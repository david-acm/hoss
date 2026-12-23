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

// Issue #351: switching between the season's playlists (christmas-folk and christmas-arcade) keeps the same carol at the
// same playback position, and the round's remaining carols.

const styleOf = playlist => (playlist === 'christmas-folk' ? 'folk' : 'arcade');
const otherStyle = playlist => (playlist === 'christmas-folk' ? 'christmas-arcade' : 'christmas-folk');
const carolOf = track => track.replace(/-(folk|arcade)$/, '');

// Starts a season playlist on a tapped page and returns helpers to read what plays and where it started.
async function season(playlist, seed, durations) {
  const { env, music } = await page();
  if (durations) env.audio.durations = durations;
  music.seed(seed);
  music.want(playlist);
  env.tap();
  await env.settle();
  const offsets = () => tunes(env).map(s => s.started.offset);
  return { env, music, offsets, track: () => music.state().track };
}

for (const from of ['christmas-folk', 'christmas-arcade']) {
  test(`keeps the same carol at the same position when switching from ${from} (#351)`, async () => {
    // Every seed, so an independent shuffle of the other playlist cannot pass by chance.
    for (let seed = 1; seed <= 12; seed++) {
      const p = await season(from, seed);
      const carol = p.track();
      p.env.clock.advance(20000);
      p.music.want(otherStyle(from));
      await p.env.settle();
      const expected = `${carolOf(carol)}-${styleOf(otherStyle(from))}`;
      assert.equal(p.track(), expected, `seed ${seed}: ${carol} at 20 s, switched to ${otherStyle(from)}`);
      assert.ok(Math.abs(p.offsets()[1] - 20) < 1e-9, `seed ${seed}: starts at ${p.offsets()[1]}, expected 20 s`);
    }
  });
}

test('clamps the carried position when the other theme\'s arrangement is shorter (#351)', async () => {
  const p = await season('christmas-folk', 1, {
    'silent-night-arcade.ogg': 15, 'deck-the-halls-arcade.ogg': 15, 'jingle-bells-arcade.ogg': 15,
  });
  const carol = carolOf(p.track());
  p.env.clock.advance(20000);   // 20 s in, past the arcade arrangement's 15 s
  p.music.want('christmas-arcade');
  await p.env.settle();
  assert.equal(p.track(), `${carol}-arcade`);
  const at = p.offsets()[1];
  assert.ok(at >= 0 && at < 15 - 2.5, `arcade starts at ${at}, expected inside its 15 s before the 2.5 s hand-over`);
  p.env.clock.advance(100);
  await p.env.settle();
  assert.equal(p.track(), `${carol}-arcade`, 'the same carol is still playing a moment later');
});

test('hands over to the next carol from a clamped position in a shorter arrangement (#351)', async () => {
  const p = await season('christmas-folk', 1, {
    'silent-night-arcade.ogg': 15, 'deck-the-halls-arcade.ogg': 15, 'jingle-bells-arcade.ogg': 15,
  });
  const carol = carolOf(p.track());
  p.env.clock.advance(20000);
  p.music.want('christmas-arcade');
  await p.env.settle();
  const at = p.offsets()[1];
  p.env.clock.advance(Math.max(15 - 2.5 - at, 0) * 1000 + 100);
  await p.env.settle();
  assert.notEqual(p.track(), `${carol}-arcade`, 'the next carol takes over as the clamped one fades');
  assert.equal(p.offsets().at(-1), 0, 'the next carol starts from its beginning');
});

for (const from of ['christmas-folk', 'christmas-arcade']) {
  test(`keeps the round's remaining carols after switching from ${from} (#351)`, async () => {
    for (let seed = 1; seed <= 8; seed++) {
      // The round as it plays without a switch.
      const plain = await season(from, seed);
      const round = [carolOf(plain.track())];
      for (let i = 0; i < 2; i++) {
        plain.music.next();
        await plain.env.settle();
        round.push(carolOf(plain.track()));
      }

      const p = await season(from, seed);
      const to = otherStyle(from);
      p.env.clock.advance(20000);
      p.music.want(to);
      await p.env.settle();
      const played = [carolOf(p.track())];
      for (let i = 0; i < 2; i++) {
        p.music.next();
        await p.env.settle();
        played.push(carolOf(p.track()));
        assert.equal(p.offsets().at(-1), 0, `seed ${seed}: carol ${i + 2} of the round starts from its beginning`);
        assert.ok(p.track().endsWith(`-${styleOf(to)}`), `seed ${seed}: ${p.track()} is in the ${to} style`);
      }
      assert.deepEqual(played, round, `seed ${seed}: the round after the switch`);
      assert.equal(new Set(played).size, 3, `seed ${seed}: no carol twice in the round`);
    }
  });
}

test('switching back and forth keeps the carol, the position and the rest of the round (#351)', async () => {
  const p = await season('christmas-folk', 2);
  const carol = carolOf(p.track());
  p.env.clock.advance(10000);
  p.music.want('christmas-arcade');
  await p.env.settle();
  assert.equal(p.track(), `${carol}-arcade`);
  p.env.clock.advance(5000);
  p.music.want('christmas-folk');
  await p.env.settle();
  assert.equal(p.track(), `${carol}-folk`);
  p.env.clock.advance(5000);
  p.music.want('christmas-arcade');
  await p.env.settle();
  assert.equal(p.track(), `${carol}-arcade`);
  const offsets = p.offsets();
  [10, 15, 20].forEach((expected, i) =>
    assert.ok(Math.abs(offsets[i + 1] - expected) < 1e-9, `switch ${i + 1} starts at ${offsets[i + 1]}, expected ${expected}`));

  // The rest of the round, as folk plays it without switches.
  const plain = await season('christmas-folk', 2);
  plain.music.next();
  await plain.env.settle();
  const second = carolOf(plain.track());
  plain.music.next();
  await plain.env.settle();
  const third = carolOf(plain.track());
  p.music.next();
  await p.env.settle();
  assert.equal(carolOf(p.track()), second);
  assert.equal(p.offsets().at(-1), 0);
  p.music.want('christmas-folk');
  await p.env.settle();
  assert.equal(p.track(), `${second}-folk`, 'a later switch keeps the carol the round moved on to');
  p.music.next();
  await p.env.settle();
  assert.equal(carolOf(p.track()), third);
});

test('keeps the carol and position across Music off, a theme change and Music on (#351)', async () => {
  const p = await season('christmas-folk', 7);
  const carol = carolOf(p.track());
  p.env.clock.advance(12000);
  p.music.want(null);   // Music off
  await p.env.settle();
  p.music.want('christmas-arcade');   // the theme changed meanwhile; Music on again
  await p.env.settle();
  assert.equal(p.track(), `${carol}-arcade`);
  assert.ok(Math.abs(p.offsets()[1] - 12) < 1e-9, `starts at ${p.offsets()[1]}, expected 12 s`);
  p.music.next();
  await p.env.settle();
  assert.notEqual(carolOf(p.track()), carol, 'the round moves on to another carol');
  assert.equal(p.offsets().at(-1), 0);
});

test('a carol cut short by hiding the page, then shown in the other theme, resumes the same carol where it was (#351)', async () => {
  for (let seed = 1; seed <= 8; seed++) {
    const p = await season('christmas-arcade', seed);
    const carol = carolOf(p.track());
    p.env.clock.advance(9000);
    p.env.hide();
    await p.env.settle();
    p.music.want('christmas-folk');
    await p.env.settle();
    p.env.show();
    await p.env.settle();
    assert.equal(p.track(), `${carol}-folk`, `seed ${seed}`);
    assert.ok(Math.abs(p.offsets()[1] - 9) < 1e-9, `seed ${seed}: starts at ${p.offsets()[1]}, expected 9 s`);
  }
});

test('a fresh round after all three carols, across switches, never repeats the carol just played (#351)', async () => {
  for (let seed = 1; seed <= 8; seed++) {
    const p = await season('christmas-folk', seed);
    const played = [carolOf(p.track())];
    let playlist = 'christmas-folk';
    for (let i = 0; i < 8; i++) {
      p.env.clock.advance(3000);
      if (i % 2 === 0) {
        playlist = otherStyle(playlist);
        p.music.want(playlist);
        await p.env.settle();
        assert.equal(carolOf(p.track()), played.at(-1), `seed ${seed}: switch ${i} keeps the carol`);
      }
      p.music.next();
      await p.env.settle();
      played.push(carolOf(p.track()));
    }
    for (const start of [0, 3, 6]) {
      assert.equal(new Set(played.slice(start, start + 3)).size, 3, `seed ${seed}: round ${played.slice(start, start + 3)}`);
    }
    played.slice(1).forEach((carol, i) => assert.notEqual(carol, played[i], `seed ${seed}: ${played.join(',')}`));
  }
});

test('carries the position between a carol and a theme tune when the season starts or ends (#351)', async () => {
  const a = await season('christmas-folk', 3);
  a.env.clock.advance(10000);
  a.music.want('night-shift');   // the season ends
  await a.env.settle();
  assert.equal(a.music.state().track, 'night-shift');
  assert.ok(Math.abs(a.offsets()[1] - (0.495 + 10)) < 1e-9, `neon starts at ${a.offsets()[1]}, expected 10 s into its loop`);

  const { env, music } = await page();
  music.seed(3);
  music.want('brass-rail-waltz');
  env.tap();
  await env.settle();
  env.clock.advance(7000);
  music.want('christmas-arcade');   // the season starts
  await env.settle();
  assert.ok(Math.abs(tunes(env)[1].started.offset - 7) < 1e-9, `the carol starts at ${tunes(env)[1].started.offset}, expected 7 s`);
});

// The table's thrilling moments (issue 372): the bus after the duck (lift, then the low-pass) and the tune's drone.
const liftOf = env => tunes(env)[0].outputs[0].outputs[0].outputs[0];
const toneOf = env => liftOf(env).outputs[0];
const oscillators = env => env.audio.made.flatMap(ctx => ctx.started).filter(node => node.kind === 'oscillator');
const lastTarget = param => param.events.filter(e => e[0] === 'target').at(-1);

async function playing(name = 'brass-rail-waltz') {
  const { env, music, fx } = await page();
  music.want(name);
  env.tap();
  await env.settle();
  return { env, music, fx };
}

test('plays the tune as it is, with no drone, while the table is calm (issue 372)', async () => {
  const { env, music } = await playing();
  assert.equal(music.state().mood, 'calm');
  assert.equal(oscillators(env).length, 0, 'no drone is made before a mood wants one');
  assert.equal(toneOf(env).type, 'lowpass');
  assert.equal(toneOf(env).outputs[0], env.audio.made[0].destination);
});

test('lifts the tune with a steady drone on its key note for a Hoss (issue 372)', async () => {
  const { env, music } = await playing();
  env.clock.advance(3000);
  music.mood('hoss');
  assert.equal(music.state().mood, 'hoss');
  assert.deepEqual(lastTarget(liftOf(env).gain), ['target', 1.35, 3, 0.5]);
  assert.deepEqual(lastTarget(toneOf(env).frequency), ['target', 4000, 3, 0.3], 'the low-pass stays open (the fake page runs at 8 kHz)');
  const drone = oscillators(env);
  assert.deepEqual(drone.map(o => o.frequency.events[0][1]), [146.83, 146.83 * 1.5, 146.83 * 2, 0.1], 'D, its fifth and octave, and the throb');
  assert.deepEqual(drone.map(o => o.type), ['triangle', 'sine', 'sine', undefined]);
  const level = drone[0].outputs[0].outputs[0];
  assert.deepEqual(lastTarget(level.gain), ['target', 0.035, 3, 0.5]);
  assert.equal(level.outputs[0].outputs[0], tunes(env)[0].outputs[0], 'into the tune\'s own gain, so it fades with it');
});

test('muffles the tune and throbs the drone on the brink, then opens up at once back to calm (issue 372)', async () => {
  const { env, music } = await playing();
  music.mood('brink');
  const drone = oscillators(env);
  const level = drone[0].outputs[0].outputs[0];
  const throb = level.outputs[0];
  assert.deepEqual(lastTarget(toneOf(env).frequency), ['target', 800, 0, 0.25]);
  assert.deepEqual(lastTarget(level.gain), ['target', 0.065, 0, 0.25]);
  assert.deepEqual(lastTarget(drone[3].frequency), ['target', 3, 0, 0.25], 'three throbs a second');
  assert.deepEqual(lastTarget(throb.gain), ['target', 0.6, 0, 0.25]);
  env.clock.advance(2000);
  music.mood('calm');
  assert.deepEqual(lastTarget(toneOf(env).frequency), ['target', 4000, 2, 0.08], 'the breath out: open within a few tenths');
  assert.deepEqual(toneOf(env).frequency.events.slice(-3).map(e => e[0]), ['cancel', 'set', 'target'],
    'held where the shift had reached before the next one (no cancelAndHoldAtTime here), so nothing jumps');
  assert.deepEqual(lastTarget(liftOf(env).gain), ['target', 1, 2, 0.4]);
  assert.deepEqual(lastTarget(level.gain), ['target', 0, 2, 0.4]);
  assert.equal(oscillators(env).length, 4, 'the same drone, faded out');
});

test('holds the drone on the tune\'s own key: A under the night shift (issue 372)', async () => {
  const { env, music } = await playing('night-shift');
  music.mood('doublehoss');
  assert.deepEqual(oscillators(env).slice(0, 3).map(o => o.frequency.events[0][1]), [110, 165, 220]);
  assert.deepEqual(lastTarget(oscillators(env)[3].frequency), ['target', 1.5, 0, 0.4], 'a Double Hoss throbs slowly');
});

test('a tune that starts later starts in the table\'s mood (issue 372)', async () => {
  const { env, music } = await page();
  music.want('brass-rail-waltz');
  music.mood('hoss');
  assert.equal(oscillators(env).length, 0, 'nothing plays yet');
  env.tap();
  await env.settle();
  assert.equal(oscillators(env).length, 4);
  assert.deepEqual(lastTarget(liftOf(env).gain), ['target', 1.35, 0, 0.5]);
});

test('the drone stops with its tune, and the next tune gets its own (issue 372)', async () => {
  const { env, music } = await playing();
  music.mood('hoss');
  env.clock.advance(5000);
  music.want('night-shift');
  await env.settle();
  assert.ok(oscillators(env).slice(0, 4).every(o => o.stopped === 5 + 1.5 + 0.05), 'faded out with the waltz');
  assert.deepEqual(oscillators(env).slice(4, 7).map(o => o.frequency.events[0][1]), [110, 165, 220], 'the night shift\'s own');
});

test('follows the table\'s shifts through hoss-feedback.js, and ignores a mood it does not know (issue 372)', async () => {
  const { env, music, fx } = await playing();
  fx.play([], [], 'wood', [{ mood: 'brink', at: 1500 }]);
  env.clock.advance(1500);
  assert.equal(music.state().mood, 'brink');
  music.mood('panic');
  assert.equal(music.state().mood, 'brink');
  fx.settle();
  assert.equal(music.state().mood, 'calm');
});
