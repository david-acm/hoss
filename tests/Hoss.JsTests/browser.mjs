// A fake page for Hoss.Ui's scripts under plain Node: the globals they reach for (window, document, navigator,
// matchMedia, timers, performance, requestAnimationFrame, AudioContext, fetch), all on one fake clock that only moves
// when a test moves it. No real timer, no sleep: a test calls browser(), imports a fresh copy of the script (fresh.mjs),
// then taps, hides, moves the clock and reads what happened.

/** Listeners by event type, as addEventListener keeps them. */
class Listeners {
  constructor() {
    this.byType = new Map();
  }
  add(type, listener) {
    if (!this.byType.has(type)) this.byType.set(type, new Set());
    this.byType.get(type).add(listener);
  }
  remove(type, listener) {
    this.byType.get(type)?.delete(listener);
  }
  count(type) {
    return this.byType.get(type)?.size ?? 0;
  }
  fire(type, event = {}) {
    for (const listener of [...(this.byType.get(type) ?? [])]) listener({ type, ...event });
  }
}

/** The page's clock: timers and animation frames run only when advance() passes their time. */
export class Clock {
  constructor() {
    this.now = 0;
    this.timers = new Map();   // id -> { at, fn }
    this.frames = new Map();   // id -> fn
    this.next = 1;
  }
  setTimeout(fn, ms = 0) {
    const id = this.next++;
    this.timers.set(id, { at: this.now + Math.max(0, +ms || 0), fn });
    return id;
  }
  clearTimeout(id) {
    this.timers.delete(id);
  }
  requestAnimationFrame(fn) {
    const id = this.next++;
    this.frames.set(id, fn);
    return id;
  }
  cancelAnimationFrame(id) {
    this.frames.delete(id);
  }
  /** Moves time on by `ms`, running each timer when its time comes, in order. */
  advance(ms) {
    const end = this.now + ms;
    for (;;) {
      let due = null;
      for (const [id, timer] of this.timers) if (timer.at <= end && (!due || timer.at < due[1].at)) due = [id, timer];
      if (!due) break;
      this.timers.delete(due[0]);
      this.now = due[1].at;
      due[1].fn();
    }
    this.now = end;
  }
  /** One animation frame `ms` after the last: time moves on, then every frame callback waiting runs. */
  frame(ms = 16) {
    this.advance(ms);
    const waiting = [...this.frames.values()];
    this.frames.clear();
    waiting.forEach(fn => fn(this.now));
  }
  /** How many timers wait. */
  get pending() {
    return this.timers.size;
  }
}

/** An AudioParam that keeps its value and the automation it was given. */
class Param {
  constructor(value = 1) {
    this.value = value;
    this.events = [];
  }
  setValueAtTime(value, at) {
    this.value = value;
    this.events.push(['set', value, at]);
    return this;
  }
  linearRampToValueAtTime(value, at) {
    this.events.push(['linear', value, at]);
    return this;
  }
  exponentialRampToValueAtTime(value, at) {
    if (!(value > 0)) throw new RangeError('an exponential ramp needs a positive value');
    this.events.push(['exponential', value, at]);
    return this;
  }
  setTargetAtTime(value, at, constant) {
    this.events.push(['target', value, at, constant]);
    return this;
  }
  cancelScheduledValues(at) {
    this.events.push(['cancel', at]);
    return this;
  }
}

/** A Web Audio node: the params the scripts use, connect/disconnect, start/stop (recorded). */
class Node {
  constructor(ctx, kind) {
    this.ctx = ctx;
    this.kind = kind;
    for (const name of ['gain', 'frequency', 'Q', 'detune', 'playbackRate']) this[name] = new Param(name === 'frequency' ? 440 : name === 'detune' ? 0 : 1);
    this.outputs = [];
    this.started = null;
    this.stopped = null;
    if (kind === 'source') Object.assign(this, { buffer: null, loop: false, loopStart: 0, loopEnd: 0 });
  }
  connect(to) {
    this.outputs.push(to);
    return to;
  }
  disconnect() {
    this.outputs = [];
  }
  start(at = 0, offset = 0) {
    this.started = { at, offset };
    this.ctx.started.push(this);
  }
  stop(at = 0) {
    this.stopped = at;
  }
  setPeriodicWave() {}
  /** Ends the source now, as the end of its buffer would. */
  end() {
    this.onended?.();
  }
}

/** A fake AudioContext on the page's clock; `audio` (the page's audio settings) says how it behaves. */
function audioContextClass(clock, audio) {
  return class AudioContext {
    constructor() {
      this.sampleRate = 8000;
      this.state = audio.activated() ? 'running' : 'suspended';
      this.destination = { kind: 'destination' };
      this.listeners = new Listeners();
      this.started = [];
      this.origin = clock.now;
      this.frozenAt = null;
      this.closed = false;
      this.resumes = 0;
      audio.made.push(this);
    }
    get currentTime() {
      return this.frozenAt ?? (clock.now - this.origin) / 1000;
    }
    /** As iOS can leave it after the app was in the background: its clock stopped while it says it is running. */
    freeze() {
      this.frozenAt = this.currentTime;
    }
    addEventListener(type, listener) {
      this.listeners.add(type, listener);
    }
    removeEventListener(type, listener) {
      this.listeners.remove(type, listener);
    }
    setState(state) {
      this.state = state;
      this.listeners.fire('statechange');
    }
    resume() {
      this.resumes++;
      if (audio.stuck) return new Promise(() => {});   // iOS: a resume that never settles
      return Promise.resolve().then(() => {
        if (this.state !== 'closed' && this.state !== 'running' && audio.activated()) this.setState('running');
      });
    }
    suspend() {
      this.setState('suspended');
      return Promise.resolve();
    }
    close() {
      this.closed = true;
      this.setState('closed');
      return Promise.resolve();
    }
    createGain() { return new Node(this, 'gain'); }
    createOscillator() { return new Node(this, 'oscillator'); }
    createBiquadFilter() { return new Node(this, 'filter'); }
    createBufferSource() { return new Node(this, 'source'); }
    createPeriodicWave() { return {}; }
    createBuffer(channels, length, rate) {
      const data = new Float32Array(length);
      return { length, sampleRate: rate, duration: length / rate, numberOfChannels: channels, getChannelData: () => data };
    }
    decodeAudioData(data, ok, fail) {
      const decoded = audio.decode(data);
      decoded.then(ok, fail);
      return decoded;
    }
  };
}

/**
 * Sets up the fake page and returns its handles. Options: `coarse` (a touch screen: navigator.vibrate is used),
 * `reducedMotion`, `vibrate` (false: no navigator.vibrate at all, as on iOS), `opus` (the browser plays Opus).
 */
export function browser({ coarse = true, reducedMotion = false, vibrate = true, opus = true, width = 1000, height = 800 } = {}) {
  const clock = new Clock();
  const page = new Listeners();
  const doc = new Listeners();
  const vibrations = [];
  const fetched = [];
  const audio = {
    made: [],
    stuck: false,
    activated: () => activation.hasBeenActive,
    durations: {},    // file name -> seconds the decoded buffer lasts
    missing: new Set(),   // file names that answer 404
    decode: data => Promise.resolve({ duration: audio.durations[data.name] ?? 60, name: data.name }),
  };
  const activation = { hasBeenActive: false };
  const media = { '(pointer: coarse)': coarse, '(prefers-reduced-motion: reduce)': reducedMotion };

  const document = {
    hidden: false,
    addEventListener: (type, listener) => doc.add(type, listener),
    removeEventListener: (type, listener) => doc.remove(type, listener),
    createElement: () => ({ canPlayType: type => (opus && type.includes('opus') ? 'probably' : '') }),
  };
  const navigator = {
    userActivation: activation,
    ...(vibrate ? { vibrate: pattern => (vibrations.push({ at: clock.now, pattern }), true) } : {}),
  };
  const globals = {
    window: globalThis,
    document,
    navigator,
    addEventListener: (type, listener) => page.add(type, listener),
    removeEventListener: (type, listener) => page.remove(type, listener),
    matchMedia: query => ({ matches: !!media[query] }),
    setTimeout: (fn, ms) => clock.setTimeout(fn, ms),
    clearTimeout: id => clock.clearTimeout(id),
    requestAnimationFrame: fn => clock.requestAnimationFrame(fn),
    cancelAnimationFrame: id => clock.cancelAnimationFrame(id),
    performance: { now: () => clock.now },
    innerWidth: width,
    innerHeight: height,
    AudioContext: audioContextClass(clock, audio),
    webkitAudioContext: undefined,
    fetch: async url => {
      const name = String(url).split('/').pop();
      fetched.push(name);
      return audio.missing.has(name)
        ? { ok: false, arrayBuffer: async () => ({ name }) }
        : { ok: true, arrayBuffer: async () => ({ name }) };
    },
    Element: class Element {},
    DeviceOrientationEvent: undefined,
  };
  for (const [name, value] of Object.entries(globals)) {
    Object.defineProperty(globalThis, name, { value, configurable: true, writable: true });
  }

  return {
    clock,
    page,
    document: doc,
    vibrations,
    fetched,
    audio,
    media,
    /** The player's tap (pointerdown + touchend, as a phone sends): the page has had a gesture from now on. */
    tap(target) {
      activation.hasBeenActive = true;
      page.fire('pointerdown', { target, pointerType: 'touch' });
      page.fire('pointerup', { target, pointerType: 'touch' });
      page.fire('touchend', { target });
    },
    key() {
      activation.hasBeenActive = true;
      page.fire('keydown', { key: 'a' });
    },
    hide() {
      document.hidden = true;
      doc.fire('visibilitychange');
    },
    show() {
      document.hidden = false;
      doc.fire('visibilitychange');
    },
    /** Lets every promise that can settle now settle (no time passes). */
    async settle(rounds = 20) {
      for (let i = 0; i < rounds; i++) await new Promise(resolve => setImmediate(resolve));
    },
  };
}
