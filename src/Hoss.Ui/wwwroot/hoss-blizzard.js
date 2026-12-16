// The blizzard (owner's request): shake the phone, or tilt it briskly a few times, and the season's snow thickens into
// a blizzard, slanted with the tilt, then calms. Pure: no page, no clock. The caller (hoss-snow.js) passes each reading
// and the time (ms), and reads how strong the blizzard is (0..1) at any time, so BlizzardShould can drive it with
// made-up readings (BlizzardTraces.js: what an iPhone reports while it is shaken, or only held, carried and put down).
//
// Three kinds of reading, each counting gusts:
// - motion (a phone's acceleration without gravity, m/s², and rotation rate, degrees a second): a gust is a jolt of
//   `jolt` or more, or a twist of `twist` or more, in any direction, that goes the other way from the last one counted
//   (a shake goes back and forth; a single turn, a step or a knock goes one way), at least `beat` ms after the last
//   gust. A phone that reports motion is read by it alone.
// - tilt (beta and gamma, degrees; a phone that reports no motion): a brisk tilt, either way, either axis, travels
//   `tilt.brisk` (in `tilt.range` degrees) at `tilt.speed` or faster without turning back.
// - the pointer on a desktop (-1..1 across the screen): a quick sweep travels `brisk` at `speed` or faster.
// `gusts` gusts within `window` ms start a blizzard. It builds in over `build` ms, holds `hold` ms after the last gust,
// then calms over `calm` ms. More gusts while it blows keep it going and thicken it, `step` each, up to `peak`.
//
// Why motion: an iPhone's shake is mostly the hand moving, and a wrist's twist is often under 15°, so the tilt
// alone (once the only reading, across only, clamped at ±30° from the middle) missed most shakes.

export const settings = Object.freeze({
  brisk: 0.5,        // pointer: travel of one quick sweep (a quarter of the full swing)
  speed: 0.002,      // pointer, per ms: the full swing (-1 to 1) in a second
  gap: 250,          // ms between readings beyond which a swing starts over
  tilt: Object.freeze({
    range: 30,       // degrees for 1
    brisk: 0.35,     // a brisk tilt: 10.5° without turning back
    speed: 0.0015,   // at 45° a second or faster
    leap: 1.5,       // a step of more than 45° between two readings is the angles wrapping round, not a tilt
  }),
  jolt: 8,           // m/s² (about 0.8 g beyond gravity): a hand's shake; a step or lifting the phone stays under 5
  twist: 100,        // degrees a second: a wrist's flick; reading, walking or putting it down stays under it
  beat: 150,         // ms at least between two gusts (a knock rings for less)
  fresh: 1000,       // ms the motion's last reading counts for: meanwhile the tilt counts no gusts
  gusts: 3,          // gusts to start a blizzard
  window: 4000,      // ms they must fall within
  build: 1000,       // ms to build in
  hold: 5000,        // ms it holds after the last gust
  calm: 3000,        // ms to calm back
  start: 0.8,        // how strong a blizzard starts: thick from the first moment
  step: 0.1,         // and how much stronger each further gust makes it
  peak: 1,           // the cap: still behind the page, never hiding a word or a button
});

/** A calm sky: no readings yet, no blizzard. */
export function create() {
  return {
    x: null, y: 0, t: 0, dx: 0, dy: 0, swing: 0, counted: false,
    heard: -Infinity, beatAt: -Infinity, jolt: null, twist: null,
    gusts: [], start: -Infinity, until: -Infinity, level: 0,
  };
}

/** One pointer reading `x` (-1..1) at `now` (ms). True when it completed a quick sweep. */
export function read(sky, x, now, s = settings) {
  return swing(sky, x, 0, now, s.brisk, s.speed, Infinity, s);
}

/** The phone's tilt { beta, gamma } (degrees) at `now` (ms). True when it completed a brisk tilt. */
export function tilt(sky, e, now, s = settings) {
  if (e.beta == null || e.gamma == null) return false;
  const x = e.gamma / s.tilt.range, y = e.beta / s.tilt.range;
  if (now - sky.heard < s.fresh) {
    // The motion decides; keep the place so a later tilt starts from here.
    sky.x = x; sky.y = y; sky.t = now; sky.swing = 0; sky.counted = false;
    return false;
  }
  return swing(sky, x, y, now, s.tilt.brisk, s.tilt.speed, s.tilt.leap, s);
}

/** The phone's motion { acceleration, rotationRate } at `now` (ms). True when it counted a gust. */
export function motion(sky, e, now, s = settings) {
  const a = vector(e.acceleration, 'x', 'y', 'z');
  const r = vector(e.rotationRate, 'alpha', 'beta', 'gamma');
  if (!a && !r) return false;   // a device with no such sensor reports nothing: the tilt decides
  sky.heard = now;
  if (now - sky.beatAt < s.beat) return false;
  const jolted = a && length(a) >= s.jolt && (!sky.jolt || dot(a, sky.jolt) < 0);
  const twisted = r && length(r) >= s.twist && (!sky.twist || dot(r, sky.twist) < 0);
  if (!jolted && !twisted) return false;
  if (jolted) sky.jolt = a;
  if (twisted) sky.twist = r;
  sky.beatAt = now;
  gust(sky, now, s);
  return true;
}

function vector(v, ...keys) {
  if (!v) return null;
  const out = keys.map(k => v[k]);
  return out.every(n => typeof n === 'number' && Number.isFinite(n)) ? out : null;
}

const dot = (a, b) => a.reduce((sum, n, i) => sum + n * b[i], 0);
const length = a => Math.sqrt(dot(a, a));

// One reading (x, y) of a swing: travel at `speed` or faster that keeps its way (each step within a right angle of the
// one before) adds up; `brisk` of it is a gust, once per swing. A pause, a slow step or a turn back starts a new swing.
function swing(sky, x, y, now, brisk, speed, leap, s) {
  if (sky.x === null) {
    sky.x = x; sky.y = y; sky.t = now;
    return false;
  }
  const dx = x - sky.x, dy = y - sky.y, dt = now - sky.t;
  sky.x = x; sky.y = y; sky.t = now;
  const step = Math.hypot(dx, dy);
  if (dt <= 0 || step === 0) return false;
  const fast = step / dt >= speed && dt <= s.gap && step <= leap;
  if (!fast || dx * sky.dx + dy * sky.dy < 0) {
    // A new swing: a pause, too slow, a leap, or turning back.
    sky.swing = 0;
    sky.counted = false;
  }
  sky.dx = dx; sky.dy = dy;
  if (!fast) return false;
  sky.swing += step;
  if (sky.counted || sky.swing < brisk) return false;
  sky.counted = true;
  gust(sky, now, s);
  return true;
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
