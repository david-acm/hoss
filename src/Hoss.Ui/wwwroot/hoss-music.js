// Hoss background music (Layout/MusicPlayer tells it which tune is wanted; docs/sound-and-haptics.md#music).
// One quiet tune per theme, pre-rendered by tools/music (our own melodies and synthesis, no samples) into wwwroot/music
// as Opus (.ogg) and AAC (.m4a). Fetched only once Music is on, decoded once, and played through Web Audio:
// - Seamless: each file holds the loop plus half a second of the same music either side, and an AudioBufferSourceNode
//   loops over one loop's length inside it (from `seams`), so codec edges and encoder priming never reach the loop
//   point, which sits where the decoded music repeats most exactly.
// - The page's one AudioContext (hoss-feedback.js audioContext()), so on iOS (Safari 17+ and the app's WKWebView) the
//   audio session is ambient: the ring/silent switch mutes the music like the cues, and it mixes with the player's
//   own audio instead of stopping it.
// - Starts only after a tap or key (browsers require it); a page that already had one starts at once.
// - One quiet level, well under the cues, with a gain per tune so the themes are heard at the same level (gains);
//   ducks under every cue but the card flicks and the bid tok (onCue); fades out while the page is hidden and back in,
//   where it left off, when it is shown; a theme change cross-fades, the new tune carrying on from the same position.
// - When iOS left the AudioContext stuck after the app was in the background, hoss-feedback.js replaces it (onRenew)
//   and the music starts over on the new one: from the next tap, or at once where the page may start audio itself.
// - In the Christmas season the page asks for a playlist instead (`playlists`): the theme's three carols, each played
//   through and then another, cross-fading as one ends; shuffled each round, never the same carol twice in a row. The
//   two seasonal playlists share the round, so a theme change keeps the same carol, in the other theme's style, and the
//   carols still to come in the round (#351).
// - The table's thrilling moments (issue 372, Table/Thrill.cs) shift the tune that plays, never the file (`moods`): a
//   lone hand lifts it a few dB with a quiet drone on the tune's own key note under it (a Double Hoss lifts it more and
//   the drone pulses); the hand's last trick on the line muffles it through a low-pass while the drone pulses quickly;
//   back to calm the tune opens up at once and the drone dies away. hoss-feedback.js passes the moods on (onMood), so
//   they follow the Music switch, not the Sound one.
// Best effort throughout: no audio, a file that will not load or decode, just stays quiet; nothing here throws.

import { audioContext, onCue, onMood, onRenew } from './hoss-feedback.js';

// The loop lengths the files were rendered to (tools/music/scores.py; MusicFilesShould keeps them equal); a carol
// (tools/music/carols.py) is played through once instead.
export const tunes = {
  'brass-rail-waltz': { loop: 32.75 },
  'night-shift': { loop: 40 },
  'silent-night-folk': { carol: true },
  'deck-the-halls-folk': { carol: true },
  'jingle-bells-folk': { carol: true },
  'silent-night-arcade': { carol: true },
  'deck-the-halls-arcade': { carol: true },
  'jingle-bells-arcade': { carol: true },
};

// The season's carols per style (ThemeMusic.Carols; MusicFilesShould keeps them equal), played in a shuffled order.
export const playlists = {
  'christmas-folk': ['silent-night-folk', 'deck-the-halls-folk', 'jingle-bells-folk'],
  'christmas-arcade': ['silent-night-arcade', 'deck-the-halls-arcade', 'jingle-bells-arcade'],
};

// Where each file's loop starts (seconds into the file; it ends one loop later): inside the half second of the loop
// that each file holds before it, at the spot both decoded formats repeat most exactly. Written by tools/music/render.py.
const seams = {
  'brass-rail-waltz': 0.41, // seam
  'night-shift': 0.495, // seam
};
const LEVEL = 0.045; // the files are at -16 LUFS: about -43 LUFS playing, 8 to 10 dB under the cues
// Each tune's gain over LEVEL (#335): the files match at -16 LUFS, but the neon tunes (night-shift, the arcade carols)
// put most of their energy in the bass, which a phone's or laptop's small speaker hardly plays, so they were heard
// well under the wooden ones. These match what a small speaker plays of each tune (a 4th-order high-pass at 500 Hz)
// to the wooden waltz; the wooden tunes stay within half a dB of LEVEL.
const gains = {
  'brass-rail-waltz': 1,
  'night-shift': 1.79,
  'silent-night-folk': 1.06,
  'deck-the-halls-folk': 0.99,
  'jingle-bells-folk': 1.05,
  'silent-night-arcade': 2.4,
  'deck-the-halls-arcade': 2.37,
  'jingle-bells-arcade': 1.96,
};
// The moods (issue 372): `lift` the music's gain over its level, `cutoff` the low-pass (Hz; OPEN lets everything
// through), `drone` the drone's level (in the file's own scale, so a tune's gain applies to it too), `pulse` how fast the
// drone throbs (Hz, 0 for a steady drone); `level` and `filter` are the time constants (s) the shift moves with.
const OPEN = 20000;
export const moods = {
  calm: { lift: 1, cutoff: OPEN, drone: 0, pulse: 0, level: 0.4, filter: 0.08 },
  hoss: { lift: 1.35, cutoff: OPEN, drone: 0.035, pulse: 0, level: 0.5, filter: 0.3 },
  doublehoss: { lift: 1.5, cutoff: OPEN, drone: 0.05, pulse: 1.5, level: 0.4, filter: 0.3 },
  brink: { lift: 1.25, cutoff: 800, drone: 0.065, pulse: 3, level: 0.25, filter: 0.25 },
};
// Each tune's key note (Hz), which the drone holds with its fifth and octave: D, A, D, D and G.
export const keys = {
  'brass-rail-waltz': 146.83,
  'night-shift': 110,
  'silent-night-folk': 146.83,
  'deck-the-halls-folk': 146.83,
  'jingle-bells-folk': 98,
  'silent-night-arcade': 146.83,
  'deck-the-halls-arcade': 146.83,
  'jingle-bells-arcade': 98,
};
const THROB = 0.4; // how deep the drone's pulse goes (its gain swings between 1 - 2 * THROB and 1)
const FADE = 1.5; // out, and the outgoing half of the theme cross-fade
const START = 0.05; // in: just enough to avoid a click, so the music comes in cleanly (#335)
const HIDE = 0.6; // out when the page is hidden
const DUCK = 0.45; // about -7 dB under a cue
const CALM = new Set(['deal', 'card', 'collect', 'bid']); // too small and too frequent to duck for
const NEXT = 2.5; // a carol hands over to the next this long before its file ends (the files fade out over 2.5 s)
const LOADING = 20000; // ms a tune may take to fetch and decode before it is given up (a stuck context can hang decoding)

let wanted = null; // the tune or playlist Layout/MusicPlayer asked for, or null
let bus = null; // { ctx, duck: GainNode -> lift: GainNode -> tone: low-pass } -> ctx.destination
let current = null; // { name, source, gain, origin, drone } playing (origin: context time at the tune's start)
let feeling = 'calm'; // the table's mood (mood()), kept for the next tune when none plays
let stopped = null; // { name, at } the tune that last stopped and where it was (seconds into it)
let duckUntil = 0;
let watched = null;
const positions = new Map(); // tune -> seconds into its loop when it last stopped
const buffers = new Map(); // tune -> Promise<AudioBuffer>
// The season's round, shared by both playlists (#351): carols by name without the style (`jingle-bells`), each played
// in the wanted playlist's style.
const carols = [...new Set(Object.values(playlists).flat().map(carol))];
let round = null; // { playing, left: the rest of this round, in order }, or null before the first carol

// A carol's name without its style: `jingle-bells-folk` -> `jingle-bells`.
function carol(name) {
  return name.replace(/-(folk|arcade)$/, '');
}
let random = Math.random; // seed() replaces it, for the tests

/** The tune or playlist to play (a key of `tunes` or `playlists`), or null for none. Starts on the next tap if the page has had none yet. */
export function want(name) {
  wanted = name && (tunes[name] || playlists[name]) ? name : null;
  sync();
}

/** Moves the playlist on to its next carol now, as the end of a carol does (the tests, MusicShould, and a curious console). */
export function next() {
  if (!round || !playlists[wanted]) return;
  round.playing = draw(round, carols);
  sync();
}

/** Shuffles with a seeded generator from now on, and deals every playlist again (the tests: no Math.random there). */
export function seed(value) {
  let a = value >>> 0;
  random = () => {
    // mulberry32
    a = (a + 0x6d2b79f5) >>> 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
  round = null;
  sync();
}

// The next carol of a playlist: the rest of this round, or a new shuffled round that never starts with the one just
// played.
function draw(round, list) {
  if (!round.left.length) {
    const deck = [...list];
    for (let i = deck.length - 1; i > 0; i--) {
      const j = Math.floor(random() * (i + 1));
      [deck[i], deck[j]] = [deck[j], deck[i]];
    }
    if (deck.length > 1 && deck[0] === round.playing) [deck[0], deck[deck.length - 1]] = [deck[deck.length - 1], deck[0]];
    round.left = deck;
  }
  return round.left.shift();
}

// The tune `want`ed names now: itself, or its playlist's carol of the season's round (dealing the first round when
// there is none), in the playlist's style.
function track(name) {
  if (!name || tunes[name]) return name;
  if (!round) {
    round = { playing: null, left: [] };
    round.playing = draw(round, carols);
  }
  const playing = `${round.playing}-`;
  return playlists[name].find(tune => tune.startsWith(playing));
}

/**
 * The table's mood (a key of `moods`; hoss-feedback.js passes Game.razor's shifts on): the tune playing shifts to it,
 * and a tune that starts later starts in it. An unknown name changes nothing.
 */
export function mood(name) {
  if (!moods[name]) return;
  feeling = name;
  shape();
}

/** What is playing, for the tests (MusicShould) and a curious console. */
export function state() {
  const source = current?.source;
  return {
    wanted,
    mood: feeling,
    playlist: playlists[wanted] ? wanted : null,
    track: current?.name ?? null,
    playing: !!current && bus?.ctx.state === 'running',
    loop: source?.loop ?? null,
    duck: bus ? bus.duck.gain.value : 1,
    loopStart: source?.loopStart ?? null,
    loopEnd: source?.loopEnd ?? null,
    duration: source?.buffer?.duration ?? null,
  };
}

// Opus where the browser says it can play it (Chromium, Firefox, newer Safari), else AAC; the other if that fails.
function formats() {
  try {
    return document.createElement('audio').canPlayType('audio/ogg; codecs="opus"') ? ['ogg', 'm4a'] : ['m4a', 'ogg'];
  } catch {
    return ['m4a', 'ogg'];
  }
}

// Older Safari has only the callback form of decodeAudioData.
function decode(ctx, data) {
  return new Promise((resolve, reject) => {
    const decoding = ctx.decodeAudioData(data, resolve, reject);
    if (decoding?.then) decoding.then(resolve, reject);
  });
}

// The promise, or a rejection once `ms` have passed without it settling.
function within(ms, promise) {
  return new Promise((resolve, reject) => {
    const timer = setTimeout(() => reject(new Error('timed out')), ms);
    promise.then(
      value => (clearTimeout(timer), resolve(value)),
      error => (clearTimeout(timer), reject(error)),
    );
  });
}

function load(ctx, name) {
  if (!buffers.has(name)) {
    const loading = within(LOADING, (async () => {
      for (const ext of formats()) {
        try {
          const response = await fetch(new URL(`./music/${name}.${ext}`, import.meta.url));
          if (response.ok) return await decode(ctx, await response.arrayBuffer());
        } catch {
          // Try the other format.
        }
      }
      throw new Error(`no playable file for ${name}`);
    })());
    buffers.set(name, loading);
    loading.catch(() => buffers.delete(name));
  }
  return buffers.get(name);
}

function output(ctx) {
  if (!bus || bus.ctx !== ctx) {
    const duck = ctx.createGain();
    const lift = ctx.createGain();
    const tone = ctx.createBiquadFilter();
    tone.type = 'lowpass';
    tone.frequency.value = Math.min(OPEN, ctx.sampleRate / 2);
    tone.Q.value = 0.7;
    duck.connect(lift).connect(tone).connect(ctx.destination);
    bus = { ctx, duck, lift, tone };
  }
  return bus;
}

// A param moving to `value` from now, the way the moods do (setTargetAtTime from where it is). Where there is no
// cancelAndHoldAtTime, cancelling a shift still under way would drop the param back to where that shift began (a jump,
// heard as a click), so it is held at the value it has reached first.
function toward(param, value, constant, now) {
  if (param.cancelAndHoldAtTime) param.cancelAndHoldAtTime(now);
  else {
    const reached = param.value;
    param.cancelScheduledValues(now);
    param.setValueAtTime(reached, now);
  }
  param.setTargetAtTime(value, now, constant);
}

// The tune's drone, made the first time a mood wants it: the key note (triangle), its fifth and octave (sines), through
// a level and a throb (an LFO on its gain) into the tune's own gain, so it fades, hides and cross-fades with the tune.
function droneOf(playing) {
  if (playing.drone) return playing.drone;
  const ctx = bus.ctx;
  const now = ctx.currentTime;
  const level = ctx.createGain();
  level.gain.setValueAtTime(0, now);
  const throb = ctx.createGain();
  throb.gain.setValueAtTime(1, now);
  const depth = ctx.createGain();
  depth.gain.setValueAtTime(0, now);
  const lfo = ctx.createOscillator();
  lfo.frequency.setValueAtTime(0.1, now);
  lfo.connect(depth).connect(throb.gain);
  const root = keys[playing.name] ?? 146.83;
  const voices = [['triangle', 1, 1], ['sine', 1.5, 0.5], ['sine', 2, 0.3]].map(([type, ratio, loud]) => {
    const osc = ctx.createOscillator();
    osc.type = type;
    osc.frequency.setValueAtTime(root * ratio, now);
    const amount = ctx.createGain();
    amount.gain.setValueAtTime(loud, now);
    osc.connect(amount).connect(level);
    osc.start(now);
    return osc;
  });
  level.connect(throb).connect(playing.gain);
  lfo.start(now);
  playing.drone = { level, throb, depth, lfo, oscillators: [...voices, lfo] };
  return playing.drone;
}

// Shapes the tune playing to the table's mood: its lift, the low-pass and its drone.
function shape() {
  if (!bus || !current) return;
  try {
    const m = moods[feeling];
    const now = bus.ctx.currentTime;
    toward(bus.lift.gain, m.lift, m.level, now);
    toward(bus.tone.frequency, Math.min(m.cutoff, bus.ctx.sampleRate / 2), m.filter, now);
    if (m.drone === 0 && !current.drone) return;
    const drone = droneOf(current);
    toward(drone.level.gain, m.drone, m.level, now);
    toward(drone.lfo.frequency, Math.max(m.pulse, 0.1), m.level, now);
    toward(drone.depth.gain, m.pulse > 0 ? THROB : 0, m.level, now);
    toward(drone.throb.gain, m.pulse > 0 ? 1 - THROB : 1, m.level, now);
  } catch {
    // The tune plays on as it is.
  }
}

// Whether two carols belong to the same playlist (the next carol of a round starts from its own beginning).
function samePlaylist(a, b) {
  return Object.values(playlists).some(list => list.includes(a) && list.includes(b));
}

function start(ctx, name, buffer) {
  const { loop } = tunes[name];
  const now = ctx.currentTime;
  const gain = ctx.createGain();
  gain.gain.setValueAtTime(0.0001, now);
  const level = LEVEL * (gains[name] ?? 1);
  gain.gain.exponentialRampToValueAtTime(level, now + START);
  const source = ctx.createBufferSource();
  source.buffer = buffer;
  source.connect(gain).connect(output(ctx).duck);
  // Where it left off; another tune (a theme change) carries on from where the last one stopped (#335), and the other
  // theme's arrangement of the same carol from the same spot, or as near its end as it reaches (#351).
  let at = positions.get(name) ?? 0;
  if (stopped && stopped.name !== name) {
    if (carol(stopped.name) === carol(name) && tunes[name].carol) {
      const last = Math.max(buffer.duration - NEXT - 0.5, 0); // still before the hand-over to the next carol
      at = Math.min(Math.max(stopped.at, 0), last);
    } else if (!samePlaylist(stopped.name, name) && !(tunes[name].carol && tunes[stopped.name].carol)) {
      // Another carol of the round (the next one) starts from its beginning.
      const span = loop ?? Math.max(buffer.duration - NEXT, 1);
      at = stopped.at % span;
    }
  }
  if (loop) {
    source.loop = true;
    source.loopStart = seams[name];
    source.loopEnd = seams[name] + loop;
    source.start(now, seams[name] + at);
  } else {
    source.start(now, at);
  }
  current = { name, source, gain, origin: now - at, drone: null };
  if (!loop) handOver(current, buffer.duration);
  shape();
}

// A carol, played through: as it fades out the playlist moves on, so the next one cross-fades in. Timers run on the
// page's clock and the music on the AudioContext's (which stops while it is suspended), so the timer checks the music's
// own time and waits again when it is early; the source's end is the fallback.
function handOver(playing, duration) {
  const ctx = bus.ctx;
  const due = () => playing.origin + duration - NEXT;
  const done = () => {
    if (current !== playing || playing.handed || !playlists[wanted]) return;
    playing.handed = true; // once: the next carol may take a moment to load while this one rings out
    next();
  };
  const check = () => {
    if (current !== playing) return;
    const left = due() - ctx.currentTime;
    if (left > 0.05) playing.timer = setTimeout(check, left * 1000);
    else done();
  };
  playing.source.onended = done;
  check();
}

function stop(fade) {
  if (!current) return;
  const { name, source, gain, origin, timer, drone } = current;
  const ctx = bus.ctx;
  const now = ctx.currentTime;
  clearTimeout(timer);
  const at = now - origin;
  if (tunes[name].loop) positions.set(name, at % tunes[name].loop);
  else if (at < source.buffer.duration - NEXT && round?.playing === carol(name)) positions.set(name, at);
  else positions.delete(name); // a carol cut short (hidden, a theme change) resumes where it was; one moved past starts over
  // Where the music was, for the other theme's tune to carry on from (a carol in its last seconds included).
  stopped = { name, at: tunes[name].loop ? at % tunes[name].loop : Math.max(at, 0) };
  current = null;
  try {
    gain.gain.cancelScheduledValues(now);
    gain.gain.setValueAtTime(Math.max(gain.gain.value, 0.0001), now);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + fade);
    source.stop(now + fade + 0.05);
    drone?.oscillators.forEach(osc => osc.stop(now + fade + 0.05));
    source.onended = () => {
      gain.disconnect();
      // Keep only the decoded tunes that may play again soon (a decoded loop is several MB, a carol more).
      if (name !== wantedTrack() && name !== current?.name) buffers.delete(name);
    };
  } catch {
    // Already stopped.
  }
}

function duck({ sound, start: from, end }) {
  if (!bus || !current || CALM.has(sound)) return;
  try {
    const gain = bus.duck.gain;
    const at = Math.max(from, bus.ctx.currentTime);
    duckUntil = Math.max(duckUntil, end);
    gain.cancelScheduledValues(at);
    gain.setTargetAtTime(DUCK, at, 0.03);
    gain.setTargetAtTime(1, duckUntil, 0.15);
  } catch {
    // No ducking here.
  }
}

let busy = false;
let again = false;
let epoch = 0; // moves on when the context is replaced: a step still waiting on the old one then changes nothing

// Brings what plays in line with what is wanted; one step at a time, as loading a tune takes a moment.
async function sync() {
  if (busy) {
    again = true;
    return;
  }
  busy = true;
  const mine = epoch;
  try {
    do {
      again = false;
      await step(mine);
    } while (again && mine === epoch);
  } catch {
    // No music here.
  } finally {
    if (mine === epoch) busy = false;
  }
}

// The tune that should play now: the wanted one (or its playlist's carol), none while the page is hidden.
function wantedTrack() {
  return wanted && !document.hidden ? track(wanted) : null;
}

async function step(mine) {
  const target = wantedTrack();
  if ((current?.name ?? null) === target) return;
  if (!target) {
    stop(document.hidden ? HIDE : FADE);
    return;
  }
  const ctx = audioContext(navigator.userActivation?.hasBeenActive ?? false);
  if (!ctx) return; // waits for the first tap
  if (ctx !== watched) {
    ctx.addEventListener('statechange', sync);
    watched = ctx;
  }
  if (ctx.state !== 'running') return; // resuming: statechange brings it back here
  const buffer = await load(ctx, target);
  if (mine !== epoch) return; // the context was replaced meanwhile: the new one's sync carries on
  if (target !== wantedTrack()) {
    again = true; // the wish changed while it loaded
    return;
  }
  stop(FADE);
  start(ctx, target, buffer);
}

// The first tap or key (from a gesture, so the AudioContext may start) and the page coming back into view.
function unlock() {
  if (!wanted) return;
  audioContext(true);
  sync();
}

// The context was replaced (hoss-feedback.js revive): what played on the old one is gone; start over on a new one.
function renewed() {
  if (current) clearTimeout(current.timer);
  current = null;
  bus = null;
  watched = null;
  buffers.clear(); // decoded on the old context
  duckUntil = 0;
  epoch++;
  busy = false;
  again = false;
  sync();
}

['pointerdown', 'keydown', 'touchend'].forEach(type => addEventListener(type, unlock, { capture: true, passive: true }));
document.addEventListener('visibilitychange', sync);
onCue(duck);
onMood(mood);
onRenew(renewed);
