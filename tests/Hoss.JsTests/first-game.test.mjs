// The first game's script (wwwroot/hoss-first-game.js): where the focus and the finger go, and how the timeline comes into view.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { fresh } from './fresh.mjs';

const { allBut, around, bringIntoView, focusTarget, point, tipOn } = await fresh('hoss-first-game.js');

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

  assert.equal(on({ x: 160, y: 80, w: 80, h: 40 }).down, false, 'a seat at the top');
  assert.equal(on({ x: 160, y: 570, w: 40, h: 20 }).down, true, 'the score bar, just above the words');
  assert.equal(on({ x: 40, y: 740, w: 54, h: 76 }).down, false, 'a card in the hand: the hand may hang off it');
  assert.equal(on({ x: 40, y: 790, w: 90, h: 48 }).down, true, 'a button at the foot of the screen');
  const { x, y } = on({ x: 100, y: 200, w: 60, h: 84 });
  assert.ok(x > 100 && x < 160 && y > 200 && y < 284, 'the tip is on the card');
});

test('the screen darkens, but not over what is pointed at', () => {
  assert.equal(allBut([], 100, 50), 'path(evenodd, "M0 0h100v50h-100z")');
  assert.match(allBut([{ x: 10, y: 10, w: 40, h: 6 }], 100, 50), /^path\(evenodd, "M0 0h100v50h-100zM13 10h34a3 3 .*z"\)$/);
});

/** A page with the pieces point() looks for: each selector's boxes. */
function page(boxes) {
  const listeners = new Map(), frames = [];
  let now = 0;
  const element = box => ({ hidden: null, style: {}, getBoundingClientRect: () => box, toggleAttribute(name, on) { this[name] = on; } });
  const rings = element(at(0, 0, 0, 0));
  rings.children = [];
  rings.replaceChildren = (...now) => { rings.children = now; };
  const [dim, finger] = [element(), element(at(0, 0, 60, 72))];
  const layer = { ...element(at(0, 0, 390, 844)), offsetWidth: 390, dataset: {}, children: [dim, rings, finger] };
  const find = selector => (boxes[selector] ?? []).map(element);
  const words = { querySelectorAll: selector => find(selector) };
  globalThis.document = { createElement: () => element() };
  globalThis.window = { addEventListener: (type, f) => listeners.set(type, f), removeEventListener: type => listeners.delete(type) };
  globalThis.requestAnimationFrame = f => frames.push(f);
  globalThis.cancelAnimationFrame = () => { frames.length = 0; };
  Object.defineProperty(globalThis, 'performance', { value: { now: () => (now += 400) }, configurable: true });
  const root = {
    querySelector: selector => selector === '[data-words]' ? words : layer,
    querySelectorAll: find,
  };
  return { root, layer, dim, rings, finger, listeners, frames, boxes };
}

const WORDS = '[data-words], [data-words] > button';

test('what the words are about is ringed, the finger goes to the first, and follows a card that lands', () => {
  const p = page({ '.a': [at(100, 200, 60, 84)], '.b': [at(200, 200, 60, 84)], '.gone': [], [WORDS]: [at(10, 600, 370, 118)], '[data-from]': [at(150, 620, 40, 24)] });

  point(p.root, ['.a', '.b', '.gone'], false);

  assert.equal(p.layer.dataset.on, 'look');
  assert.deepEqual(p.rings.children.map(r => [r.hidden, r.style.left]), [[false, '98px'], [false, '198px'], [true, undefined]]);
  assert.match(p.dim.style.clipPath, /evenodd/);
  const first = p.finger.style.translate;
  p.boxes['.a'] = [at(120, 200, 60, 84)];
  p.frames.shift()();
  assert.notEqual(p.finger.style.translate, first);
  assert.equal(p.finger.hidden, false);
  while (p.frames.length) p.frames.shift()();
  assert.ok(p.listeners.has('resize'), 'it still follows a turned screen');

  point(p.root, [], false);
  assert.equal(p.layer.dataset.on, '');
  assert.equal(p.listeners.size, 0);
  assert.equal(p.rings.children.length, 0);
});

test('with something to tap the finger goes there, and nothing darkens', () => {
  const p = page({ '.king': [at(100, 200, 60, 84)], 'button[data-coach="focus"]:not(:disabled)': [at(40, 720, 54, 76)], [WORDS]: [at(10, 600, 370, 118)] });

  point(p.root, ['.king'], true);

  assert.equal(p.layer.dataset.on, 'tap');
  assert.equal(p.dim.style.clipPath, undefined);
  assert.equal(p.rings.children.length, 1);
  assert.match(p.finger.style.translate, /^7\dpx 7\d\dpx$/);
  point(null, [], false);
  assert.equal(p.listeners.size, 0);
});

test('with nothing on the page to point at the finger stays away', () => {
  const p = page({ [WORDS]: [at(10, 600, 370, 118)] });

  point(p.root, ['.gone'], false);

  assert.equal(p.finger.hidden, true);
  point(null, [], false);
});
