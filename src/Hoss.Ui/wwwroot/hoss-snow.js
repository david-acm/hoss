// The season's snowfall in depth (Components/Season/Snowfall): each layer is shifted by its depth (data-shift, px at full
// tilt) as the phone tilts, so the near snow moves most and the page reads as a window onto falling snow.
//
// What moves it, in order: the device's orientation (deviceorientation: how the phone is held when the first reading
// comes in is the middle, and the middle follows slowly, so holding it at any angle comes to rest); on a desktop the
// mouse pointer's place on the screen; and with neither, a slow drift. Smooth (one requestAnimationFrame loop easing
// towards the target), cheap (a transform on three layers, nothing that lays the page out) and stopped while the page
// is hidden. With prefers-reduced-motion nothing follows the tilt (the CSS also holds the flakes still).
//
// iOS asks before a page may read the orientation (DeviceOrientationEvent.requestPermission). That is asked only from a
// tap on the page's own ground (never a button, a link or a field, so it never interrupts a move), never on load, and
// only once while the page is open: a refusal is final. In the iOS app the shell answers for the web view and asks for
// the page as the snow starts (Snowfall: MotionAccess; Platforms/iOS/MotionPermission), so no tap is needed and no
// question shows there.
//
// The tilt is read on the device only: never kept, never sent anywhere.

const ease = 0.08;            // how much of the way to the target each frame covers
const range = 30;             // degrees of tilt for the full shift
const recentre = 0.004;       // how fast the middle follows the way the phone is held
const idleAfter = 4000;       // ms without a reading or a pointer before the drift takes over

const runs = new Map();       // root element -> its run
let asked = false;            // iOS: the question was asked (once while the page is open)

const clamp = v => Math.max(-1, Math.min(1, v));
const reduced = () => matchMedia('(prefers-reduced-motion: reduce)').matches;

function onOrientation(run, e) {
  if (e.gamma == null || e.beta == null) return;
  if (!run.centre) run.centre = { x: e.gamma, y: e.beta };
  run.centre.x += (e.gamma - run.centre.x) * recentre;
  run.centre.y += (e.beta - run.centre.y) * recentre;
  run.target = { x: clamp((e.gamma - run.centre.x) / range), y: clamp((e.beta - run.centre.y) / range) };
  run.sensor = performance.now();
}

function onPointer(run, e) {
  if (e.pointerType !== 'mouse') return;
  if (performance.now() - run.sensor < idleAfter) return;   // the device's tilt comes first
  run.target = { x: clamp(e.clientX / innerWidth * 2 - 1), y: clamp(e.clientY / innerHeight * 2 - 1) };
  run.pointer = performance.now();
}

// iOS: the first tap on the page's ground asks, once.
function onTap(e) {
  if (asked || typeof DeviceOrientationEvent === 'undefined' || typeof DeviceOrientationEvent.requestPermission !== 'function') return;
  if (e.target instanceof Element && e.target.closest('button, a, input, select, textarea, label, [role=button], [role=dialog]')) return;
  asked = true;
  DeviceOrientationEvent.requestPermission().catch(() => {});
}

function frame(run, now) {
  run.raf = 0;
  if (document.hidden) return;
  const quiet = now - Math.max(run.sensor, run.pointer) > idleAfter;
  const goal = quiet ? { x: Math.sin(now / 7000) * 0.25, y: Math.sin(now / 9000) * 0.15 } : run.target;
  run.at.x += (goal.x - run.at.x) * ease;
  run.at.y += (goal.y - run.at.y) * ease;
  for (const layer of run.layers) {
    const shift = layer.shift;
    layer.el.style.transform = `translate3d(${(-run.at.x * shift).toFixed(2)}px, ${(-run.at.y * shift * 0.5).toFixed(2)}px, 0)`;
  }
  run.raf = requestAnimationFrame(t => frame(run, t));
}

function resume(run) {
  if (!run.raf && !document.hidden) run.raf = requestAnimationFrame(t => frame(run, t));
}

/** Starts the snow at `root` (the snowfall element) following the tilt; does nothing with reduced motion. */
export function start(root) {
  if (!root || runs.has(root)) return;
  if (reduced()) {
    root.dataset.tilt = 'off';
    return;
  }
  const run = {
    layers: [...root.querySelectorAll('[data-shift]')].map(el => ({ el, shift: +el.dataset.shift || 0 })),
    at: { x: 0, y: 0 }, target: { x: 0, y: 0 }, centre: null, sensor: -Infinity, pointer: -Infinity, raf: 0,
  };
  run.handlers = {
    deviceorientation: e => onOrientation(run, e),
    pointermove: e => onPointer(run, e),
    pointerup: onTap,
  };
  run.visibility = () => (document.hidden ? (cancelAnimationFrame(run.raf), run.raf = 0) : resume(run));
  for (const [type, handler] of Object.entries(run.handlers)) addEventListener(type, handler, { passive: true });
  document.addEventListener('visibilitychange', run.visibility);
  runs.set(root, run);
  root.dataset.tilt = 'on';
  resume(run);
}

/** Stops following the tilt at `root` (the page is going). */
export function stop(root) {
  const run = runs.get(root);
  if (!run) return;
  cancelAnimationFrame(run.raf);
  for (const [type, handler] of Object.entries(run.handlers)) removeEventListener(type, handler);
  document.removeEventListener('visibilitychange', run.visibility);
  runs.delete(root);
}
