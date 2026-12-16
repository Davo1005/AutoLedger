function isLocalPage(): boolean {
  const { protocol, hostname, origin } = window.location;
  if (protocol !== "http:" && protocol !== "https:") return false;
  if (hostname !== "localhost" && hostname !== "[::1]" && !/^127(?:\.\d{1,3}){3}$/.test(hostname)) return false;

  // A foreign site embedding the dealer UI does not own a local preview visit.
  try {
    let frame: Window = window;
    while (frame.parent !== frame) {
      frame = frame.parent;
      if (frame.location.origin !== origin) return false;
    }
  } catch {
    return false;
  }
  return true;
}

export function trackLocalPreviewPage(): (() => void) | undefined {
  if (!isLocalPage() || typeof EventSource !== "function" || typeof window.crypto?.randomUUID !== "function") return;

  let page: { stream: EventSource; path: string } | undefined;

  function openPage() {
    if (page) return;
    const path = "/api/local-lifecycle/pages/" + crypto.randomUUID();
    // EventSource reconnects to this same ID while the document is still active.
    page = { path, stream: new EventSource(path + "/events") };
  }

  function closePage() {
    if (!page) return;
    const { stream, path } = page;
    page = undefined;
    stream.close();
    const closeUrl = path + "/close";
    if (navigator.sendBeacon?.(closeUrl)) return;
    // If the browser cannot queue a beacon, request a close that survives unloading.
    void fetch(closeUrl, {
      method: "POST", keepalive: true, credentials: "same-origin",
      mode: "same-origin", redirect: "error", cache: "no-store"
    }).catch(() => {});
  }

  window.addEventListener("pagehide", closePage);
  window.addEventListener("pageshow", openPage);
  openPage();
  return () => {
    window.removeEventListener("pagehide", closePage);
    window.removeEventListener("pageshow", openPage);
    closePage();
  };
}
