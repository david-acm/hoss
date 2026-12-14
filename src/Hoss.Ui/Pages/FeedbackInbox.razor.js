// The owner's inbox key. It arrives once in the URL fragment (/feedback-inbox#key=...), which the browser never sends
// to the server, so it lands in no request log; it is kept for this tab only and wiped from the address bar at once.
const storageKey = 'hoss-inbox-key';

export function takeKey() {
  const match = /(?:^#|&)key=([^&]+)/.exec(location.hash);
  if (match) {
    sessionStorage.setItem(storageKey, decodeURIComponent(match[1]));
    history.replaceState(history.state, '', location.pathname + location.search);
  }
  return sessionStorage.getItem(storageKey);
}
