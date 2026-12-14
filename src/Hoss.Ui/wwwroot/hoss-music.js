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
// - One fixed level, well under the cues; ducks under every cue but the card flicks and the bid tok (onCue); fades out
//   while the page is hidden and back in, where it left off, when it is shown; a theme change cross-fades.
// Best effort throughout: no audio, a file that will not load or decode, just stays quiet; nothing here throws.

import { audioContext, onCue } from './hoss-feedback.js';

// The loop lengths the files were rendered to (tools/music/scores.py; MusicFilesShould keeps them equal).
export const tunes = {
  'brass-rail-waltz': { loop: 32.75 },
  'night-shift': { loop: 40 },
};

// Where each file's loop starts (seconds into the file; it ends one loop later): inside the half second of the loop
// that each file holds before it, at the spot both decoded formats repeat most exactly. Written by tools/music/render.py.
const seams = {
  'brass-rail-waltz': 0.435, // seam
  'night-shift': 0.495, // seam
};
const LEVEL = 0.045; // the files are at -16 LUFS: about -43 LUFS playing, 8 to 10 dB under the cues
const FADE = 1.5; // in, out and the theme cross-fade
const HIDE = 0.6; // out when the page is hidden
const DUCK = 0.45; // about -7 dB under a cue
const CALM = new Set(['deal', 'card', 'collect', 'bid']); // too small and too frequent to duck for

let wanted = null; // the tune Layout/MusicPlayer asked for, or null
let bus = null; // { ctx, duck: GainNode } -> ctx.destination
let current = null; // { name, source, gain, origin } playing (origin: context time at the loop's start)
let duckUntil = 0;
let watched = null;
const positions = new Map(); // tune -> seconds into its loop when it last stopped
const buffers = new Map(); // tune -> Promise<AudioBuffer>

/** The tune to play (a key of `tunes`), or null for none. Starts on the next tap if the page has had none yet. */
export function want(name) {
  wanted = name && tunes[name] ? name : null;
  sync();
}

/** What is playing, for the tests (MusicShould) and a curious console. */
export function state() {
  const source = current?.source;
  return {
    wanted,
    track: current?.name ?? null,
    playing: !!current && bus?.ctx.state === 'running',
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

function load(ctx, name) {
  if (!buffers.has(name)) {
    const loading = (async () => {
      for (const ext of formats()) {
        try {
          const response = await fetch(new URL(`./music/${name}.${ext}`, import.meta.url));
          if (response.ok) return await decode(ctx, await response.arrayBuffer());
        } catch {
          // Try the other format.
        }
      }
      throw new Error(`no playable file for ${name}`);
    })();
    buffers.set(name, loading);
    loading.catch(() => buffers.delete(name));
  }
  return buffers.get(name);
}

function output(ctx) {
  if (!bus || bus.ctx !== ctx) {
    const duck = ctx.createGain();
    duck.connect(ctx.destination);
    bus = { ctx, duck };
  }
  return bus;
}

function start(ctx, name, buffer) {
  const { loop } = tunes[name];
  const now = ctx.currentTime;
  const gain = ctx.createGain();
  gain.gain.setValueAtTime(0.0001, now);
  gain.gain.exponentialRampToValueAtTime(LEVEL, now + FADE);
  const source = ctx.createBufferSource();
  source.buffer = buffer;
  source.loop = true;
  source.loopStart = seams[name];
  source.loopEnd = seams[name] + loop;
  source.connect(gain).connect(output(ctx).duck);
  const at = positions.get(name) ?? 0;
  source.start(now, seams[name] + at);
  current = { name, source, gain, origin: now - at };
}

function stop(fade) {
  if (!current) return;
  const { name, source, gain, origin } = current;
  const ctx = bus.ctx;
  const now = ctx.currentTime;
  positions.set(name, (now - origin) % tunes[name].loop);
  current = null;
  try {
    gain.gain.cancelScheduledValues(now);
    gain.gain.setValueAtTime(Math.max(gain.gain.value, 0.0001), now);
    gain.gain.exponentialRampToValueAtTime(0.0001, now + fade);
    source.stop(now + fade + 0.05);
    source.onended = () => {
      gain.disconnect();
      // Keep only the decoded tunes that may play again soon (a decoded loop is several MB).
      if (name !== wanted && name !== current?.name) buffers.delete(name);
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

// Brings what plays in line with what is wanted; one step at a time, as loading a tune takes a moment.
async function sync() {
  if (busy) {
    again = true;
    return;
  }
  busy = true;
  try {
    do {
      again = false;
      await step();
    } while (again);
  } catch {
    // No music here.
  } finally {
    busy = false;
  }
}

async function step() {
  const target = wanted && !document.hidden ? wanted : null;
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
  if (target !== (wanted && !document.hidden ? wanted : null)) {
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

['pointerdown', 'keydown', 'touchend'].forEach(type => addEventListener(type, unlock, { capture: true, passive: true }));
document.addEventListener('visibilitychange', sync);
onCue(duck);
