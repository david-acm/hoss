// The season's snowfall in depth (Components/Season/Snowfall): each layer is shifted by its depth (data-shift, px; at
// full tilt it moves `reach` of that) as the phone tilts, so the near snow moves most and the page reads as a window onto
// falling snow.
//
// What moves it, in order: the device's orientation (deviceorientation: how the phone is held when the first reading
// comes in is the middle, and the middle follows slowly, so holding it at any angle comes to rest); on a desktop the
// mouse pointer's place on the screen; and with neither, a slow drift. Smooth: each tilt reading is first averaged
// with the ones before (`steady`), then one requestAnimationFrame loop glides towards it (`glide`, by the time between
// frames, so a hand's tremor and sway never make the flakes tremble), cheap (a transform on three layers, nothing that lays the page out) and stopped while the page
// is hidden. With prefers-reduced-motion nothing follows the tilt (the CSS also holds the flakes still).
//
// iOS asks before a page may read the orientation and the motion (one question for both: WebKit's
// DeviceOrientationAndMotionAccessController, asked by DeviceOrientationEvent.requestPermission). That is asked only from a
// tap on the page's own ground (never a button, a link or a field, so it never interrupts a move), never on load, and
// only once while the page is open: a refusal is final. In the iOS app the shell answers for the web view and asks for
// the page as the snow starts (Snowfall: MotionAccess; Platforms/iOS/MotionPermission), so no tap is needed and no
// question shows there.
//
// A shake of the phone (devicemotion; the tilt only leans the snow) or, on a desktop, a few quick sweeps of the mouse
// blow up a blizzard (hoss-blizzard.js decides when and how strong): the storm layer's extra flakes show (--storm),
// every flake falls faster (the animations' playbackRate) and the layers slant with the tilt (a skew), then it calms. Nothing new is drawn: the storm flakes are
// part of the page from the start, still and unseen while it is calm.
//
// The tilt and the motion are read on the device only: never kept, never sent anywhere.

import * as blizzard from './hoss-blizzard.js';

// Calmer since TestFlight build 64 (owner: "too sensitive, mild it down"). It was: a frame covered 0.08 of the way (about
// 0.2 s to settle), 30° for the full shift and the full data-shift (near snow 1.07 px a degree, at most 32 px). Then
// (owner: "increase the parallax a bit, not the sensitivity") a real tilt leans further, at most 30 px, not 21, while a
// small tilt moves about as little as before: the lean grows faster than the tilt (`gentle`, see lean()).
const reach = 0.95;           // how much of a layer's data-shift it moves at full tilt (near snow: at most 30 px)
const range = 40;             // degrees of tilt for the full shift
const gentle = 0.68;          // the lean's slope in the middle, against a straight line (near snow: 0.52 px a degree)
const glide = 400;            // ms: how slowly the layers follow (the time to cover about two thirds of the way)
const steady = 0.2;           // how much of each new tilt reading counts against the ones before (a hand's tremor)
const recentre = 0.004;       // how fast the middle follows the way the phone is held
const idleAfter = 4000;       // ms without a reading or a pointer before the drift takes over
const faster = 2.5;           // how much faster the snow falls at the blizzard's peak (2.5: three and a half times)
const slant = 18;             // degrees the blizzard's own flakes slant at full tilt at its peak (the everyday snow half)

const runs = new Map();       // root element -> its run
let asked = false;            // iOS: the question was asked (once while the page is open)

const clamp = v => Math.max(-1, Math.min(1, v));
// How far a layer leans (of its full shift) for a tilt v (-1..1): as gently as before near the middle, so a few degrees
// and a hand's sway move the flakes only a little, and further than before towards a full tilt (1 at 1).
const lean = v => v * (gentle + (1 - gentle) * Math.abs(v));
const reduced = () => matchMedia('(prefers-reduced-motion: reduce)').matches;

function onOrientation(run, e) {
  if (e.gamma == null || e.beta == null) return;
  if (!run.centre) run.centre = { x: e.gamma, y: e.beta };
  run.centre.x += (e.gamma - run.centre.x) * recentre;
  run.centre.y += (e.beta - run.centre.y) * recentre;
  const goal = { x: clamp((e.gamma - run.centre.x) / range), y: clamp((e.beta - run.centre.y) / range) };
  const fresh = performance.now() - run.sensor > idleAfter;   // the first reading in a while: no average to keep
  run.target = fresh ? goal : {
    x: run.target.x + (goal.x - run.target.x) * steady,
    y: run.target.y + (goal.y - run.target.y) * steady,
  };
  run.sensor = performance.now();
}

function onMotion(run, e) {
  blizzard.motion(run.sky, e, performance.now());
}

function onPointer(run, e) {
  if (e.pointerType !== 'mouse') return;
  if (performance.now() - run.sensor < idleAfter) return;   // the device's tilt comes first
  run.target = { x: clamp(e.clientX / innerWidth * 2 - 1), y: clamp(e.clientY / innerHeight * 2 - 1) };
  run.pointer = performance.now();
  blizzard.read(run.sky, run.target.x, run.pointer);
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
  const step = 1 - Math.exp(-Math.min(100, now - (run.last ?? now)) / glide);
  run.last = now;
  run.at.x += (goal.x - run.at.x) * step;
  run.at.y += (goal.y - run.at.y) * step;
  const storm = blow(run, now);
  const x = lean(run.at.x), y = lean(run.at.y);
  for (const layer of run.layers) {
    const shift = layer.shift * reach;
    const skew = storm ? ` skewX(${(run.at.x * slant * storm * layer.slant).toFixed(2)}deg)` : '';
    layer.el.style.transform = `translate3d(${(-x * shift).toFixed(2)}px, ${(-y * shift * 0.5).toFixed(2)}px, 0)${skew}`;
  }
  run.raf = requestAnimationFrame(t => frame(run, t));
}

// The blizzard's strength now (0 when calm), passed to the page only when it changes: --storm for the storm flakes,
// data-blizzard, and how fast every flake falls.
function blow(run, now) {
  const storm = blizzard.intensity(run.sky, now);
  if (Math.abs(storm - run.storm) < 0.01 && (storm > 0) === (run.storm > 0)) return run.storm;
  run.storm = storm;
  run.root.style.setProperty('--storm', storm.toFixed(3));
  run.root.dataset.blizzard = storm > 0 ? 'on' : 'off';
  for (const animation of run.root.getAnimations({ subtree: true })) animation.playbackRate = 1 + faster * storm;
  return storm;
}

function resume(run) {
  run.last = undefined;   // back from hidden: no jump for the time away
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
    layers: [...root.querySelectorAll('[data-shift]')].map(el => ({
      el, shift: +el.dataset.shift || 0, slant: el.classList.contains('blizzard') ? 1 : 0.5,
    })),
    at: { x: 0, y: 0 }, target: { x: 0, y: 0 }, centre: null, sensor: -Infinity, pointer: -Infinity, raf: 0,
    root, sky: blizzard.create(), storm: 0,
  };
  run.handlers = {
    deviceorientation: e => onOrientation(run, e),
    devicemotion: e => onMotion(run, e),
    pointermove: e => onPointer(run, e),
    pointerup: onTap,
  };
  run.visibility = () => (document.hidden ? (cancelAnimationFrame(run.raf), run.raf = 0) : resume(run));
  for (const [type, handler] of Object.entries(run.handlers)) addEventListener(type, handler, { passive: true });
  document.addEventListener('visibilitychange', run.visibility);
  runs.set(root, run);
  root.dataset.tilt = 'on';
  root.dataset.blizzard = 'off';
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
