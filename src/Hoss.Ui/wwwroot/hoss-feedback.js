// Hoss sound and vibration (Game.razor sends what TableCues chose; docs/sound-and-haptics.md has the table).
// Every sound is synthesized right here with the Web Audio API at runtime: no audio files, no samples, nothing
// downloaded. Each theme has its own set of the same sixteen cues (cueSets; the heartbeat and the wah-wah are one sound for both): the wooden table plays paper, wood, brass
// and plucked strings, neon plays chiptune. A cue keeps its moment, timing and loudness in both; only the instrument
// changes. Notes start within 300 ms (the game's fanfare and fall within 750 ms), start and end softly, and go through
// one quiet master gain and a low-pass, so nothing is harsh; plucked strings and the bell ring out a little longer.
// Best effort throughout: a browser that blocks audio until the first tap, or has no vibration (iOS Safari), just stays
// quiet, and nothing here ever throws to the page. On iOS (Safari 17+ and the app's WKWebView) the audio session is
// "ambient": the ring/silent switch mutes these sounds and they mix with the player's music instead of stopping it.
// Elsewhere there is no such switch to read: they play at the media volume. A host with native haptics (the iOS app,
// whose WKWebView has no navigator.vibrate) registers a relay with useHost; play then hands it each pattern when it is
// due, on the same timers, instead of navigator.vibrate.
//
// For other audio on the page (hoss-music.js): audioContext() is the one shared AudioContext, and onCue(callback)
// reports each cue as it is scheduled, so music can duck under it; onRenew(callback) says when the context was replaced
// (iOS can leave it stuck after the app was in the background: revive); onMood(callback) hears the table's thrilling
// moments (issue 372) as they come, whatever the Sound switch says: the music follows its own switch.

const MASTER = 0.35;
let audio = null;
let master = null;
let live = null;
let wanted = false;
let host = null;
const listeners = new Set();
const renewals = new Set();
const moods = new Set(); // hoss-music.js: the table's thrilling moments (onMood)
let moodTimers = [];
let heart = null; // the next heartbeat's timer (hearts)
const REVIVE = 1500; // ms back in view for the context to be running again before it is replaced

// The vibration patterns (ms on, off, on…): light taps for cards, distinct shapes for your move, and the feedback
// ladder (docs/sound-and-haptics.md): wins rise (short taps that get longer), losses fall (long, then shorter, or one
// dull buzz), and a bigger moment is a longer rhythm, never a louder one (the web has no amplitude). No gap is under
// 40 ms, or older motors merge the taps into one buzz.
export const patterns = {
  deal: [12],
  card: [12],
  turn: [35, 60, 35],
  // The idle reminder (15, 30, 60 s into your move's wait): each firmer than the last, as a longer rhythm with longer
  // taps: a tick-tock, three knocks, then two thuds and a long buzz.
  nudge: [20, 100, 20],
  nudgeagain: [40, 80, 40, 80, 40],
  nudgelast: [80, 60, 80, 60, 200],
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
  // The right bar slammed on the felt: a heavy thud and a small aftershock, far more than a card's tap.
  slam: [60, 45, 25],
  // The thrilling moments (issue 372): the heartbeat (lub-dub, with its sound: hearts) while the music is muffled, and a
  // heavy hit with two aftershocks as the card that decided the hand lands (in place of its tap).
  heartbeat: [30, 110, 55],
  decisive: [90, 45, 45, 45, 25],
  // The result of a hand on the line: a buzz with each note of the wah-wah for a loss (the last one long), three firm
  // buzzes with the celebration for a win.
  wahwah: [150, 230, 150, 230, 150, 230, 650],
  triumph: [70, 90, 70, 90, 70],
};

/** The cue set a theme plays: neon's chiptune for "neon", the wooden table's for every other name (the default). */
export function themeOf(theme) {
  return theme === 'neon' ? 'neon' : 'wood';
}

// How long each cue sounds, in seconds from its start until it has died away (what onCue reports as its end).
export const spans = {
  wood: {
    deal: 0.07, card: 0.1, collect: 0.24, bid: 0.09, count: 0.6, turn: 0.26, success: 0.9, fail: 0.45, hoss: 0.47,
    successbig: 1.1, failbig: 0.75, fanfare: 1.5, fall: 1.1, slam: 0.3, heartbeat: 0.35, wahwah: 2,
  },
  neon: {
    deal: 0.07, card: 0.1, collect: 0.24, bid: 0.09, count: 0.3, turn: 0.25, success: 0.3, fail: 0.31, hoss: 0.46,
    successbig: 0.45, failbig: 0.48, fanfare: 0.72, fall: 0.75, slam: 0.3, heartbeat: 0.35, wahwah: 2,
  },
};

// A small seeded generator, so the noise and the plucked strings sound the same every time.
function seeded(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** The cues' output on a context: one quiet master gain and a soft low-pass into its destination. Returns the gain. */
export function output(ctx) {
  const gain = ctx.createGain();
  gain.gain.value = MASTER;
  const soften = ctx.createBiquadFilter();
  soften.type = 'lowpass';
  soften.frequency.value = 5000;
  gain.connect(soften).connect(ctx.destination);
  return gain;
}

/**
 * Both themes' cues, built on a context (the page's own, or an OfflineAudioContext to render them) and played into
 * `out`: { wood: { deal: at => …, … }, neon: { … } }, `at` in the context's seconds.
 */
export function cueSets(ctx, out) {
  // ---------- the shared voices ----------
  const random = seeded(7);
  let noiseBuffer = null;
  const noise = () => {
    if (!noiseBuffer) {
      noiseBuffer = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate);
      const data = noiseBuffer.getChannelData(0);
      const r = seeded(99);
      for (let i = 0; i < data.length; i++) data[i] = r() * 2 - 1;
    }
    return noiseBuffer;
  };

  function envelope(at, peak, attack, length) {
    const level = ctx.createGain();
    level.gain.setValueAtTime(0.0001, at);
    level.gain.exponentialRampToValueAtTime(Math.max(peak, 0.0002), at + attack);
    level.gain.exponentialRampToValueAtTime(0.0001, at + length);
    level.connect(out);
    return level;
  }

  // A pure sine, for thuds and chimes.
  function sine(at, frequency, length, peak, glideTo) {
    const tone = ctx.createOscillator();
    tone.type = 'sine';
    tone.frequency.setValueAtTime(frequency, at);
    if (glideTo) tone.frequency.exponentialRampToValueAtTime(glideTo, at + length);
    tone.connect(envelope(at, peak, 0.006, length));
    tone.start(at);
    tone.stop(at + length + 0.02);
  }

  // Filtered noise: the paper of a card. A band around `frequency`, optionally sweeping to `sweepTo`.
  function brush(at, length, frequency, peak, sweepTo, q = 1.1) {
    const source = ctx.createBufferSource();
    source.buffer = noise();
    const band = ctx.createBiquadFilter();
    band.type = 'bandpass';
    band.Q.value = q;
    band.frequency.setValueAtTime(frequency, at);
    if (sweepTo) band.frequency.exponentialRampToValueAtTime(sweepTo, at + length);
    source.connect(band).connect(envelope(at, peak, 0.008, length));
    source.start(at, random() * 0.5);
    source.stop(at + length + 0.02);
  }

  // ---------- wood: blocks, a knuckle, a brass bell, plucked strings ----------

  // Modal synthesis: a few decaying sine partials (wood blocks, bells).
  function modal(at, f0, ratios, amps, decays, peak) {
    ratios.forEach((ratio, i) => {
      const tone = ctx.createOscillator();
      tone.type = 'sine';
      tone.frequency.value = f0 * ratio;
      const level = ctx.createGain();
      level.gain.setValueAtTime(0.0001, at);
      level.gain.exponentialRampToValueAtTime(peak * amps[i], at + 0.002);
      level.gain.setTargetAtTime(0.0001, at + 0.002, decays[i] / 6.9);
      tone.connect(level).connect(out);
      tone.start(at);
      tone.stop(at + decays[i] + 0.05);
    });
  }

  // A plucked string (Karplus-Strong), computed once per pitch and colour into a buffer and kept: then a pluck costs
  // what a card flick does.
  const strings = new Map();
  function string(frequency, t60, bright, pos) {
    const rate = ctx.sampleRate;
    const period = Math.max(4, Math.floor(rate / frequency - 0.5));
    const key = `${period}|${t60}|${bright}|${pos}`;
    let made = strings.get(key);
    if (made) return made;
    const length = Math.ceil(rate * Math.min(t60 * 1.05, 4));
    const wave = new Float32Array(length);
    const r = seeded(period * 7919 + Math.round(t60 * 100));
    const excite = new Float32Array(period);
    let s = 0;
    const smooth = 1 - Math.min(0.95, bright);
    for (let i = 0; i < period; i++) {
      s = smooth * s + (1 - smooth) * (r() * 2 - 1);
      excite[i] = s;
    }
    const pick = Math.max(1, Math.round(pos * period));
    let peak = 0;
    for (let i = 0; i < period; i++) {
      wave[i] = excite[i] - (i >= pick ? excite[i - pick] * 0.9 : 0);
      peak = Math.max(peak, Math.abs(wave[i]));
    }
    for (let i = 0; i < period; i++) wave[i] /= peak || 1;
    const loss = Math.pow(0.001, 1 / (frequency * t60));
    for (let i = period; i < length; i++) wave[i] = loss * 0.5 * (wave[i - period] + (i - period - 1 >= 0 ? wave[i - period - 1] : 0));
    const fade = Math.floor(rate * 0.01);
    for (let i = 0; i < fade; i++) wave[length - 1 - i] *= i / fade;
    const buffer = ctx.createBuffer(1, length, rate);
    buffer.getChannelData(0).set(wave);
    made = { buffer, tune: frequency / (rate / (period + 0.5)) };
    strings.set(key, made);
    return made;
  }

  function pluck(at, frequency, { peak = 0.25, t60 = 1.2, bright = 0.5, pos = 0.2 } = {}) {
    const { buffer, tune } = string(frequency, t60, bright, pos);
    const source = ctx.createBufferSource();
    source.buffer = buffer;
    source.playbackRate.value = tune;
    const level = ctx.createGain();
    level.gain.value = peak;
    source.connect(level).connect(out);
    source.start(at);
  }

  // A small wooden block tapped on the table.
  const tok = (at, peak = 0.2, pitch = 1) => {
    modal(at, 640 * pitch, [1, 2.47, 4.1], [1, 0.45, 0.2], [0.07, 0.035, 0.02], peak);
    brush(at, 0.012, 2500, peak * 0.5, null, 0.8);
    sine(at, 190, 0.05, peak * 0.4);
  };
  // A knuckle on the tabletop: a low body thump, a short wooden ring and the knock's noise.
  const knock = (at, peak = 0.22) => {
    sine(at, 150, 0.09, peak, 95);
    modal(at, 410, [1, 2.3, 3.9], [1, 0.4, 0.2], [0.06, 0.03, 0.02], peak * 0.45);
    brush(at, 0.02, 1100, peak * 0.45, null, 1.2);
  };
  // A small brass counter bell: inharmonic partials, a quick soft tail.
  const bell = (at, f0, peak = 0.08, length = 0.9) =>
    modal(at, f0, [1, 2.32, 4.25, 5.43, 6.8], [1, 0.55, 0.3, 0.2, 0.1], [1, 0.6, 0.38, 0.28, 0.2].map(d => d * length), peak);
  // A mountain dulcimer's bright pluck, and a palm-muted one.
  const dulcimer = (at, f, peak = 0.28, t60 = 1.1) => pluck(at, f, { peak: peak * 0.6, t60, bright: 0.6, pos: 0.16 });
  const muted = (at, f, peak = 0.3, t60 = 0.35) => pluck(at, f, { peak: peak * 0.6, t60, bright: 0.3, pos: 0.3 });
  // A low, dull wooden thunk under a loss.
  const thunk = (at, peak = 0.12) => {
    sine(at, 110, 0.14, peak, 80);
    brush(at, 0.03, 500, peak * 0.4, null, 1);
  };

  // ---------- neon: chiptune ----------

  // Pulse waves (the old consoles' 12.5 %, 25 % and 50 % duty), made once.
  const pulses = new Map();
  function pulse(duty) {
    let wave = pulses.get(duty);
    if (!wave) {
      const n = 32;
      const real = new Float32Array(n);
      const imag = new Float32Array(n);
      for (let k = 1; k < n; k++) real[k] = (2 * Math.sin(k * Math.PI * duty)) / (k * Math.PI);
      wave = ctx.createPeriodicWave(real, imag);
      pulses.set(duty, wave);
    }
    return wave;
  }

  // One chip note: a pulse (or the triangle bass) with a square-ish envelope, an optional slide into the note, a glide
  // away from it and a vibrato, through a low-pass so it buzzes rather than hisses.
  function chip(at, frequency, length, peak, { duty = 0.25, wave, from, glideTo, vibrato = 0 } = {}) {
    const tone = ctx.createOscillator();
    if (wave) tone.type = wave;
    else tone.setPeriodicWave(pulse(duty));
    if (from) {
      tone.frequency.setValueAtTime(from, at);
      tone.frequency.exponentialRampToValueAtTime(frequency, at + 0.03);
    } else {
      tone.frequency.setValueAtTime(frequency, at);
    }
    if (glideTo) {
      tone.frequency.setValueAtTime(frequency, at + length * 0.35);
      tone.frequency.exponentialRampToValueAtTime(glideTo, at + length);
    }
    if (vibrato) {
      const lfo = ctx.createOscillator();
      lfo.frequency.value = 9;
      const depth = ctx.createGain();
      depth.gain.setValueAtTime(0, at);
      depth.gain.linearRampToValueAtTime(frequency * vibrato, at + length * 0.5);
      lfo.connect(depth).connect(tone.frequency);
      lfo.start(at);
      lfo.stop(at + length + 0.03);
    }
    const level = ctx.createGain();
    level.gain.setValueAtTime(0.0001, at);
    level.gain.exponentialRampToValueAtTime(peak, at + 0.004);
    level.gain.setValueAtTime(peak, at + length * 0.6);
    level.gain.exponentialRampToValueAtTime(0.0001, at + length);
    const soft = ctx.createBiquadFilter();
    soft.type = 'lowpass';
    soft.frequency.value = 3400;
    tone.connect(soft).connect(level).connect(out);
    tone.start(at);
    tone.stop(at + length + 0.03);
  }
  // Each neon cue's level (`leveled` below), so it is as loud as the cue it replaced, within 2 dB.
  let level = 1;
  const leveled = (gain, cue) => at => {
    level = gain;
    try {
      cue(at);
    } finally {
      level = 1;
    }
  };
  const lead = (at, f, length, peak, options) => chip(at, f, length, peak * 0.3 * level, options);
  const bass = (at, f, length, peak, options) => chip(at, f, length, peak * 0.55 * level, { wave: 'triangle', ...options });
  // The sparkle above a note: the same note an octave up, thin and quiet, a moment late (the old consoles' echo).
  const sparkle = (at, f, length, peak) => chip(at, f * 2, length, peak * 0.09 * level, { duty: 0.125 });
  // A short noise burst through a low-pass: the console's drum channel.
  function crunch(at, length, peak, frequency = 900) {
    const source = ctx.createBufferSource();
    source.buffer = noise();
    const low = ctx.createBiquadFilter();
    low.type = 'lowpass';
    low.frequency.setValueAtTime(frequency, at);
    low.frequency.exponentialRampToValueAtTime(frequency / 4, at + length);
    source.connect(low).connect(envelope(at, peak * level, 0.003, length));
    source.start(at, random() * 0.5);
    source.stop(at + length + 0.02);
  }

  // ---------- the sets ----------
  // The motifs are plain intervals of our own, the same in both themes: success a rising fifth (C5 → G5), fail a falling
  // major third (G4 → E♭4); a big win adds the octave (C6), a big loss the root (C4); the game is four notes up
  // (C5 E5 G5 C6) or the fall, slower. A Hoss call is the bid's sound four times, quickening.
  const C4 = 261.63, Eb4 = 311.13, G4 = 392, C5 = 523.25, E5 = 659.25, G5 = 783.99, C6 = 1046.5;

  // A heartbeat (issue 372), the same at both tables: a low thump (lub), then a softer one (dub) 140 ms later, each a
  // falling sine with a touch of its octave and a puff of low noise, so a phone's small speaker plays it too. In step
  // with the heartbeat pattern (30 ms, 110 ms off, 55 ms).
  const heartbeat = at => {
    sine(at, 110, 0.16, 0.11, 52);
    sine(at, 220, 0.06, 0.07, 140);
    brush(at, 0.05, 300, 0.06, null, 0.8);
    sine(at + 0.14, 100, 0.15, 0.08, 50);
    sine(at + 0.14, 200, 0.05, 0.05, 130);
  };

  // The sad wah-wah (issue 372), the same at both tables, in place of the loss's sound as a hand on the line is lost:
  // four falling notes a semitone apart (B♭3 A3 A♭3 G3) on a muted horn of our own, a sawtooth through a resonant
  // low-pass that opens and closes on each note (the "wah"), the last held, wobbling and drooping; no louder than the
  // loss it replaces (ThemeSoundsShould).
  const wahwah = at => {
    const notes = [[233.08, 0, 0.32], [220, 0.38, 0.32], [207.65, 0.76, 0.32], [196, 1.14, 0.8]];
    notes.forEach(([frequency, start, length], i) => {
      const t = at + start;
      const last = i === notes.length - 1;
      const horn = ctx.createOscillator();
      horn.type = 'sawtooth';
      horn.frequency.setValueAtTime(frequency, t);
      if (last) {
        horn.frequency.setValueAtTime(frequency, t + length - 0.3);
        horn.frequency.exponentialRampToValueAtTime(frequency * 0.94, t + length);
      }
      const mute = ctx.createBiquadFilter();
      mute.type = 'lowpass';
      mute.Q.value = 6;
      mute.frequency.setValueAtTime(350, t);
      mute.frequency.exponentialRampToValueAtTime(1300, t + Math.min(0.12, length / 3));
      mute.frequency.exponentialRampToValueAtTime(500, t + length);
      const level = ctx.createGain();
      level.gain.setValueAtTime(0.0001, t);
      level.gain.exponentialRampToValueAtTime(0.05, t + 0.03);
      level.gain.setValueAtTime(0.05, t + length - 0.08);
      level.gain.exponentialRampToValueAtTime(0.0001, t + length);
      horn.connect(mute).connect(level).connect(out);
      horn.start(t);
      horn.stop(t + length + 0.02);
      if (!last) return;
      // The last note's wobble: a slow vibrato on the pitch and on the mute.
      const wobble = ctx.createOscillator();
      wobble.frequency.setValueAtTime(5.5, t);
      const depth = ctx.createGain();
      depth.gain.setValueAtTime(4, t);
      wobble.connect(depth).connect(horn.frequency);
      const sweep = ctx.createGain();
      sweep.gain.setValueAtTime(250, t);
      wobble.connect(sweep).connect(mute.frequency);
      wobble.start(t);
      wobble.stop(t + length + 0.02);
    });
  };

  const wood = {
    heartbeat,
    wahwah,
    deal: at => brush(at, 0.045, 2400, 0.16),
    card: at => {
      brush(at, 0.06, 1600, 0.22);
      sine(at, 150, 0.07, 0.16);
    },
    collect: at => brush(at, 0.22, 700, 0.14, 2000),
    bid: at => tok(at, 0.14),
    count: at => bell(at, 1318.5, 0.075, 0.8),
    turn: at => {
      knock(at, 0.13);
      knock(at + 0.15, 0.115);
    },
    success: at => {
      dulcimer(at, C5, 0.34);
      dulcimer(at + 0.1, G5, 0.39, 1.3);
    },
    fail: at => {
      muted(at, G4, 0.3);
      muted(at + 0.13, Eb4, 0.32, 0.45);
      thunk(at + 0.13, 0.08);
    },
    hoss: at => [0, 0.16, 0.28, 0.37].forEach((t, i) => tok(at + t, 0.11 + i * 0.025, 1 + i * 0.04)),
    successbig: at => {
      dulcimer(at, C5, 0.33);
      dulcimer(at + 0.1, G5, 0.36);
      dulcimer(at + 0.2, C6, 0.36, 1.5);
      bell(at + 0.2, C6, 0.035, 0.9);
    },
    failbig: at => {
      muted(at, G4, 0.3);
      muted(at + 0.12, Eb4, 0.3);
      muted(at + 0.24, C4, 0.34, 0.6);
      thunk(at + 0.24, 0.1);
    },
    fanfare: at => {
      // A quick autoharp strum, then the dulcimer up the four notes with a bell on the top one.
      [C4, 329.63, G4, C5].forEach((f, i) => pluck(at + i * 0.018, f, { peak: 0.07, t60: 1.6, bright: 0.45, pos: 0.2 }));
      [C5, E5, G5].forEach((f, i) => dulcimer(at + 0.14 + i * 0.1, f, 0.36));
      dulcimer(at + 0.44, C6, 0.4, 1.8);
      bell(at + 0.44, C6, 0.045, 1.1);
    },
    fall: at => {
      muted(at, G4, 0.28, 0.5);
      muted(at + 0.2, Eb4, 0.28, 0.5);
      pluck(at + 0.4, C4, { peak: 0.18, t60: 0.9, bright: 0.28, pos: 0.3 });
      pluck(at + 0.4, 130.81, { peak: 0.11, t60: 1.2, bright: 0.2, pos: 0.3 });
      thunk(at + 0.4, 0.12);
    },
    // The right bar slammed down: the card's slap, a deep thump of the tabletop, its wood ringing and a crack of
    // splinters.
    slam: at => {
      brush(at, 0.07, 1300, 0.2);
      sine(at, 120, 0.24, 0.19, 45);
      knock(at, 0.11);
      modal(at, 220, [1, 2.6], [1, 0.35], [0.2, 0.09], 0.06);
      brush(at + 0.01, 0.04, 3600, 0.08, null, 2.5);
    },
  };

  const neon = {
    heartbeat,
    wahwah,
    // The card sounds, a little brighter, with a console's touch: a tick on the deal, a kick drum under the card, a
    // rising zap as the trick is gathered.
    deal: at => {
      brush(at, 0.045, 3000, 0.15);
      chip(at, 2093, 0.025, 0.012, { duty: 0.125 });
    },
    card: at => {
      brush(at, 0.06, 2000, 0.2);
      chip(at, 170, 0.07, 0.07, { wave: 'triangle', glideTo: 55 });
    },
    collect: at => {
      brush(at, 0.22, 700, 0.12, 2600);
      chip(at, 330, 0.2, 0.014, { duty: 0.125, glideTo: 1320 });
    },
    // A blip that jumps the octave.
    bid: leveled(1.6, at => {
      lead(at, 520, 0.035, 0.2, { duty: 0.125 });
      lead(at + 0.035, 1040, 0.045, 0.16, { duty: 0.125 });
    }),
    // The coin: a short B5, then a held E6.
    count: leveled(0.8, at => {
      lead(at, 987.77, 0.06, 0.22, { duty: 0.5 });
      lead(at + 0.06, 1318.5, 0.22, 0.22, { duty: 0.5 });
    }),
    // Two notes up, each sliding in from below.
    turn: leveled(0.85, at => {
      lead(at, 660, 0.12, 0.16, { from: 495 });
      lead(at + 0.09, 880, 0.14, 0.16, { from: 660 });
      sparkle(at + 0.12, 880, 0.1, 0.16);
    }),
    // A power-up: the rising fifth over a fast zap and a triangle bass.
    success: leveled(0.65, at => {
      lead(at, C5, 0.11, 0.22, { duty: 0.25 });
      lead(at + 0.09, G5, 0.19, 0.22, { duty: 0.25, vibrato: 0.01 });
      chip(at, 262, 0.26, 0.018, { duty: 0.125, glideTo: 2093 });
      bass(at, C4, 0.11, 0.16);
      bass(at + 0.09, G4 / 2, 0.19, 0.16);
    }),
    // The falling third on a hollow square, sagging, with a bump.
    fail: leveled(0.45, at => {
      lead(at, G4, 0.12, 0.24, { duty: 0.5 });
      lead(at + 0.1, Eb4, 0.2, 0.24, { duty: 0.5, glideTo: 290 });
      bass(at, G4 / 2, 0.12, 0.16);
      bass(at + 0.1, Eb4 / 2, 0.2, 0.16, { glideTo: 140 });
      crunch(at + 0.1, 0.08, 0.05);
    }),
    // The bid blip four times, quickening and climbing a semitone each, a drum under the last.
    hoss: leveled(1.5, at => [0, 0.16, 0.28, 0.37].forEach((t, i) => {
      const f = 520 * Math.pow(2, i / 12);
      lead(at + t, f, 0.035, 0.15 + i * 0.03, { duty: 0.125 });
      lead(at + t + 0.035, f * 2, 0.04, 0.12 + i * 0.02, { duty: 0.125 });
      if (i === 3) crunch(at + t, 0.06, 0.05, 1800);
    })),
    // A 1-up: the success motif and the octave, each with its echo.
    successbig: leveled(0.65, at => {
      lead(at, C5, 0.11, 0.22);
      lead(at + 0.09, G5, 0.12, 0.22);
      lead(at + 0.18, C6, 0.26, 0.2, { vibrato: 0.012 });
      [C5, G5, C6].forEach((f, i) => sparkle(at + 0.045 + i * 0.09, f, 0.08 + i * 0.04, 0.2));
      bass(at, C4 / 2, 0.11, 0.16);
      bass(at + 0.09, G4 / 2, 0.11, 0.16);
      bass(at + 0.18, C4, 0.26, 0.16);
    }),
    // A big loss: the fail motif down to the root, the last note sinking with a wobble.
    failbig: leveled(0.5, at => {
      lead(at, G4, 0.12, 0.24, { duty: 0.5 });
      lead(at + 0.1, Eb4, 0.13, 0.24, { duty: 0.5 });
      lead(at + 0.2, C4, 0.28, 0.24, { duty: 0.5, glideTo: 240, vibrato: 0.02 });
      bass(at, G4 / 2, 0.12, 0.16);
      bass(at + 0.1, Eb4 / 2, 0.13, 0.16);
      bass(at + 0.2, C4 / 2, 0.28, 0.16, { glideTo: 110 });
      crunch(at + 0.2, 0.1, 0.06);
    }),
    // Level clear: four notes up, the top one held with vibrato over a sparkling arpeggio.
    fanfare: leveled(0.8, at => {
      [C5, E5, G5].forEach((f, i) => lead(at + i * 0.1, f, 0.1, 0.2));
      lead(at + 0.3, C6, 0.36, 0.22, { vibrato: 0.012 });
      [C6, 1318.5, 1567.98, 2093].forEach((f, i) => sparkle(at + 0.32 + i * 0.05, f, 0.08, 0.3));
      bass(at, C4 / 2, 0.1, 0.18);
      bass(at + 0.1, E5 / 4, 0.1, 0.18);
      bass(at + 0.2, G4 / 2, 0.1, 0.18);
      bass(at + 0.3, C4, 0.36, 0.18);
    }),
    // Game over: the slow fall, the last note sinking with a wide wobble.
    fall: leveled(0.53, at => {
      lead(at, G4, 0.17, 0.2, { duty: 0.5 });
      lead(at + 0.18, Eb4, 0.17, 0.2, { duty: 0.5 });
      lead(at + 0.36, C4, 0.38, 0.2, { duty: 0.5, glideTo: 220, vibrato: 0.03 });
      bass(at, G4 / 2, 0.17, 0.16);
      bass(at + 0.18, Eb4 / 2, 0.17, 0.16);
      bass(at + 0.36, C4 / 2, 0.38, 0.16, { glideTo: 100 });
      crunch(at + 0.36, 0.12, 0.05, 600);
    }),
    // The right bar slammed down: the card's flick over a big kick drum dropping away, the noise channel's crash and a
    // zap falling with it.
    slam: at => {
      brush(at, 0.06, 2000, 0.16);
      chip(at, 150, 0.22, 0.13, { wave: 'triangle', glideTo: 40 });
      crunch(at, 0.16, 0.08, 2200);
      chip(at, 880, 0.12, 0.02, { duty: 0.125, glideTo: 110 });
    },
  };

  return { wood, neon };
}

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
    master = output(audio);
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
 * Calls back (no arguments) when the page's AudioContext has been replaced (see revive): whatever played on the old
 * one is gone, so start over on audioContext(). Returns the function that stops the calls.
 */
export function onRenew(callback) {
  renewals.add(callback);
  return () => renewals.delete(callback);
}

// Drops the context (closing it) and everything made on it; the next audioContext(true) makes a new one.
function renew() {
  const old = audio;
  audio = null;
  master = null;
  live = null;
  try {
    old?.close().catch(() => {});
  } catch {
    // Already closed.
  }
  renewals.forEach(callback => {
    try {
      callback();
    } catch {
      // A listener's own failure never stops the others.
    }
  });
}

// Back in view (on iOS: the app back from the background). WebKit can leave the context interrupted for good, with a
// resume that never settles, or report it running with its clock stopped; either way nothing played again until the app
// was restarted. So give it a moment to come back, and if it has not, replace it: the next tap (or at once, on a page
// that has had one) makes a new one, and onRenew tells the music to start over on it.
function revive() {
  const ctx = audio;
  if (!ctx || document.hidden || ctx.state === 'closed') return;
  const from = ctx.currentTime;
  if (ctx.state !== 'running') ctx.resume().catch(() => {});
  setTimeout(() => {
    if (audio !== ctx || document.hidden) return;
    if (ctx.state === 'running' && ctx.currentTime > from) return;
    renew();
  }, REVIVE);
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
document.addEventListener('visibilitychange', revive);

/** Plays one sound now, or `delay` seconds from now, in the theme's set (the demo page and play below). */
export function sound(name, theme, delay = 0) {
  try {
    const ctx = context(navigator.userActivation?.hasBeenActive ?? true);
    const set = themeOf(theme);
    if (!ctx || ctx.state !== 'running') return;
    live ??= cueSets(ctx, master);
    const cue = live[set][name];
    if (!cue) return;
    const start = ctx.currentTime + delay;
    cue(start);
    const heard = { sound: name, theme: set, start, end: start + spans[set][name] };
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
 * Calls back with the table's mood (issue 372: "calm", "hoss", "doublehoss", "brink") as each shift comes, so the music
 * can follow it. Returns the function that stops the calls.
 */
export function onMood(callback) {
  moods.add(callback);
  return () => moods.delete(callback);
}

/**
 * The heartbeat that goes with each thrilling moment (issue 372): `beats` beats from the shift on, the first two `every`
 * ms apart and each gap after that `faster` times the last, down to `fastest` ms. A Hoss's few beats mark the call; the
 * brink beats quicker and quicker until the next mood (the deciding card's hush) and at most 40 times. Each beat sounds
 * and vibrates together, as the shift's Sound and Vibration switches say; a hidden page neither sounds nor vibrates.
 */
export const hearts = {
  hoss: { beats: 4, every: 1000 },
  doublehoss: { beats: 6, every: 900 },
  brink: { beats: 40, every: 1000, faster: 0.92, fastest: 420 },
};

// Starts the heartbeat of `name` (none for calm), in place of any still beating.
function beat(name, wants, theme) {
  clearTimeout(heart);
  heart = null;
  const plan = hearts[name];
  if (!plan || !(wants.sound || wants.vibration)) return;
  let left = plan.beats;
  let gap = plan.every;
  const once = () => {
    heart = null;
    if (left-- <= 0) return;
    if (!document.hidden) {
      if (wants.sound) sound('heartbeat', theme);
      if (wants.vibration && (host || canVibrate())) buzz('heartbeat');
    }
    heart = setTimeout(once, gap);
    if (plan.faster) gap = Math.max(plan.fastest, Math.round(gap * plan.faster));
  };
  once();
}

/** Tells the music the table's mood now (each shift of play, when it is due). */
export function mood(name) {
  if (typeof name !== 'string') return;
  moods.forEach(listener => {
    try {
      listener(name);
    } catch {
      // A listener's own failure never stops the table.
    }
  });
}

/** Drops the mood shifts still on their way and tells the music the table's mood now: the table is closing. */
export function settle(name = 'calm') {
  moodTimers.forEach(clearTimeout);
  moodTimers = [];
  clearTimeout(heart);
  heart = null;
  mood(name);
}

/**
 * One change of the table: tones [{ sound, at }] and buzzes [{ pattern, at }], `at` in ms from now, the moment the
 * change is on screen and its animations start, in the theme on screen (its name: "wood", "neon"), and the table's mood
 * shifts [{ mood, at, sound, vibration }] (issue 372: the music muffles; the heartbeat sounds and vibrates as the two
 * switches say). With reduced motion the deal's cards only fade in, so its taps become one; the
 * sounds stay (they are not motion).
 */
export function play(tones, buzzes, theme, shifts = []) {
  shifts.forEach(s => {
    const timer = setTimeout(() => {
      moodTimers = moodTimers.filter(t => t !== timer);
      mood(s.mood);
      beat(s.mood, s, theme);
    }, s.at);
    moodTimers.push(timer);
  });
  if (tones.length > 0) {
    wanted = true;
    tones.forEach(t => sound(t.sound, theme, t.at / 1000));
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
