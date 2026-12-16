// The page's language (Layout/LanguageProvider): what the browser or the device prefers, read once per visit and
// never sent anywhere, and the page's lang attribute, so a screen reader speaks the page in its language.

export function preferred() {
  const list = navigator.languages && navigator.languages.length ? navigator.languages : [navigator.language];
  return Array.from(list).filter(tag => typeof tag === 'string' && tag.length > 0);
}

export function mark(tag) {
  document.documentElement.lang = tag;
}
