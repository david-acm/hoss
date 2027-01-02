// The mission path and its rewards (hoss-missions.js): the drawings are text, so they are read here as text, at every moment.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { existsSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import { fresh } from './fresh.mjs';

const LOOKS = ['country', 'vegas'];
const css = await readFile(new URL('../../src/Hoss.Ui/Components/FirstGame/MissionPath.razor.css', import.meta.url), 'utf8');

/** What a browser would trip over: a number that isn't one, a tag left open, a name for a fill that isn't there. */
function sound(svg, what) {
  assert.doesNotMatch(svg, /NaN|undefined|null|Infinity/, what);
  const open = [];
  for (const [, end, name, self] of svg.matchAll(/<(\/?)([a-zA-Z]+)(?:\s[^<>]*?)?(\/?)>/g)) {
    if (end) assert.equal(open.pop(), name, what);
    else if (!self) open.push(name);
  }
  assert.deepEqual(open, [], what);
  for (const [, id] of svg.matchAll(/url\(#([\w-]+)\)/g)) assert.ok(svg.includes(`id="${id}"`), `${what}: #${id}`);
  for (const [, href] of svg.matchAll(/<image href="([^"]+)"/g)) assert.ok(served(href), `${what}: ${href}`);
}

/** The textures are this app's own files, asked for from the site's root. */
const served = href => href.startsWith('/_content/Hoss.Ui/textures/') && existsSync(new URL(`../../src/Hoss.Ui/wwwroot/${href.slice('/_content/Hoss.Ui/'.length)}`, import.meta.url));

test('the road is drawn in both looks, however far the learner is', async () => {
  const { roadPicture } = await fresh('hoss-missions.js');
  for (const look of LOOKS)
    for (let done = 0; done <= 5; done++) sound(roadPicture(look, { done, letter: 'Á' }), `${look}, ${done} done`);
  assert.notEqual(roadPicture('country', { done: 1 }), roadPicture('vegas', { done: 1 }));
  assert.equal(roadPicture('another', { done: 1 }), roadPicture('country', { done: 1 }), 'a look with no road of its own takes the country one');
});

const texturesOf = svg => [...svg.matchAll(/textures\/([\w-]+)\.webp/g)].map(m => m[1]).sort();

test('what the table is made of is drawn with the table\'s own textures, and the land with its own', async () => {
  const { roadPicture, rewardPicture } = await fresh('hoss-missions.js');
  const road = texturesOf(roadPicture('country', { done: 1 }));
  for (const name of ['walnut-planks', 'card-stock', 'grass', 'leaves', 'dirt']) assert.ok(road.includes(name), name);
  const boulevard = texturesOf(roadPicture('vegas', { done: 1 }));
  for (const name of ['sand', 'asphalt']) assert.ok(boulevard.includes(name), name);
  for (let mission = 1; mission <= 5; mission++) {
    const reward = rewardPicture('country', mission, 2700);
    if (mission !== 3) assert.match(reward, /fill="url\(#m-stock\)"/, `mission ${mission}'s cards are on the card stock`);   // that one is a flag
    assert.ok(!texturesOf(reward).includes('grass'), 'a reward loads no more than it draws with');
  }
  assert.deepEqual(texturesOf(rewardPicture('vegas', 1, 2700)), [], 'neon\'s table has no textures, so its cards have none');
  assert.match(await readFile(new URL('../../src/Hoss.Ui/Components/FirstGame/MissionReward.razor.css', import.meta.url), 'utf8'), /\.reward \{[^}]*background: var\(--hoss-table\);/, 'a reward lies on the table\'s felt, or its grid');
});

test('a trump card wears the band it has at the table', async () => {
  const { rewardPicture } = await fresh('hoss-missions.js');
  const bands = (look, mission) => rewardPicture(look, mission, 2700).split('fill="var(--hoss-trump-band)"').length - 1;
  for (const look of LOOKS) assert.deepEqual([1, 2, 3, 4, 5].map(mission => bands(look, mission)), [0, 1, 0, 0, 4], look);   // the nine of hearts; both red jacks, the king and the ace
});

test('the land goes on past the path on both sides, drawn once and mirrored', async () => {
  const { roadPicture } = await fresh('hoss-missions.js');
  for (const look of LOOKS) {
    const road = roadPicture(look, { done: 2, at: 2 }), pieces = [...road.matchAll(/<g id="([\w-]+)"/g)].map(m => m[1]);
    assert.ok(pieces.length >= 2, look);
    for (const piece of pieces) assert.equal(road.split(`href="#${piece}"`).length - 1, 2, `${look}: ${piece} on each side`);
  }
});

test('the next sign has a light behind it, and no border of its own: that is its button\'s', async () => {
  const { roadPicture } = await fresh('hoss-missions.js');
  for (const look of LOOKS)
    for (let done = 0; done <= 5; done++) {
      const road = roadPicture(look, { done }), lit = road.split(/fill="url\(#[mv]-glow\)"\/><\/g><\/g><g data-stop="/);
      assert.equal(lit.length - 1, done < 5 ? 1 : 0, `${look}, ${done} done`);
      if (done < 5) assert.equal(lit[1][0], `${done + 1}`, 'behind the next one, outside its sign');
    }
});

test('the end of the road lights up with the last mission', async () => {
  const { roadPicture } = await fresh('hoss-missions.js');
  for (const look of LOOKS) {
    const scenery = done => roadPicture(look, { done }).split(/<g data-(?:light|stop)/)[0];
    assert.equal(scenery(0), scenery(4));
    assert.notEqual(scenery(4), scenery(5));
  }
});

test('every reward can be drawn at any moment, and stands still at its end', async () => {
  const { LASTS, STILL, rewardPicture } = await fresh('hoss-missions.js');
  for (const look of LOOKS)
    for (let mission = 1; mission <= 5; mission++) {
      const seen = new Set();
      for (let t = 0; t <= LASTS; t += 50) {
        const svg = rewardPicture(look, mission, t);
        sound(svg, `${look} ${mission} at ${t}`);
        seen.add(svg);
      }
      assert.ok(seen.size > 30, `${look} ${mission} moves`);
      assert.ok(STILL < LASTS);
    }
});

test('nothing is left in the air on a reward\'s last picture, which stays', async () => {
  const { LASTS, rewardPicture } = await fresh('hoss-missions.js');
  const pieces = svg => svg.match(/<[a-z]/gi).length;
  for (const look of LOOKS)
    for (let mission = 1; mission <= 5; mission++)
      assert.equal(pieces(rewardPicture(look, mission, LASTS)), pieces(rewardPicture(look, mission, LASTS * 2)), `${look} ${mission}`);
});

test('the first trick is shown with the card it was won with, in its reward and on its sign', async () => {
  const { LASTS, rewardPicture, roadPicture } = await fresh('hoss-missions.js');
  const ranks = svg => [...svg.matchAll(/>(10|[9JQKA])<\/text>/g)].map(m => m[1]);
  for (const look of LOOKS) {
    for (const [won, rank] of [['KD', 'K'], ['AD', 'A']]) {
      assert.deepEqual(ranks(rewardPicture(look, 1, LASTS, 'SET', won)), ['10', 'Q', '9', rank], `${look}: the reward with ${won}`);
      for (const done of [0, 1]) assert.deepEqual(ranks(roadPicture(look, { done, won })).slice(0, 4), ['10', 'Q', '9', rank], `${look}: the sign with ${won}, ${done} done`);
    }
    assert.equal(rewardPicture(look, 1, LASTS), rewardPicture(look, 1, LASTS, 'SET', 'AD'), 'the ace where nobody says');
    // While a deploy is under way an older hoss-missions.js, which says no card, may come with these drawings.
    const drawings = (await fresh(`hoss-missions-${look}.js`))[look];
    assert.deepEqual(ranks(drawings.rewards[0](LASTS, 'SET')), ['10', 'Q', '9', 'A'], look);
    assert.deepEqual(ranks(drawings.stop(0, 'done')), ['10', 'Q', '9', 'A'], look);
  }
});

test('the broken promise wears the word of the page\'s language', async () => {
  const { STILL, rewardPicture } = await fresh('hoss-missions.js');
  for (const look of LOOKS) assert.match(rewardPicture(look, 4, STILL, 'HUNDIDOS'), />HUNDIDOS</);
});

test('a failing sign never flashes: it dims at most twice in a second', async () => {
  const { LASTS, rewardPicture } = await fresh('hoss-missions.js');
  for (let mission = 1; mission <= 5; mission++) {
    // The brightness of the brightest tube, sampled as a browser would draw it.
    const lights = Array.from({ length: LASTS / 20 }, (_, i) => [...rewardPicture('vegas', mission, i * 20).matchAll(/<g opacity="([\d.]+)"><path[^>]*stroke="(?:var\(--hoss-team-(?:us|them)\)|#FF2D6B)"/g)].reduce((sum, m) => sum + +m[1], 0));
    for (let from = 0; from + 50 <= lights.length; from++) {
      const second = lights.slice(from, from + 50);
      let dips = 0;
      for (let i = 1; i < second.length - 1; i++) if (second[i] < second[i - 1] && second[i] <= second[i + 1]) dips++;
      assert.ok(dips <= 2, `mission ${mission} dips ${dips} times from ${from * 20}`);
    }
  }
});

test('the buttons lie over the stops that are drawn', async () => {
  const { STOPS } = await fresh('hoss-missions-art.js');
  for (let i = 0; i < 5; i++) {
    const [, x, y] = new RegExp(`\\.stop-${i + 1} \\{ --x: (\\d+); --y: (\\d+);`).exec(css);
    assert.deepEqual([+x, +y], STOPS[i]);
  }
});

test('the marker walks along the road from one stop to the next', async () => {
  const { STOPS, markerAt } = await fresh('hoss-missions-art.js');
  for (let stop = 0; stop <= 5; stop++) {
    const { x, y } = markerAt(stop);
    assert.ok(Math.abs(x - STOPS[stop][0]) < .01 && y < STOPS[stop][1], `it stands on stop ${stop + 1}`);
  }
  for (let u = 0; u < 5; u += .1) assert.ok(markerAt(u + .1).y < markerAt(u).y + 6, `it goes up the road at ${u.toFixed(1)}`);
});

/** A host that keeps what was put in it, and the two things a walk moves. */
function host() {
  const moved = { marker: [], sign: [], picture: [] };
  const piece = list => ({ setAttribute: (_, value) => list.push(value) });
  const picture = { set innerHTML(value) { moved.picture.push(value); } };
  return { moved, innerHTML: '', querySelector: s => s === '[data-moves]' ? picture : s === '[data-marker]' ? piece(moved.marker) : piece(moved.sign) };
}

/** A page whose frames come when the test says so. */
function page(still) {
  const frames = [];
  let now = 0;
  globalThis.window = { matchMedia: () => ({ matches: still }) };
  Object.defineProperty(globalThis, 'performance', { value: { now: () => now }, configurable: true });
  globalThis.requestAnimationFrame = f => frames.push(f);
  globalThis.cancelAnimationFrame = id => { frames[id - 1] = null; };
  return {
    async run(ms) {
      for (const end = now + ms; now < end;) {
        now += 50;
        for (const f of frames.splice(0)) f?.(now);
        await Promise.resolve();
        await new Promise(setImmediate);
      }
    },
  };
}

test('a reward plays once, and its last picture stays', async () => {
  const clock = page(false), at = host();
  const { LASTS, playReward, rewardPicture } = await fresh('hoss-missions.js');
  const [first, last] = [0, LASTS].map(t => rewardPicture('country', 5, t));
  playReward(at, 'country', 5, 'SET');
  assert.equal(at.innerHTML, first);
  await clock.run(LASTS + 100);
  assert.ok(at.moved.picture.length > 30);
  assert.ok(last.includes(`<g data-moves="">${at.moved.picture.at(-1)}</g>`));
  assert.equal(at.innerHTML, first, 'only what moves is drawn again: the textures are loaded once');
  assert.ok(at.moved.picture.every(drawn => !drawn.includes('<image')));
});

test('a reward keeps the winning card while it moves', async () => {
  const clock = page(false), at = host();
  const { LASTS, playReward } = await fresh('hoss-missions.js');
  playReward(at, 'country', 1, 'SET', 'KD');
  assert.match(at.innerHTML, />K<\/text>/);
  await clock.run(LASTS + 100);
  assert.ok(at.moved.picture.length > 30 && at.moved.picture.every(drawn => drawn.includes('>K</text>') && !drawn.includes('>A</text>')));
});

test('with less motion a reward is its still picture, and the marker is simply there', async () => {
  page(true);
  const at = host();
  const { STILL, playReward, rewardPicture, walk } = await fresh('hoss-missions.js');
  const { placeMarker } = await fresh('hoss-missions-art.js');
  playReward(at, 'country', 2, 'SET');
  assert.equal(at.innerHTML, rewardPicture('country', 2, STILL));
  await walk(at, 1, 2);
  assert.deepEqual(at.moved, { marker: [placeMarker(2)], sign: [], picture: [] });
});

test('the sign jumps, then the marker walks on; leaving the page ends it', async () => {
  const clock = page(false), at = host();
  const { stop, walk } = await fresh('hoss-missions.js');
  const { placeMarker } = await fresh('hoss-missions-art.js');
  const walked = walk(at, 0, 1);
  await clock.run(2000);
  await walked;
  assert.ok(at.moved.sign.length > 3 && at.moved.marker.length > 10);
  assert.equal(at.moved.marker.at(-1), placeMarker(1));

  const cut = walk(at, 1, 2);
  await clock.run(100);
  stop(at);
  stop(at);
  const last = at.moved.marker.length;
  await clock.run(3000);
  await cut;
  assert.equal(at.moved.marker.length, last, 'the marker stays where the page was left');
});

test('nothing is drawn where there is nothing to draw in', async () => {
  page(false);
  const { bringToStop, drawRoad, playReward, walk } = await fresh('hoss-missions.js');
  drawRoad(null, 'country', {});
  playReward(null, 'country', 1);
  await walk(null, 0, 1);
  bringToStop(null);
  const seen = [];
  bringToStop({ querySelector: s => s.includes('a-real-game') ? { scrollIntoView: o => seen.push(o.block) } : null });
  assert.deepEqual(seen, ['center'], 'with all done, the end of the road');
});
