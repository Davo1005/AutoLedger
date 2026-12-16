# AutoLedger

AutoLedger helps a used-car dealer see what one vehicle cost, what it earned and how much the buyer still owes. This local demonstration includes Armenian, English and Russian interfaces and settlement exports.

## Run a demo

Use Python 3.9 or later, the .NET 10 SDK selected by `global.json`, and PostgreSQL 18 command-line tools. Use a regular operating-system account that can run `initdb`. Put `initdb`, `pg_ctl` and `psql` on PATH, or set `AUTOLEDGER_PG_BIN` to their directory. Initial dependency restore needs access to NuGet or a populated package cache. From the checkout root run:

```text
python demo.py verify
python demo.py start
python demo.py seed
```

Open the URL printed by the launcher. The default card is `http://localhost:58541/?stock=AL-DEMO-001`. Use a separate browser profile when running another AutoLedger demo on localhost. Choose a language and sign in as `owner`. The launcher generates distinct local passwords in `.local/demo/accounts.json`. The file contains private credentials. For the other views, sign in as `sales`, `accountant` or `other-owner`.

The seed records a 12,000 USD purchase, 2,500 USD shipping and a 400,000 AMD repair at 400 AMD per USD. It also records a later quote of 410. The settled card shows 15,500 USD landed cost, an 18,000 USD sale, 2,500 USD gross profit, 6,000 USD received and 12,000 USD due.

| Language | Open the seeded card |
| --- | --- |
| Հայերեն | Ընտրեք «Հայերեն» և բացեք մեքենայի քարտը։ Ինքնարժեքը 15 500 USD է, համախառն շահույթը՝ 2 500 USD։ |
| English | Choose English and open the vehicle card. Landed cost is 15,500 USD and gross profit is 2,500 USD. |
| Русский | Выберите русский язык и откройте карточку машины. Себестоимость составляет 15 500 USD, валовая прибыль — 2 500 USD. |

## Test, stop and reopen

### Import vehicles

Sign in as `owner` and open `/?view=import` on the running demo. The [mixed sample](web/public/examples/vehicle-import-review.csv) contains three rows. Preview the rows, switch languages and inspect the amount and currency errors. Correct the negative price and change the unsupported currency to USD in your local copy. Select the corrected file and confirm. A successful commit adds every row in one transaction. Repeating it keeps the saved cars and returns a conflict. Each file can contain up to 200 data rows and 128 KiB of UTF-8 CSV.

If upgrading an existing checkout, close its pages, stop the running demo and run `python demo.py prepare` before starting the new revision. This rebuilds the API and installs the matching browser assets alongside the existing local database.

### Run the tests

```text
python demo.py test
python demo.py status
python demo.py stop
python demo.py start
```

The test command runs the Release build, xUnit tests and HTTP integration checks with PostgreSQL in a generated schema. It closes a cluster it started just for the test. Before stopping the demo, close its pages and finish any database work. The stop command keeps the database and credentials under `.local/demo`. The next start opens the same data. Use `AUTOLEDGER_HTTP_PORT` and `AUTOLEDGER_PG_PORT` before the first run to select free ports. The defaults are 58541 and 58542. Health and database readiness are available at `/health` and `/ready`.

## Source and verification

- [Architecture and data model](docs/ARCHITECTURE.md)
- [Current handoff](HANDOFF.md), [settlement verification](qa/autoledger-001.md) and [import verification](qa/autoledger-002.md)
- [Product requirements](01_AutoDealer_MasterPrompt.md)
- [Application and compiled UI fingerprints](docs/accepted-files.sha256)
- [Dealer presentation](marketing/index.html)
- [Third-party component inventory](docs/components/third-party.csv) and [license](LICENSE)

The native launcher serves the included UI and import sample from the accepted build. To build the UI from source, run `npm ci` and `npm run build` in `web/` with Node 24. The compiled application is written to `web/dist`. See the [contributor instructions](AGENTS.md) for source verification.

An alternative Docker Compose configuration builds both UI and API from source and stores PostgreSQL and application keys in named volumes. Run `python demo.py compose-env`, then `docker compose --env-file .local/demo/compose.env up --build -d`. The containerized site binds to 127.0.0.1 on the configured HTTP port. After closing demo sessions, `docker compose --env-file .local/demo/compose.env down` stops the services and retains the volumes. Use one installation mode per demo.
