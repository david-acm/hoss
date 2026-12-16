// The blizzard (owner's request): shake the phone (on a desktop, sweep the mouse quickly a few times) and the season's
// snow thickens into a blizzard, slanted with the tilt, then calms. Pure: no page, no clock. The caller (hoss-snow.js)
// passes each reading and the time (ms), and reads how strong the blizzard is (0..1) at any time, so BlizzardShould can
// drive it with made-up readings (BlizzardTraces.js: what an iPhone reports while it is shaken, or only held, carried
// and put down).
//
// Two kinds of reading count gusts:
// - a phone's motion (acceleration without gravity, m/s², and rotation rate, degrees a second): a gust is a jolt of
//   `jolt` or more, or a twist of `twist` or more, in any direction, that goes the other way from the last one counted
//   (a shake goes back and forth; a single turn, a step or a knock goes one way), at least `beat` ms after the last
//   gust. `shakes` of them within `shakeWindow` ms start a blizzard. The phone's tilt only leans the snow (owner's
//   decision): it counts no gusts.
// - the pointer on a desktop (-1..1 across the screen): a quick sweep travels `brisk` at `speed` or faster. `sweeps`
//   of them within `sweepWindow` ms start a blizzard.
// It builds in over `build` ms, holds `hold` ms after the last gust, then calms over `calm` ms. More gusts while it
// blows keep it going and thicken it, `step` each, up to `peak`.
//
// Why motion: an iPhone's shake is mostly the hand moving, and a wrist's twist is often under 15°, so the tilt (once the
// only reading, across only, clamped at ±30° from the middle) missed most shakes.
//
// How firm a shake (owner, on TestFlight build 64: "too sensitive, mild it down"; it was 8 m/s², 100°/s, three within
// 4 s). What a phone in the hand reports, gravity left out: reading it, under 1 m/s² and 10°/s; walking, 2-5 m/s² and
// up to 60°/s; walking briskly or on stairs, up to about 10 m/s² and 100°/s; a brisk tilt of 20° in a quarter second,
// about 130°/s; turning round, a single sweep of up to about 240°/s (one way, so one gust at most). A shake asked for on
// purpose moves the phone ±4 cm or more three or four times a second (about 19-25 m/s² at each end) or turns the wrist
// ±12° or more (about 225°/s and up). So: 13 m/s² (about 1.3 g) and 180°/s, between the two, and four reversals within
// 3 s (a second or so of real shaking; a knock, a step or a turn makes one or two).
export const settings = Object.freeze({
  brisk: 0.5,        // pointer: travel of one quick sweep (a quarter of the full swing)
  speed: 0.002,      // pointer, per ms: the full swing (-1 to 1) in a second
  gap: 250,          // ms between readings beyond which a swing starts over
  sweeps: 3,         // pointer: quick sweeps to start a blizzard
  sweepWindow: 4000, // pointer: ms they must fall within
  jolt: 13,          // phone: m/s² (about 1.3 g beyond gravity): a firm shake; walking briskly stays under 11
  twist: 180,        // phone: degrees a second: a firm flick of the wrist; a brisk tilt or a step stays under 140
  beat: 150,         // phone: ms at least between two gusts (a knock rings for less)
  shakes: 4,         // phone: gusts (each the other way from the last) to start a blizzard
  shakeWindow: 3000, // phone: ms they must fall within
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
    x: null, t: 0, dir: 0, swing: 0, counted: false,
    beatAt: -Infinity, jolt: null, twist: null,
    gusts: [], start: -Infinity, until: -Infinity, level: 0,
  };
}

/** One pointer reading `x` (-1..1) at `now` (ms). True when it completed a quick sweep. */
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
  gust(sky, now, s, s.sweeps, s.sweepWindow);
  return true;
}

/** The phone's motion { acceleration, rotationRate } at `now` (ms). True when it counted a gust. */
export function motion(sky, e, now, s = settings) {
  const a = vector(e.acceleration, 'x', 'y', 'z');
  const r = vector(e.rotationRate, 'alpha', 'beta', 'gamma');
  if (!a && !r) return false;   // a device with no such sensor reports nothing
  if (now - sky.beatAt < s.beat) return false;
  const jolted = a && length(a) >= s.jolt && (!sky.jolt || dot(a, sky.jolt) < 0);
  const twisted = r && length(r) >= s.twist && (!sky.twist || dot(r, sky.twist) < 0);
  if (!jolted && !twisted) return false;
  if (jolted) sky.jolt = a;
  if (twisted) sky.twist = r;
  sky.beatAt = now;
  gust(sky, now, s, s.shakes, s.shakeWindow);
  return true;
}

function vector(v, ...keys) {
  if (!v) return null;
  const out = keys.map(k => v[k]);
  return out.every(n => typeof n === 'number' && Number.isFinite(n)) ? out : null;
}

const dot = (a, b) => a.reduce((sum, n, i) => sum + n * b[i], 0);
const length = a => Math.sqrt(dot(a, a));

/** How strong the blizzard is at `now`: 0 (calm) to `peak`. */
export function intensity(sky, now, s = settings) {
  if (now < sky.start) return 0;
  const rise = Math.min(1, (now - sky.start) / s.build);
  const fall = now <= sky.until ? 1 : Math.max(0, 1 - (now - sky.until) / s.calm);
  return sky.level * Math.min(rise, fall);
}

// One gust at `now`: `need` of them within `within` ms start a blizzard (the pointer's sweeps and the phone's shakes
// each have their own); once it blows, every gust keeps it going.
function gust(sky, now, s, need, within) {
  sky.gusts = sky.gusts.filter(t => now - t < within);
  sky.gusts.push(now);
  const blowing = intensity(sky, now, s);
  if (blowing === 0 && sky.gusts.length < need) return;
  const level = blowing === 0
    ? s.start
    : Math.min(s.peak, sky.level + s.step);
  // Already blowing: carry on from how strong it is now (no jump back to calm), towards the new level.
  sky.start = blowing === 0 ? now : now - (blowing / level) * s.build;
  sky.level = level;
  sky.until = now + s.hold;
}
