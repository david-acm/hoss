// The waiting lines of the web's reconnect card (Layout/ReconnectModal): the table being set, one line and one scene at a
// time, while the page waits for a server that was asleep (docs/waiting.md). The card carries them all from the first HTML,
// hidden, because the page is cut off from the server that would render them; this script shows one after the other, and
// the last one stays. A short drop keeps the card's plain words, and so does a device with no network: there it isn't the
// table that is late. The app's own waiting card (Components/WaitingCard) keeps the same times.

const slowAfter = 2500;
const lineFor = 3000;

let card = null;
let timer = 0;

function show(at) {
  const lines = [...card.querySelectorAll('[data-waiting-line]')];
  if (navigator.onLine === false || !lines.length) return stop();   // no lines: the WaitingMessages flag is off
  lines.forEach((line, i) => { line.hidden = i !== at; });
  card.dataset.waiting = '';
  timer = at + 1 < lines.length ? setTimeout(() => show(at + 1), lineFor) : 0;
}

/** The page waits for the server: the lines come in once the wait is long enough to notice. */
export function start(modal) {
  if (card) return;
  card = modal;
  timer = setTimeout(() => show(0), slowAfter);
}

/** The wait is over. */
export function stop() {
  clearTimeout(timer);
  if (card) delete card.dataset.waiting;
  card = null;
}
