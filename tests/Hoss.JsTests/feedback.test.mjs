// hoss-feedback.js: the cue scheduler (play: sounds now or later, vibration patterns on timers), the host's haptics
// relay, the shared AudioContext (made from a tap, ambient on iOS, replaced when iOS leaves it stuck) and the cue sets.
// What each sound sounds like (rendered audio) stays with the E2E ThemeSoundsShould: Node has no Web Audio.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { browser } from './browser.mjs';
import { fresh } from './fresh.mjs';

async function page(options) {
  const env = browser(options);
  const fx = await fresh('hoss-feedback.js');
  return { env, fx };
}

const relay = () => {
  const calls = [];
  return { calls, invokeMethodAsync: (method, pattern) => (calls.push({ method, pattern }), Promise.resolve()) };
};

test('vibrates each pattern at its time from now, on the page clock', async () => {
  const { env, fx } = await page();
  fx.play([], [{ pattern: 'deal', at: 0 }, { pattern: 'card', at: 120 }, { pattern: 'turn', at: 400 }], 'wood');
  assert.deepEqual(env.vibrations, []);
  env.clock.advance(0);
  assert.deepEqual(env.vibrations, [{ at: 0, pattern: fx.patterns.deal }]);
  env.clock.advance(400);
  assert.deepEqual(env.vibrations.map(v => [v.at, v.pattern]), [[0, [12]], [120, [12]], [400, [35, 60, 35]]]);
});

test('with reduced motion the deal is one tap, the rest as sent', async () => {
  const { env, fx } = await page({ reducedMotion: true });
  fx.play([], [0, 80, 160, 240].map(at => ({ pattern: 'deal', at })).concat({ pattern: 'turn', at: 300 }), 'wood');
  env.clock.advance(1000);
  assert.deepEqual(env.vibrations.map(v => v.at), [0, 300]);
});

test('never vibrates without a touch screen, or where the browser has no vibration', async () => {
  for (const options of [{ coarse: false }, { vibrate: false }]) {
    const { env, fx } = await page(options);
    fx.play([], [{ pattern: 'win', at: 0 }], 'wood');
    fx.vibrate('win');
    env.clock.advance(1000);
    assert.deepEqual(env.vibrations, [], JSON.stringify(options));
    assert.equal(env.clock.pending, 0, 'no timer is even set');
  }
});

test('hands each pattern to the host relay when there is one, on the same timers', async () => {
  const { env, fx } = await page({ vibrate: false });
  const host = relay();
  fx.useHost(host);
  fx.play([], [{ pattern: 'trickwon', at: 50 }, { pattern: 'slam', at: 90 }], 'neon');
  env.clock.advance(60);
  assert.deepEqual(host.calls, [{ method: 'Vibrate', pattern: 'trickwon' }]);
  env.clock.advance(60);
  assert.deepEqual(host.calls.map(c => c.pattern), ['trickwon', 'slam']);
  assert.deepEqual(env.vibrations, [], 'the browser is not asked as well');
});

test('goes back to the browser once the host lets go', async () => {
  const { env, fx } = await page();
  const host = relay();
  fx.useHost(host);
  fx.useHost(null);
  fx.play([], [{ pattern: 'card', at: 0 }], 'wood');
  env.clock.advance(0);
  assert.equal(host.calls.length, 0);
  assert.equal(env.vibrations.length, 1);
});

test('never throws when the host relay is gone', async () => {
  const { env, fx } = await page({ vibrate: false });
  fx.useHost({ invokeMethodAsync: () => { throw new Error('disposed'); } });
  fx.play([], [{ pattern: 'card', at: 0 }], 'wood');
  assert.doesNotThrow(() => env.clock.advance(0));
  fx.useHost({ invokeMethodAsync: () => Promise.reject(new Error('circuit gone')) });
  fx.play([], [{ pattern: 'card', at: 0 }], 'wood');
  assert.doesNotThrow(() => env.clock.advance(0));
  await env.settle();
});

test('vibrate ignores a pattern it does not know, and a refusal', async () => {
  const { env, fx } = await page();
  fx.vibrate('nope');
  assert.deepEqual(env.vibrations, []);
  globalThis.navigator.vibrate = () => { throw new Error('no user activation'); };
  assert.doesNotThrow(() => fx.vibrate('card'));
});

test('every pattern keeps its taps at least 40 ms apart (older motors merge closer ones)', async () => {
  const { fx } = await page();
  for (const [name, pattern] of Object.entries(fx.patterns)) {
    pattern.filter((_, i) => i % 2 === 1).forEach(gap => assert.ok(gap >= 40, `${name}: a ${gap} ms gap`));
  }
});

test('the idle reminder taps firmer each time your move waits longer: more time buzzing, and a longer tap', async () => {
  const { fx } = await page();
  const reminders = ['nudge', 'nudgeagain', 'nudgelast'].map(name => fx.patterns[name]);
  reminders.forEach((pattern, i) => assert.ok(pattern, `reminder ${i + 1} has a pattern`));
  const on = pattern => pattern.filter((_, i) => i % 2 === 0);
  const total = reminders.map(p => on(p).reduce((a, b) => a + b, 0));
  const longest = reminders.map(p => Math.max(...on(p)));
  assert.ok(total[0] < total[1] && total[1] < total[2], `time buzzing ${total} rises`);
  assert.ok(longest[0] < longest[1] && longest[1] < longest[2], `longest tap ${longest} rises`);
  assert.ok(total[0] > 20, 'the first reminder is firmer than the old 10 ms tick-tock');
});

test('plays no sound before the first tap, and no AudioContext is made', async () => {
  const { env, fx } = await page();
  const heard = [];
  fx.onCue(cue => heard.push(cue));
  fx.play([{ sound: 'card', at: 0 }], [], 'wood');
  assert.deepEqual(heard, []);
  assert.equal(env.audio.made.length, 0);
  assert.equal(fx.audioContext(), null);
});

test('once sound is wanted, the first tap makes the context and the next cue sounds', async () => {
  const { env, fx } = await page();
  fx.want(true);
  env.tap();
  assert.equal(env.audio.made.length, 1);
  assert.equal(env.audio.made[0].state, 'running');
  const heard = [];
  fx.onCue(cue => heard.push(cue));
  fx.play([{ sound: 'card', at: 0 }, { sound: 'success', at: 250 }], [], 'neon');
  assert.deepEqual(heard.map(c => [c.sound, c.theme, c.start, +(c.end - c.start).toFixed(3)]),
    [['card', 'neon', 0, fx.spans.neon.card], ['success', 'neon', 0.25, fx.spans.neon.success]]);
  assert.ok(env.audio.made[0].started.length > 0, 'the cues started their sources');
});

test('a tap starts no audio while sound is not wanted', async () => {
  const { env, fx } = await page();
  fx.want(false);
  env.tap();
  assert.equal(env.audio.made.length, 0);
});

test('prime wants sound and starts it from the gesture it is called in', async () => {
  const { env, fx } = await page();
  env.tap();
  assert.equal(env.audio.made.length, 0);
  fx.prime();
  assert.equal(env.audio.made.length, 1);
});

test('plays the wooden table for any theme but neon', async () => {
  const { env, fx } = await page();
  assert.equal(fx.themeOf('neon'), 'neon');
  assert.equal(fx.themeOf('chalk'), 'wood');
  assert.equal(fx.themeOf(undefined), 'wood');
  env.tap();
  const heard = [];
  fx.onCue(cue => heard.push(cue.theme));
  fx.sound('bid', 'chalk');
  fx.sound('bid', 'neon');
  fx.sound('nope', 'wood');
  assert.deepEqual(heard, ['wood', 'neon']);
});

test('stops telling a cue listener once it unsubscribes, and a failing one never stops a sound', async () => {
  const { env, fx } = await page();
  env.tap();
  const heard = [];
  fx.onCue(() => { throw new Error('broken listener'); });
  const off = fx.onCue(cue => heard.push(cue.sound));
  fx.sound('card', 'wood');
  off();
  fx.sound('card', 'wood');
  assert.deepEqual(heard, ['card']);
});

test('every cue of both sets builds and plays, and reports its span', async () => {
  const { env, fx } = await page();
  env.tap();
  fx.prime();
  const ctx = fx.audioContext();
  const sets = fx.cueSets(ctx, fx.output(ctx));
  for (const theme of ['wood', 'neon']) {
    assert.deepEqual(Object.keys(sets[theme]).sort(), Object.keys(fx.spans[theme]).sort(), theme);
    for (const [name, cue] of Object.entries(sets[theme])) {
      const before = ctx.started.length;
      assert.doesNotThrow(() => cue(1), `${theme} ${name}`);
      assert.ok(ctx.started.length > before, `${theme} ${name} starts a source`);
      ctx.started.slice(before).forEach(node => assert.ok(node.started.at >= 1, `${theme} ${name} starts on time`));
    }
  }
  assert.equal(fx.spans.wood.slam, fx.spans.neon.slam);
});

test('sets the ambient audio session before it makes the context (iOS: the silent switch mutes it)', async () => {
  const { env, fx } = await page();
  globalThis.navigator.audioSession = { type: 'auto' };
  env.tap();
  fx.prime();
  assert.equal(globalThis.navigator.audioSession.type, 'ambient');
});

test('plays on where there is no audio session, and where it refuses the type', async () => {
  const { env, fx } = await page();
  Object.defineProperty(globalThis.navigator, 'audioSession', { get() { throw new Error('refused'); }, configurable: true });
  env.tap();
  fx.prime();
  assert.equal(env.audio.made.length, 1);
});

test('stays quiet where the browser has no Web Audio', async () => {
  const env = browser();
  globalThis.AudioContext = undefined;
  const fx = await fresh('hoss-feedback.js');
  env.tap();
  fx.prime();
  assert.equal(fx.audioContext(true), null);
  assert.doesNotThrow(() => fx.play([{ sound: 'card', at: 0 }], [], 'wood'));
});

test('resumes a suspended context when it is asked for again', async () => {
  const { env, fx } = await page();
  env.tap();
  fx.prime();
  const ctx = fx.audioContext();
  ctx.state = 'suspended';
  assert.equal(fx.audioContext(), ctx);
  await env.settle();
  assert.equal(ctx.state, 'running');
});

test('back in view, a context that came back running is kept', async () => {
  const { env, fx } = await page();
  env.tap();
  fx.prime();
  const ctx = fx.audioContext();
  const renewed = [];
  fx.onRenew(() => renewed.push(1));
  env.hide();
  env.show();
  env.clock.advance(1500);
  assert.equal(fx.audioContext(), ctx);
  assert.deepEqual(renewed, []);
});

for (const [how, breakIt] of [
  ['stuck: a resume that never settles', (env, ctx) => { env.audio.stuck = true; ctx.state = 'interrupted'; }],
  ['frozen: running with its clock stopped', (_, ctx) => ctx.freeze()],
]) {
  test(`back in view, a context iOS left ${how} is replaced after 1.5 s and the listeners told`, async () => {
    const { env, fx } = await page();
    env.tap();
    fx.prime();
    const ctx = fx.audioContext();
    let renewed = 0;
    fx.onRenew(() => { throw new Error('a broken listener'); });
    const off = fx.onRenew(() => renewed++);
    env.hide();
    breakIt(env, ctx);
    env.show();
    env.clock.advance(1499);
    assert.equal(renewed, 0, 'it gets a moment to come back');
    env.clock.advance(1);
    assert.equal(renewed, 1);
    assert.equal(ctx.closed, true, 'the old context is closed');
    env.audio.stuck = false;
    const next = fx.audioContext(true);
    assert.notEqual(next, ctx);
    assert.equal(next.state, 'running');
    off();
  });
}

test('a page hidden again before the check keeps its context', async () => {
  const { env, fx } = await page();
  env.tap();
  fx.prime();
  const ctx = fx.audioContext();
  ctx.freeze();
  env.show();
  env.hide();
  env.clock.advance(2000);
  assert.equal(fx.audioContext(), ctx);
});

test('passes the table\'s mood shifts on at their times (issue 372)', async () => {
  const { env, fx } = await page();
  const heard = [];
  const stop = fx.onMood(name => heard.push([env.clock.now, name]));
  fx.play([], [], 'wood', [{ mood: 'hoss', at: 0, sound: false, vibration: false }, { mood: 'brink', at: 1500, sound: false, vibration: false }]);
  assert.deepEqual(heard, []);
  env.clock.advance(1500);
  assert.deepEqual(heard, [[0, 'hoss'], [1500, 'brink']]);
  stop();
  fx.mood('calm');
  assert.equal(heard.length, 2, 'stops telling a listener once it unsubscribes');
});

// The heartbeat that beats with a mood (issue 372): its sounds as onCue hears them, its vibrations as the page felt them.
async function beating(wants = { sound: true, vibration: true }) {
  const { env, fx } = await page();
  fx.want(true);
  env.tap();
  const sounds = [];
  fx.onCue(cue => cue.sound === 'heartbeat' && sounds.push(env.clock.now));
  const beats = () => env.vibrations.filter(v => v.pattern === fx.patterns.heartbeat).map(v => v.at);
  const shift = (mood, at = 0) => fx.play([], [], 'wood', [{ mood, at, ...wants }]);
  return { env, fx, sounds, beats, shift };
}

test('beats a few heartbeats as a Hoss is called, the sound and the buzz together (issue 372)', async () => {
  const { env, fx, sounds, beats, shift } = await beating();
  shift('hoss');
  env.clock.advance(10000);
  assert.deepEqual(sounds, [0, 1000, 2000, 3000]);
  assert.deepEqual(beats(), [0, 1000, 2000, 3000]);
  assert.equal(fx.hearts.doublehoss.beats > fx.hearts.hoss.beats, true, 'a Double Hoss beats a little longer');
});

test('beats faster and faster on the brink until the deciding card hushes it (issue 372)', async () => {
  const { env, fx, sounds, shift } = await beating();
  const heard = [];
  fx.onMood(name => heard.push(name));
  shift('brink');
  shift('hush', 3000);
  env.clock.advance(10000);
  assert.deepEqual(sounds, [0, 1000, 1920, 2766], 'a second apart at first, each beat 8% sooner, and none once hushed');
  assert.deepEqual(heard, ['brink', 'hush'], 'the hush still reaches the music');
});

test('the brink\'s beat quickens to a floor and stays there (issue 372)', async () => {
  const { env, fx, sounds, shift } = await beating();
  shift('brink');
  env.clock.advance(60000);
  const gaps = sounds.slice(1).map((at, i) => at - sounds[i]);
  gaps.slice(1).forEach((gap, i) => assert.ok(gap <= gaps[i], `beat ${i + 2} is no slower than the one before`));
  assert.equal(Math.min(...gaps), fx.hearts.brink.fastest);
  assert.equal(gaps.at(-1), fx.hearts.brink.fastest);
});

test('the brink stops beating on its own after 40 beats, if no calm ever comes (issue 372)', async () => {
  const { env, sounds, shift } = await beating();
  shift('brink');
  env.clock.advance(60000);
  assert.equal(sounds.length, 40);
});

test('the heartbeat follows the Sound and Vibration switches the shift carries (issue 372)', async () => {
  const quiet = await beating({ sound: false, vibration: true });
  quiet.shift('hoss');
  quiet.env.clock.advance(5000);
  assert.deepEqual(quiet.sounds, []);
  assert.equal(quiet.beats().length, 4);

  const still = await beating({ sound: true, vibration: false });
  still.shift('hoss');
  still.env.clock.advance(5000);
  assert.equal(still.sounds.length, 4);
  assert.deepEqual(still.beats(), []);
});

test('a hidden page neither sounds nor feels the heartbeat, and settle stops it (issue 372)', async () => {
  const { env, fx, sounds, beats, shift } = await beating();
  shift('brink');
  env.clock.advance(0);
  env.hide();
  env.clock.advance(1600);
  assert.deepEqual(sounds, [0], 'only the beat before the page was hidden');
  env.show();
  env.clock.advance(800);
  assert.equal(sounds.length, 2, 'back in view, it beats on');
  fx.settle();
  env.clock.advance(5000);
  assert.equal(sounds.length, 2);
  assert.equal(beats().length, 2);
  assert.equal(env.clock.pending, 0, 'nothing left waiting');
});

test('settle drops the shifts still on their way and calms the music now, as the table closes (issue 372)', async () => {
  const { env, fx } = await page();
  const heard = [];
  fx.onMood(name => heard.push(name));
  fx.onMood(() => {
    throw new Error('a broken listener');
  });
  fx.play([], [], 'wood', [{ mood: 'brink', at: 1000, sound: true, vibration: true }]);
  fx.settle();
  env.clock.advance(5000);
  assert.deepEqual(heard, ['calm'], 'the brink that was on its way never comes, and a failing listener stops nothing');
  assert.equal(env.clock.pending, 0);
});

test('the thrilling moments\' patterns: a lub-dub, and a hit harder than the slam (issue 372)', async () => {
  const { env, fx } = await page();
  const busy = pattern => pattern.filter((_, i) => i % 2 === 0).reduce((a, b) => a + b, 0);
  assert.equal(fx.patterns.heartbeat.filter((_, i) => i % 2 === 0).length, 2, 'lub, dub');
  assert.ok(busy(fx.patterns.decisive) > busy(fx.patterns.slam), 'the deciding card buzzes longer than the right bar');
  assert.ok(Math.max(...fx.patterns.decisive) > Math.max(...fx.patterns.slam), 'and with a longer first hit');
  fx.play([], [{ pattern: 'decisive', at: 400 }], 'wood');
  env.clock.advance(400);
  assert.deepEqual(env.vibrations, [{ at: 400, pattern: fx.patterns.decisive }]);
});

test('the result of a hand on the line: a wah-wah buzz for a loss, three for a win (issue 372)', async () => {
  const { env, fx } = await page();
  const on = pattern => pattern.filter((_, i) => i % 2 === 0);
  assert.equal(on(fx.patterns.wahwah).length, 4, 'one buzz for each of its four notes');
  assert.ok(on(fx.patterns.wahwah).at(-1) > 2 * on(fx.patterns.wahwah)[0], 'the last one long, like its last note');
  assert.equal(on(fx.patterns.triumph).length, 3, 'three buzzes');
  assert.equal(fx.patterns.flatline, undefined, 'the flatline is gone (the owner\'s choice)');
  fx.play([], [{ pattern: 'wahwah', at: 0 }, { pattern: 'triumph', at: 3000 }], 'wood');
  env.clock.advance(3000);
  assert.deepEqual(env.vibrations, [{ at: 0, pattern: fx.patterns.wahwah }, { at: 3000, pattern: fx.patterns.triumph }]);
});

test('the wah-wah is four falling notes, the same at both tables, gone before the table opens the music (issue 372)', async () => {
  const { env, fx } = await page();
  env.tap();
  fx.prime();
  const ctx = fx.audioContext();
  const sets = fx.cueSets(ctx, fx.output(ctx));
  assert.equal(fx.spans.wood.wahwah, fx.spans.neon.wahwah);
  assert.ok(fx.spans.wood.wahwah <= 2.1, 'TableCues.WahwahLength calms the music once it has died away');
  assert.equal(fx.spans.wood.flatline, undefined);
  const before = ctx.started.length;
  sets.wood.wahwah(1);
  const notes = ctx.started.slice(before).filter(n => n.type === 'sawtooth');
  assert.equal(notes.length, 4, 'four notes');
  const pitch = n => n.frequency.events.find(e => e[0] === 'set')[1];
  notes.slice(1).forEach((n, i) => assert.ok(pitch(n) < pitch(notes[i]), `note ${i + 2} is lower than the one before`));
});
