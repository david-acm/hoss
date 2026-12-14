// Hoss celebrations (Components/Celebration; docs/sound-and-haptics.md#celebrations): short, skippable special
// animations for the biggest wins, played inside the layer the component renders (over the felt, or on the game-won
// screen), so everything is clipped to it and never crosses the hand, the status line or the buttons. The Web
// Animations API on elements made here, coloured only with the theme's --hoss-* custom properties, timed by the theme's
// --hoss-motion-celebrate (every duration below is written for 1800 ms and scaled to it). The layer never takes a
// tap (pointer-events: none): a tap or key reaches the page and also skips the celebration (it fades out at once). No
// full-screen flash and nothing that blinks (WCAG 2.3.1); with reduced motion only a still seal fades in and out.
// Nothing here throws to the page.

const CROWN = 'M3 8l4.5 4L12 5l4.5 7L21 8l-2 11H5z';
const STAR = 'M12 1l2.9 8.1L23 12l-8.1 2.9L12 23l-2.9-8.1L1 12l8.1-2.9z';
const SUITS = [['♠︎', false], ['♥︎', true], ['♦︎', true], ['♣︎', false]];
const BASE = 1800;

let current = null;   // { box, done, timer }

const rnd = (a, b) => a + Math.random() * (b - a);
const reduced = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

function scaleOf(layer) {
  const token = getComputedStyle(layer).getPropertyValue('--hoss-motion-celebrate').trim();
  const ms = parseFloat(token);
  return token.endsWith('ms') && ms > 0 ? ms / BASE : 1;
}

function el(box, style, parent) {
  const e = document.createElement('div');
  Object.assign(e.style, { position: 'absolute' }, style || {});
  (parent || box).appendChild(e);
  return e;
}

function shape(box, path, size, color, parent) {
  const e = el(box, { width: size + 'px', height: size + 'px', color }, parent);
  e.innerHTML = `<svg viewBox="0 0 24 24" width="${size}" height="${size}" fill="currentColor" aria-hidden="true"><path d="${path}"/></svg>`;
  return e;
}

function card(box, { text, red }, w) {
  const c = el(box, {
    width: w + 'px', height: w * 1.4 + 'px', marginLeft: -w / 2 + 'px', marginTop: -w * 0.7 + 'px',
    background: 'var(--hoss-card-face)', border: '1px solid var(--hoss-card-edge)', borderRadius: 'var(--hoss-radius-card)',
    boxShadow: 'var(--hoss-card-shadow)', color: red ? 'var(--hoss-suit-red)' : 'var(--hoss-suit-black)',
    fontFamily: 'var(--hoss-font-rank)', fontWeight: 'var(--hoss-rank-weight)', fontSize: Math.round(w * 0.38) + 'px', lineHeight: '1',
    display: 'flex', alignItems: 'center', justifyContent: 'center', whiteSpace: 'nowrap',
  });
  c.textContent = text;
  return c;
}

// A thrown path with gravity, sampled into keyframes.
function arc(dx, dy, g, spin, steps = 8) {
  const frames = [];
  for (let i = 0; i <= steps; i++) {
    const t = i / steps;
    frames.push({
      transform: `translate(${dx * t}px, ${dy * t + g * t * t}px) rotate(${spin * t}deg)`,
      opacity: t < 0.75 ? 1 : 1 - (t - 0.75) / 0.25,
    });
  }
  return frames;
}

const COLOURS = ['var(--hoss-team-us)', 'var(--hoss-sparkle)', 'var(--hoss-primary)', 'var(--hoss-card-face)'];

// Every celebration gets (o): box (the wrapper to draw in), w, h (its size), k (the time scale), label, cards and
// anchor (the game-won headline, in the box's coordinates). Each returns its length in ms, before scaling.

function seal(o, quiet = false, delay = 0) {
  const { w, h, k } = o;
  const unit = Math.min(w, h);
  const size = Math.max(110, Math.min(unit * 0.5, 230));
  const ring = el(o.box, {
    left: w / 2 - size / 2 + 'px', top: h / 2 - size * 0.32 + 'px', width: size + 'px', height: size * 0.64 + 'px',
    display: 'flex', alignItems: 'center', justifyContent: 'center', boxSizing: 'border-box',
    background: 'var(--hoss-banner)', color: 'var(--hoss-made)', border: '4px double var(--hoss-banner-edge)',
    borderRadius: 'var(--hoss-radius-large)', boxShadow: 'var(--hoss-banner-shadow)', textAlign: 'center',
    fontFamily: 'var(--hoss-font-display)', fontSize: Math.round(size * (o.label.length > 8 ? 0.11 : 0.16)) + 'px', lineHeight: '1.1',
    textShadow: 'var(--hoss-headline-glow)', letterSpacing: '.02em',
  });
  ring.dataset.seal = 'true';
  if (o.label) ring.textContent = o.label;
  else shape(o.box, CROWN, size * 0.4, 'var(--hoss-sparkle)', ring).style.position = 'static';
  if (o.still) {
    ring.animate([{ opacity: 0 }, { opacity: 1, offset: 0.12 }, { opacity: 1, offset: 0.8 }, { opacity: 0 }], { duration: 1600 * k, fill: 'both' });
    return 1600;
  }
  if (quiet) {
    ring.animate([
      { opacity: 0, transform: 'scale(.6)' }, { opacity: 1, transform: 'scale(1.06)', offset: 0.25 },
      { opacity: 1, transform: 'scale(1)', offset: 0.35 }, { opacity: 1, transform: 'scale(1)', offset: 0.82 },
      { opacity: 0, transform: 'scale(.96)' },
    ], { duration: 1500 * k, delay: delay * k, easing: 'ease-out', fill: 'both' });
    return 1500 + delay;
  }
  ring.animate([
    { opacity: 0, transform: 'scale(2.6) rotate(-16deg)' },
    { opacity: 1, transform: 'scale(.94) rotate(-7deg)', offset: 0.2, easing: 'ease-out' },
    { opacity: 1, transform: 'scale(1.03) rotate(-8deg)', offset: 0.28 },
    { opacity: 1, transform: 'scale(1) rotate(-8deg)', offset: 0.36 },
    { opacity: 1, transform: 'scale(1) rotate(-8deg)', offset: 0.84 },
    { opacity: 0, transform: 'scale(1) rotate(-8deg)' },
  ], { duration: 1700 * k, easing: 'cubic-bezier(.55,0,.8,.3)', fill: 'both' });
  return 1700;
}

// ---- big wins, over the felt ------------------------------------------------------------------------------------------

// Seal slam: the seal drops in large and lands with a dust ring, eight stars and a small dip of the felt.
function stamp(o) {
  const { w, h, k } = o;
  const unit = Math.min(w, h);
  seal(o);
  const ring = el(o.box, { left: w / 2 + 'px', top: h / 2 + 'px', width: '10px', height: '10px', margin: '-5px',
    borderRadius: '50%', border: '3px solid var(--hoss-sparkle)' });
  ring.animate([{ transform: 'scale(1)', opacity: 0 }, { transform: 'scale(1)', opacity: 0.8, offset: 0.01 }, { transform: `scale(${unit / 9})`, opacity: 0 }],
    { duration: 700 * k, delay: 340 * k, easing: 'ease-out', fill: 'both' });
  for (let i = 0; i < 8; i++) {
    const a = (i / 8) * Math.PI * 2; const d = unit * 0.36;
    const star = shape(o.box, STAR, 14, 'var(--hoss-sparkle)');
    Object.assign(star.style, { left: w / 2 - 7 + 'px', top: h / 2 - 7 + 'px' });
    star.animate([
      { transform: 'translate(0,0) scale(0)', opacity: 0 },
      { transform: `translate(${Math.cos(a) * d}px, ${Math.sin(a) * d * 0.7}px) scale(1.2)`, opacity: 1, offset: 0.5 },
      { transform: `translate(${Math.cos(a) * d * 1.1}px, ${Math.sin(a) * d * 0.77}px) scale(.6)`, opacity: 0 },
    ], { duration: 900 * k, delay: 360 * k, easing: 'ease-out', fill: 'both' });
  }
  o.box.animate([{ transform: 'scale(1)' }, { transform: 'scale(.985)', offset: 0.5 }, { transform: 'scale(1)' }], { duration: 240 * k, delay: 330 * k });
  return 1800;
}

// Brass burst: confetti and suit glyphs burst up from your side of the felt, arc and fall.
function burst(o) {
  const { w, h, k } = o;
  const unit = Math.min(w, h);
  const from = { x: w / 2, y: h * 0.88 };
  for (let i = 0; i < 34; i++) {
    const a = rnd(-160, -20) * Math.PI / 180; const v = rnd(0.45, 0.85) * unit;
    let p;
    if (i % 5 === 0) {
      const [glyph, red] = SUITS[i % 4];
      p = el(o.box, { left: from.x + 'px', top: from.y + 'px', color: red ? 'var(--hoss-suit-red)' : 'var(--hoss-card-face)',
        fontFamily: 'var(--hoss-font)', fontSize: Math.round(unit * 0.06) + 'px', lineHeight: '1' });
      p.textContent = glyph;
    } else {
      p = el(o.box, { left: from.x + 'px', top: from.y + 'px', width: rnd(6, 10) + 'px', height: rnd(10, 16) + 'px',
        background: COLOURS[i % COLOURS.length], borderRadius: 'calc(var(--hoss-radius) / 4)' });
    }
    p.animate(arc(Math.cos(a) * v, Math.sin(a) * v, unit * 0.9, rnd(-540, 540)),
      { duration: rnd(1300, 1750) * k, delay: rnd(0, 120) * k, easing: 'cubic-bezier(.2,.6,.4,1)', fill: 'both' });
  }
  return seal(o, true, 150);
}

// Card fountain: the hand's six best cards fountain up from the centre, fan out and fall away.
function fountain(o) {
  const { w, h, k } = o;
  const unit = Math.min(w, h);
  const size = Math.max(34, unit * 0.13);
  o.cards.slice(0, 6).forEach((c, i) => {
    const e = card(o.box, c, size);
    Object.assign(e.style, { left: w / 2 + 'px', top: h / 2 + unit * 0.1 + 'px' });
    const spread = (i - 2.5) / 2.5;
    const up = -unit * rnd(0.55, 0.7);
    e.animate([
      { transform: 'translate(0,0) rotate(0) scale(.6)', opacity: 0 },
      { transform: `translate(${spread * unit * 0.18}px, ${up}px) rotate(${spread * 30}deg) scale(1)`, opacity: 1, offset: 0.35, easing: 'cubic-bezier(.2,.7,.3,1)' },
      { transform: `translate(${spread * unit * 0.32}px, ${up * 0.55}px) rotate(${spread * 22}deg) scale(1)`, opacity: 1, offset: 0.6 },
      { transform: `translate(${spread * unit * 0.48}px, ${unit * 0.35}px) rotate(${spread * 80}deg) scale(.9)`, opacity: 0, easing: 'cubic-bezier(.5,0,.8,.4)' },
    ], { duration: 1600 * k, delay: i * 55 * k, fill: 'both' });
  });
  return Math.max(1900, seal(o, true, 400));
}

// A small burst of dots after a rising trail; the dots fade, they never strobe.
function firework(o, x, y, r, colours, delay, n = 16) {
  const { k } = o;
  for (let i = 0; i < n; i++) {
    const a = (i / n) * Math.PI * 2 + rnd(-0.1, 0.1);
    const colour = colours[i % colours.length];
    const dot = el(o.box, { left: x - 3 + 'px', top: y - 3 + 'px', width: '6px', height: '6px', borderRadius: '50%',
      background: colour, boxShadow: `0 0 6px ${colour}` });
    dot.animate([
      { transform: 'translate(0,0) scale(.4)', opacity: 0 },
      { transform: 'translate(0,0) scale(1)', opacity: 1, offset: 0.05 },
      { transform: `translate(${Math.cos(a) * r}px, ${Math.sin(a) * r}px) scale(1)`, opacity: 1, offset: 0.55, easing: 'ease-in' },
      { transform: `translate(${Math.cos(a) * r * 1.1}px, ${Math.sin(a) * r * 1.1 + r * 0.35}px) scale(.5)`, opacity: 0 },
    ], { duration: 1050 * k, delay: delay * k, easing: 'cubic-bezier(.15,.8,.3,1)', fill: 'both' });
  }
  const trail = el(o.box, { left: x - 2 + 'px', top: y + r * 1.6 + 'px', width: '4px', height: '14px', borderRadius: '2px', background: colours[0] });
  trail.animate([{ transform: 'translateY(0)', opacity: 0 }, { opacity: 1, offset: 0.2 }, { transform: `translateY(${-r * 1.6}px)`, opacity: 0 }],
    { duration: 320 * k, delay: Math.max(0, delay - 320) * k, easing: 'ease-out', fill: 'both' });
}

// Team fireworks: three small bursts in your team's colour and the sparkle, staggered.
function fireworks(o) {
  const { w, h } = o;
  const unit = Math.min(w, h);
  [[0.28, 0.34, 0], [0.72, 0.3, 380], [0.5, 0.5, 760]]
    .forEach(([fx, fy, d]) => firework(o, w * fx, h * fy, unit * 0.2, ['var(--hoss-team-us)', 'var(--hoss-sparkle)'], d + 300));
  return Math.max(2000, seal(o, true, 900));
}

// Felt shine: a soft band of light sweeps across the felt, stars popping along its path.
function shine(o) {
  const { w, h, k } = o;
  const band = el(o.box, { left: '0', top: -h * 0.2 + 'px', width: w * 0.45 + 'px', height: h * 1.4 + 'px',
    background: 'linear-gradient(90deg, transparent, color-mix(in srgb, var(--hoss-sparkle) 38%, transparent), transparent)' });
  band.animate([{ transform: `translateX(${-w * 0.6}px) rotate(18deg)` }, { transform: `translateX(${w * 1.2}px) rotate(18deg)` }],
    { duration: 950 * k, easing: 'cubic-bezier(.4,0,.2,1)', fill: 'both' });
  for (let i = 0; i < 7; i++) {
    const star = shape(o.box, STAR, rnd(10, 18), 'var(--hoss-sparkle)');
    Object.assign(star.style, { left: w * (0.1 + i * 0.13) + 'px', top: h * rnd(0.15, 0.85) + 'px' });
    star.animate([
      { transform: 'scale(0) rotate(-90deg)', opacity: 0 }, { transform: 'scale(1.5) rotate(10deg)', opacity: 1, offset: 0.4 },
      { transform: 'scale(0) rotate(40deg)', opacity: 0 },
    ], { duration: 700 * k, delay: (120 + i * 110) * k, easing: 'ease-out', fill: 'both' });
  }
  return Math.max(1700, seal(o, true, 250));
}

// Crown drop: the crown, large, drops onto your side of the felt, bounces once and sheds stars.
function crown(o) {
  const { w, h, k } = o;
  const unit = Math.min(w, h);
  const size = Math.max(48, unit * 0.2);
  const at = { x: w / 2, y: h * 0.86 };
  const piece = shape(o.box, CROWN, size, 'var(--hoss-sparkle)');
  Object.assign(piece.style, { left: at.x - size / 2 + 'px', top: at.y - size + 'px' });
  piece.animate([
    { transform: `translateY(${-unit * 0.8}px) rotate(-20deg)`, opacity: 0 },
    { transform: 'translateY(0) rotate(4deg)', opacity: 1, offset: 0.3, easing: 'ease-in' },
    { transform: `translateY(${-size * 0.18}px) rotate(-2deg)`, opacity: 1, offset: 0.38, easing: 'ease-out' },
    { transform: 'translateY(0) rotate(0)', opacity: 1, offset: 0.46 },
    { transform: 'translateY(0) rotate(0)', opacity: 1, offset: 0.85 },
    { transform: 'translateY(-6px)', opacity: 0 },
  ], { duration: 1700 * k, fill: 'both' });
  for (let i = 0; i < 9; i++) {
    const a = (-170 + i * 20) * Math.PI / 180; const d = size * rnd(0.8, 1.3);
    const star = shape(o.box, STAR, 12, i % 2 ? 'var(--hoss-sparkle)' : 'var(--hoss-team-us)');
    Object.assign(star.style, { left: at.x - 6 + 'px', top: at.y - size * 0.45 + 'px' });
    star.animate([
      { transform: 'translate(0,0) scale(0)', opacity: 0 },
      { transform: `translate(${Math.cos(a) * d}px, ${Math.sin(a) * d}px) scale(1.2)`, opacity: 1, offset: 0.6 },
      { transform: `translate(${Math.cos(a) * d * 1.15}px, ${Math.sin(a) * d * 1.15}px) scale(.4)`, opacity: 0 },
    ], { duration: 800 * k, delay: 520 * k, easing: 'ease-out', fill: 'both' });
  }
  return Math.max(1800, seal(o, true, 650));
}

// ---- the game won, on the game-won screen around the headline --------------------------------------------------------

// Crown rain: crowns and stars drift down and sway.
function trophy(o) {
  const { w, h, k } = o;
  for (let i = 0; i < 22; i++) {
    const isCrown = i % 3 === 0; const size = isCrown ? rnd(18, 28) : rnd(10, 16);
    const piece = shape(o.box, isCrown ? CROWN : STAR, size, i % 4 === 1 ? 'var(--hoss-team-us)' : 'var(--hoss-sparkle)');
    Object.assign(piece.style, { left: rnd(0.04, 0.96) * w + 'px', top: '-30px' });
    const sway = rnd(-40, 40);
    piece.animate([
      { transform: 'translate(0,0) rotate(0)', opacity: 0 },
      { transform: `translate(${sway * 0.5}px, ${h * 0.3}px) rotate(${sway}deg)`, opacity: 1, offset: 0.3 },
      { transform: `translate(${-sway * 0.3}px, ${h * 0.7}px) rotate(${-sway}deg)`, opacity: 1, offset: 0.7 },
      { transform: `translate(${sway * 0.2}px, ${h + 30}px) rotate(${sway * 0.5}deg)`, opacity: 0 },
    ], { duration: rnd(1500, 2000) * k, delay: rnd(0, 400) * k, easing: 'linear', fill: 'both' });
  }
  return 2400;
}

// Victory fan: two small fans of cards spring open either side of the headline, never over it.
function fan(o) {
  const { k } = o;
  const s = o.anchor;
  const size = Math.max(30, Math.min(o.w * 0.08, 56));
  o.cards.slice(0, 6).forEach((c, i) => {
    const left = i < 3; const j = left ? i : i - 3;
    const e = card(o.box, c, size);
    Object.assign(e.style, { left: (left ? s.left - size * 0.9 : s.right + size * 0.9) + 'px', top: s.top + s.height / 2 + size * 0.2 + 'px', transformOrigin: '50% 140%' });
    const angle = (left ? -1 : 1) * (8 + j * 16);
    e.animate([
      { transform: 'translateY(30px) rotate(0) scale(.5)', opacity: 0 },
      { transform: `rotate(${angle}deg) scale(1)`, opacity: 1, offset: 0.32, easing: 'cubic-bezier(.3,1.35,.55,1)' },
      { transform: `rotate(${angle}deg) scale(1)`, opacity: 1, offset: 0.8 },
      { transform: `translateY(-14px) rotate(${angle * 1.2}deg) scale(1)`, opacity: 0 },
    ], { duration: 1900 * k, delay: j * 90 * k, fill: 'both' });
  });
  for (let i = 0; i < 6; i++) {
    const star = shape(o.box, STAR, 14, 'var(--hoss-sparkle)');
    Object.assign(star.style, { left: s.left + (i / 5) * s.width - 7 + 'px', top: Math.max(0, s.top - 18) + 'px' });
    star.animate([{ transform: 'scale(0)', opacity: 0 }, { transform: 'scale(1.3)', opacity: 1, offset: 0.5 }, { transform: 'scale(0)', opacity: 0 }],
      { duration: 800 * k, delay: (500 + i * 80) * k, fill: 'both' });
  }
  return 2300;
}

// Fireworks finale: five bursts in your team's colour, the sparkle and the primary, around the headline.
function finale(o) {
  const s = o.anchor;
  const c = { x: s.left + s.width / 2, y: s.top + s.height / 2 };
  const r = Math.max(50, Math.min(s.width, 320) * 0.32);
  const colours = ['var(--hoss-team-us)', 'var(--hoss-sparkle)', 'var(--hoss-primary)'];
  [[-1.1, -0.5, 0], [1.1, -0.6, 300], [-0.6, 0.6, 600], [0.7, 0.5, 850], [0, -1.1, 1100]].forEach(([dx, dy, d], i) =>
    firework(o, c.x + dx * r, c.y + dy * r, r * 0.55, [colours[i % 3], colours[(i + 1) % 3]], d + 300, 14));
  return 2500;
}

const ALL = { stamp, burst, fountain, fireworks, shine, crown, trophy, fan, finale };

function finish() {
  if (!current) return;
  const { box, done, timer } = current;
  current = null;
  clearTimeout(timer);
  box.remove();
  done();
}

// Any tap or key skips: the celebration fades out at once. The tap itself still reaches the page.
function skip() {
  if (!current || current.skipping) return;
  current.skipping = true;
  const mine = current;
  try {
    mine.box.getAnimations({ subtree: true }).forEach(a => a.pause());
    mine.box.animate([{ opacity: 1 }, { opacity: 0 }], { duration: 120, fill: 'forwards' }).finished
      .then(() => { if (current === mine) finish(); }, () => { if (current === mine) finish(); });
  } catch {
    finish();
  }
}

['pointerdown', 'keydown'].forEach(type => addEventListener(type, skip, { capture: true, passive: true }));

/**
 * Plays celebration `name` in `layer` (an element the page renders, clipped to the felt or the game-won hero):
 * options { label, cards: [{ text, red }], anchor (a selector inside the layer's parent: the headline) }. Resolves
 * once it is over (its time, or a tap); with reduced motion a still seal stands in for the motion.
 */
export function play(layer, name, options = {}) {
  finish();
  return new Promise(resolve => {
    try {
      const box = document.createElement('div');
      Object.assign(box.style, { position: 'absolute', inset: '0', pointerEvents: 'none' });
      layer.appendChild(box);
      const area = layer.getBoundingClientRect();
      const target = options.anchor ? layer.parentElement?.querySelector(options.anchor) : null;
      const r = target ? target.getBoundingClientRect() : area;
      const anchor = { left: r.left - area.left, top: r.top - area.top, width: r.width, height: r.height, right: r.right - area.left };
      const o = { box, w: area.width, h: area.height, k: scaleOf(layer), label: options.label ?? '', cards: options.cards ?? [], anchor, still: reduced() };
      const length = o.still || !ALL[name] ? seal(o) : ALL[name](o);
      current = { box, done: resolve, timer: setTimeout(() => finish(), length * o.k + 50) };
    } catch {
      resolve();
    }
  });
}

/** Ends whatever plays now (the page is leaving the table). */
export function stop() {
  finish();
}
