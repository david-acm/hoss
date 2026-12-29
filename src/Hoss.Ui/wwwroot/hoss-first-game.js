// The first game (Pages/Learn): each step asks for one tap, so the focus goes to that one control as it comes. A keyboard's
// Enter and a screen reader's double tap then answer the step; a finger notices nothing (no scroll, no ring).
export function focusTarget(root) {
  const target = root?.querySelector('button[data-coach="focus"]:not(:disabled)');
  if (target && document.activeElement !== target) target.focus({ preventScroll: true });
}

/** Whether the device asks for less motion: the timeline is then stepped by hand (Components/GameTimeline). */
export const reducedMotion = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

/** The timeline's board opens under its WATCH button: the page scrolls so all of it shows. */
export const bringIntoView = root => root?.scrollIntoView({ block: 'center', behavior: reducedMotion() ? 'auto' : 'smooth' });
