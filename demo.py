"""Run a checkout-local AutoLedger demo with Python 3.9+, .NET 10 and PostgreSQL 18."""
import argparse
from contextlib import contextmanager
import hashlib
from http.cookiejar import CookieJar
import json
import os
from pathlib import Path
import secrets
import shutil
import socket
import subprocess
import sys
import time
import urllib.error
import urllib.request
import uuid

ROOT = Path(__file__).resolve().parent
LOCAL = ROOT / ".local" / "demo"
DATA = LOCAL / "pgdata"
RELEASE = LOCAL / "app"
PWFILE = LOCAL / "accounts.json"
PIDFILE = LOCAL / "api.pid"
WEB_HOST = "127.0.0.1"
NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)


@contextmanager
def command_lock():
    LOCAL.mkdir(parents=True, exist_ok=True)
    with (LOCAL / "launcher.lock").open("a+b") as lock:
        lock.seek(0)
        try:
            if os.name == "nt":
                import msvcrt
                msvcrt.locking(lock.fileno(), msvcrt.LK_NBLCK, 1)
            else:
                import fcntl
                fcntl.flock(lock, fcntl.LOCK_EX | fcntl.LOCK_NB)
        except OSError:
            raise ValueError("Another command is managing this checkout. Let it finish first.")
        yield


def run(args, **kwargs):
    return subprocess.run([str(a) for a in args], cwd=ROOT, check=True, **kwargs)


def pg(name):
    directory = os.environ.get("AUTOLEDGER_PG_BIN")
    found = shutil.which(name, path=directory) if directory else shutil.which(name)
    if not found:
        raise ValueError(f"Install PostgreSQL 18 or set AUTOLEDGER_PG_BIN to the directory containing {name}.")
    return found


def settings():
    LOCAL.mkdir(parents=True, exist_ok=True)
    if not PWFILE.exists():
        values = {name: secrets.token_hex(24) for name in
                  ("owner", "sales", "accountant", "other-owner", "app", "admin")}
        values.update(http_port=int(os.getenv("AUTOLEDGER_HTTP_PORT", "58541")),
                      pg_port=int(os.getenv("AUTOLEDGER_PG_PORT", "58542")))
        if any(not 1024 <= values[key] <= 65535 for key in ("http_port", "pg_port")):
            raise ValueError("Choose local ports between 1024 and 65535.")
        with PWFILE.open("x", encoding="utf8") as stream:
            json.dump(values, stream, indent=2)
    return json.loads(PWFILE.read_text(encoding="utf8"))


def free_port(host, port):
    with socket.socket() as listener:
        listener.bind((host, port))


def db_running():
    return (DATA / "PG_VERSION").is_file() and subprocess.run(
        [pg("pg_ctl"), "status", "-D", str(DATA)], stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL).returncode == 0


def sql(cfg, script):
    env = dict(os.environ, PGPASSWORD=cfg["admin"], AL_APP_PASSWORD=cfg["app"])
    return run([pg("psql"), "-X", "-A", "-t", "-v", "ON_ERROR_STOP=1", "-h", "127.0.0.1",
                "-p", cfg["pg_port"], "-U", "al_demo_admin", "-d", "postgres"],
               input=script, env=env, text=True, stdout=subprocess.PIPE).stdout.strip()


def start_db(cfg):
    if not (DATA / "PG_VERSION").exists():
        # initdb reads only this short-lived password file.
        key = LOCAL / "init.pw"
        try:
            with key.open("x", encoding="ascii") as stream:
                stream.write(cfg["admin"] + "\n")
            run([pg("initdb"), "-D", DATA, "-U", "al_demo_admin", "--encoding=UTF8",
                 "--locale=C", "-A", "scram-sha-256", f"--pwfile={key}"])
        finally:
            key.unlink(missing_ok=True)
    if not db_running():
        free_port("127.0.0.1", cfg["pg_port"])
        pg_options = f"-h 127.0.0.1 -p {cfg['pg_port']}"
        if os.name != "nt":
            pg_options += ' -k ""'
        run([pg("pg_ctl"), "-D", DATA, "-l", LOCAL / "postgres.log",
             "-o", pg_options, "-w", "start"], creationflags=NO_WINDOW)
    if not Path(sql(cfg, "SHOW data_directory;")).samefile(DATA):
        raise ValueError("The database port belongs to another PostgreSQL cluster.")
    sql(cfg, r"""\getenv app_pw AL_APP_PASSWORD
SELECT format('CREATE ROLE al_app LOGIN NOSUPERUSER NOCREATEDB NOCREATEROLE PASSWORD %L', :'app_pw')
WHERE NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'al_app') \gexec
SELECT 'CREATE DATABASE autoledger OWNER al_app'
WHERE NOT EXISTS (SELECT FROM pg_database WHERE datname = 'autoledger') \gexec
""")


def app_env(cfg):
    env = dict(os.environ)
    env.update(ConnectionStrings__AutoLedger=f"Host=127.0.0.1;Port={cfg['pg_port']};Database=autoledger;Username=al_app;Password={cfg['app']}",
               ASPNETCORE_ENVIRONMENT="Development", DOTNET_ENVIRONMENT="Development",
               AutoLedger__DemoPassword=cfg["owner"], AutoLedger__SalesPassword=cfg["sales"],
               AutoLedger__AccountantPassword=cfg["accountant"], AutoLedger__OtherOwnerPassword=cfg["other-owner"],
               AutoLedger__LocalIdleStop="true", AutoLedger__PreviewControlDirectory=str(LOCAL))
    return env


def http(cfg):
    origin = f"http://localhost:{cfg['http_port']}"
    browser = urllib.request.build_opener(urllib.request.ProxyHandler({}),
                                         urllib.request.HTTPCookieProcessor(CookieJar()))
    def request(path, data=None, token=None):
        headers = {"Origin": origin}
        body = None
        if data is not None:
            headers["Content-Type"] = "application/json"
            body = json.dumps(data).encode()
        if token:
            headers["X-CSRF-TOKEN"] = token
        req = urllib.request.Request(origin + path, data=body, headers=headers)
        with browser.open(req, timeout=4) as response:
            return json.load(response)
    return origin, request


def reachable(request, path):
    try:
        return request(path)
    except (OSError, ValueError):
        return None


def prepare():
    run(["dotnet", "restore", "AutoLedger.slnx", "--locked-mode", "--disable-parallel"])
    run(["dotnet", "publish", "src/AutoLedger.Api/AutoLedger.Api.csproj", "-c", "Release",
         "-m:1", "--no-restore", "-o", RELEASE])
    shutil.copytree(ROOT / "demo-ui", RELEASE / "wwwroot", dirs_exist_ok=True)


def start(cfg):
    origin, request = http(cfg)
    if PIDFILE.exists() and reachable(request, "/ready") == {"status": "ready"}:
        print(origin)
        return
    if not (RELEASE / "AutoLedger.Api.dll").exists():
        prepare()
    free_port(WEB_HOST, cfg["http_port"])
    owned_db = not db_running()
    app = None
    try:
        start_db(cfg)
        with (LOCAL / "app.log").open("ab") as log:
            app = subprocess.Popen(["dotnet", "AutoLedger.Api.dll", "--urls", f"http://{WEB_HOST}:{cfg['http_port']}"], cwd=RELEASE,
                                   env=app_env(cfg), stdout=log, stderr=subprocess.STDOUT,
                                   stdin=subprocess.DEVNULL, creationflags=NO_WINDOW,
                                   start_new_session=os.name != "nt")
        PIDFILE.write_text(str(app.pid), encoding="ascii")
        for _ in range(120):
            if app.poll() is not None:
                raise ValueError("API startup failed. Inspect .local/demo/app.log.")
            if reachable(request, "/ready") == {"status": "ready"}:
                print(origin, "• demo credentials are in .local/demo/accounts.json")
                return
            time.sleep(0.5)
        raise ValueError("API startup exceeded its readiness window.")
    except BaseException:
        if app is not None and app.poll() is None:
            app.terminate()
            app.wait(timeout=15)
        if app is not None:
            PIDFILE.unlink(missing_ok=True)
        if owned_db and db_running():
            run([pg("pg_ctl"), "-D", DATA, "-m", "smart", "-w", "stop"])
        raise


def seed(cfg):
    origin, request = http(cfg)
    session = request("/api/v1/session")
    logged_in = request("/api/v1/login", {"userName":"owner", "password":cfg["owner"]}, session["csrfToken"])
    def post(route, data):
        return request("/api/v1/" + route, data, logged_in["csrfToken"])
    vehicle = "vehicles/AL-DEMO-001"
    try:
        card = request("/api/v1/" + vehicle)
    except urllib.error.HTTPError as error:
        if error.code != 404:
            raise
        card = post("vehicles", {"stockId":"AL-DEMO-001", "purchaseAmount":12000, "purchaseCurrency":"USD"})
    if card["purchaseUsd"] != 12000:
        raise ValueError("The example stock ID already has a different purchase.")
    def request_id(label):
        return str(uuid.uuid5(uuid.NAMESPACE_URL, "urn:autoledger:demo:AL-DEMO-001:" + label))
    if not card["sale"]:
        rates = request("/api/v1/exchange-rates")
        for date, rate in (("2026-12-01",400), ("2026-12-02",410)):
            entry = next((r for r in rates if r["rateDate"] == date and r["currency"] == "AMD"), None)
            if entry is None:
                post("exchange-rates", {"currency":"AMD", "rateDate":date, "source":"DEMO-FX", "unitsPerUsd":rate})
            elif entry["unitsPerUsd"] != rate or entry["source"] != "DEMO-FX":
                raise ValueError("A different quote already exists for the example date.")
        for kind, amount, currency in (("Shipping",2500,"USD"), ("Repair",400000,"AMD")):
            card = post(vehicle + "/costs", {"category":kind, "amount":amount, "currency":currency,
                        "rateDate":"2026-12-01", "requestId":request_id(kind)})
        if card["landedCostUsd"] != 15500:
            raise ValueError("The example car has other costs. Inspect its card before selling.")
        if card["status"] != "Reserved":
            post(vehicle + "/reservations", {})
        card = post(vehicle + "/sales", {"amountUsd":18000})
    if card["sale"]["amountUsd"] != 18000 or card["landedCostUsd"] != 15500:
        raise ValueError("The existing sale differs from the example.")
    if not card["paidUsd"]:
        card = post(vehicle + "/payments", {"amountUsd":6000, "requestId":request_id("payment")})
    if (card["paidUsd"], card["balanceDueUsd"], card["sale"]["grossProfitUsd"]) != (6000,12000,2500):
        raise ValueError("The example vehicle's settlement differs from the expected totals.")
    print(origin + "/?stock=AL-DEMO-001", "• cost 15500 USD, profit 2500 USD, paid 6000 USD, due 12000 USD")


def stop(cfg):
    _, request = http(cfg)
    if PIDFILE.exists() and reachable(request, "/health"):
        status = request("/api/local-lifecycle")
        if status["activePages"]:
            raise ValueError("Close the open AutoLedger pages before stopping the demo.")
        pid = int(PIDFILE.read_text(encoding="ascii"))
        (LOCAL / f"stop-{pid}").write_text("released", encoding="ascii")
        for _ in range(35):
            if not reachable(request, "/health"):
                break
            time.sleep(1)
        else:
            raise ValueError("The stamped API did not stop. Leave its database running.")
    elif PIDFILE.exists():
        free_port(WEB_HOST, cfg["http_port"])
    PIDFILE.unlink(missing_ok=True)
    if db_running():
        if sql(cfg, "SELECT count(*) FROM pg_stat_activity WHERE datname='autoledger';") != "0":
            raise ValueError("An active demo database session is still using this cluster.")
        run([pg("pg_ctl"), "-D", DATA, "-m", "smart", "-w", "stop"])


def test(cfg):
    owned_db = not db_running()
    try:
        start_db(cfg)
        run(["dotnet", "restore", "AutoLedger.slnx", "--locked-mode", "--disable-parallel"])
        run(["dotnet", "build", "AutoLedger.slnx", "-c", "Release", "-m:1", "--no-restore"])
        for suite in ("Unit", "Integration"):
            run(["dotnet", "test", f"tests/{suite}/AutoLedger.{suite}.csproj", "-c", "Release",
                 "--no-build", "--no-restore", "-m:1", "--", "RunConfiguration.MaxCpuCount=1"], env=app_env(cfg))
    finally:
        if owned_db and db_running():
            run([pg("pg_ctl"), "-D", DATA, "-m", "smart", "-w", "stop"])


def compose_env(cfg):
    path = LOCAL / "compose.env"
    names = {"AL_DB_ADMIN_PASSWORD":"admin", "AL_DB_APP_PASSWORD":"app", "AL_DEMO_PASSWORD":"owner",
             "AL_DEMO_SALES_PASSWORD":"sales", "AL_DEMO_ACCOUNTANT_PASSWORD":"accountant",
             "AL_DEMO_OTHER_OWNER_PASSWORD":"other-owner", "AL_HTTP_PORT":"http_port"}
    path.write_text("".join(f"{key}={cfg[value]}\n" for key, value in names.items()), encoding="ascii")
    print("Generated .local/demo/compose.env")


def verify():
    lines = (ROOT / "docs/accepted-files.sha256").read_text(encoding="utf8").splitlines()
    for line in lines:
        expected, name = line.split("  ", 1)
        if hashlib.sha256((ROOT / name).read_bytes()).hexdigest() != expected:
            raise ValueError("Accepted file differs: " + name)
    print(f"Verified {len(lines)} accepted files.")


if __name__ == "__main__":
    os.umask(0o077)
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("action", choices=["verify","prepare","start","seed","test","stop","status","compose-env"])
    action = parser.parse_args().action
    try:
        if action == "verify": verify()
        else:
            with command_lock():
                if action == "prepare": prepare()
                else:
                    config = settings()
                    if action == "start": start(config)
                    elif action == "seed": seed(config)
                    elif action == "test": test(config)
                    elif action == "stop": stop(config)
                    elif action == "compose-env": compose_env(config)
                    else: print(reachable(http(config)[1], "/ready") or "offline")
    except (OSError, ValueError, subprocess.CalledProcessError) as error:
        sys.exit(str(error))
