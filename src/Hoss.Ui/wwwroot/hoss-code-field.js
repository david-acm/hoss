// The landing page's GOT A CODE? field on a phone (Pages/Home.razor). While it has the focus the page keeps only the
// sign and the field (Blazor marks the landing `typing-code`; Home.razor.css hides the rest), so the field moves up to
// just below the sign, in sight above the on-screen keyboard. This module makes that a move, not a jump, and keeps the
// page at its top while the code is typed.
//
// Why the page must be brought back: iOS (Safari and the app's web view) lays the keyboard over the page and, as the
// field takes the focus, pans the page up by as much as it takes to show the field above the keyboard. The field then
// moves up under the sign and that pan is left showing bare wood below it (the owner's iPhone, #276). So as the page
// changes, it goes back to its top whenever the field, in its new place, fits above the keyboard (the visual viewport's
// height), and again each time iOS pans while the code is typed.
//
// The move (FLIP): where the field was on screen is noted as it takes or loses the focus; once the page has changed,
// the field starts where it was (--code-from, a translate) and settles into its new place by the CSS animation
// (`data-code-motion` on the landing: `up`, or `back` as the field lets go and the rest of the landing fades back in).
// With prefers-reduced-motion the CSS fades it in place instead. A desktop's landing never changes, so nothing moves.
//
// It also minds the name field: a way in tapped without a name points at it (Home.razor's NamedAsync), and a phone opens
// its keyboard only for a focus given within the tap. The server's comes too late for that, so this gives it here first.
// With a game to go back to (`resuming`) the page asks about that game first, so the field waits.

// What becomes of a name once it is submitted is hoss-name-field.js's, watched along with the code field.

import { watchName } from './hoss-name-field.js';

const pages = new WeakMap();

export function watch(landing) {
  if (!landing || pages.has(landing)) return;
  const field = landing.querySelector('.code-join');
  if (!field) return;

  const typing = () => landing.classList.contains('typing-code');
  const sight = () => window.visualViewport?.height ?? window.innerHeight;
  let was = typing();
  let fromTop = null;   // the field's top on the page (not the screen) as it took or lost the focus
  let restBottom = 0;   // the field's bottom on the page in its place while the code is typed

  const note = () => { fromTop = field.getBoundingClientRect().top + window.scrollY; };

  // Back to the top while the field fits above the keyboard there: no bare wood, nothing to scroll back.
  const settle = () => {
    if (typing() && window.scrollY > 0 && restBottom <= sight()) window.scrollTo(0, 0);
  };

  const done = e => {
    if (e.target !== field) return;
    delete landing.dataset.codeMotion;
    field.style.removeProperty('--code-from');
  };

  const changed = () => {
    const now = typing();
    if (now === was) return;
    was = now;
    const onScreen = (fromTop ?? field.getBoundingClientRect().top + window.scrollY) - window.scrollY;
    fromTop = null;
    if (now) {
      restBottom = field.getBoundingClientRect().bottom + window.scrollY;
      settle();
    }
    const shift = onScreen - field.getBoundingClientRect().top;
    if (Math.abs(shift) < 1) return;
    field.style.setProperty('--code-from', `${shift}px`);
    delete landing.dataset.codeMotion;
    void field.offsetWidth;   // restart the animation should the field turn back mid-way
    landing.dataset.codeMotion = now ? 'up' : 'back';
  };

  const askForTheName = e => {
    if (landing.classList.contains('resuming') || !e.target.closest('.tile, .learn-link')) return;
    const name = landing.querySelector('#name');
    if (name && !name.value.trim()) name.focus();
  };

  const letGoOfTheName = watchName(landing);
  const observer = new MutationObserver(changed);
  observer.observe(landing, { attributes: true, attributeFilter: ['class'] });
  landing.addEventListener('click', askForTheName);
  field.addEventListener('focusin', note);
  field.addEventListener('focusout', note);
  field.addEventListener('animationend', done);
  field.addEventListener('animationcancel', done);
  window.visualViewport?.addEventListener('resize', settle);
  window.visualViewport?.addEventListener('scroll', settle);
  window.addEventListener('scroll', settle);

  // A tap that came before this module was loaded has already changed the page: bring it to its top all the same.
  if (was) {
    restBottom = field.getBoundingClientRect().bottom + window.scrollY;
    settle();
  }
  landing.dataset.codeWatched = '';   // ready (the E2E tests wait for it before they tap)

  pages.set(landing, () => {
    letGoOfTheName();
    observer.disconnect();
    landing.removeEventListener('click', askForTheName);
    field.removeEventListener('focusin', note);
    field.removeEventListener('focusout', note);
    field.removeEventListener('animationend', done);
    field.removeEventListener('animationcancel', done);
    window.visualViewport?.removeEventListener('resize', settle);
    window.visualViewport?.removeEventListener('scroll', settle);
    window.removeEventListener('scroll', settle);
    delete landing.dataset.codeWatched;
  });
}

export function unwatch(landing) {
  pages.get(landing)?.();
  pages.delete(landing);
}
