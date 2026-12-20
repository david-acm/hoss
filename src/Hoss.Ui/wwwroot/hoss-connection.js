// The device's network, for the upfront connection status (Layout/ConnectionBanner, #332): tells the banner when the
// browser says the device went offline or came back (navigator.onLine and the online/offline events), and when the page
// is visible again after being in the background, so it can check the server at once. Whether the server itself can be
// reached is the banner's own check: a device can be "online" on a network that reaches nothing.

let banner = null;

const tell = () => banner?.invokeMethodAsync("BrowserOnlineChanged", navigator.onLine !== false);
const visible = () => {
  if (!document.hidden) banner?.invokeMethodAsync("PageVisible");
};

/** Starts watching for the banner; answers whether the device has a network now. */
export function watch(dotnet) {
  unwatch();
  banner = dotnet;
  window.addEventListener("online", tell);
  window.addEventListener("offline", tell);
  document.addEventListener("visibilitychange", visible);
  return navigator.onLine !== false;
}

/** Stops watching (the page is leaving). */
export function unwatch() {
  window.removeEventListener("online", tell);
  window.removeEventListener("offline", tell);
  document.removeEventListener("visibilitychange", visible);
  banner = null;
}
