// The first game's script (wwwroot/hoss-first-game.js): where the focus, the finger and the arrows go, and how the timeline comes into view.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { fresh } from './fresh.mjs';

const { allBut, around, arrow, bringIntoView, focusTarget, openAt, point, route, tipOn } = await fresh('hoss-first-game.js');

const askForLessMotion = less => { globalThis.window = { matchMedia: () => ({ matches: less }) }; };

test('the timeline scrolls into view, and jumps where less motion is asked for', () => {
  const asked = [];
  const board = { scrollIntoView: how => asked.push(how) };

  askForLessMotion(false);
  bringIntoView(board);
  askForLessMotion(true);
  bringIntoView(board);
  bringIntoView(null);

  assert.deepEqual(asked, [{ block: 'center', behavior: 'smooth' }, { block: 'center', behavior: 'auto' }]);
});

test('the one thing to tap takes the focus, without a scroll', () => {
  const asked = [];
  const target = { focus: how => asked.push(how) };
  globalThis.document = { activeElement: null };

  focusTarget({ querySelector: () => target });
  globalThis.document.activeElement = target;
  focusTarget({ querySelector: () => target });
  focusTarget(null);

  assert.deepEqual(asked, [{ preventScroll: true }]);
});

// ---- Pointing at what the words are about ----

const at = (left, top, width, height) => ({ left, top, width, height, right: left + width, bottom: top + height });

test('things ringed together get one box, and what is not on the page none', () => {
  assert.deepEqual(around([at(10, 20, 30, 40), at(50, 10, 10, 10), at(0, 0, 0, 0)]), { x: 10, y: 10, w: 50, h: 50 });
  assert.equal(around([at(0, 0, 0, 0)]), null);
  assert.equal(around([]), null);
});

test('the finger comes from below, and from above where it would cover the words or leave the screen', () => {
  const words = { x: 10, y: 600, w: 370, h: 110 };
  const on = box => tipOn(box, { words, height: 844 });

  assert.equal(on({ x: 60, y: 200, w: 120, h: 120 }).down, false, 'a suit on the felt');
  assert.equal(on({ x: 160, y: 570, w: 40, h: 20 }).down, true, 'something just above the words');
  assert.equal(on({ x: 40, y: 740, w: 54, h: 76 }).down, false, 'a card in the hand: the hand may hang off it');
  assert.equal(on({ x: 40, y: 790, w: 90, h: 48 }).down, true, 'a button at the foot of the screen');
  const { x, y } = on({ x: 100, y: 200, w: 60, h: 84 });
  assert.ok(x > 100 && x < 160 && y > 200 && y < 284, 'the tip is on the card');
});

test('the screen darkens, but not over what is pointed at', () => {
  assert.equal(allBut([], 100, 50), 'path(evenodd, "M0 0h100v50h-100z")');
  assert.match(allBut([{ x: 10, y: 10, w: 40, h: 6 }], 100, 50), /^path\(evenodd, "M0 0h100v50h-100zM13 10h34a3 3 .*z"\)$/);
});

const PANEL = { x: 12, y: 620, w: 416, h: 108 };
const ends = way => [way[0], way[3]];

test('an arrow goes up from its word to the foot of the thing, and round the cards in its way', () => {
  const card = { x: 190, y: 120, w: 60, h: 84 };

  assert.deepEqual(ends(route(card, { panel: PANEL, from: 300 })), [[300, 618], [220, 213]]);
  const [start, end] = ends(route(card, { panel: PANEL, from: 300, blocked: true }));
  assert.deepEqual([start, end], [[300, 618], [259, 162]], 'in from the right, where its word is');
  assert.equal(route(card, { panel: PANEL, from: 100, blocked: true })[3][0], 181, 'or from the left');
});

test('just above the words an arrow is short and straight', () => {
  const way = route({ x: 100, y: 570, w: 50, h: 22 }, { panel: PANEL, from: 300 });

  assert.ok(way.every(([x]) => x === 125));
  assert.deepEqual(ends(way), [[125, 624], [125, 599]]);
});

test('below the words an arrow drops onto the thing, clear of NEXT', () => {
  const next = { x: 148, y: 706, w: 144, h: 44 };

  assert.deepEqual(ends(route({ x: 40, y: 760, w: 60, h: 84 }, { panel: PANEL, from: 90, next })), [[82, 716], [82, 751]]);
  const hand = { x: 60, y: 760, w: 320, h: 84 };
  assert.equal(route(hand, { panel: PANEL, from: 200, next })[0][0], 82);
  assert.equal(route(hand, { panel: PANEL, from: 240, next })[0][0], 358);
});

test('an arrow to a thing narrower than NEXT starts under the button, not on it', () => {
  const next = { x: 120, y: 700, w: 148, h: 44 };
  const start = (y, x = 190) => route({ x, y, w: 60, h: 84 }, { panel: PANEL, from: 200, next })[0][1];

  assert.equal(start(770), 748, 'under NEXT');
  assert.equal(start(850), 806, 'far enough below, the drop is as long as ever');
  assert.equal(start(770, 300), 726, 'nor is it cut short beside NEXT');
});

test('with no room under NEXT the arrow comes round to the side of the thing', () => {
  const next = { x: 120, y: 700, w: 148, h: 44 }, few = { x: 114, y: 756, w: 160, h: 70 };

  assert.deepEqual(ends(route(few, { panel: PANEL, from: 240, next })), [[320, 730], [283, 791]]);
  assert.deepEqual(ends(route(few, { panel: PANEL, from: 130, next })), [[68, 730], [105, 791]], 'the side its words are on');
  const card = { x: 170, y: 756, w: 60, h: 84 };
  assert.deepEqual(ends(route(card, { panel: PANEL, from: 240, next })), [[282, 730], [239, 798]], 'out past NEXT, which is wider than one card');
  assert.deepEqual(ends(route(card, { panel: PANEL, from: 130, next })), [[106, 730], [161, 798]]);
});

test('an arrow grows along its way, its head at the front', () => {
  const way = route({ x: 190, y: 120, w: 60, h: 84 }, { panel: PANEL, from: 300 });
  const [half, whole] = [arrow(way, .5, 6), arrow(way, 1, 6)];

  assert.deepEqual(whole.tip.map(Math.round), [220, 213]);
  assert.ok(half.tip[1] > 300 && half.tip[1] < 560);
  assert.match(whole.head, /^M220\.0 213\.0L.*z$/);
  assert.match(whole.line, /^M300\.0 618\.0L/);
});

/** A page with the pieces point() looks for: each selector's boxes. */
function page(boxes, { still = false } = {}) {
  const listeners = new Map(), frames = [];
  let now = 0;
  const element = box => ({
    hidden: null, style: { setProperty() {} }, dataset: {}, children: [], attributes: {}, getBoundingClientRect: () => box,
    toggleAttribute(name, on) { this[name] = on; }, setAttribute(name, value) { this.attributes[name] = value; },
    append(...pieces) { this.children.push(...pieces); }, replaceChildren(...pieces) { this.children = pieces; },
  });
  const [dim, rings, arrows, finger] = [element(), element(), element(), element(at(0, 0, 60, 72))];
  dim.children = [element()];
  const layer = { ...element(at(0, 0, 390, 844)), offsetWidth: 390, children: [dim, rings, arrows, finger] };
  const find = selector => (boxes[selector] ?? []).map(element);
  const words = { querySelectorAll: find };
  globalThis.document = { createElement: () => element(), createElementNS: () => element() };
  globalThis.window = { matchMedia: () => ({ matches: still }), addEventListener: (type, f) => listeners.set(type, f), removeEventListener: type => listeners.delete(type) };
  globalThis.requestAnimationFrame = f => frames.push(f);
  globalThis.cancelAnimationFrame = () => { frames.length = 0; };
  Object.defineProperty(globalThis, 'performance', { value: { now: () => (now += 100) }, configurable: true });
  const root = {
    querySelector: selector => selector === '[data-words]' ? words : layer,
    querySelectorAll: find,
  };
  const run = () => { while (frames.length) frames.shift()(); };
  return { root, layer, dim, rings, arrows, finger, listeners, frames, boxes, run };
}

const WORDS = { '[data-words]': [at(10, 600, 370, 118)], '[data-words] > button': [at(121, 690, 148, 44)], '[data-from]': [at(150, 620, 40, 24)] };
const tipOf = group => group.dataset.tip.split(' ').map(Number);

test('what the words are about is ringed, an arrow grows to it, and follows a card that lands', () => {
  const p = page({ ...WORDS, '.a': [at(100, 200, 60, 84)], '.b': [at(200, 200, 60, 84)], '.gone': [] });

  point(p.root, ['.a', '.b', '.gone'], false);

  assert.equal(p.layer.dataset.on, 'look');
  assert.deepEqual(p.rings.children.map(r => [r.hidden, r.style.left]), [[false, '98px'], [false, '198px'], [true, undefined]]);
  assert.match(p.dim.style.clipPath, /evenodd/);
  assert.equal(p.finger.hidden, true, 'the finger means tap');
  p.boxes['.a'] = [at(120, 200, 60, 84)];
  p.run();
  assert.deepEqual(tipOf(p.arrows.children[0]), [150, 293], 'at the foot of where the card ended');
  assert.deepEqual(p.arrows.children.map(a => a.hidden), [false, true], 'one arrow');
  assert.ok(p.listeners.has('resize'), 'it still follows a turned screen');

  point(p.root, [], false);
  assert.equal(p.layer.dataset.on, '');
  assert.equal(p.listeners.size, 0);
  assert.equal(p.rings.children.length + p.arrows.children.length, 0);
});

test('NEXT stays bright where it stands on the edge of the words', () => {
  const p = page({ ...WORDS, '.a': [at(100, 200, 60, 84)] }, { still: true });

  point(p.root, ['.a'], false);

  // In one path the two holes would cancel out where they meet, and darken the button.
  const holes = shade => shade.style.clipPath.match(/M(?!0 0h)/g)?.length ?? 0;
  assert.equal(holes(p.dim), 2, 'the thing and the words');
  assert.equal(holes(p.dim.children[0]), 1, 'NEXT, in a shade of its own');
  point(null, [], false);
});

test('two things each get an arrow, and with less motion they are there at once', () => {
  const p = page({ ...WORDS, '.a': [at(20, 200, 50, 70)], '.b': [at(76, 200, 50, 70)] }, { still: true });

  point(p.root, ['.a', '.b'], false);

  assert.deepEqual(p.arrows.children.map(a => tipOf(a)[0]), [45, 101]);
  point(null, [], false);
});

test('a ring opens where a label stands, and only there', () => {
  assert.equal(openAt([], { x: 100, y: 200, w: 60, h: 84 }), '');
  assert.equal(openAt([{ x: 110, y: 186, w: 40, h: 16 }], { x: 100, y: 200, w: 60, h: 84 }),
    'path(evenodd, "M-60.0 -60.0h180.0v204.0h-180.0zM18 -14h24a8 8 0 0 1 8 8v0a8 8 0 0 1 -8 8h-24a8 8 0 0 1 -8 -8v0a8 8 0 0 1 8 -8z")', 'as round as the label');
});

test('the winning card keeps its label in the light, over the ring', () => {
  const labels = (...on) => on.flatMap(o => ['.tag', '.bar', '.note', '.seat-tag'].map(l => o + l)).join(', ');
  const won = at(110, 186, 40, 16), far = at(300, 186, 40, 16);
  const p = page({ ...WORDS, '.a': [at(100, 200, 60, 84)], [labels('')]: [won, far], [labels('.a ', '.a ~ ')]: [won] }, { still: true });

  point(p.root, ['.a'], false);

  assert.equal(p.rings.children[0].style.clipPath, 'path(evenodd, "M-60.0 -60.0h184.0v208.0h-184.0zM20 -13h24a9 9 0 0 1 9 9v0a9 9 0 0 1 -9 9h-24a9 9 0 0 1 -9 -9v0a9 9 0 0 1 9 -9z")');
  assert.match(p.dim.children[0].style.clipPath, /M118 186h24a8 8 0 0 1 8 8/, 'the darkening is open over the label too, on the layer that has no hole for the card');
  point(null, [], false);
});

test('the ring round the promised tricks opens for the flag over them, which stays in the light', () => {
  const flag = '[data-testid="race-flag"]', cells = at(80, 500, 120, 20);
  globalThis.getComputedStyle = () => ({ visibility: 'visible' });
  const p = page({ ...WORDS, '.cells': [cells], [flag]: [at(168, 479, 32, 16)] }, { still: true });

  point(p.root, ['.cells'], false);
  assert.match(p.rings.children[0].style.clipPath, /evenodd/);
  assert.match(p.dim.children[0].style.clipPath, /M176 479h16/, 'bright, as the tricks are');

  point(p.root, [flag], false);
  assert.equal(p.rings.children[0].style.clipPath, '', 'round the flag itself the ring is whole');

  globalThis.getComputedStyle = () => ({ visibility: 'hidden' });
  point(p.root, ['.cells'], false);
  assert.equal(p.rings.children[0].style.clipPath, '', 'the first hand hides its flag');
  point(null, [], false);
});

test('on the mission path the finger points at the sign, clear of the words beside it', () => {
  const button = 'button[data-coach="focus"]:not(:disabled)';
  const p = page({ [button]: [at(56, 609, 270, 62)], [`${button} [data-tip]`]: [at(56, 609, 58, 62)] }, { still: true });

  point(p.root, [], true);

  const [x] = p.finger.style.translate.split(' ').map(parseFloat);
  assert.ok(x > 56 && x + 42 < 56 + 102, `the hand ends before the words: ${x}`);
  point(null, [], false);
});

test('the arrow comes to the label a card wears, never onto it', () => {
  const labels = (...on) => on.flatMap(o => ['.tag', '.bar', '.note', '.seat-tag'].map(l => o + l)).join(', ');
  const above = { ...WORDS, '[data-words]': [at(10, 20, 370, 100)], '[data-words] > button': [at(20, 90, 60, 30)], '[data-from]': [at(150, 40, 40, 24)] };
  const p = page({ ...above, '.a': [at(140, 200, 60, 84)], [labels('.a ', '.a ~ ')]: [at(150, 186, 40, 16)] }, { still: true });

  point(p.root, ['.a'], false);

  assert.deepEqual(tipOf(p.arrows.children[0]), [170, 177], 'over WON, not on it');
  point(null, [], false);
});

test('a whole hand of cards gets an arrow on each end', () => {
  const p = page({ ...WORDS, '.hand': [at(40, 760, 54, 76), at(98, 760, 54, 76), at(296, 760, 54, 76)] }, { still: true });

  point(p.root, ['.hand'], false);

  assert.deepEqual(p.arrows.children.map(a => [a.hidden, tipOf(a)[0]]), [[false, 58], [false, 332]]);
  point(null, [], false);
});

test('an arrow goes round a card on its way', () => {
  const p = page({ ...WORDS, '.top': [at(165, 80, 60, 84)], '.felt .playing-card': [at(165, 80, 60, 84), at(165, 300, 60, 84)] }, { still: true });

  point(p.root, ['.top'], false);

  assert.deepEqual(tipOf(p.arrows.children[0]), [156, 122], 'in from the side');
  point(null, [], false);
});

test('a row of cards over the felt hides what lies under it, so an arrow goes straight to it', () => {
  const row = '[data-testid="coach-ladder"] .playing-card';
  const p = page({ ...WORDS, [row]: [at(100, 80, 60, 84), at(166, 80, 60, 84)], '.felt .playing-card': [at(100, 80, 60, 84), at(140, 300, 60, 84)] }, { still: true });

  point(p.root, [row], false);

  assert.equal(p.rings.children.length, 1, 'ringed as one');
  assert.deepEqual(tipOf(p.arrows.children[0]), [163, 173], 'to its foot');
  point(null, [], false);
});

test('where the learner chooses, no finger says what to tap', () => {
  const p = page({ ...WORDS, 'button[data-coach="focus"]:not(:disabled)': [at(40, 720, 54, 76), at(110, 720, 54, 76)] }, { still: true });

  point(p.root, [], true, true);

  assert.equal(p.finger.hidden, true);
  assert.equal(p.finger.style.translate, undefined);
  point(null, [], false);
});

test('the finger goes to the thing to tap, nothing darkens, and another card the words name gets an arrow', () => {
  const [king, queen] = ['[data-testid=card-KS]', '[data-testid=card-QS]'];
  const p = page({
    ...WORDS, [king]: [at(100, 200, 60, 84)], [queen]: [at(200, 200, 60, 84)], '[data-card="KS"]:not([data-from])': [at(90, 650, 30, 24)],
    'button[data-coach="focus"]:not(:disabled)': [at(40, 720, 54, 76)],
  });

  point(p.root, [king, queen], true);
  p.run();

  assert.equal(p.layer.dataset.on, 'tap');
  assert.equal(p.dim.style.clipPath, undefined);
  assert.equal(p.rings.children.length, 2);
  assert.match(p.finger.style.translate, /^7\dpx 7\d\dpx$/);
  assert.equal(p.finger.hidden, false);
  assert.deepEqual(p.arrows.children.map(tipOf), [[130, 293]], 'the queen is not in the words');
  point(null, [], false);
  assert.equal(p.listeners.size, 0);
});

test('with nothing on the page to point at there is no arrow and no finger', () => {
  const p = page(WORDS);

  point(p.root, ['.gone'], false);
  assert.equal(p.arrows.children[0].hidden, true);
  point(p.root, [], true);
  assert.equal(p.finger.hidden, true);
  point(null, [], false);
});
