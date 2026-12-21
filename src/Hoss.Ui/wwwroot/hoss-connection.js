// The device's network, for the upfront connection status (Layout/ConnectionBanner, issue 332): tells the banner when the
// browser says the device went offline or came back (navigator.onLine and the online/offline events), and when the page
// is visible again after being in the background, so it can check the server at once. Whether the server itself can be
// reached is the banner's own check: a device can be "online" on a network that reaches nothing.
//
// On the web the page runs on the server (Blazor Server), and while the browser is offline the circuit cannot send a
// render: the server learns the browser went offline, but its banner never arrives. So while the browser says it is
// offline, and while it is back but the server has not answered yet, this script shows and hides the banner element
// itself, with the words the element carries in each language. Once the browser is back online and the server has
// answered the check, the element is handed back to Blazor, which renders it from ConnectionStatus.

let banner = null;
let element = null;
let checkUrl = null;
let showing = false;   // this script, not Blazor, decides what the element shows
let checking = 0;

const tell = () => {
  const online = navigator.onLine !== false;
  if (!online) {
    stopRetrying();
    showLocally("offline");
  } else if (showing) reconnected();
  banner?.invokeMethodAsync("BrowserOnlineChanged", online).catch(() => {});
};

const visible = () => {
  if (document.hidden) return;
  // Back in view while the network is back but the server was not reached: check it now.
  if (retryTimer) retryNow();
  banner?.invokeMethodAsync("PageVisible").catch(() => {});
};

// The network is back but the server did not answer the check: the script holds the offline notice and checks again
// every few seconds, and when the page is visible again, until the server answers; then it hands the element back.
const retryEvery = 5000;
let retryTimer = 0;

function stopRetrying() {
  clearTimeout(retryTimer);
  retryTimer = 0;
}

function retryLater() {
  clearTimeout(retryTimer);
  retryTimer = setTimeout(retryNow, retryEvery);
}

function retryNow() {
  clearTimeout(retryTimer);
  retryTimer = 0;
  if (showing && navigator.onLine !== false) reconnected();
  else if (showing) retryLater();
}

function words(kind) {
  const spanish = (document.documentElement.lang || "").toLowerCase().startsWith("es");
  return element.dataset[kind + (spanish ? "Es" : "En")] ?? "";
}

// Blazor renders the same element from the server's view, which can lag the browser's (its circuit may still be
// reconnecting): while this script decides, a render that changes the element is put back to what the script shows.
let localKind = null;
let observer = null;

function applyLocally() {
  if (!showing || !element || localKind === null) return;
  const kind = localKind;
  if (!element.hidden && element.dataset.state === kind) return;
  element.hidden = false;
  element.setAttribute("data-testid", "connection-status");
  element.dataset.state = kind;
  element.classList.toggle("offline", kind === "offline");
  element.classList.toggle("waiting", kind !== "offline");
  const text = element.querySelector(".connection-text");
  if (text.textContent !== words(kind)) text.textContent = words(kind);
}

function showLocally(kind) {
  if (!element) return;
  showing = true;
  localKind = kind;
  observer ??= new MutationObserver(applyLocally);
  observer.observe(element, { attributes: true, childList: true, subtree: true, characterData: true });
  applyLocally();
}

/** Back online: say it is reconnecting, and hand the element back to Blazor once the server answers. */
async function reconnected() {
  showLocally("reconnecting");
  const attempt = ++checking;
  let answered = false;
  if (new URL(checkUrl, location.href).origin !== location.origin) {
    answered = true;   // the iOS app: the server is another origin, which the page may not fetch; Blazor checks it there
  } else {
    try {
      await fetch(checkUrl, { cache: "no-store" });
      answered = true;   // any answer: the server is there
    } catch {
      answered = false;
    }
  }
  if (attempt !== checking || !showing || !element) return;
  if (!answered) {
    showLocally("offline");
    retryLater();
    return;
  }
  // The server is there. Blazor renders the banner again once its circuit is back; until then nothing is waiting.
  stopRetrying();
  showing = false;
  localKind = null;
  observer?.disconnect();
  element.hidden = true;
  element.removeAttribute("data-testid");
}

/** Starts watching for the banner; answers whether the device has a network now. */
export function watch(dotnet, bannerElement, check) {
  unwatch();
  banner = dotnet;
  element = bannerElement;
  checkUrl = check;
  window.addEventListener("online", tell);
  window.addEventListener("offline", tell);
  document.addEventListener("visibilitychange", visible);
  const online = navigator.onLine !== false;
  if (!online) showLocally("offline");
  return online;
}

/** Stops watching (the page is leaving). */
export function unwatch() {
  window.removeEventListener("online", tell);
  window.removeEventListener("offline", tell);
  document.removeEventListener("visibilitychange", visible);
  stopRetrying();
  banner = null;
  element = null;
  showing = false;
  localKind = null;
  observer?.disconnect();
  checking++;
}
