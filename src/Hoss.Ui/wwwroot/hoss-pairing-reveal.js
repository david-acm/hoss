// Pairing reveal at game start (issue 337): holds the two teams in the centre of the table, then measures each
// player's final seat badge around the table and writes --to-x / --to-y / --to-scale onto each chip before
// switching data-phase to "fly". Any tap or Escape dismisses immediately without swallowing the tap.
let activeStop = null;

function readMotionMs(name, fallback) {
  if (typeof getComputedStyle !== 'function' || !document?.documentElement) return fallback;
  const raw = getComputedStyle(document.documentElement).getPropertyValue(`--hoss-motion-${name}`).trim();
  const value = parseFloat(raw);
  return Number.isFinite(value) && value > 0 ? value : fallback;
}

function seatBadgeFor(spot) {
  const el = spot === 'bottom'
    ? document.querySelector('[data-testid=my-badge]')
    : document.querySelector(`[data-testid=table-seat-${spot}] [data-testid^="seat-badge-"]`);
  if (!el) return null;
  const rect = el.getBoundingClientRect();
  return rect.width > 0 && rect.height > 0 ? el : null;
}

export function play(layer) {
  stop();
  if (!layer || typeof window === 'undefined') return Promise.resolve('done');

  const reduced = window.matchMedia?.('(prefers-reduced-motion: reduce)')?.matches === true;
  if (reduced) layer.dataset.reducedMotion = 'true';

  const enterMs = readMotionMs('enter', 440);
  const moveMs = readMotionMs('move', 360);
  const holdMs = reduced ? Math.round(enterMs * 2.8) : Math.round(enterMs * 2.2);
  const flyMs = reduced ? Math.round(enterMs * 0.9) : Math.round(moveMs * 2.1);

  return new Promise(resolve => {
    let settled = false;
    let holdTimer = null;
    let flyTimer = null;

    const finish = reason => {
      if (settled) return;
      settled = true;
      clearTimeout(holdTimer);
      clearTimeout(flyTimer);
      document.removeEventListener('pointerdown', onDismiss, true);
      document.removeEventListener('keydown', onKey, true);
      if (activeStop === abort) activeStop = null;
      resolve(reason);
    };

    const abort = () => finish('stopped');
    const onDismiss = () => finish('dismissed');
    const onKey = e => {
      if (e.key === 'Escape') finish('dismissed');
    };

    activeStop = abort;
    document.addEventListener('pointerdown', onDismiss, true);
    document.addEventListener('keydown', onKey, true);

    holdTimer = setTimeout(() => {
      if (settled) return;
      if (!reduced) {
        layer.querySelectorAll('[data-seat-spot]').forEach(chip => {
          const target = seatBadgeFor(chip.dataset.seatSpot);
          if (!target) return;
          const from = chip.getBoundingClientRect();
          const to = target.getBoundingClientRect();
          const dx = (to.left + to.width / 2) - (from.left + from.width / 2);
          const dy = (to.top + to.height / 2) - (from.top + from.height / 2);
          const scale = from.width > 0 ? Math.min(1.05, Math.max(0.72, to.width / from.width)) : 1;
          chip.style.setProperty('--to-x', `${Math.round(dx)}px`);
          chip.style.setProperty('--to-y', `${Math.round(dy)}px`);
          chip.style.setProperty('--to-scale', scale.toFixed(3));
        });
      }
      layer.dataset.phase = 'fly';
      flyTimer = setTimeout(() => finish('done'), flyMs);
    }, holdMs);
  });
}

export function stop() {
  if (activeStop) activeStop();
}
