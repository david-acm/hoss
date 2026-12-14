// Hoss theme audio prototype (scratch, not in the app). Everything is synthesized with Web Audio: no files, no
// samples. Works on a live AudioContext (demo.html) and on an OfflineAudioContext (render.html → WAV/MP3).
//
//   createEngine(ctx, destination) → { sets: { today, wood, neon }, play(set, name, at), music, startMusic, stopMusic }
//
// The "today" set is a copy of src/Hoss.Ui/wwwroot/hoss-feedback.js as it is on main (timbre 'wood' = triangle
// beeps, 'neon' = filtered square). "wood" is the proposal: the same card sounds, the beeps replaced by wood, brass
// and plucked strings. "neon" is today's neon set unchanged (the beeps move there).

export function rng(seed) {
  let a = seed >>> 0;
  return () => {
    a = (a + 0x6d2b79f5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
export const hz = m => 440 * Math.pow(2, (m - 69) / 12);

const MASTER = 0.35;

export function createEngine(ctx, destination, options = {}) {
  const master = ctx.createGain();
  master.gain.value = MASTER;
  const soften = ctx.createBiquadFilter();
  soften.type = 'lowpass';
  soften.frequency.value = 5000;
  master.connect(soften).connect(destination);

  // Music: its own level, a duck stage (cues push it down), a high-pass (no rumble) and the same master.
  const musicLevel = ctx.createGain();
  musicLevel.gain.value = options.musicVolume ?? 0.5;
  const duck = ctx.createGain();
  duck.gain.value = 1;
  const musicHp = ctx.createBiquadFilter();
  musicHp.type = 'highpass';
  musicHp.frequency.value = 70;
  musicLevel.connect(duck).connect(musicHp).connect(master);
  let ducking = options.duck ?? true;

  const random = rng(options.seed ?? 7);

  // ---------- primitives ----------
  let noiseBuffer = null;
  function noise() {
    if (!noiseBuffer) {
      noiseBuffer = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate);
      const data = noiseBuffer.getChannelData(0);
      const r = rng(99);
      for (let i = 0; i < data.length; i++) data[i] = r() * 2 - 1;
    }
    return noiseBuffer;
  }

  function envelope(out, at, peak, attack, length) {
    const level = ctx.createGain();
    level.gain.setValueAtTime(0.0001, at);
    level.gain.exponentialRampToValueAtTime(Math.max(peak, 0.0002), at + attack);
    level.gain.exponentialRampToValueAtTime(0.0001, at + length);
    level.connect(out);
    return level;
  }

  // Today's pitched note: wood = triangle, neon = square through a low-pass at under half the level.
  function note(out, at, frequency, length, peak, timbre, glideTo) {
    const tone = ctx.createOscillator();
    const chip = timbre === 'neon';
    tone.type = chip ? 'square' : 'triangle';
    tone.frequency.setValueAtTime(frequency, at);
    if (glideTo) tone.frequency.exponentialRampToValueAtTime(glideTo, at + length);
    const level = envelope(out, at, chip ? peak * 0.45 : peak, 0.012, length);
    if (chip) {
      const soft = ctx.createBiquadFilter();
      soft.type = 'lowpass';
      soft.frequency.value = 2200;
      tone.connect(soft).connect(level);
    } else {
      tone.connect(level);
    }
    tone.start(at);
    tone.stop(at + length + 0.02);
  }

  function sine(out, at, frequency, length, peak, glideTo) {
    const tone = ctx.createOscillator();
    tone.type = 'sine';
    tone.frequency.setValueAtTime(frequency, at);
    if (glideTo) tone.frequency.exponentialRampToValueAtTime(glideTo, at + length);
    tone.connect(envelope(out, at, peak, 0.004, length));
    tone.start(at);
    tone.stop(at + length + 0.02);
  }

  function brush(out, at, length, frequency, peak, sweepTo, q = 1.1, type = 'bandpass') {
    const source = ctx.createBufferSource();
    source.buffer = noise();
    const band = ctx.createBiquadFilter();
    band.type = type;
    band.Q.value = q;
    band.frequency.setValueAtTime(frequency, at);
    if (sweepTo) band.frequency.exponentialRampToValueAtTime(sweepTo, at + length);
    source.connect(band).connect(envelope(out, at, peak, 0.004, length));
    source.start(at, random() * 0.5);
    source.stop(at + length + 0.02);
  }

  // Modal synthesis: a few decaying sine partials (wood blocks, bells).
  function modal(out, at, f0, ratios, amps, decays, peak) {
    ratios.forEach((r, i) => {
      const tone = ctx.createOscillator();
      tone.type = 'sine';
      tone.frequency.value = f0 * r;
      const g = ctx.createGain();
      g.gain.setValueAtTime(0.0001, at);
      g.gain.exponentialRampToValueAtTime(peak * amps[i], at + 0.002);
      g.gain.setTargetAtTime(0.0001, at + 0.002, decays[i] / 6.9);
      tone.connect(g).connect(out);
      tone.start(at);
      tone.stop(at + decays[i] + 0.05);
    });
  }

  // Karplus-Strong plucked string, computed once per pitch/colour into a buffer and cached (cheap to play).
  const ksCache = new Map();
  function ksBuffer(frequency, t60, bright, pos) {
    const sr = ctx.sampleRate;
    const N = Math.max(4, Math.floor(sr / frequency - 0.5));
    const key = `${N}|${t60}|${bright}|${pos}`;
    let hit = ksCache.get(key);
    if (hit) return hit;
    const len = Math.ceil(sr * Math.min(t60 * 1.05, 4));
    const out = new Float32Array(len);
    const r = rng(N * 7919 + Math.round(t60 * 100));
    const exc = new Float32Array(N);
    let s = 0;
    const a = 1 - Math.min(0.95, bright);
    for (let i = 0; i < N; i++) {
      s = a * s + (1 - a) * (r() * 2 - 1);
      exc[i] = s;
    }
    const P = Math.max(1, Math.round(pos * N));
    let peak = 0;
    for (let i = 0; i < N; i++) {
      out[i] = exc[i] - (i >= P ? exc[i - P] * 0.9 : 0);
      peak = Math.max(peak, Math.abs(out[i]));
    }
    for (let i = 0; i < N; i++) out[i] /= peak || 1;
    const rho = Math.pow(0.001, 1 / (frequency * t60));
    for (let i = N; i < len; i++) out[i] = rho * 0.5 * (out[i - N] + (i - N - 1 >= 0 ? out[i - N - 1] : 0));
    const fade = Math.floor(sr * 0.01);
    for (let i = 0; i < fade; i++) out[len - 1 - i] *= i / fade;
    const buffer = ctx.createBuffer(1, len, sr);
    buffer.getChannelData(0).set(out);
    hit = { buffer, rate: frequency / (sr / (N + 0.5)) };
    ksCache.set(key, hit);
    return hit;
  }

  function pluck(out, at, frequency, { peak = 0.25, t60 = 1.2, bright = 0.5, pos = 0.2, pan = 0 } = {}) {
    const { buffer, rate } = ksBuffer(frequency, t60, bright, pos);
    const source = ctx.createBufferSource();
    source.buffer = buffer;
    source.playbackRate.value = rate;
    const g = ctx.createGain();
    g.gain.value = peak;
    source.connect(g);
    if (pan && ctx.createStereoPanner) {
      const p = ctx.createStereoPanner();
      p.pan.value = pan;
      g.connect(p).connect(out);
    } else {
      g.connect(out);
    }
    source.start(at);
  }

  // ---------- wood voices ----------
  const woodTok = (out, at, peak = 0.2, pitch = 1) => {
    modal(out, at, 640 * pitch, [1, 2.47, 4.1], [1, 0.45, 0.2], [0.07, 0.035, 0.02], peak);
    brush(out, at, 0.012, 2500, peak * 0.5, null, 0.8);
    sine(out, at, 190, 0.05, peak * 0.4);
  };
  // A knuckle on the tabletop: a low body thump, a short wooden ring and the knock's noise.
  const knock = (out, at, peak = 0.22) => {
    sine(out, at, 150, 0.09, peak, 95);
    modal(out, at, 410, [1, 2.3, 3.9], [1, 0.4, 0.2], [0.06, 0.03, 0.02], peak * 0.45);
    brush(out, at, 0.02, 1100, peak * 0.45, null, 1.2);
  };
  // A small brass counter bell (inharmonic partials, a quick soft tail).
  const bell = (out, at, f0, peak = 0.08, len = 0.9) =>
    modal(out, at, f0, [1, 2.32, 4.25, 5.43, 6.8], [1, 0.55, 0.3, 0.2, 0.1], [1, 0.6, 0.38, 0.28, 0.2].map(d => d * len), peak);
  const clink = (out, at, peak = 0.08) => {
    modal(out, at, 2350, [1, 1.52, 2.7], [1, 0.6, 0.3], [0.18, 0.12, 0.08], peak);
    modal(out, at + 0.06, 2780, [1, 1.47, 2.6], [1, 0.5, 0.3], [0.22, 0.14, 0.09], peak * 0.8);
  };
  const dulcimer = (out, at, f, peak = 0.28, t60 = 1.1) => pluck(out, at, f, { peak: peak * 0.6, t60, bright: 0.6, pos: 0.16 });
  const muted = (out, at, f, peak = 0.3, t60 = 0.35) => pluck(out, at, f, { peak: peak * 0.6, t60, bright: 0.3, pos: 0.3 });
  const thunk = (out, at, peak = 0.12) => {
    sine(out, at, 110, 0.14, peak, 80);
    brush(out, at, 0.03, 500, peak * 0.4, null, 1);
  };

  // ---------- the sets ----------
  const sfx = ctx.createGain();
  sfx.connect(master);

  const todaySet = timbre => ({
    deal: at => brush(sfx, at, 0.045, timbre === 'neon' ? 3000 : 2400, 0.16),
    card: at => {
      brush(sfx, at, 0.06, timbre === 'neon' ? 2000 : 1600, 0.22);
      sine(sfx, at, 150, 0.07, 0.16);
    },
    collect: at => brush(sfx, at, 0.22, 700, 0.14, timbre === 'neon' ? 2600 : 2000),
    bid: at => {
      note(sfx, at, 520, 0.07, 0.2, timbre);
      sine(sfx, at, 1040, 0.04, 0.04);
    },
    count: at => {
      sine(sfx, at, 1318.5, 0.26, 0.1);
      sine(sfx, at, 1975.5, 0.2, 0.04);
    },
    success: at => {
      note(sfx, at, 523.25, 0.11, 0.2, timbre);
      note(sfx, at + 0.09, 783.99, 0.19, 0.2, timbre);
    },
    fail: at => {
      note(sfx, at, 392, 0.12, 0.18, timbre);
      note(sfx, at + 0.1, 311.13, 0.19, 0.18, timbre, 300);
    },
    turn: at => {
      note(sfx, at, 660, 0.12, 0.12, timbre);
      note(sfx, at + 0.09, 880, 0.14, 0.12, timbre);
    },
    hoss: at =>
      [0, 0.16, 0.28, 0.37].forEach((t, i) => {
        note(sfx, at + t, 520, 0.07, 0.14 + i * 0.03, timbre);
        sine(sfx, at + t, 1040, 0.04, 0.04);
      }),
    successbig: at => {
      note(sfx, at, 523.25, 0.11, 0.2, timbre);
      note(sfx, at + 0.09, 783.99, 0.12, 0.2, timbre);
      note(sfx, at + 0.18, 1046.5, 0.24, 0.18, timbre);
    },
    failbig: at => {
      note(sfx, at, 392, 0.12, 0.18, timbre);
      note(sfx, at + 0.1, 311.13, 0.13, 0.18, timbre);
      note(sfx, at + 0.2, 261.63, 0.26, 0.18, timbre, 250);
    },
    fanfare: at => {
      note(sfx, at, 523.25, 0.1, 0.18, timbre);
      note(sfx, at + 0.1, 659.25, 0.1, 0.18, timbre);
      note(sfx, at + 0.2, 783.99, 0.1, 0.18, timbre);
      note(sfx, at + 0.3, 1046.5, 0.34, 0.2, timbre);
      sine(sfx, at + 0.3, 2093, 0.3, 0.03);
    },
    fall: at => {
      note(sfx, at, 392, 0.17, 0.16, timbre);
      note(sfx, at + 0.18, 311.13, 0.17, 0.16, timbre);
      note(sfx, at + 0.36, 261.63, 0.36, 0.16, timbre, 245);
    },
  });

  const todayWood = todaySet('wood');
  const neon = todaySet('neon');

  // The proposal for wood: the card sounds stay exactly as today; every beep becomes wood, brass or a plucked string.
  // The motifs keep their intervals (success a rising fifth, fail a falling major third, the big rungs one note
  // further, the game four notes up), so what players already learned still holds.
  const wood = {
    deal: todayWood.deal,
    card: todayWood.card,
    collect: todayWood.collect,
    bid: at => woodTok(sfx, at, 0.14),
    count: at => bell(sfx, at, 1318.5, 0.075, 0.8),
    turn: at => {
      knock(sfx, at, 0.17);
      knock(sfx, at + 0.15, 0.15);
    },
    success: at => {
      dulcimer(sfx, at, 523.25, 0.26);
      dulcimer(sfx, at + 0.1, 783.99, 0.3, 1.3);
    },
    fail: at => {
      muted(sfx, at, 392, 0.3);
      muted(sfx, at + 0.13, 311.13, 0.32, 0.45);
      thunk(sfx, at + 0.13, 0.08);
    },
    hoss: at => [0, 0.16, 0.28, 0.37].forEach((t, i) => woodTok(sfx, at + t, 0.11 + i * 0.025, 1 + i * 0.04)),
    successbig: at => {
      dulcimer(sfx, at, 523.25, 0.26);
      dulcimer(sfx, at + 0.1, 783.99, 0.28);
      dulcimer(sfx, at + 0.2, 1046.5, 0.28, 1.5);
      bell(sfx, at + 0.2, 1046.5, 0.035, 0.9);
    },
    failbig: at => {
      muted(sfx, at, 392, 0.3);
      muted(sfx, at + 0.12, 311.13, 0.3);
      muted(sfx, at + 0.24, 261.63, 0.34, 0.6);
      thunk(sfx, at + 0.24, 0.1);
    },
    fanfare: at => {
      [261.63, 329.63, 392, 523.25].forEach((f, i) => pluck(sfx, at + i * 0.018, f, { peak: 0.07, t60: 1.6, bright: 0.45, pos: 0.2 }));
      [523.25, 659.25, 783.99].forEach((f, i) => dulcimer(sfx, at + 0.14 + i * 0.1, f, 0.26));
      dulcimer(sfx, at + 0.44, 1046.5, 0.3, 1.8);
      bell(sfx, at + 0.44, 1046.5, 0.045, 1.1);
    },
    fall: at => {
      muted(sfx, at, 392, 0.28, 0.5);
      muted(sfx, at + 0.2, 311.13, 0.28, 0.5);
      pluck(sfx, at + 0.4, 261.63, { peak: 0.18, t60: 0.9, bright: 0.28, pos: 0.3 });
      pluck(sfx, at + 0.4, 130.81, { peak: 0.11, t60: 1.2, bright: 0.2, pos: 0.3 });
      thunk(sfx, at + 0.4, 0.12);
    },
    // Alternatives to compare in the demo.
    'turn (alt: counter bell)': at => bell(sfx, at, 1568, 0.08, 0.7),
    'turn (alt: dulcimer pair)': at => {
      dulcimer(sfx, at, 659.25, 0.18, 0.8);
      dulcimer(sfx, at + 0.11, 880, 0.18, 0.9);
    },
    'count (alt: chip clink)': at => clink(sfx, at, 0.08),
    'bid (alt: knock)': at => knock(sfx, at, 0.18),
  };

  const sets = { today: todayWood, wood, neon };

  // Which cues push the music down (the moments that matter; card flicks do not).
  const ducks = new Set(['turn', 'success', 'fail', 'successbig', 'failbig', 'fanfare', 'fall', 'hoss']);
  function duckAt(at, hold) {
    if (!ducking) return;
    duck.gain.setTargetAtTime(0.45, at, 0.03);
    duck.gain.setTargetAtTime(1, at + hold, 0.3);
  }

  function play(set, name, at = ctx.currentTime) {
    const s = sets[set]?.[name];
    if (!s) return;
    if (ducks.has(name)) duckAt(at, name === 'fanfare' || name === 'fall' ? 1.2 : 0.5);
    s(at);
  }

  // ---------- music ----------
  // A session: its own gain (for fade in/out) and, for chiptune, an echo. scheduleBar(session, t, bar).
  function session(track) {
    const out = ctx.createGain();
    out.gain.value = 0.0001;
    out.connect(musicLevel);
    const s = { out, track, dry: out };
    if (track.echo) {
      const send = ctx.createGain();
      send.gain.value = track.echo.wet;
      const delay = ctx.createDelay(2);
      delay.delayTime.value = track.echo.time;
      const fb = ctx.createGain();
      fb.gain.value = track.echo.feedback;
      const lp = ctx.createBiquadFilter();
      lp.type = 'lowpass';
      lp.frequency.value = 2200;
      send.connect(delay).connect(lp).connect(fb).connect(delay);
      lp.connect(out);
      s.echo = send;
    }
    if (track.lowpass) {
      const lp = ctx.createBiquadFilter();
      lp.type = 'lowpass';
      lp.frequency.value = track.lowpass;
      lp.connect(out);
      s.dry = lp;
    }
    return s;
  }

  const pulseWaves = new Map();
  function pulse(duty) {
    let w = pulseWaves.get(duty);
    if (!w) {
      const n = 24;
      const real = new Float32Array(n);
      const imag = new Float32Array(n);
      for (let k = 1; k < n; k++) real[k] = (2 * Math.sin(k * Math.PI * duty)) / (k * Math.PI);
      w = ctx.createPeriodicWave(real, imag);
      pulseWaves.set(duty, w);
    }
    return w;
  }

  function chip(s, at, f, length, peak, { duty = 0.25, wave, vibrato = 0, glideFrom, echo = false, release = 0.05 } = {}) {
    const o = ctx.createOscillator();
    if (wave) o.type = wave;
    else o.setPeriodicWave(pulse(duty));
    if (glideFrom) {
      o.frequency.setValueAtTime(glideFrom, at);
      o.frequency.exponentialRampToValueAtTime(f, at + 0.06);
    } else o.frequency.setValueAtTime(f, at);
    if (vibrato && length > 0.25) {
      const lfo = ctx.createOscillator();
      lfo.frequency.value = 5.2;
      const depth = ctx.createGain();
      depth.gain.setValueAtTime(0, at);
      depth.gain.linearRampToValueAtTime(f * vibrato, at + 0.3);
      lfo.connect(depth).connect(o.frequency);
      lfo.start(at);
      lfo.stop(at + length + release + 0.02);
    }
    const g = ctx.createGain();
    g.gain.setValueAtTime(0.0001, at);
    g.gain.exponentialRampToValueAtTime(peak, at + 0.008);
    g.gain.setValueAtTime(peak, at + Math.max(0.01, length - 0.02));
    g.gain.setTargetAtTime(0.0001, at + Math.max(0.01, length - 0.02), release / 3);
    o.connect(g).connect(s.dry);
    if (echo && s.echo) g.connect(s.echo);
    o.start(at);
    o.stop(at + length + release * 2 + 0.05);
  }

  function hat(s, at, peak = 0.03, length = 0.03) {
    brush(s.dry, at, length, 8000, peak, null, 0.7, 'highpass');
  }

  // A soft reed (pump) organ chord: two detuned saws per note, low-passed, slow in and out.
  function reed(s, at, freqs, length, peak) {
    freqs.forEach(f =>
      [-4, 4].forEach(cents => {
        const o = ctx.createOscillator();
        o.type = 'sawtooth';
        o.frequency.value = f * Math.pow(2, cents / 1200);
        const lp = ctx.createBiquadFilter();
        lp.type = 'lowpass';
        lp.frequency.value = 900;
        lp.Q.value = 0.4;
        const g = ctx.createGain();
        g.gain.setValueAtTime(0.0001, at);
        g.gain.linearRampToValueAtTime(peak, at + 0.6);
        g.gain.setValueAtTime(peak, at + length - 0.2);
        g.gain.linearRampToValueAtTime(0.0001, at + length + 0.6);
        o.connect(lp).connect(g).connect(s.dry);
        o.start(at);
        o.stop(at + length + 0.7);
      }),
    );
  }

  const tracks = makeTracks({ pluck, chip, hat, reed, sine, brush });

  let live = null;
  function startMusic(name, at = ctx.currentTime + 0.05, fadeIn = 2) {
    stopMusic(0.6);
    const track = tracks[name];
    const s = session(track);
    s.out.gain.setValueAtTime(0.0001, at);
    s.out.gain.exponentialRampToValueAtTime(s.track.gain ?? 1, at + fadeIn);
    const state = { s, next: at, bar: 0, timer: null };
    const pump = () => {
      while (state.next < ctx.currentTime + 1.5) {
        track.bar(s, state.next, state.bar % track.bars, Math.floor(state.bar / track.bars));
        state.next += track.barSeconds;
        state.bar++;
      }
    };
    pump();
    state.timer = setInterval(pump, 250);
    live = state;
    return track;
  }
  function stopMusic(fade = 1.5) {
    if (!live) return;
    clearInterval(live.timer);
    const g = live.s.out.gain;
    const now = ctx.currentTime;
    g.cancelScheduledValues(now);
    g.setValueAtTime(Math.max(g.value, 0.0001), now);
    g.exponentialRampToValueAtTime(0.0001, now + fade);
    const old = live.s.out;
    setTimeout(() => old.disconnect(), (fade + 2) * 1000);
    live = null;
  }
  // Offline: every bar from `at` for `seconds`, no fade (the caller fades or cuts a seamless loop).
  function scheduleMusic(name, at, seconds) {
    const track = tracks[name];
    const s = session(track);
    s.out.gain.value = track.gain ?? 1;
    for (let b = 0, t = at; t < at + seconds; b++, t += track.barSeconds) track.bar(s, t, b % track.bars, Math.floor(b / track.bars));
    return track;
  }

  return {
    ctx,
    _voices: { pluck, chip, hat, reed, sine, brush, session },
    sets,
    play,
    tracks,
    startMusic,
    stopMusic,
    scheduleMusic,
    setMusicVolume: v => musicLevel.gain.setTargetAtTime(v, ctx.currentTime, 0.1),
    setDucking: on => (ducking = on),
  };
}

// ---------------- the four loops (all melodies are our own, written for Hoss) ----------------
function makeTracks({ pluck, chip, hat, reed, sine, brush }) {
  const jitter = (bar, i) => (rng(bar * 31 + i * 7 + 1)() - 0.5) * 0.016;
  const vel = (bar, i) => 0.88 + rng(bar * 17 + i * 13 + 5)() * 0.2;

  // Wood A, "Brass Rail Waltz": D major, 3/4, 88 bpm, 16 bars (about 33 s). Mountain dulcimer melody, a low
  // guitar-like bass on 1, an autoharp strum on 2 and 3.
  const waltzBeat = 60 / 88;
  const waltzChords = ['D', 'D', 'G', 'D', 'Bm', 'G', 'A', 'A', 'D', 'D', 'G', 'D', 'G', 'A', 'D', 'D'];
  const chordTones = {
    D: { root: 50, tones: [62, 66, 69] },
    G: { root: 43, tones: [62, 67, 71] },
    A: { root: 45, tones: [61, 64, 69] },
    Bm: { root: 47, tones: [62, 66, 71] },
    C: { root: 48, tones: [60, 64, 67] },
    Em: { root: 40, tones: [59, 64, 67] },
    F: { root: 41, tones: [60, 65, 69] },
  };
  // [beat, midi, beats]
  const waltzTune = [
    [[0, 66, 2], [2, 69, 1]],
    [[0, 74, 2], [2, 69, 1]],
    [[0, 71, 1], [1, 74, 1], [2, 71, 1]],
    [[0, 69, 3]],
    [[0, 66, 1], [1, 71, 1], [2, 74, 1]],
    [[0, 76, 2], [2, 74, 1]],
    [[0, 73, 2], [2, 71, 1]],
    [[0, 69, 3]],
    [[0, 66, 2], [2, 69, 1]],
    [[0, 74, 2], [2, 78, 1]],
    [[0, 76, 1], [1, 74, 1], [2, 71, 1]],
    [[0, 69, 2], [2, 66, 1]],
    [[0, 67, 1], [1, 71, 1], [2, 74, 1]],
    [[0, 76, 1], [1, 73, 1], [2, 69, 1]],
    [[0, 74, 3]],
    [[2, 69, 1]],
  ];
  const woodWaltz = {
    title: 'Wood A: Brass Rail Waltz (dulcimer, bass, autoharp; D major 3/4)',
    bars: 16,
    gain: 1.1,
    barSeconds: 3 * waltzBeat,
    bar(s, t, bar, pass) {
      const c = chordTones[waltzChords[bar]];
      pluck(s.dry, t + jitter(bar, 0), hz(c.root), { peak: 0.24 * vel(bar, 0), t60: 2.2, bright: 0.22, pos: 0.25, pan: -0.15 });
      [1, 2].forEach(beat =>
        c.tones.forEach((m, k) =>
          pluck(s.dry, t + beat * waltzBeat + k * 0.02 + jitter(bar, beat), hz(m), {
            peak: 0.055 * vel(bar, beat + k),
            t60: 0.9,
            bright: 0.38,
            pos: 0.12,
            pan: 0.25,
          }),
        ),
      );
      waltzTune[bar].forEach(([beat, m, len], i) => {
        const f = hz(m);
        pluck(s.dry, t + beat * waltzBeat + jitter(bar, i + 3), f, { peak: 0.2 * vel(bar, i + 3), t60: 0.9 + len * 0.45, bright: 0.55, pos: 0.16, pan: 0.05 });
        // Every other pass a soft octave-down echo of long notes, like a second player joining.
        if (pass % 2 === 1 && len >= 2) pluck(s.dry, t + beat * waltzBeat + 0.03, f / 2, { peak: 0.08, t60: 1.6, bright: 0.35, pos: 0.2, pan: -0.2 });
      });
    },
  };

  // Wood B, "Porch Light Air": G mixolydian, 4/4, 66 bpm, 8 bars (about 29 s). Reed (pump) organ chords, a dulcimer
  // melody over its drone strings, a soft bass on 1 and 3.
  const airBeat = 60 / 66;
  const airChords = ['G', 'G', 'C', 'G', 'F', 'G', 'D7', 'G'];
  const airPad = {
    G: [55, 59, 62],
    C: [55, 60, 64],
    F: [57, 60, 65],
    D7: [54, 57, 60],
  };
  const airRoot = { G: 43, C: 48, F: 41, D7: 50 };
  const airTune = [
    [[0, 62, 1], [1, 67, 1], [2, 69, 1], [3, 71, 1]],
    [[0, 74, 2], [2, 71, 1], [3, 69, 1]],
    [[0, 72, 2], [2, 71, 1], [3, 69, 1]],
    [[0, 67, 4]],
    [[0, 72, 2], [2, 69, 1], [3, 65, 1]],
    [[0, 67, 2], [2, 71, 1], [3, 74, 1]],
    [[0, 76, 1], [1, 74, 1], [2, 71, 1], [3, 69, 1]],
    [[0, 67, 4]],
  ];
  const woodAir = {
    title: 'Wood B: Porch Light Air (reed organ, dulcimer with drone; G mixolydian 4/4)',
    bars: 8,
    gain: 1.05,
    barSeconds: 4 * airBeat,
    bar(s, t, bar) {
      const ch = airChords[bar];
      reed(s, t, airPad[ch].map(hz), 4 * airBeat, 0.016);
      [0, 2].forEach(b => pluck(s.dry, t + b * airBeat + jitter(bar, b), hz(airRoot[ch]), { peak: 0.2 * vel(bar, b), t60: 2.4, bright: 0.2, pos: 0.25, pan: -0.15 }));
      for (let b = 0; b < 4; b++) {
        pluck(s.dry, t + b * airBeat + 0.012, hz(55), { peak: 0.04, t60: 1.0, bright: 0.35, pos: 0.15, pan: 0.2 });
        pluck(s.dry, t + b * airBeat + 0.024, hz(62), { peak: 0.035, t60: 1.0, bright: 0.35, pos: 0.15, pan: 0.2 });
      }
      airTune[bar].forEach(([beat, m, len], i) =>
        pluck(s.dry, t + beat * airBeat + jitter(bar, i + 5), hz(m), { peak: 0.2 * vel(bar, i + 5), t60: 1 + len * 0.5, bright: 0.55, pos: 0.16, pan: 0.05 }),
      );
    },
  };

  // Neon A, "Night Shift": A minor, 96 bpm, 16 bars (40 s). Triangle bass, 12.5% pulse arpeggio with echo, 25% pulse
  // lead with a little vibrato, a soft kick and hats. The lead rests in bars 9-12 to leave room.
  const nBeat = 60 / 96;
  const nChords = ['Am7', 'Fmaj7', 'C', 'G', 'Am7', 'Fmaj7', 'C', 'E'];
  const nTones = {
    Am7: { root: 45, arp: [69, 72, 76, 79] },
    Fmaj7: { root: 41, arp: [65, 69, 72, 76] },
    C: { root: 48, arp: [67, 72, 76, 79] },
    G: { root: 43, arp: [67, 71, 74, 79] },
    E: { root: 40, arp: [68, 71, 76, 80] },
  };
  const nLead = [
    [[0, 76, 1.5], [1.5, 74, 0.5], [2, 72, 1], [3, 69, 1]],
    [[0, 72, 1.5], [1.5, 74, 0.5], [2, 76, 2]],
    [[0, 79, 1], [1, 76, 1], [2, 74, 1], [3, 72, 1]],
    [[0, 74, 3], [3, 71, 0.5], [3.5, 74, 0.5]],
    [[0, 76, 1.5], [1.5, 79, 0.5], [2, 81, 1], [3, 79, 1]],
    [[0, 76, 1], [1, 74, 1], [2, 72, 2]],
    [[0, 74, 1], [1, 76, 1], [2, 79, 1], [3, 76, 1]],
    [[0, 71, 2], [2, 68, 1], [3, 71, 1]],
  ];
  const neonNight = {
    title: 'Neon A: Night Shift (chiptune, A minor, 96 bpm)',
    bars: 16,
    gain: 0.36,
    barSeconds: 4 * nBeat,
    echo: { time: nBeat * 0.75, feedback: 0.32, wet: 0.5 },
    lowpass: 3200,
    bar(s, t, bar) {
      const c = nTones[nChords[bar % 8]];
      for (let e = 0; e < 8; e++) chip(s, t + e * nBeat / 2, hz(c.root + (e % 2 ? 12 : 0)), nBeat / 2 * 0.7, 0.13, { wave: 'triangle', release: 0.03 });
      for (let x = 0; x < 16; x++) chip(s, t + x * nBeat / 4, hz(c.arp[x % 4]), nBeat / 4 * 0.6, 0.022, { duty: 0.125, echo: true, release: 0.03 });
      [0, 2].forEach(b => sine(s.dry, t + b * nBeat, 120, 0.14, 0.2, 45));
      [1, 3].forEach(b => brush(s.dry, t + b * nBeat, 0.08, 1800, 0.035, null, 0.9));
      for (let e = 0; e < 8; e++) if (e % 2) hat(s, t + e * nBeat / 2, 0.025);
      const melodyBar = bar < 8 ? bar : bar >= 12 ? bar - 8 : -1;
      if (melodyBar >= 0)
        nLead[melodyBar].forEach(([beat, m, len]) => chip(s, t + beat * nBeat, hz(m), len * nBeat * 0.92, 0.05, { duty: 0.25, vibrato: 0.006, echo: true }));
    },
  };

  // Neon B, "Arcade Lounge": D major 7ths, 76 bpm, 16 bars (50 s). Slow triangle bass, up-down square arpeggio
  // through a long echo, a gliding pulse lead, a quiet shaker. No kick: the calm one.
  const lBeat = 60 / 76;
  const lChords = ['Dmaj7', 'Bm7', 'Gmaj7', 'A6'];
  const lTones = {
    Dmaj7: { root: 38, arp: [62, 66, 69, 73] },
    Bm7: { root: 47, arp: [62, 66, 69, 71] },
    Gmaj7: { root: 43, arp: [62, 66, 67, 71] },
    A6: { root: 45, arp: [61, 64, 66, 69] },
  };
  const lLead = [
    [[0, 81, 2], [2, 78, 1], [3, 76, 1]],
    [[0, 74, 3], [3, 73, 1]],
    [[0, 71, 1], [1, 74, 1], [2, 78, 2]],
    [[0, 76, 4]],
    [[0, 81, 1], [1, 83, 1], [2, 81, 1], [3, 78, 1]],
    [[0, 74, 2], [2, 76, 1], [3, 78, 1]],
    [[0, 79, 2], [2, 78, 1], [3, 76, 1]],
    [[0, 73, 2], [2, 69, 2]],
  ];
  const neonLounge = {
    title: 'Neon B: Arcade Lounge (chiptune, D major 7ths, 76 bpm, slower)',
    bars: 16,
    gain: 0.33,
    barSeconds: 4 * lBeat,
    echo: { time: lBeat * 0.75, feedback: 0.4, wet: 0.6 },
    lowpass: 2600,
    bar(s, t, bar) {
      const c = lTones[lChords[bar % 4]];
      chip(s, t, hz(c.root), lBeat * 1.8, 0.14, { wave: 'triangle', release: 0.1 });
      chip(s, t + 2 * lBeat, hz(c.root + 7), lBeat * 1.8, 0.11, { wave: 'triangle', release: 0.1 });
      const order = [0, 1, 2, 3, 2, 1, 0, 1];
      order.forEach((k, e) => chip(s, t + e * lBeat / 2, hz(c.arp[k]), lBeat / 2 * 0.5, 0.026, { duty: 0.5, echo: true, release: 0.04 }));
      for (let e = 0; e < 8; e++) if (e % 2) hat(s, t + e * lBeat / 2, 0.016, 0.05);
      const melodyBar = bar < 8 ? bar : bar >= 12 ? bar - 8 : -1;
      if (melodyBar >= 0) {
        let prev = null;
        lLead[melodyBar].forEach(([beat, m, len]) => {
          chip(s, t + beat * lBeat, hz(m), len * lBeat * 0.95, 0.045, { duty: 0.25, vibrato: 0.005, echo: true, glideFrom: prev, release: 0.12 });
          prev = hz(m);
        });
      }
    },
  };

  return { woodWaltz, woodAir, neonNight, neonLounge };
}

// A short table scene (about 26 s) to hear music and cues together, ducking included.
export const scene = [
  [1.0, 'deal'], [1.15, 'deal'], [1.3, 'deal'], [1.45, 'deal'], [1.6, 'deal'], [1.75, 'deal'],
  [3.0, 'bid'], [4.2, 'bid'], [5.4, 'hoss'], [7.0, 'turn'],
  [8.5, 'card'], [9.1, 'card'], [9.7, 'card'], [10.3, 'card'], [11.3, 'success'],
  [12.8, 'card'], [13.4, 'card'], [14.0, 'card'], [14.6, 'card'], [15.6, 'collect'],
  [17.0, 'card'], [17.6, 'card'], [18.2, 'card'], [18.8, 'card'], [19.8, 'fail'],
  [21.5, 'successbig'], [22.4, 'count'], [24.0, 'fanfare'],
];

export function wav(buffer) {
  const ch = buffer.numberOfChannels;
  const len = buffer.length;
  const sr = buffer.sampleRate;
  const bytes = new DataView(new ArrayBuffer(44 + len * ch * 2));
  const str = (o, s) => [...s].forEach((c, i) => bytes.setUint8(o + i, c.charCodeAt(0)));
  str(0, 'RIFF');
  bytes.setUint32(4, 36 + len * ch * 2, true);
  str(8, 'WAVE');
  str(12, 'fmt ');
  bytes.setUint32(16, 16, true);
  bytes.setUint16(20, 1, true);
  bytes.setUint16(22, ch, true);
  bytes.setUint32(24, sr, true);
  bytes.setUint32(28, sr * ch * 2, true);
  bytes.setUint16(32, ch * 2, true);
  bytes.setUint16(34, 16, true);
  str(36, 'data');
  bytes.setUint32(40, len * ch * 2, true);
  const data = [...Array(ch)].map((_, c) => buffer.getChannelData(c));
  let o = 44;
  for (let i = 0; i < len; i++)
    for (let c = 0; c < ch; c++) {
      const v = Math.max(-1, Math.min(1, data[c][i]));
      bytes.setInt16(o, v < 0 ? v * 0x8000 : v * 0x7fff, true);
      o += 2;
    }
  return new Uint8Array(bytes.buffer);
}
