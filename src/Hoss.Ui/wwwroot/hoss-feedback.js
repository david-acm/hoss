// Hoss sound and vibration (Game.razor sends what TableCues chose; docs/sound-and-haptics.md has the table).
// Every sound is synthesized right here with the Web Audio API at runtime: no audio files, no samples, nothing
// downloaded. Each is short (under 300 ms; the game's fanfare and fall, the longest, under 750 ms), starts and ends softly, and goes through one quiet master gain and a
// low-pass, so nothing is harsh. Best effort throughout: a browser that blocks audio until the first tap, or has
// no vibration (iOS Safari), just stays quiet, and nothing here ever throws to the page. On iOS (Safari 17+ and the
// app's WKWebView) the audio session is "ambient": the ring/silent switch mutes these sounds and they mix with the
// player's music instead of stopping it. Elsewhere there is no such switch to read: they play at the media volume. A host with native haptics
// (the iOS app, whose WKWebView has no navigator.vibrate) registers a relay with useHost; play then hands it each
// pattern when it is due, on the same timers, instead of navigator.vibrate.
//
// For other audio on the page (hoss-music.js): audioContext() is the one shared AudioContext, and onCue(callback)
// reports each cue as it is scheduled, so music can duck under it.

const MASTER = 0.35;
let audio = null;
let master = null;
let noiseBuffer = null;
let wanted = false;
let host = null;
const listeners = new Set();

// The vibration patterns (ms on, off, on…): light taps for cards, distinct shapes for your move, and the feedback
// ladder (docs/sound-and-haptics.md): wins rise (short taps that get longer), losses fall (long, then shorter, or one
// dull buzz), and a bigger moment is a longer rhythm, never a louder one (the web has no amplitude). No gap is under
// 40 ms, or older motors merge the taps into one buzz.
export const patterns = {
  deal: [12],
  card: [12],
  turn: [35, 60, 35],
  nudge: [10, 120, 10],
  trickwon: [14, 55, 30],
  tricklost: [45],
  hoss: [18, 70, 18, 55, 18, 45, 18, 40, 60],
  doublehoss: [18, 70, 18, 55, 18, 45, 18, 40, 18, 40, 18, 40, 110],
  handwon: [16, 60, 22, 60, 40],
  handlost: [80, 70, 30],
  bigwon: [16, 50, 22, 50, 34, 90, 110],
  biglost: [130, 80, 60, 80, 30],
  win: [20, 50, 28, 50, 36, 50, 48, 120, 180],
  loss: [140, 110, 260],
};

// Ambient audio (the Audio Session API, Safari 17+): set before the AudioContext is made, so the silent switch mutes it.
// A browser without the API (Chromium, Firefox, older Safari) is left as it is.
function ambient() {
  try {
    const session = navigator.audioSession;
    if (session && session.type !== 'ambient') session.type = 'ambient';
  } catch {
    // The session refused the type: the sounds play as the browser decides.
  }
}

function context(create) {
  if (!audio) {
    if (!create) return null;
    const Context = window.AudioContext ?? window.webkitAudioContext;
    if (!Context) return null;
    ambient();
    audio = new Context();
    master = audio.createGain();
    master.gain.value = MASTER;
    const soften = audio.createBiquadFilter();
    soften.type = 'lowpass';
    soften.frequency.value = 5000;
    master.connect(soften).connect(audio.destination);
  }
  // Suspended (made before a tap) or, on iOS, interrupted (a call, the app in the background): resume it.
  if (audio.state !== 'running' && audio.state !== 'closed') audio.resume().catch(() => {});
  return audio;
}

/**
 * The page's one AudioContext, shared with other audio (hoss-music.js), or null while there is none. With `create`
 * it is made if the page has had a tap (call it from the tap to be sure). Made here it already has the ambient
 * session on iOS (the silent switch mutes it); connect to its `destination` at your own level.
 */
export function audioContext(create = false) {
  try {
    return context(create && (navigator.userActivation?.hasBeenActive ?? true));
  } catch {
    return null;
  }
}

/**
 * Calls back with { sound, theme, start, end } (seconds on audioContext()'s clock) for every cue as it is scheduled,
 * so music can duck under it. Returns the function that stops the calls.
 */
export function onCue(callback) {
  listeners.add(callback);
  return () => listeners.delete(callback);
}

// Browsers start audio only from a user gesture: once sound is wanted, the next tap or key creates or resumes it.
function unlock() {
  if (!wanted) return;
  try {
    context(true);
  } catch {
    // No audio here.
  }
}

/** Wants sound from now on and starts audio, if called from a user gesture (the listening sample page). */
export function prime() {
  wanted = true;
  unlock();
}

/**
 * Whether sound is wanted (the table's Sound switch, on by default): the player's next tap or key then starts the audio,
 * so the first sound after it plays rather than waiting for a tap of its own.
 */
export function want(on) {
  wanted = !!on;
}

['pointerdown', 'keydown', 'touchend'].forEach(type => addEventListener(type, unlock, { capture: true, passive: true }));

function envelope(at, peak, attack, length) {
  const level = audio.createGain();
  level.gain.setValueAtTime(0.0001, at);
  level.gain.exponentialRampToValueAtTime(peak, at + attack);
  level.gain.exponentialRampToValueAtTime(0.0001, at + length);
  level.connect(master);
  return level;
}

// A pitched note. Wood is a warm triangle; neon a soft chip-tune square, filtered and quieter.
function note(at, frequency, length, peak, timbre, glideTo) {
  const tone = audio.createOscillator();
  const chip = timbre === 'neon';
  tone.type = chip ? 'square' : 'triangle';
  tone.frequency.setValueAtTime(frequency, at);
  if (glideTo) tone.frequency.exponentialRampToValueAtTime(glideTo, at + length);
  const level = envelope(at, chip ? peak * 0.45 : peak, 0.012, length);
  if (chip) {
    const soft = audio.createBiquadFilter();
    soft.type = 'lowpass';
    soft.frequency.value = 2200;
    tone.connect(soft).connect(level);
  } else {
    tone.connect(level);
  }
  tone.start(at);
  tone.stop(at + length + 0.02);
}

// A pure sine, for thuds and chimes.
function sine(at, frequency, length, peak) {
  const tone = audio.createOscillator();
  tone.type = 'sine';
  tone.frequency.value = frequency;
  tone.connect(envelope(at, peak, 0.006, length));
  tone.start(at);
  tone.stop(at + length + 0.02);
}

// Filtered noise: the paper of a card. A band around `frequency`, optionally sweeping to `sweepTo`.
function brush(at, length, frequency, peak, sweepTo) {
  if (!noiseBuffer) {
    noiseBuffer = audio.createBuffer(1, audio.sampleRate, audio.sampleRate);
    const data = noiseBuffer.getChannelData(0);
    for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
  }
  const source = audio.createBufferSource();
  source.buffer = noiseBuffer;
  const band = audio.createBiquadFilter();
  band.type = 'bandpass';
  band.Q.value = 1.1;
  band.frequency.setValueAtTime(frequency, at);
  if (sweepTo) band.frequency.exponentialRampToValueAtTime(sweepTo, at + length);
  source.connect(band).connect(envelope(at, peak, 0.008, length));
  source.start(at, Math.random() * 0.5);
  source.stop(at + length + 0.02);
}

// The sounds. The success and fail motifs are two plain intervals of our own: a rising fifth
// (C5 → G5) and a falling major third (G4 → E♭4); neither is a tune from anywhere.
export const sounds = {
  deal: (at, timbre) => brush(at, 0.045, timbre === 'neon' ? 3000 : 2400, 0.16),
  card: (at, timbre) => {
    brush(at, 0.06, timbre === 'neon' ? 2000 : 1600, 0.22);
    sine(at, 150, 0.07, 0.16);
  },
  collect: (at, timbre) => brush(at, 0.22, 700, 0.14, timbre === 'neon' ? 2600 : 2000),
  bid: (at, timbre) => {
    note(at, 520, 0.07, 0.2, timbre);
    sine(at, 1040, 0.04, 0.04);
  },
  count: at => {
    sine(at, 1318.5, 0.26, 0.1);
    sine(at, 1975.5, 0.2, 0.04);
  },
  success: (at, timbre) => {
    note(at, 523.25, 0.11, 0.2, timbre);
    note(at + 0.09, 783.99, 0.19, 0.2, timbre);
  },
  fail: (at, timbre) => {
    note(at, 392, 0.12, 0.18, timbre);
    note(at + 0.1, 311.13, 0.19, 0.18, timbre, 300);
  },
  turn: (at, timbre) => {
    note(at, 660, 0.12, 0.12, timbre);
    note(at + 0.09, 880, 0.14, 0.12, timbre);
  },
  // The ladder's higher rungs are the same two voices, one note further, so they are learned at once: a big win is
  // the success motif and the octave (C5 → G5 → C6), a big loss the fail motif down to the root (G4 → E♭4 → C4); the
  // game is four notes up (C5 E5 G5 C6) or the fall, slower. A Hoss call is the bid tok four times, quickening.
  hoss: (at, timbre) => [0, 0.16, 0.28, 0.37].forEach((t, i) => {
    note(at + t, 520, 0.07, 0.14 + i * 0.03, timbre);
    sine(at + t, 1040, 0.04, 0.04);
  }),
  successbig: (at, timbre) => {
    note(at, 523.25, 0.11, 0.2, timbre);
    note(at + 0.09, 783.99, 0.12, 0.2, timbre);
    note(at + 0.18, 1046.5, 0.24, 0.18, timbre);
  },
  failbig: (at, timbre) => {
    note(at, 392, 0.12, 0.18, timbre);
    note(at + 0.1, 311.13, 0.13, 0.18, timbre);
    note(at + 0.2, 261.63, 0.26, 0.18, timbre, 250);
  },
  fanfare: (at, timbre) => {
    note(at, 523.25, 0.1, 0.18, timbre);
    note(at + 0.1, 659.25, 0.1, 0.18, timbre);
    note(at + 0.2, 783.99, 0.1, 0.18, timbre);
    note(at + 0.3, 1046.5, 0.34, 0.2, timbre);
    sine(at + 0.3, 2093, 0.3, 0.03);
  },
  fall: (at, timbre) => {
    note(at, 392, 0.17, 0.16, timbre);
    note(at + 0.18, 311.13, 0.17, 0.16, timbre);
    note(at + 0.36, 261.63, 0.36, 0.16, timbre, 245);
  },
};

/** Plays one sound now (the demo page and play below). */
export function sound(name, timbre, delay = 0) {
  try {
    const ctx = context(navigator.userActivation?.hasBeenActive ?? true);
    if (!ctx || ctx.state !== 'running' || !sounds[name]) return;
    const start = ctx.currentTime + delay;
    sounds[name](start, timbre);
    // Each sound has died away within 750 ms (the fanfare and the fall), the others well under it.
    const heard = { sound: name, theme: timbre, start, end: start + (name === 'fanfare' || name === 'fall' ? 0.75 : 0.4) };
    listeners.forEach(listener => {
      try {
        listener(heard);
      } catch {
        // A listener's own failure never stops a sound.
      }
    });
  } catch {
    // No audio here.
  }
}

const canVibrate = () => typeof navigator.vibrate === 'function' && window.matchMedia('(pointer: coarse)').matches;

/** The host's haptics relay (Hoss.Ui's Layout/HostHaptics, a .NET object), or null for the browser's own vibration. */
export function useHost(relay) {
  host = relay ?? null;
}

// One pattern, now: to the host when it has one, else to the browser.
function buzz(name) {
  if (!host) {
    vibrate(name);
    return;
  }
  try {
    host.invokeMethodAsync('Vibrate', name).catch(() => {});
  } catch {
    // The relay is gone (the page is closing).
  }
}

/** Runs one vibration pattern now. */
export function vibrate(name) {
  if (!canVibrate() || !patterns[name]) return;
  try {
    navigator.vibrate(patterns[name]);
  } catch {
    // Vibration refused (no user activation yet).
  }
}

/**
 * One change of the table: tones [{ sound, at }] and buzzes [{ pattern, at }], `at` in ms from now, the moment the
 * change is on screen and its animations start. With reduced motion the deal's cards only fade in, so its taps
 * become one; the sounds stay (they are not motion).
 */
export function play(tones, buzzes, timbre) {
  if (tones.length > 0) {
    wanted = true;
    tones.forEach(t => sound(t.sound, timbre, t.at / 1000));
  }

  if (buzzes.length > 0 && (host || canVibrate())) {
    let taps = buzzes;
    if (window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
      const firstDeal = buzzes.find(b => b.pattern === 'deal');
      taps = buzzes.filter(b => b.pattern !== 'deal' || b === firstDeal);
    }
    taps.forEach(b => setTimeout(() => buzz(b.pattern), b.at));
  }
}
