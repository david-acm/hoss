// The blizzard (owner's request): tilt the phone briskly a few times and the season's snow thickens into a blizzard,
// slanted with the tilt, then calms. Pure: no page, no clock. The caller (hoss-snow.js) passes each reading and the time
// (ms), and reads how strong the blizzard is (0..1) at any time, so BlizzardShould can drive it with made-up times.
//
// A brisk tilt: the reading (the tilt across, or the pointer across the screen on a desktop, both -1..1) travels at least
// `brisk` in one direction, at `speed` or faster. `gusts` brisk tilts within `window` ms start a blizzard. It builds in
// over `build` ms, holds `hold` ms after the last brisk tilt, then calms over `calm` ms. More brisk tilts while it
// blows keep it going and thicken it, `step` each, up to `peak`.

export const settings = Object.freeze({
  brisk: 0.5,        // travel of one brisk tilt (a quarter of the full swing)
  speed: 0.002,      // per ms: the full swing (-1 to 1) in a second
  gap: 250,          // ms between readings beyond which a swing starts over
  gusts: 3,          // brisk tilts to start a blizzard
  window: 4000,      // ms they must fall within
  build: 1000,       // ms to build in
  hold: 5000,        // ms it holds after the last brisk tilt
  calm: 3000,        // ms to calm back
  start: 0.8,        // how strong a blizzard starts: thick from the first moment
  step: 0.1,         // and how much stronger each further brisk tilt makes it
  peak: 1,           // the cap: still behind the page, never hiding a word or a button
});

/** A calm sky: no readings yet, no blizzard. */
export function create() {
  return { x: null, t: 0, dir: 0, swing: 0, counted: false, gusts: [], start: -Infinity, until: -Infinity, level: 0 };
}

/** One reading `x` (-1..1) at `now` (ms). True when it completed a brisk tilt. */
export function read(sky, x, now, s = settings) {
  if (sky.x === null) {
    sky.x = x;
    sky.t = now;
    return false;
  }
  const dx = x - sky.x;
  const dt = now - sky.t;
  sky.x = x;
  sky.t = now;
  if (dt <= 0 || dx === 0) return false;
  const dir = Math.sign(dx);
  if (dt > s.gap || dir !== sky.dir || Math.abs(dx) / dt < s.speed) {
    // A new swing: a pause, the other way, or too slow.
    sky.dir = dir;
    sky.swing = 0;
    sky.counted = false;
    if (Math.abs(dx) / dt < s.speed || dt > s.gap) return false;
  }
  sky.swing += Math.abs(dx);
  if (sky.counted || sky.swing < s.brisk) return false;
  sky.counted = true;
  gust(sky, now, s);
  return true;
}

/** The phone's tilt { beta, gamma } (degrees) at `now` (ms). True when it completed a brisk tilt. */
export function tilt(sky, e, now, s = settings) {
  if (!sky.centre) sky.centre = { x: e.gamma };
  sky.centre.x += (e.gamma - sky.centre.x) * 0.004;
  return read(sky, Math.max(-1, Math.min(1, (e.gamma - sky.centre.x) / 30)), now, s);
}

/** The phone's motion { acceleration, rotationRate } at `now` (ms). True when it completed a shake. */
export function motion(sky, e, now, s = settings) {
  return false;
}

/** How strong the blizzard is at `now`: 0 (calm) to `peak`. */
export function intensity(sky, now, s = settings) {
  if (now < sky.start) return 0;
  const rise = Math.min(1, (now - sky.start) / s.build);
  const fall = now <= sky.until ? 1 : Math.max(0, 1 - (now - sky.until) / s.calm);
  return sky.level * Math.min(rise, fall);
}

function gust(sky, now, s) {
  sky.gusts = sky.gusts.filter(t => now - t < s.window);
  sky.gusts.push(now);
  const blowing = intensity(sky, now, s);
  if (blowing === 0 && sky.gusts.length < s.gusts) return;
  const level = blowing === 0
    ? s.start
    : Math.min(s.peak, sky.level + s.step);
  // Already blowing: carry on from how strong it is now (no jump back to calm), towards the new level.
  sky.start = blowing === 0 ? now : now - (blowing / level) * s.build;
  sky.level = level;
  sky.until = now + s.hold;
}
