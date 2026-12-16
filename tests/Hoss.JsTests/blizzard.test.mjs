// hoss-blizzard.js, pure: when a shake (a phone's motion) or quick mouse sweeps start the blizzard, and how strong it
// is over time. Readings and times in, a strength out: no page, no clock.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';
import { fresh } from './fresh.mjs';

const b = await fresh('hoss-blizzard.js');

// Readings every 16 ms from one pointer place to another (-1..1); returns the time it ends.
const swing = (sky, from, to, start, ms) => {
  for (let t = 0; t <= ms; t += 16) b.read(sky, from + (to - from) * t / ms, start + t);
  return start + ms;
};
// Brisk sweeps, left and right in turn, each 200 ms, from `start`; returns the time the last one ends.
const shake = (sky, count, start) => {
  let at = start;
  for (let i = 0; i < count; i++) at = swing(sky, i % 2 ? 0.4 : -0.4, i % 2 ? -0.4 : 0.4, at, 200);
  return at;
};
// `count` jolts (m/s², across) or twists (°/s, around the long side), each the other way from the one before, `every`
// ms apart; the strength just after the last.
const phone = (kind, size, count, every) => {
  const sky = b.create();
  let at = 0;
  for (let i = 0; i < count; i++, at += every) {
    const v = (i % 2 ? -1 : 1) * size;
    b.motion(sky, kind === 'jolt'
      ? { acceleration: { x: v, y: 0, z: 0 }, rotationRate: { alpha: 0, beta: 0, gamma: 0 } }
      : { acceleration: { x: 0, y: 0, z: 0 }, rotationRate: { alpha: 0, beta: 0, gamma: v } }, at);
  }
  return b.intensity(sky, at + 1000);
};
const near = (actual, expected, message) =>
  actual.forEach((v, i) => assert.ok(Math.abs(v - expected[i]) < 0.01, `${message}: [${actual}] vs [${expected}]`));

test('starts after three quick sweeps in a row, thick from the start', () => {
  const two = b.create();
  const three = b.create();
  assert.equal(b.intensity(two, shake(two, 2, 0) + 1500), 0, 'two quick sweeps are not yet a blizzard');
  assert.ok(Math.abs(b.intensity(three, shake(three, 3, 0) + 1500) - 0.8) < 0.001);
});

test('takes no notice of slow sweeps, however far', () => {
  const sky = b.create();
  let at = 0;
  for (let i = 0; i < 6; i++) at = swing(sky, i % 2 ? 0.8 : -0.8, i % 2 ? -0.8 : 0.8, at, 2000);
  assert.equal(b.intensity(sky, at), 0);
});

test('needs the quick sweeps within four seconds', () => {
  const sky = b.create();
  let at = shake(sky, 2, 0) + 4500;
  b.read(sky, -0.4, at);
  at = shake(sky, 1, at);
  assert.equal(b.intensity(sky, at + 1500), 0, 'the first two are too long ago');
});

test('a pause between readings starts the swing over', () => {
  const sky = b.create();
  b.read(sky, -0.4, 0);
  assert.equal(b.read(sky, 0, 100), false, 'quick, but not yet far enough');
  assert.equal(b.read(sky, 0.4, 400), false, 'the rest of the way after a long gap counts no sweep');
  assert.equal(b.read(sky, 0.4, 500), false, 'no movement');
  assert.equal(b.read(sky, 0.9, 500), false, 'no time passed');
});

test('builds in over a second, holds five, then calms over three', () => {
  const sky = b.create();
  shake(sky, 3, 0);
  const start = sky.start;
  near([0, 500, 1000, 5000, 6500, 8000, 9000].map(t => b.intensity(sky, start + t)), [0, 0.4, 0.8, 0.8, 0.4, 0, 0],
    'the blizzard over time');
  assert.equal(b.intensity(sky, start - 1), 0, 'nothing before it starts');
});

test('thickens and lasts longer with more sweeps, up to a cap', () => {
  const sky = b.create();
  const levels = [];
  let at = shake(sky, 3, 0) + 1000;
  b.read(sky, 0.4, at);
  for (let i = 0; i < 5; i++) {
    at = shake(sky, 1, at) + 1000;
    b.read(sky, i % 2 ? 0.4 : -0.4, at);
    levels.push(b.intensity(sky, at));
  }
  levels.push(b.intensity(sky, at + 3900));
  near(levels, [0.9, 1, 1, 1, 1, 1], 'each further sweep thickens it a little, never past the cap');
});

for (const [kind, size] of [['jolt', 11], ['twist', 150]]) {
  test(`takes no notice of a gentle shake (${kind} ${size})`, () => {
    assert.equal(phone(kind, size, 8, 200), 0);
  });
}

for (const [kind, size] of [['jolt', 14], ['twist', 200]]) {
  test(`starts after four firm shakes (${kind} ${size})`, () => {
    assert.equal(phone(kind, size, 3, 200), 0, 'three firm shakes are not yet a blizzard');
    assert.ok(phone(kind, size, 4, 200) > 0, 'the fourth starts it');
  });
}

test('needs the four firm shakes within three seconds', () => {
  assert.equal(phone('jolt', 14, 4, 1100), 0);
});

test('counts a shake only when it goes the other way from the last, and not within a beat', () => {
  const sky = b.create();
  const jolt = x => ({ acceleration: { x, y: 0, z: 0 } });
  assert.equal(b.motion(sky, jolt(14), 0), true);
  assert.equal(b.motion(sky, jolt(14), 300), false, 'the same way again: a knock, a step');
  assert.equal(b.motion(sky, jolt(-14), 400), true);
  assert.equal(b.motion(sky, jolt(14), 450), false, 'within the beat');
});

test('takes no notice of a device without motion sensors', () => {
  const sky = b.create();
  assert.equal(b.motion(sky, {}, 0), false);
  assert.equal(b.motion(sky, { acceleration: { x: null, y: 0, z: 0 }, rotationRate: { alpha: NaN, beta: 0, gamma: 0 } }, 0), false);
});

// The made-up iPhone readings (tests/Hoss.E2eTests/BlizzardTraces.js, a plain script): a firm shake must start the
// blizzard within 2 s of its `from`; everyday handling, a gentle wiggle and brisk tilts never.
const scope = {};
vm.runInNewContext(readFileSync(new URL('../Hoss.E2eTests/BlizzardTraces.js', import.meta.url), 'utf8'), scope);
const traces = scope.blizzardTraces();

const started = trace => {
  const sky = b.create();
  for (const e of trace.samples) {
    b.motion(sky, e, e.t);
    if (b.intensity(sky, e.t) > 0) return e.t - (trace.from ?? 0);
  }
  return -1;
};

test('the traces hold both kinds: shakes and everyday handling', () => {
  assert.ok(traces.filter(t => t.shake).length >= 4);
  assert.ok(traces.filter(t => !t.shake).length >= 11);
});

for (const trace of traces) {
  test(trace.shake ? `starts within 2 s of ${trace.name}` : `stays calm through ${trace.name}`, () => {
    const after = started(trace);
    if (trace.shake) assert.ok(after >= 0 && after <= 2000, `started ${after} ms after the shake began`);
    else assert.equal(after, -1);
  });
}
