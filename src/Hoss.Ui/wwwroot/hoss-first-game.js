// The first game (Pages/Learn): each step asks for one tap, so the focus goes to that one control as it comes. A keyboard's
// Enter and a screen reader's double tap then answer the step; a finger notices nothing (no scroll, no ring).
export function focusTarget(root) {
  const target = root?.querySelector('button[data-coach="focus"]:not(:disabled)');
  if (target && document.activeElement !== target) target.focus({ preventScroll: true });
}

/** Whether the device asks for less motion: the timeline is then stepped by hand (Components/GameTimeline). */
export const reducedMotion = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

/** The timeline's board opens under its WATCH button: the page scrolls so all of it shows. */
export const bringIntoView = root => root?.scrollIntoView({ block: 'center', behavior: reducedMotion() ? 'auto' : 'smooth' });

// ---- What the words are about ----

const TAP = 'button[data-coach="focus"]:not(:disabled)';
const HAND = 62;   // how far the drawn hand reaches from its tip (Components/FirstGame/PointingHand)

/** The box round all of them, or null when none is on the page. */
export function around(boxes) {
  const seen = boxes.filter(b => b.width > 0 && b.height > 0);
  if (!seen.length) return null;
  const [x, y] = [Math.min(...seen.map(b => b.left)), Math.min(...seen.map(b => b.top))];
  return { x, y, w: Math.max(...seen.map(b => b.right)) - x, h: Math.max(...seen.map(b => b.bottom)) - y };
}

/**
 * Where the fingertip goes on the thing to tap: near its foot, so the box can still be read, coming from below; or, where the hand would
 * cover the words (or leave the screen), near its top, coming from above.
 */
export function tipOn(box, { words, height }) {
  const tall = box.h > 60;
  const x = box.x + box.w * (box.w > 150 ? .5 : .62);
  const y = box.y + box.h - (tall ? box.h * .3 : box.h * .25);
  const foot = words && box.y + box.h <= words.y + 1 ? words.y : height;
  return y + HAND > foot + (tall ? 30 : 0) ? { x, y: box.y + box.h * (tall ? .3 : .25), down: true } : { x, y, down: false };
}

const rounded = ({ x, y, w, h }, r) =>
  `M${x + r} ${y}h${w - 2 * r}a${r} ${r} 0 0 1 ${r} ${r}v${h - 2 * r}a${r} ${r} 0 0 1 ${-r} ${r}h${2 * r - w}a${r} ${r} 0 0 1 ${-r} ${-r}v${2 * r - h}a${r} ${r} 0 0 1 ${r} ${-r}z`;

/** The whole screen but the boxes, as a path: what is darkened. */
export const allBut = (boxes, width, height) =>
  `path(evenodd, "M0 0h${width}v${height}h${-width}z${boxes.map(b => rounded(b, b.r ?? Math.min(8, b.w / 2, b.h / 2))).join('')}")`;

const wider = (b, by) => ({ x: b.x - by, y: b.y - by, w: b.w + 2 * by, h: b.h + 2 * by });

// ---- The arrows ----

const clamp = (v, low, high) => Math.min(Math.max(v, low), high);

/**
 * An arrow's way from the words to a thing, as a curve's four points: out of the words' panel beside the word at `from`, to the
 * thing's edge. `blocked`: other cards lie on the straight way, so it goes round them and comes in from the side. `next` is the
 * button on the panel's lower edge, which it keeps clear of; `scale` the table's size against a phone's.
 */
export function route(box, { panel, from, next, blocked, scale = 1 }) {
  const middle = box.x + box.w / 2, foot = box.y + box.h;
  if (box.y > panel.y + panel.h - 20) {
    // Below the words there is only a short drop, straight onto the thing.
    let x = clamp(from, box.x + Math.min(18, box.w / 2), box.x + box.w - Math.min(18, box.w / 2));
    if (next && x > next.x - 14 && x < next.x + next.w + 14 && box.w > next.w) x = from < next.x + next.w / 2 ? box.x + 22 : box.x + box.w - 22;
    // From under NEXT where that hangs over the thing; with no room there, round to its side.
    const under = next && x > next.x - 14 && x < next.x + next.w + 14 ? next.y + next.h + 4 : 0;
    if (under > box.y - 22) {
      const side = from < middle ? -1 : 1, edge = middle + side * box.w / 2, y = box.y + box.h / 2;
      const out = side < 0 ? Math.min(edge - 46, next.x - 14) : Math.max(edge + 46, next.x + next.w + 14);   // NEXT may be the wider one
      return [[out, panel.y + panel.h + 2], [out, y - 10], [edge + side * 34, y], [edge + side * 9, y]];
    }
    const start = Math.max(box.y - 44, under), drop = box.y - 9 - start;
    return [[x, start], [x, start + drop * .3], [x, start + drop * .7], [x, box.y - 9]];
  }
  const top = panel.y - 2, gap = top - foot;
  if (gap < 70 * scale) return [[middle, top + 6], [middle, top], [middle, foot + 14], [middle, foot + 7]];
  if (!blocked) return [[from, top], [from, top - gap * .55], [middle, foot + gap * .5], [middle, foot + 9]];
  const side = from < panel.x + panel.w / 2 ? -1 : 1, out = panel.x + panel.w / 2 + side * 150 * scale, y = box.y + box.h / 2;
  return [[from, top], [out, top - 60 * scale], [out + side * 10, y], [middle + side * (box.w / 2 + 9), y]];
}

const along = (p, t) => [0, 1].map(i =>
  (1 - t) ** 3 * p[0][i] + 3 * (1 - t) ** 2 * t * p[1][i] + 3 * (1 - t) * t * t * p[2][i] + t ** 3 * p[3][i]);

/** The arrow drawn as far as `grown` (0 to 1) of its way: its line and its head as SVG paths, and where its tip is. */
export function arrow(way, grown, width) {
  const steps = 40, points = Array.from({ length: steps + 1 }, (_, i) => along(way, i / steps * grown));
  const tip = points[steps], before = points[steps - 3], head = width * 2.9;
  const angle = Math.atan2(tip[1] - before[1], tip[0] - before[0]);
  const back = (turn, length) => `${(tip[0] - Math.cos(angle + turn) * length).toFixed(1)} ${(tip[1] - Math.sin(angle + turn) * length).toFixed(1)}`;
  const line = points.filter(([x, y]) => Math.hypot(x - tip[0], y - tip[1]) > head * .8).map(([x, y]) => `${x.toFixed(1)} ${y.toFixed(1)}`);
  return { line: `M${[...line, back(0, head * .8)].join('L')}`, head: `M${tip.map(v => v.toFixed(1)).join(' ')}L${back(-.5, head)}L${back(.5, head)}z`, tip };
}

/** One arrow's pieces: the line's dark edge, the head (with an edge of its own), the line. */
function arrowPieces() {
  const make = (name, kind) => {
    const piece = document.createElementNS('http://www.w3.org/2000/svg', name);
    if (kind) piece.setAttribute('class', kind);
    return piece;
  };
  const group = make('g');
  group.append(make('path', 'edge'), make('path', 'head'), make('path', 'line'));
  return group;
}

/** Eased from 0 to 1 between two times. */
const between = (now, from, to) => { const t = clamp((now - from) / (to - from), 0, 1); return t < .5 ? 2 * t * t : 1 - 2 * (1 - t) ** 2; };

// ---- The labels ----

/** What a card or a seat wears: WON, HIGH BID, a bar's R or L, PARTNER HAS IT, a seat's bid. */
const LABELS = ['.tag', '.bar', '.note', '.seat-tag'];

/** The bid's flag over the race: it stands out of the cells, so a ring round those opens for it, and it stays in the light with them. */
const FLAG = '[data-testid="race-flag"]';

const meet = (a, b) => a.x < b.x + b.w && a.x + a.w > b.x && a.y < b.y + b.h && a.y + a.h > b.y;

/** The first hand's flag is there, and not to be seen (Pages/Learn). */
const seen = e => getComputedStyle(e).visibility !== 'hidden';

/** A label, as round at its ends as it is drawn. */
const pill = label => ({ ...label, r: Math.min(label.w, label.h) / 2 });

/** A ring's shape round `box`, open where `labels` stand, its glow with it: a clip in the ring's own pixels. */
export function openAt(labels, box) {
  if (!labels.length) return '';
  const far = 60, rect = (x, y, w, h) => `M${x.toFixed(1)} ${y.toFixed(1)}h${w.toFixed(1)}v${h.toFixed(1)}h${(-w).toFixed(1)}z`;
  return `path(evenodd, "${rect(-far, -far, box.w + 2 * far, box.h + 2 * far)}${labels.map(l => rounded({ ...l, x: l.x - box.x, y: l.y - box.y }, pill(l).r)).join('')}")`;
}

let letGo = () => {};

/**
 * Points at what a step is about: `looks` are selectors, each ringed. An arrow means look: it grows from the underlined words to
 * the first of them (to both, of two; to both ends of a whole hand of cards), and the rest of the screen darkens. The finger means tap: with `tap` it goes to the thing
 * to tap, which has a glow of its own, and only another card that the words name gets an arrow. Nothing to point at takes it all away.
 * With `choose` there is more than one thing to tap: no finger, so the learner decides.
 * The cards may still be landing, so it all follows them for a moment, and again when the screen turns.
 */
export function point(root, looks, tap, choose = false) {
  letGo();
  letGo = () => {};
  const layer = root?.querySelector('[data-testid="learn-pointing"]');
  if (!layer) return;
  const [dim, rings, arrows, finger] = layer.children;
  layer.dataset.on = tap ? 'tap' : looks.length ? 'look' : '';
  rings.replaceChildren(...looks.map(() => document.createElement('i')));
  arrows.replaceChildren();
  finger.toggleAttribute('hidden', !tap || choose);
  if (!layer.dataset.on) return;

  const words = root.querySelector('[data-words]');
  // Which look gets an arrow, and the words it comes from.
  const chip = selector => { const card = /card-(\w+)/.exec(selector)?.[1]; return card && `[data-card="${card}"]:not([data-from])`; };
  const pointed = tap
    ? looks.map((look, i) => ({ i, start: chip(look) })).filter(a => a.start && words?.querySelectorAll(a.start).length)
    : [0, 1].map(nth => ({ i: looks.length === 2 ? nth : 0, start: '[data-from]', other: looks.length !== 2 && nth === 1 }));
  arrows.replaceChildren(...pointed.map(arrowPieces));

  const still = reducedMotion(), began = performance.now();
  let [frame, tip] = [0, ''];
  const place = () => {
    // The layer covers the screen; its own size says what a pixel is worth where the page is zoomed.
    const own = layer.getBoundingClientRect(), k = (layer.offsetWidth || own.width) / (own.width || 1);
    const here = box => box && { x: (box.x - own.left) * k, y: (box.y - own.top) * k, w: box.w * k, h: box.h * k };
    const each = (where, selector) => [...where.querySelectorAll(selector)].map(e => e.getBoundingClientRect());
    const find = (where, selector) => here(around(each(where, selector)));
    const [width, height] = [own.width * k, own.height * k];
    const boxes = looks.map(selector => find(root, selector));
    const panel = find(root, '[data-words]'), next = find(root, '[data-words] > button');
    // A label lies over the ring's border, never under it: the ring opens there, and what is pointed at keeps its own in the light.
    const labelsOf = (...on) => each(root, on.flatMap(o => LABELS.map(l => o + l)).join(', ')).filter(b => b.width).map(b => here(around([b])));
    const labels = labelsOf(''), flags = [...root.querySelectorAll(FLAG)].filter(seen).map(e => here(around([e.getBoundingClientRect()]))).filter(Boolean);
    const worn = looks.map(() => []);
    boxes.forEach((box, i) => {
      const ring = rings.children[i];
      ring.hidden = !box;
      if (!box) return;
      const round = wider(box, 2), flag = flags.filter(f => meet(f, wider(round, 6)) && f.y < box.y), near = [...labels.filter(l => meet(l, wider(round, 6))), ...flag];
      Object.assign(ring.style, { left: `${round.x}px`, top: `${round.y}px`, width: `${round.w}px`, height: `${round.h}px`, clipPath: openAt(near.map(l => wider(l, 1)), round) });
      worn[i] = [...labelsOf(`${looks[i]} `, `${looks[i]} ~ `), ...flag];
    });
    if (!tap) {
      dim.style.clipPath = allBut([...boxes.filter(Boolean).map(b => wider(b, 2)), panel && wider(panel, 3)].filter(Boolean), width, height);
      // NEXT stands across the words' edge, and a label across its card's: in the same path the two holes would cancel out where they meet, and darken it.
      dim.children[0].style.clipPath = allBut([...next ? [wider(next, 6)] : [], ...worn.flat().map(pill)], width, height);
    }

    const scale = panel ? clamp(panel.w / 416, .85, 1.6) : 1, ladder = each(root, '[data-testid="coach-ladder"] .playing-card');
    // A row of cards laid over the felt hides the trick under it: nothing there is in an arrow's way.
    const cards = (ladder.length ? ladder : each(root, '.felt .playing-card')).map(b => here(around([b]))).filter(Boolean);
    pointed.forEach(({ i, start, other }, nth) => {
      const group = arrows.children[nth], box = boxes[i], word = panel && find(words, start);
      // One arrow on a row of cards would mean the card it lands on; one on each end means them all.
      const row = !tap && looks.length !== 2 && box && next && box.w > next.w && box.y > panel.y + panel.h - 20;
      const grown = still ? 1 : between(performance.now(), began + 240 + (tap ? 300 : 0), began + 740 + (tap ? 300 : 0));
      const shown = box && word && grown && (row || !other);
      group.toggleAttribute('hidden', !shown);
      if (!shown) return;
      const middle = box.x + box.w / 2;
      const blocked = cards.some(c => c.y > box.y + box.h - 4 && c.y < panel.y && c.x < middle + 6 && c.x + c.w > middle - 6);
      const from = row ? box.x + (other ? box.w : 0) : word.x + word.w / 2 + (looks.length === 2 && !tap ? (nth ? 14 : -14) : 0);
      // It comes to the label that a thing wears, not onto it.
      const [crown, base] = [Math.min(box.y, ...worn[i].map(l => l.y)), Math.max(box.y + box.h, ...worn[i].map(l => l.y + l.h))];
      const { line, head, tip } = arrow(route({ ...box, y: crown, h: base - crown }, { panel, from, next, blocked, scale }), grown, (tap ? 4.5 : 6) * Math.min(scale, 1.3));
      const [edge, top, shaft] = group.children;
      edge.setAttribute('d', line);
      top.setAttribute('d', head);
      shaft.setAttribute('d', line);
      group.style.setProperty('--width', `${(tap ? 4.5 : 6) * Math.min(scale, 1.3)}px`);
      group.dataset.tip = tip.map(Math.round).join(' ');
    });

    if (!tap || choose) return;
    const target = find(root, `${TAP} [data-tip]`) ?? find(root, TAP);
    finger.toggleAttribute('hidden', !target);
    if (!target) return;
    const { x, y, down } = tipOn(target, { words: panel, height });
    const at = `${Math.round(x)}px ${Math.round(y)}px`;
    if (at === tip) return;
    if (!tip) {
      // It sets off from the underlined words.
      const start = words && (find(words, '[data-from]') ?? panel);
      if (start) {
        finger.style.transition = 'none';
        finger.style.translate = `${Math.round(start.x + start.w / 2)}px ${Math.round(start.y + start.h)}px`;
        finger.getBoundingClientRect();
        finger.style.transition = '';
      }
    }
    tip = at;
    finger.style.translate = at;
    finger.toggleAttribute('data-down', down);
  };

  const follow = () => {
    place();
    if (performance.now() < began + 1500) frame = requestAnimationFrame(follow);
  };
  follow();
  window.addEventListener('resize', place);
  window.addEventListener('scroll', place, true);   // the mission path scrolls on a short screen
  letGo = () => {
    cancelAnimationFrame(frame);
    window.removeEventListener('resize', place);
    window.removeEventListener('scroll', place, true);
  };
}
