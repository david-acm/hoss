// Detects whether the browser is iOS mobile (iPhone, iPad, iPod, including iPadOS Safari's desktop-class UA).
// Pure helper taking a navigator-like object so Node tests cover every branch without a DOM.
export function isIosMobile(nav = globalThis.navigator) {
  if (!nav) return false;
  const ua = typeof nav.userAgent === "string" ? nav.userAgent : "";
  if (/Windows Phone|IEMobile|Android/i.test(ua)) return false;
  if (/iPhone|iPad|iPod/i.test(ua)) return true;
  const platform = typeof nav.platform === "string" ? nav.platform : "";
  const touchPoints = typeof nav.maxTouchPoints === "number" ? nav.maxTouchPoints : 0;
  return (platform === "MacIntel" || /Macintosh/i.test(ua)) && touchPoints > 1;
}
