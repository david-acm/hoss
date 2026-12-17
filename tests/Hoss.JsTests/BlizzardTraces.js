// Made-up phone readings for blizzard.test.mjs: what an iPhone reports (about 60 a second, a little noise) while it is
// handled in a few everyday ways and while it is shaken on purpose. Each sample has the tilt as the page reads it (beta:
// forward and back, gamma: across; degrees) and the motion (acceleration without gravity, m/s², per device axis; and the
// rotation rate, degrees a second, around each axis: alpha the screen's normal, beta across, gamma lengthwise).
//
// Every trace is built from how the phone moves: angles over time, the rate is their slope, and the acceleration is
// that of where the phone is (a hand's sway, a step's bounce, the arc a wrist's twist swings it through). A trace
// starts with half a second held still, so the page has found how the phone is held. `shake: true` traces are a person
// asking for the blizzard: they must start it within 2 s of `from`; the others must never start it.
//
// A plain script (no module): it sets blizzardTraces() on its scope (blizzard.test.mjs runs it in a vm context).
(function (scope) {
  const hz = 60;
  const rad = Math.PI / 180;

  // Seeded noise, the same on every run (mulberry32).
  function noise(seed) {
    let a = seed >>> 0;
    return () => {
      a = (a + 0x6d2b79f5) >>> 0;
      let t = a;
      t = Math.imul(t ^ (t >>> 15), t | 1);
      t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
      return ((t ^ (t >>> 14)) >>> 0) / 4294967296 * 2 - 1;
    };
  }

  // A smooth step from 0 to 1 over [0, 1] (raised cosine): how a hand starts and stops a move.
  const ease = u => (u <= 0 ? 0 : u >= 1 ? 1 : (1 - Math.cos(Math.PI * u)) / 2);

  // Samples `ms` long from `pose(t)` = { beta, gamma, alpha, x, y, z } (degrees, and the phone's place in metres): the
  // rates and accelerations are the pose's own slopes, then a little sensor noise is added.
  function sample(seed, ms, pose) {
    const rnd = noise(seed);
    const d = 1;   // ms, for the slopes
    const out = [];
    for (let i = 0, t = 0; t <= ms; i++, t = Math.round(i * 1000 / hz)) {
      const p = pose(t), p1 = pose(t + d), p0 = pose(t - d);
      const slope = k => (p1[k] - p0[k]) / (2 * d) * 1000;                       // per second
      const bend = k => (p1[k] - 2 * p[k] + p0[k]) / (d * d) * 1e6;               // per second²
      out.push({
        t,
        beta: p.beta + rnd() * 0.15, gamma: p.gamma + rnd() * 0.15, alpha: p.alpha,
        acceleration: { x: bend('x') + rnd() * 0.15, y: bend('y') + rnd() * 0.15, z: bend('z') + rnd() * 0.15 },
        rotationRate: { alpha: slope('alpha') + rnd() * 2, beta: slope('beta') + rnd() * 2, gamma: slope('gamma') + rnd() * 2 },
      });
    }
    return out;
  }

  // The way a phone is held to read it: leaning back 40°, level across, still.
  const held = { beta: 40, gamma: 0, alpha: 0, x: 0, y: 0, z: 0 };
  const at = (extra) => ({ ...held, ...extra });
  const wave = (t, hzOf, amp, phase = 0) => amp * Math.sin(2 * Math.PI * hzOf * t / 1000 + phase);
  // A hand starts and stops a shake over a few tenths of a second (no sudden jerk): 0 before `from`, 1 between, 0 after `to`.
  const fade = (t, from, to) => ease((t - from) / 150) * (1 - ease((t - to + 150) / 150));

  // A wrist's twist swings the phone through an arc about 8 cm from the wrist.
  const arm = 0.08;

  // A brisk tilt over and back, `deg` degrees each way in `ms`, `count` times, from `from` (u: the moves made so far).
  const tilts = (t, from, deg, ms, count) => {
    const u = (t - from) / ms;
    if (t < from) return 0;
    if (u >= count) return count % 2 ? deg : 0;
    return deg * (Math.floor(u) % 2 === 0 ? ease(u % 1) : 1 - ease(u % 1));
  };

  const traces = [
    // Asking for the blizzard: a firm shake, back and forth, for a second and a half. Calmer since build 64 (the owner:
    // "too sensitive"): the wrist turns ±12° or more at 3 a second (about 225°/s at the turn's middle), or the hand moves
    // the phone ±4 cm at 3.5 a second (about 19 m/s² at each end).
    {
      name: 'a firm shake of the wrist, ±12° across, 3 a second',
      shake: true, from: 500,
      samples: sample(2, 3000, t => {
        const g = wave(t - 500, 3, 12) * fade(t, 500, 2000);
        return at({ gamma: g, x: arm * g * rad });
      }),
    },
    {
      name: 'a big shake of the wrist, ±20° across, 4 a second',
      shake: true, from: 500,
      samples: sample(1, 3000, t => {
        const g = wave(t - 500, 4, 20) * fade(t, 500, 2000);
        return at({ gamma: g, x: arm * g * rad });
      }),
    },
    {
      name: 'a firm shake forward and back, ±12°, 3 a second',
      shake: true, from: 500,
      samples: sample(3, 3000, t => {
        const b = wave(t - 500, 3, 12) * fade(t, 500, 2000);
        return at({ beta: 40 + b, z: arm * b * rad });
      }),
    },
    {
      name: 'a firm jiggle side to side, ±4 cm, 3.5 a second (the hand moves, the phone hardly turns)',
      shake: true, from: 500,
      samples: sample(4, 3000, t => {
        const s = Math.sin(2 * Math.PI * 3.5 * (t - 500) / 1000) * fade(t, 500, 2000);
        return at({ x: 0.04 * s, gamma: 2 * s });
      }),
    },

    // Everyday handling, and gentle moves that only lean the snow: never a blizzard.
    {
      name: 'a gentle wiggle of the wrist, ±7° across, 3 a second',
      shake: false,
      samples: sample(21, 3000, t => {
        const g = wave(t - 500, 3, 7) * fade(t, 500, 2000);
        return at({ gamma: g, x: arm * g * rad });
      }),
    },
    {
      name: 'a gentle jiggle side to side, ±3 cm, 3 a second',
      shake: false,
      samples: sample(22, 3000, t => {
        const s = Math.sin(2 * Math.PI * 3 * (t - 500) / 1000) * fade(t, 500, 2000);
        return at({ x: 0.03 * s, gamma: 2 * s });
      }),
    },
    {
      name: 'brisk tilts left and right, 20° in a quarter second, six times',
      shake: false,
      samples: sample(5, 3500, t => {
        const g = tilts(t, 500, 20, 250, 6);
        return at({ gamma: g, x: arm * g * rad });
      }),
    },
    {
      name: 'brisk tilts forward and back, 20° in a quarter second, six times',
      shake: false,
      samples: sample(6, 3500, t => {
        const b = tilts(t, 500, 20, 250, 6);
        return at({ beta: 40 + b, z: arm * b * rad });
      }),
    },
    {
      name: 'reading the screen for ten seconds',
      shake: false,
      samples: sample(11, 10000, t => at({
        beta: 40 + wave(t, 0.1, 3) + wave(t, 0.7, 0.5), gamma: wave(t, 0.13, 2, 1) + wave(t, 0.9, 0.4),
        x: wave(t, 0.5, 0.002), y: wave(t, 0.7, 0.002),
      })),
    },
    {
      name: 'walking while reading, two steps a second',
      shake: false,
      samples: sample(12, 10000, t => at({
        beta: 40 + wave(t, 2, 4), gamma: wave(t, 1, 3),
        y: wave(t, 2, 0.02) + wave(t, 4, 0.0025), x: wave(t, 1, 0.012),   // a step's bounce (±3.2 m/s²), the sway
      })),
    },
    {
      name: 'walking briskly while reading, three steps a second',
      shake: false,
      samples: sample(17, 10000, t => at({
        beta: 40 + wave(t, 3, 5), gamma: wave(t, 1.5, 4),
        y: wave(t, 3, 0.022) + wave(t, 6, 0.003), x: wave(t, 1.5, 0.02),   // a firmer bounce (about ±8 m/s² at most), the sway
      })),
    },
    {
      name: 'picking the phone up from the table to read it',
      shake: false,
      samples: sample(13, 4000, t => {
        const u = ease((t - 500) / 700);
        return at({ beta: 40 * u, z: 0.25 * u });
      }),
    },
    {
      name: 'putting the phone down on the table (a knock as it lands)',
      shake: false,
      samples: sample(14, 3000, t => {
        const u = ease((t - 500) / 600);
        // Lowered 25 cm, then the table stops it: a sharp knock and a short ring, all within a twentieth of a second.
        const land = 1100;
        const knock = t >= land && t < land + 50 ? 0.0004 * Math.exp(-(t - land) / 12) * Math.sin((t - land) / 4) : 0;
        return at({ beta: 40 * (1 - u), z: -0.25 * u + knock });
      }),
    },
    {
      name: 'turning round to look behind, and back',
      shake: false,
      samples: sample(15, 5000, t => {
        // The phone, 35 cm in front of the body, swings round with it.
        const there = ease((t - 500) / 1200), back = ease((t - 2500) / 1200);
        const turn = 180 * (there - back);
        return at({ alpha: turn, gamma: 3 * (there - back), x: 0.35 * Math.sin(turn * rad), z: 0.35 * (1 - Math.cos(turn * rad)) });
      }),
    },
    {
      name: 'tilting slowly all the way over and back, again and again',
      shake: false,
      samples: sample(16, 12500, t => {
        const g = wave(t - 500, 0.25, 25) * fade(t, 500, 1e9);
        return at({ gamma: g, x: arm * g * rad });
      }),
    },
  ];

  scope.blizzardTraces = () => traces;
})(typeof window !== 'undefined' ? window : globalThis);
