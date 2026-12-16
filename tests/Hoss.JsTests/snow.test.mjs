// hoss-snow.js: the snowfall's layers lean with the phone's tilt (or the mouse on a desktop, or a slow drift), iOS is
// asked for the sensors once from a tap on the page's ground, and a shake or quick sweeps blow up the blizzard. A fake
// page (browser.mjs) and a fake snowfall element; frames run only when the test moves the clock.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { browser } from './browser.mjs';
import { fresh } from './fresh.mjs';

/** A snowfall element: layers with data-shift (the last the blizzard's own), animations whose rate it sets. */
function snowfall(shifts = [8, 16, 32]) {
  const layers = shifts.map((shift, i) => ({
    dataset: { shift: String(shift) },
    style: { transform: '' },
    classList: { contains: name => name === 'blizzard' && i === shifts.length - 1 },
  }));
  const animations = [{ playbackRate: 1 }, { playbackRate: 1 }];
  const props = {};
  return {
    layers,
    animations,
    props,
    dataset: {},
    style: { setProperty: (name, value) => { props[name] = value; } },
    querySelectorAll: selector => (selector === '[data-shift]' ? layers : []),
    getAnimations: () => animations,
  };
}

/** A layer's translate (px) and skew (deg) as its transform says. */
function moved(layer) {
  const m = /translate3d\((-?[\d.]+)px, (-?[\d.]+)px, 0\)(?: skewX\((-?[\d.]+)deg\))?/.exec(layer.style.transform);
  assert.ok(m, `a transform: ${layer.style.transform}`);
  return { x: +m[1], y: +m[2], skew: m[3] === undefined ? null : +m[3] };
}

async function setup(options) {
  const env = browser(options);
  const snow = await fresh('hoss-snow.js');
  const root = snowfall();
  return { env, snow, root };
}

/** Frames every 16 ms for `ms`, firing `each(now)` before each one. */
function frames(env, ms, each) {
  for (let t = 0; t < ms; t += 16) {
    each?.(env.clock.now);
    env.clock.frame(16);
  }
}

const tilt = (env, gamma, beta = 0) => env.page.fire('deviceorientation', { gamma, beta });
const mouse = (env, x, y = 0.5) =>
  env.page.fire('pointermove', { pointerType: 'mouse', clientX: x * innerWidth, clientY: y * innerHeight });

test('with reduced motion it marks the tilt off and listens to nothing', async () => {
  const { env, snow, root } = await setup({ reducedMotion: true });
  snow.start(root);
  assert.equal(root.dataset.tilt, 'off');
  assert.equal(env.page.count('deviceorientation') + env.page.count('pointermove'), 0);
  assert.equal(env.clock.frames.size, 0);
});

test('starts once per element: tilt on, calm, one frame loop', async () => {
  const { env, snow, root } = await setup();
  snow.start(root);
  snow.start(root);
  snow.start(null);
  assert.equal(root.dataset.tilt, 'on');
  assert.equal(root.dataset.blizzard, 'off');
  for (const type of ['deviceorientation', 'devicemotion', 'pointermove', 'pointerup']) assert.equal(env.page.count(type), 1, type);
  assert.equal(env.clock.frames.size, 1);
});

test('with nothing to follow the layers drift slowly, the near snow most', async () => {
  const { env, snow, root } = await setup();
  snow.start(root);
  frames(env, 3000);
  const [far, , near] = root.layers.map(moved);
  assert.ok(near.x !== 0 && Math.abs(near.x) < 32 * 0.95 * 0.25, `drift is small: ${near.x}`);
  assert.ok(Math.abs(near.x / far.x - 4) < 0.05, 'each layer by its depth');
});

test('the way the phone is first held is the middle: the layers lean only as it tilts from there', async () => {
  const { env, snow, root } = await setup();
  snow.start(root);
  frames(env, 2000, () => tilt(env, 25, 40));
  const still = moved(root.layers[2]);
  assert.ok(Math.abs(still.x) < 0.5 && Math.abs(still.y) < 0.5, `held at an angle, at rest: ${JSON.stringify(still)}`);
  frames(env, 1500, () => tilt(env, 25 + 40, 40));
  const leaned = moved(root.layers[2]);
  assert.ok(leaned.x < -12, `tilted right, the snow leans left: ${leaned.x}`);
  assert.ok(Math.abs(leaned.y) < 0.5, 'no forward tilt, no vertical shift');
});

test('a full tilt leans the near snow at most 30 px across and half that up and down', async () => {
  const { env, snow, root } = await setup();
  snow.start(root);
  frames(env, 3000, now => tilt(env, now < 100 ? 0 : 400, now < 100 ? 0 : 400));
  const near = moved(root.layers[2]);
  assert.ok(Math.abs(near.x + 30.4) < 0.6, `x: ${near.x}`);
  assert.ok(Math.abs(near.y + 15.2) < 0.6, `y: ${near.y}`);
});

test('half a tilt leans less than half the way (the lean is gentle in the middle)', async () => {
  const { env, snow, root } = await setup();
  snow.start(root);
  frames(env, 3000, () => mouse(env, 0.75));
  const near = moved(root.layers[2]);
  // 0.5 * (0.68 + 0.32 * 0.5) of the near layer's 32 * 0.95 px, where a straight line would give 15.2
  assert.ok(Math.abs(near.x + 12.77) < 0.3, `${near.x}`);
});

test('a single jolt of the reading counts a fifth against the ones before; after a pause it counts whole', async () => {
  const averaged = await setup();
  averaged.snow.start(averaged.root);
  tilt(averaged.env, 0);
  averaged.env.clock.frame(16);
  tilt(averaged.env, 20);
  frames(averaged.env, 2000);

  const paused = await setup();
  paused.snow.start(paused.root);
  tilt(paused.env, 0);
  frames(paused.env, 5000);
  tilt(paused.env, 20);
  frames(paused.env, 2000);

  const a = moved(averaged.root.layers[2]).x, p = moved(paused.root.layers[2]).x;
  assert.ok(a < 0 && p < 0, `both lean left: ${a}, ${p}`);
  assert.ok(Math.abs(a) < Math.abs(p) * 0.35, `averaged ${a} against fresh ${p}`);
});

test('on a desktop the mouse leads; a touch pointer does not', async () => {
  const { env, snow, root } = await setup();
  snow.start(root);
  frames(env, 2000, () => env.page.fire('pointermove', { pointerType: 'touch', clientX: innerWidth, clientY: 0 }));
  const touched = moved(root.layers[2]);
  assert.ok(Math.abs(touched.x) < 32 * 0.95 * 0.25, `a touch only drifts: ${touched.x}`);
  frames(env, 2000, () => mouse(env, 1, 0.5));
  const near = moved(root.layers[2]);
  assert.ok(near.x < -28, `the mouse at the right edge: ${near.x}`);
  assert.ok(Math.abs(near.y) < 0.5);
});

test("the device's tilt comes before the mouse until it has been quiet four seconds", async () => {
  const { env, snow, root } = await setup();
  snow.start(root);
  tilt(env, 0);
  frames(env, 2000, () => mouse(env, 1));
  assert.ok(Math.abs(moved(root.layers[2]).x) < 0.5, 'the mouse waits for the sensor');
  frames(env, 2500);
  frames(env, 2000, () => mouse(env, 1));
  assert.ok(moved(root.layers[2]).x < -28, 'then it follows');
});

test('iOS is asked once, from a tap on the page ground, never from a control', async () => {
  const { env, snow, root } = await setup();
  let asked = 0;
  globalThis.DeviceOrientationEvent = { requestPermission: () => (asked++, Promise.reject(new Error('denied'))) };
  const control = Object.assign(new Element(), { closest: selector => (selector.includes('button') ? {} : null) });
  const ground = Object.assign(new Element(), { closest: () => null });
  snow.start(root);
  env.tap(control);
  assert.equal(asked, 0, 'a button never asks');
  env.tap(ground);
  env.tap(ground);
  await env.settle();
  assert.equal(asked, 1, 'once, even when refused');
});

test('without the iOS question a tap asks nothing', async () => {
  const { env, snow, root } = await setup();
  globalThis.DeviceOrientationEvent = function DeviceOrientationEvent() {};
  snow.start(root);
  assert.doesNotThrow(() => env.tap(Object.assign(new Element(), { closest: () => null })));
});

test('stops while the page is hidden and comes back without a jump', async () => {
  const { env, snow, root } = await setup();
  snow.start(root);
  frames(env, 200, () => mouse(env, 0.5));
  mouse(env, 1);
  env.clock.frame(16);
  env.hide();
  assert.equal(env.clock.frames.size, 0, 'no frame while hidden');
  const before = moved(root.layers[2]).x;
  env.clock.advance(60_000);
  env.show();
  assert.equal(env.clock.frames.size, 1);
  env.clock.frame(16);
  assert.equal(moved(root.layers[2]).x, before, 'the first frame back counts no time away');
});

test('stop takes every listener and the frame away', async () => {
  const { env, snow, root } = await setup();
  snow.start(root);
  snow.stop(root);
  snow.stop(root);
  for (const type of ['deviceorientation', 'devicemotion', 'pointermove', 'pointerup']) assert.equal(env.page.count(type), 0, type);
  assert.equal(env.document.count('visibilitychange'), 0);
  assert.equal(env.clock.frames.size, 0);
});

test('quick mouse sweeps blow up a blizzard: storm flakes, faster snow, a slant; then it calms', async () => {
  const { env, snow, root } = await setup();
  snow.start(root);
  frames(env, 1200, now => mouse(env, 0.5 + 0.4 * Math.sin(now / 200 * Math.PI)));
  frames(env, 600, now => mouse(env, 0.5 + 0.4 * Math.sin(now / 200 * Math.PI)));
  assert.equal(root.dataset.blizzard, 'on');
  assert.ok(+root.props['--storm'] > 0.5, `--storm ${root.props['--storm']}`);
  assert.ok(root.animations.every(a => a.playbackRate > 2), 'every flake falls faster');
  const [far, , storm] = root.layers.map(moved);
  assert.ok(storm.skew !== null && far.skew !== null, 'the layers slant');
  assert.ok(Math.abs(Math.abs(storm.skew / far.skew) - 2) < 0.05, "the blizzard's own flakes slant twice as much");
  frames(env, 12_000);
  assert.equal(root.dataset.blizzard, 'off');
  assert.equal(root.props['--storm'], '0.000');
  assert.ok(root.animations.every(a => a.playbackRate === 1));
  assert.equal(moved(root.layers[2]).skew, null);
});

test("firm shakes of the phone blow up a blizzard; the tilt alone never does", async () => {
  const { env, snow, root } = await setup();
  snow.start(root);
  frames(env, 3000, now => tilt(env, 30 * Math.sin(now / 150), 20));
  assert.equal(root.dataset.blizzard, 'off', 'tilting back and forth');
  let i = 0;
  frames(env, 2000, now => {
    if (now % 208 === 0) {
      const v = (i++ % 2 ? -1 : 1) * 14;
      env.page.fire('devicemotion', { acceleration: { x: v, y: 0, z: 0 }, rotationRate: { alpha: 0, beta: 0, gamma: 0 } });
    }
  });
  assert.equal(root.dataset.blizzard, 'on');
});
