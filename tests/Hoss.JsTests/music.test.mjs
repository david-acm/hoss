// hoss-music.js: the gesture rule (nothing fetched or played before the first tap), the theme's tune looped at its
// seam, swaps and hiding (resuming where it left off), ducking under cues, the fresh start on a context iOS left stuck,
// the Christmas playlists (each carol played through, shuffled, never twice in a row) and best effort when files fail.
// That a real browser decodes and plays the files stays with the E2E MusicShould.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { browser } from './browser.mjs';
import { fresh } from './fresh.mjs';

async function page(options) {
  const env = browser(options);
  const [music, fx] = await fresh('hoss-music.js', 'hoss-feedback.js');
  return { env, music, fx };
}

// The sources started on the page's contexts, music only (a cue's sources have no `buffer.name`).
const tunes = env => env.audio.made.flatMap(ctx => ctx.started).filter(node => node.buffer?.name);

test('fetches and plays nothing before the first tap', async () => {
  const { env, music } = await page();
  music.want('brass-rail-waltz');
  await env.settle();
  env.clock.advance(60000);
  await env.settle();
  assert.deepEqual(env.fetched, []);
  assert.equal(env.audio.made.length, 0);
  assert.equal(music.state().playing, false);
  assert.equal(music.state().wanted, 'brass-rail-waltz');
});

for (const gesture of ['tap', 'key']) {
  test(`plays the tune from the first ${gesture}, looping one loop at its seam`, async () => {
    const { env, music } = await page();
    music.want('brass-rail-waltz');
    env[gesture]();
    await env.settle();
    assert.deepEqual(env.fetched, ['brass-rail-waltz.ogg']);
    const state = music.state();
    assert.equal(state.track, 'brass-rail-waltz');
    assert.equal(state.playing, true);
    assert.equal(state.loop, true);
    assert.equal(state.loopStart, 0.41);
    assert.ok(Math.abs(state.loopEnd - (0.41 + 32.75)) < 1e-9);
    assert.deepEqual(tunes(env)[0].started, { at: 0, offset: 0.41 });
  });
}

test('starts at once on a page that already had a tap', async () => {
  const { env, music } = await page();
  globalThis.navigator.userActivation.hasBeenActive = true;
  music.want('night-shift');
  await env.settle();
  assert.equal(music.state().track, 'night-shift');
});

test('fades in quickly to its quiet level', async () => {
  const { env, music } = await page();
  music.want('night-shift');
  env.tap();
  await env.settle();
  const fade = tunes(env)[0].outputs[0].gain.events;
  assert.deepEqual(fade, [['set', 0.0001, 0], ['exponential', 0.045 * 1.79, 0.05]]);   // night-shift's own gain (#335)
});

test('takes AAC where the browser cannot play Opus, and the other format when one fails', async () => {
  const aac = await page({ opus: false });
  aac.music.want('night-shift');
  aac.env.tap();
  await aac.env.settle();
  assert.deepEqual(aac.env.fetched, ['night-shift.m4a']);

  const fallback = await page();
  fallback.env.audio.missing.add('night-shift.ogg');
  fallback.music.want('night-shift');
  fallback.env.tap();
  await fallback.env.settle();
  assert.deepEqual(fallback.env.fetched, ['night-shift.ogg', 'night-shift.m4a']);
  assert.equal(fallback.music.state().track, 'night-shift');
});

test('stays quiet when no file will load, and tries again when asked again', async () => {
  const { env, music } = await page();
  env.audio.missing.add('night-shift.ogg').add('night-shift.m4a');
  music.want('night-shift');
  env.tap();
  await env.settle();
  assert.equal(music.state().track, null);
  env.audio.missing.clear();
  music.want('night-shift');
  await env.settle();
  assert.equal(music.state().track, 'night-shift');
});

test('gives a tune up after 20 s when decoding hangs (a stuck context)', async () => {
  const { env, music } = await page();
  let release;
  env.audio.decode = () => new Promise(resolve => { release = resolve; });
  music.want('night-shift');
  env.tap();
  await env.settle();
  env.clock.advance(20000);
  await env.settle();
  assert.equal(music.state().track, null);
  release({ duration: 60, name: 'night-shift.ogg' });
  await env.settle();
  assert.equal(music.state().track, null, 'a late answer changes nothing');
});

test('takes no notice of a name it does not know, and stops for none', async () => {
  const { env, music } = await page();
  music.want('night-shift');
  env.tap();
  await env.settle();
  const playing = tunes(env)[0];
  music.want('no-such-tune');
  await env.settle();
  assert.equal(music.state().wanted, null);
  assert.equal(music.state().track, null);
  assert.ok(playing.stopped > 0, 'faded out, then stopped');
});

test('cross-fades to the other theme\'s tune and carries the playback position on', async () => {
  const { env, music } = await page();
  music.want('brass-rail-waltz');
  env.tap();
  await env.settle();
  env.clock.advance(10000);
  music.want('night-shift');
  await env.settle();
  assert.equal(music.state().track, 'night-shift');
  assert.equal(tunes(env)[0].stopped, 10 + 1.5 + 0.05);
  env.clock.advance(5000);
  music.want('brass-rail-waltz');
  await env.settle();
  assert.deepEqual(tunes(env)[2].started, { at: 15, offset: 0.41 + 15 }, 'the waltz carries on 15 s into its loop, where neon was');
});

test('fades out while the page is hidden and back in where it left off when it is shown', async () => {
  const { env, music } = await page();
  music.want('night-shift');
  env.tap();
  await env.settle();
  env.clock.advance(41000);   // one loop and a second
  env.hide();
  await env.settle();
  assert.equal(music.state().track, null);
  assert.equal(tunes(env)[0].stopped, 41 + 0.6 + 0.05, 'a quicker fade than a swap');
  env.clock.advance(60000);
  env.show();
  await env.settle();
  assert.equal(music.state().track, 'night-shift');
  assert.ok(Math.abs(tunes(env)[1].started.offset - (0.495 + 1)) < 1e-9, '1 s into the loop, as it left');
});

test('keeps a decoded tune it may play again, and lets the others go', async () => {
  const { env, music } = await page();
  music.want('night-shift');
  env.tap();
  await env.settle();
  music.want('brass-rail-waltz');
  await env.settle();
  tunes(env)[0].end();   // the night shift has faded out
  music.want('night-shift');
  await env.settle();
  assert.deepEqual(env.fetched, ['night-shift.ogg', 'brass-rail-waltz.ogg', 'night-shift.ogg'], 'fetched again');
});

test('ducks under a cue, but not under the card flicks and bids', async () => {
  const { env, music, fx } = await page();
  music.want('night-shift');
  env.tap();
  await env.settle();
  const duck = env.audio.made[0];
  fx.sound('card', 'wood');
  fx.sound('bid', 'wood');
  assert.equal(music.state().duck, 1);
  const before = tunes(env)[0];
  const bus = before.outputs[0].outputs[0];
  assert.deepEqual(bus.gain.events, []);
  fx.sound('success', 'wood');
  assert.deepEqual(bus.gain.events, [['cancel', 0], ['target', 0.45, 0, 0.03], ['target', 1, 0.9, 0.15]]);
  assert.ok(duck);
});

test('no ducking before any music plays', async () => {
  const { env, music, fx } = await page();
  music.want(null);
  env.tap();
  fx.prime();
  assert.doesNotThrow(() => fx.sound('success', 'wood'));
  assert.equal(music.state().duck, 1);
});

test('waits for a suspended context to come back before it plays', async () => {
  const { env, music } = await page();
  music.want('night-shift');
  env.tap();
  await env.settle();
  const ctx = env.audio.made[0];
  music.want(null);
  await env.settle();
  ctx.state = 'interrupted';   // a call, the app in the background: resuming takes a while
  env.audio.stuck = true;
  music.want('night-shift');
  await env.settle();
  assert.equal(music.state().track, null, 'not on a context that is not running');
  ctx.setState('running');
  await env.settle();
  assert.equal(music.state().track, 'night-shift', 'statechange brings it back');
});

// iOS, back from the background: WebKit can leave the app's AudioContext stuck (interrupted for good, a resume that never
// settles) or report it running with its clock stopped. Either way the music starts over on a new context from the next
// tap (hoss-feedback.js replaces it), the tune decoded again for it.
for (const [how, breakIt] of [
  ['stuck: a resume that never settles', (env, ctx) => { env.audio.stuck = true; ctx.state = 'interrupted'; }],
  ['frozen: running with its clock stopped', (_, ctx) => ctx.freeze()],
]) {
  test(`starts over on a new context when iOS left the old one ${how}`, async () => {
    const { env, music } = await page();
    music.want('night-shift');
    env.tap();
    await env.settle();
    const old = env.audio.made[0];
    env.hide();
    await env.settle();
    assert.equal(music.state().track, null, 'faded out while hidden');
    breakIt(env, old);
    env.show();
    await env.settle();
    env.clock.advance(1500);   // hoss-feedback.js replaces the context
    await env.settle();
    assert.equal(old.closed, true);
    env.audio.stuck = false;
    env.tap();
    await env.settle();
    assert.equal(env.audio.made.length, 2);
    assert.notEqual(env.audio.made[1], old);
    assert.equal(music.state().track, 'night-shift');
    assert.equal(music.state().playing, true);
    assert.equal(env.fetched.length, 2, 'decoded again on the new context');
  });
}

test('plays the season\'s carols through, each round shuffled, never the same twice in a row', async () => {
  const { env, music } = await page();
  music.seed(7);
  music.want('christmas-folk');
  env.tap();
  await env.settle();
  const played = [];
  for (let i = 0; i < 9; i++) {
    if (i > 0) music.next();
    await env.settle();
    const state = music.state();
    assert.equal(state.playlist, 'christmas-folk');
    assert.equal(state.loop, false, 'a carol is played through');
    played.push(state.track);
  }
  const carols = ['silent-night-folk', 'deck-the-halls-folk', 'jingle-bells-folk'];
  for (const round of [0, 3, 6]) assert.deepEqual([...played.slice(round, round + 3)].sort(), [...carols].sort());
  played.slice(1).forEach((carol, i) => assert.notEqual(carol, played[i]));
});

test('hands over to the next carol 2.5 s before one ends, by the music\'s own clock', async () => {
  const { env, music } = await page();
  music.seed(1);
  env.audio.durations = { 'silent-night-arcade.ogg': 30, 'deck-the-halls-arcade.ogg': 30, 'jingle-bells-arcade.ogg': 30 };
  music.want('christmas-arcade');
  env.tap();
  await env.settle();
  const first = music.state().track;
  env.clock.advance(27400);
  await env.settle();
  assert.equal(music.state().track, first);
  env.clock.advance(200);
  await env.settle();
  assert.notEqual(music.state().track, first);
});

test('a carol\'s end hands over too, once', async () => {
  const { env, music } = await page();
  music.seed(3);
  music.want('christmas-folk');
  env.tap();
  await env.settle();
  const first = music.state().track;
  const source = tunes(env)[0];
  source.onended();
  source.onended();
  await env.settle();
  const second = music.state().track;
  assert.notEqual(second, first);
  music.next();
  await env.settle();
  assert.notEqual(music.state().track, second);
});

test('next() does nothing without a playlist', async () => {
  const { env, music } = await page();
  music.want('night-shift');
  env.tap();
  await env.settle();
  music.next();
  await env.settle();
  assert.equal(music.state().track, 'night-shift');
});

test('a carol cut short by hiding the page resumes where it was', async () => {
  const { env, music } = await page();
  music.seed(5);
  music.want('christmas-folk');
  env.tap();
  await env.settle();
  const carol = music.state().track;
  env.clock.advance(20000);
  env.hide();
  await env.settle();
  env.show();
  await env.settle();
  assert.equal(music.state().track, carol);
  assert.equal(tunes(env)[1].started.offset, 20);
});

test('a change of wish while a tune loads plays the newer wish', async () => {
  const { env, music } = await page();
  let release;
  const decode = env.audio.decode;
  env.audio.decode = data => (data.name === 'night-shift.ogg' ? new Promise(resolve => { release = () => resolve(decode(data)); }) : decode(data));
  music.want('night-shift');
  env.tap();
  await env.settle();
  music.want('brass-rail-waltz');
  release();
  await env.settle();
  assert.equal(music.state().track, 'brass-rail-waltz');
});

// Issue #335: the music's level across the themes, the playback position across a theme change, and the startup ramp.

// The gain a started tune's own GainNode ends its fade-in at (its level).
const levelOf = source => source.outputs[0].gain.events.filter(e => e[0] === 'exponential').at(-1);

async function started(name, options) {
  const p = await page(options);
  p.music.seed(11);
  p.music.want(name);
  p.env.tap();
  await p.env.settle();
  return p;
}

test('plays the neon tune at the level the wooden tune is heard at (#335)', async () => {
  const wood = await started('brass-rail-waltz');
  const neon = await started('night-shift');
  const woodLevel = levelOf(tunes(wood.env)[0])[1];
  const neonLevel = levelOf(tunes(neon.env)[0])[1];
  assert.equal(woodLevel, 0.045, 'the wooden tune keeps the level the owner set');
  // night-shift is heard about 5 dB under the waltz on a small speaker (its energy sits in the bass): +5.1 dB.
  assert.ok(Math.abs(20 * Math.log10(neonLevel / woodLevel) - 5.1) < 0.3,
    `neon plays ${(20 * Math.log10(neonLevel / woodLevel)).toFixed(2)} dB over wood, expected about +5.1 dB`);
});

test('plays the neon carols at the level the wooden carols are heard at (#335)', async () => {
  const level = async name => {
    const p = await started(name);
    return levelOf(tunes(p.env)[0])[1];
  };
  const folk = await level('christmas-folk');
  const arcade = await level('christmas-arcade');
  assert.ok(Math.abs(20 * Math.log10(folk / 0.045)) < 0.6, 'the folk carols stay within 0.6 dB of the wooden level');
  assert.ok(20 * Math.log10(arcade / folk) > 4.5,
    `arcade carols play ${(20 * Math.log10(arcade / folk)).toFixed(2)} dB over the folk carols, expected over 4.5 dB`);
});

test('keeps the playback position when switching themes, both ways (#335)', async () => {
  const { env, music } = await page();
  music.want('brass-rail-waltz');
  env.tap();
  await env.settle();
  env.clock.advance(10000);
  music.want('night-shift');
  await env.settle();
  assert.equal(music.state().track, 'night-shift');
  assert.ok(Math.abs(tunes(env)[1].started.offset - (0.495 + 10)) < 1e-9,
    `neon starts at ${tunes(env)[1].started.offset}, expected 10 s into its loop`);
  env.clock.advance(5000);
  music.want('brass-rail-waltz');
  await env.settle();
  assert.ok(Math.abs(tunes(env)[2].started.offset - (0.41 + 15)) < 1e-9,
    `wood starts at ${tunes(env)[2].started.offset}, expected 15 s into its loop`);
});

test('wraps the carried position into a shorter loop (#335)', async () => {
  const { env, music } = await page();
  music.want('night-shift');
  env.tap();
  await env.settle();
  env.clock.advance(36000);   // 36 s into the 40 s neon loop
  music.want('brass-rail-waltz');
  await env.settle();
  const into = tunes(env)[1].started.offset - 0.41;
  assert.ok(Math.abs(into - (36 - 32.75)) < 1e-6, `wood starts ${into} s into its 32.75 s loop, expected 3.25 s`);
});

test('keeps the playback position when switching themes in the Christmas season (#335)', async () => {
  const { env, music } = await page();
  music.seed(5);
  music.want('christmas-folk');
  env.tap();
  await env.settle();
  env.clock.advance(20000);
  music.want('christmas-arcade');
  await env.settle();
  assert.ok(['silent-night-arcade', 'deck-the-halls-arcade', 'jingle-bells-arcade'].includes(music.state().track));
  assert.ok(Math.abs(tunes(env)[1].started.offset - 20) < 1e-9,
    `the arcade carol starts at ${tunes(env)[1].started.offset}, expected 20 s`);
});
test('comes in cleanly, with no long startup ramp, on launch and on a theme change (#335)', async () => {
  const { env, music } = await page();
  music.want('brass-rail-waltz');
  env.tap();
  await env.settle();
  const launch = levelOf(tunes(env)[0]);
  assert.ok(launch[2] <= 0.1, `launch fade-in takes ${launch[2]} s, expected 0.1 s at most`);
  env.clock.advance(10000);
  music.want('night-shift');
  await env.settle();
  const swap = levelOf(tunes(env)[1]);
  assert.ok(swap[2] - 10 <= 0.1, `theme change fade-in takes ${swap[2] - 10} s, expected 0.1 s at most`);
});

test('the next carol of a round still starts from its beginning (#335)', async () => {
  const { env, music } = await page();
  music.seed(5);
  music.want('christmas-folk');
  env.tap();
  await env.settle();
  env.clock.advance(20000);
  music.next();
  await env.settle();
  assert.equal(tunes(env)[1].started.offset, 0);
});
