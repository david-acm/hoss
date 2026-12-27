// hoss-hand-drag.js: a card dragged with a finger or a mouse goes to a new place in the hand, the others make room, and
// the page is told the new order once, when the card has landed. A drag never taps a card, a tap never drags one.
import { afterEach, test } from 'node:test';
import assert from 'node:assert/strict';
import { fresh } from './fresh.mjs';
import { Clock } from './browser.mjs';

const width = 50, step = 56, left = 27;   // six cards of 50 px, 6 px apart, on a 390 px phone
const undo = [];
afterEach(() => undo.splice(0).forEach(fn => fn()));

function replace(name, value) {
  const was = Object.getOwnPropertyDescriptor(globalThis, name);
  Object.defineProperty(globalThis, name, { value, configurable: true, writable: true });
  undo.push(() => (was ? Object.defineProperty(globalThis, name, was) : delete globalThis[name]));
}

/** Events as the page has them: listeners by type, removed with their signal. */
class Target {
  listeners = [];
  addEventListener(type, fn, options) {
    const entry = { type, fn };
    this.listeners.push(entry);
    options?.signal?.addEventListener('abort', () => this.listeners.splice(this.listeners.indexOf(entry), 1));
  }
  fire(type, event = {}) {
    const e = { type, defaultPrevented: false, stopped: false, preventDefault() { this.defaultPrevented = true; }, stopPropagation() {}, stopImmediatePropagation() { this.stopped = true; }, ...event };
    [...this.listeners].filter(l => l.type === type).forEach(l => l.fn(e));
    return e;
  }
}

class Element extends Target {
  constructor(testid, hand) {
    super();
    this.dataset = { testid };
    this.hand = hand;
    this.wrote = 0;
    this.unstyled();
    this.animations = [];
    this.offsetWidth = width;
    this.offsetHeight = 70;
    this.offsetTop = 32;
  }
  /** The page takes the card's whole style attribute off, or writes its own over it: the drag's offset goes too. */
  unstyled() {
    const card = this;
    let translate = '';
    this.style = { get translate() { return translate; }, set translate(value) { translate = value; card.wrote++; } };
  }
  get offsetLeft() {
    return this.hand.cards.indexOf(this) * step;
  }
  getAnimations() {
    return this.animations;
  }
  closest(selector) {
    return selector.includes('card-') ? this : this.hand;
  }
}

async function page({ names = ['KS', 'QS', 'JS', 'AH', 'JC', '9D'], reducedMotion = false } = {}) {
  const clock = new Clock();
  const slid = [], told = [], observers = [];
  const window = new Target();
  Object.assign(window, { innerWidth: 390, innerHeight: 844, matchMedia: () => ({ matches: reducedMotion }), hossMotion: { slideHand: from => slid.push(from) } });
  const document = new Target();
  Object.assign(document, { hidden: false, documentElement: {} });
  const hand = new Element('hand');
  hand.captured = [];
  hand.setPointerCapture = id => hand.captured.push(id);
  hand.cards = names.map(n => new Element(`card-${n}`, hand));
  const slot = new Element('hand-slot', hand);
  Object.defineProperty(hand, 'children', { get: () => [...hand.cards, slot, new Element('hand-says', hand)] });
  hand.contains = el => el === hand || el.hand === hand;
  hand.getBoundingClientRect = () => ({ left, top: 600, width: 336, height: 102 });

  replace('window', window);
  replace('document', document);
  replace('getComputedStyle', () => ({ getPropertyValue: () => '100ms' }));
  replace('MutationObserver', class {
    constructor(fn) { this.fn = fn; this.watched = []; observers.push(this); }
    observe(target, options) { this.watched.push({ target, options }); }
    disconnect() { this.fn = () => {}; }
  });
  replace('setTimeout', (fn, ms) => clock.setTimeout(fn, ms));
  replace('clearTimeout', id => clock.clearTimeout(id));

  const { attach } = await fresh('hoss-hand-drag.js');
  let answer = () => {};
  const owner = { invokeMethodAsync: (...call) => { told.push(call); return new Promise((resolve, reject) => { answer = ok => (ok === false ? reject(new Error('gone')) : resolve()); }); } };
  const handle = attach(hand, owner);

  const card = name => hand.cards.find(c => c.dataset.testid === `card-${name}`);
  const centre = i => left + i * step + width / 2;
  const at = (x, y, more) => ({ pointerId: 1, isPrimary: true, button: 0, pointerType: 'touch', clientX: x, clientY: y, ...more });
  return {
    clock, window, document, hand, slot, slid, told, card, centre, handle,
    down: (name, more) => window.fire('pointerdown', { ...at(centre(hand.cards.indexOf(card(name))), 670, more), target: card(name) }),
    move: (x, y = 670, more) => window.fire('pointermove', at(x, y, more)),
    up: (more) => window.fire('pointerup', at(0, 0, more)),
    click: name => window.fire('click', { target: card(name), detail: 1 }),
    names: () => hand.cards.map(c => c.dataset.testid.slice(5)),
    /** The page draws the hand anew: `next` in order, as new elements where `anew`. */
    draw(next, anew = false) {
      hand.cards = next.map(n => (anew ? null : card(n)) ?? new Element(`card-${n}`, hand));
      observers.filter(o => o.watched.some(w => w.options.childList)).forEach(o => o.fn([]));
    },
    /** The deal is over: the page takes the dealt cards' style off them (the same cards stay). */
    dealEnds() {
      hand.cards.forEach(c => c.unstyled());
      this.styled();
    },
    /** What the browser tells of any style written on a card. */
    styled: () => observers
      .filter(o => o.watched.some(({ target, options }) => target === hand && options.subtree && (options.attributeFilter?.includes('style') ?? options.attributes)))
      .forEach(o => o.fn([])),
    async answered(ok) { answer(ok); await new Promise(setImmediate); },
    dragging: () => 'dragging' in hand.dataset,
    lifted: () => hand.cards.filter(c => 'lifted' in c.dataset).map(c => c.dataset.testid.slice(5)),
    shifts: () => hand.cards.map(c => parseInt(c.style.translate || '0', 10)),
  };
}

test('lifts a card once the finger has moved a little, and makes room where it would land', async () => {
  const p = await page();
  p.down('KS');
  p.move(p.centre(0) + 8);
  assert.equal(p.dragging(), false, 'a finger that hardly moves is a tap');

  p.move(p.centre(2) + 5);
  assert.deepEqual(p.lifted(), ['KS']);
  assert.deepEqual(p.hand.captured, [1]);
  assert.deepEqual(p.shifts(), [2 * step + 5, -step, -step, 0, 0, 0]);
  assert.equal(p.slot.style.left, `${2 * step}px`, 'the outline shows the place');

  p.move(p.centre(1));
  assert.deepEqual(p.shifts().slice(1), [-step, 0, 0, 0, 0], 'the third card goes back as the card returns');
});

test('holds every card where it is as the page takes the deal\'s style off them', async () => {
  const p = await page();
  p.down('KS');
  p.move(p.centre(2) + 5, 640);
  const held = p.hand.cards.map(c => c.style.translate);

  p.dealEnds();
  assert.deepEqual(p.hand.cards.map(c => c.style.translate), held, 'the finger has not moved');
  assert.deepEqual(p.lifted(), ['KS']);

  const wrote = p.hand.cards.map(c => c.wrote);
  p.styled();
  assert.deepEqual(p.hand.cards.map(c => c.wrote), wrote, 'its own writing calls for no more');
});

for (const [when, ms] of [['glides to its place', 0], ['waits for the page\'s answer', 100]])
  test(`holds the cards as the deal's style goes while a dropped card ${when}`, async () => {
    const p = await page();
    p.down('KS');
    p.move(p.centre(2));
    p.up();
    p.clock.advance(ms);
    assert.equal(p.told.length, ms ? 1 : 0);

    p.dealEnds();
    assert.deepEqual(p.shifts(), [2 * step, -step, -step, 0, 0, 0]);
    assert.equal(p.card('KS').dataset.lifted, 'landing');
  });

test('leaves the cards alone as their style changes and none is dragged', async () => {
  const p = await page();
  p.dealEnds();
  assert.deepEqual(p.hand.cards.map(c => c.wrote), [0, 0, 0, 0, 0, 0]);
});

test('needs less of a mouse, and only its main button', async () => {
  const mouse = { pointerType: 'mouse' };
  const p = await page();
  p.down('KS', { ...mouse, button: 2 });
  p.move(p.centre(3), 670, mouse);
  assert.equal(p.dragging(), false);

  p.down('KS', mouse);
  p.move(p.centre(0) + 6, 670, mouse);
  assert.equal(p.dragging(), true);
});

test('tells the page the new order once the card has landed, and lets go of it as the hand is drawn so', async () => {
  const p = await page();
  p.down('9D');
  p.move(p.centre(1) - 4);
  p.up();
  assert.deepEqual(p.told, [], 'the card glides into its place first');

  p.clock.advance(100);
  const order = ['KS', '9D', 'QS', 'JS', 'AH', 'JC'];
  assert.deepEqual(p.told, [['Arrange', order]]);
  assert.equal(p.dragging(), true, 'held where they are until the page has drawn them there');

  p.draw(order);
  assert.equal(p.dragging(), false);
  assert.deepEqual(p.lifted(), []);
  assert.deepEqual(p.shifts(), [0, 0, 0, 0, 0, 0]);
  // Where each card was on screen: just where it is now, so nothing slides or jumps.
  assert.deepEqual(order.map(n => p.slid[0].get(`card-${n}`)), order.map((_, i) => ({ left: left + i * step, dy: 0 })));
});

test('never taps: the click that ends a drag is swallowed, the next tap is not', async () => {
  const p = await page();
  p.down('KS');
  p.move(p.centre(2));
  p.up();
  const click = p.click('KS');
  assert.deepEqual([click.stopped, click.defaultPrevented], [true, true]);

  p.down('QS');
  p.up();
  assert.equal(p.click('QS').stopped, false);
});

test('swallows no click after a while, when the drag ended without one', async () => {
  const p = await page();
  p.down('KS');
  p.move(p.centre(2));
  p.up();
  p.clock.advance(1000);
  assert.equal(p.click('QS').stopped, false);
});

test('leaves the order alone when the card is dropped where it was', async () => {
  const p = await page();
  p.down('JS');
  p.move(p.centre(2) + 5, 400);
  p.up();
  p.clock.advance(100);
  assert.deepEqual(p.told, []);
  assert.equal(p.dragging(), false);
});

for (const [why, end] of [
  ['the system takes the touch away', p => p.window.fire('pointercancel', { pointerId: 1 })],
  ['the capture is lost', p => p.hand.fire('lostpointercapture', { pointerId: 1, target: p.hand })],
  ['Escape is pressed', p => p.window.fire('keydown', { key: 'Escape' })],
  ['the app goes to the background', p => p.window.fire('blur')],
  ['the page is hidden', p => { p.document.hidden = true; p.document.fire('visibilitychange'); }],
]) {
  test(`puts the card back when ${why}`, async () => {
    const p = await page();
    p.down('KS');
    p.move(p.centre(4));
    end(p);
    assert.deepEqual(p.shifts(), [0, 0, 0, 0, 0, 0]);
    p.clock.advance(100);
    assert.equal(p.dragging(), false);
    assert.deepEqual(p.told, []);
  });
}

test('ends the drag at once when the screen turns or changes size', async () => {
  const p = await page();
  p.down('KS');
  p.move(p.centre(4));
  p.window.fire('resize');
  assert.equal(p.dragging(), false);
  assert.deepEqual(p.told, []);
});

test('goes on as the card a finger touched hands its capture to the hand', async () => {
  const p = await page();
  p.down('KS');
  p.move(p.centre(1));
  p.hand.fire('lostpointercapture', { pointerId: 1, target: p.card('KS') });
  p.move(p.centre(2));
  assert.equal(p.shifts()[0], 2 * step);
});

test('ignores a second finger', async () => {
  const p = await page();
  p.down('KS');
  p.move(p.centre(2));
  const second = { pointerId: 2, isPrimary: false };
  p.down('9D', second);
  p.move(p.centre(5), 670, second);
  p.up(second);
  assert.deepEqual(p.lifted(), ['KS']);
  assert.equal(p.shifts()[0], 2 * step);
});

test('goes on when the same hand is drawn anew mid-drag (your turn came)', async () => {
  const p = await page();
  p.down('KS');
  p.move(p.centre(2));
  p.draw(p.names(), true);
  assert.deepEqual(p.lifted(), ['KS']);
  assert.deepEqual(p.shifts(), [2 * step, -step, -step, 0, 0, 0]);

  p.up();
  p.clock.advance(100);
  assert.deepEqual(p.told, [['Arrange', ['QS', 'JS', 'KS', 'AH', 'JC', '9D']]]);
});

test('gives up the drag when a card comes or goes, sliding the hand from where it was', async () => {
  const p = await page();
  p.down('KS');
  p.move(p.centre(2), 600);
  p.draw(['KS', 'QS', 'JS', 'AH', 'JC']);
  assert.equal(p.dragging(), false);
  assert.deepEqual(p.shifts(), [0, 0, 0, 0, 0]);
  assert.equal(p.slid[0].get('card-KS').left, left + 2 * step);
  assert.equal(p.slid[0].get('card-QS').left, left);
  p.up();
  p.clock.advance(1000);
  assert.deepEqual(p.told, []);
});

test('puts the cards back when the page never took the order', async () => {
  for (const ok of [true, false]) {
    const p = await page();
    p.down('KS');
    p.move(p.centre(2));
    p.up();
    p.clock.advance(100);
    await p.answered(ok);
    assert.equal(p.dragging(), false);
    assert.equal(p.slid[0].get('card-KS').left, left + 2 * step);
  }
});

// As the browser names them: Blazor adds the component's scope to a scoped stylesheet's keyframes.
const running = name => ({ animationName: `${name}-b-j7tyn8ywno`, playState: 'running' });

for (const arrival of ['card-deal', 'card-receive', 'card-fade']) {
  test(`takes no card while one is still flying in (${arrival})`, async () => {
    const p = await page();
    p.card('9D').animations.push(running(arrival));
    p.down('KS');
    p.move(p.centre(2));
    assert.equal(p.dragging(), false);

    p.card('9D').animations.pop();
    p.move(p.centre(3));
    assert.deepEqual(p.lifted(), ['KS'], 'the finger is still down as it lands');
  });
}

test('lifts a card while the coach makes one glow, that one too', async () => {
  for (const glowing of ['KS', '9D']) {
    const p = await page();
    p.card(glowing).animations.push(running('coach-glow'));
    p.down('KS');
    p.move(p.centre(2));
    assert.deepEqual(p.lifted(), ['KS']);
  }
});

test('never taps with a press that moved, though the card could not be lifted yet', async () => {
  const mouse = { pointerType: 'mouse' };
  const p = await page();
  p.card('9D').animations.push(running('card-deal'));
  p.down('KS', mouse);
  p.move(p.centre(0) + 20, 670, mouse);
  p.up(mouse);
  assert.equal(p.click('KS').stopped, true);

  p.down('KS', mouse);
  p.up(mouse);
  assert.equal(p.click('KS').stopped, false, 'the next click is a tap');
});

test('swallows no click after a while, when a press that moved ended without one', async () => {
  for (const end of [p => p.up(), p => p.window.fire('pointercancel', { pointerId: 1 })]) {
    const p = await page();
    p.card('9D').animations.push(running('card-deal'));
    p.down('KS');
    p.move(p.centre(2));
    end(p);
    p.clock.advance(1000);
    assert.equal(p.click('QS').stopped, false);
  }
});

test('keeps the finger of a press that moved to itself, though the card could not be lifted yet', async () => {
  const p = await page();
  p.card('9D').animations.push(running('card-deal'));
  p.down('KS');
  p.move(p.centre(2));
  assert.equal(p.hand.fire('touchmove', { cancelable: true }).defaultPrevented, true);
});

/** KS dropped in the third place, and no answer from the page (the connection was lost under it). */
async function unanswered() {
  const p = await page();
  p.down('KS');
  p.move(p.centre(2));
  p.up();
  p.clock.advance(100);
  assert.equal(p.told.length, 1);
  return p;
}

test('puts the cards back when the page never answers, and the next one can be dragged', async () => {
  const p = await unanswered();
  p.clock.advance(1000);
  assert.equal(p.dragging(), true, 'a slow answer is waited for');

  p.clock.advance(59000);
  assert.equal(p.dragging(), false);
  assert.equal(p.slid[0].get('card-KS').left, left + 2 * step, 'sliding back from where it was dropped');
  p.draw(p.names(), true);
  assert.deepEqual(p.shifts(), [0, 0, 0, 0, 0, 0]);

  p.down('9D');
  p.move(p.centre(1));
  assert.deepEqual(p.lifted(), ['9D']);
});

test('never taps with a press that moved while the last drop waits for its answer', async () => {
  const mouse = { pointerType: 'mouse' };
  const p = await unanswered();
  p.down('AH', mouse);
  p.move(p.centre(3) + 20, 670, mouse);
  p.up(mouse);
  assert.equal(p.click('AH').stopped, true);
});

test('takes a late answer as it comes', async () => {
  const p = await unanswered();
  p.clock.advance(60000);
  p.draw(['QS', 'JS', 'KS', 'AH', 'JC', '9D']);
  await p.answered(true);
  assert.equal(p.dragging(), false);
  assert.deepEqual(p.shifts(), [0, 0, 0, 0, 0, 0]);
});

test('goes on with a drag started since when a late answer comes, the card staying under the finger', async () => {
  const p = await unanswered();
  p.clock.advance(60000);
  p.down('QS');
  p.move(p.centre(4));
  assert.equal(p.card('QS').offsetLeft + p.shifts()[1], 4 * step);

  p.draw(['QS', 'JS', 'KS', 'AH', 'JC', '9D']);
  await p.answered(true);
  assert.deepEqual(p.lifted(), ['QS']);
  assert.deepEqual(p.shifts(), [4 * step, -step, -step, -step, -step, 0]);

  p.move(p.centre(4) + 10);
  assert.equal(p.shifts()[0], 4 * step + 10);
  p.up();
  p.clock.advance(100);
  assert.deepEqual(p.told[1], ['Arrange', ['JS', 'KS', 'AH', 'JC', 'QS', '9D']]);
});

test('still tells the page of a drop whose card was landing as a late answer came', async () => {
  const p = await unanswered();
  p.clock.advance(60000);
  p.down('9D');
  p.move(p.centre(0));
  p.up();
  p.draw(['QS', 'JS', 'KS', 'AH', 'JC', '9D']);
  assert.deepEqual(p.shifts(), [step, step, step, step, step, -5 * step]);

  p.clock.advance(100);
  assert.deepEqual(p.told[1], ['Arrange', ['9D', 'QS', 'JS', 'KS', 'AH', 'JC']]);
});

test('keeps the lifted card on the screen', async () => {
  const p = await page();
  p.down('KS');
  p.move(-500, 5000);
  const [x, y] = p.card('KS').style.translate.split(' ').map(parseFloat);
  assert.ok(left + x >= 0, `left edge at ${left + x}`);
  assert.ok(600 + 32 + y + 70 <= 844, `bottom edge at ${632 + y + 70}`);
});

test('lands at once under reduced motion', async () => {
  const p = await page({ reducedMotion: true });
  p.down('KS');
  p.move(p.centre(1));
  p.up();
  p.clock.advance(0);
  assert.equal(p.told.length, 1);
});

test('stops listening once the hand is gone', async () => {
  const p = await page();
  p.down('KS');
  p.move(p.centre(2));
  p.handle.dispose();
  assert.equal(p.dragging(), false);
  p.down('KS');
  p.move(p.centre(2));
  assert.equal(p.dragging(), false);
});

test('keeps the finger of a drag to itself, so the browser sees no flick and the next tap counts', async () => {
  const p = await page();
  const finger = { cancelable: true };
  p.hand.fire('touchstart', { target: p.card('KS') });
  p.down('KS');
  assert.equal(p.hand.fire('touchmove', finger).defaultPrevented, false, 'a press may still be a tap');

  p.move(p.centre(2));
  assert.equal(p.hand.fire('touchmove', finger).defaultPrevented, true);
  assert.equal(p.hand.fire('touchmove', { cancelable: false }).defaultPrevented, false, 'too late to ask');
  p.up();
  p.clock.advance(1000);
  assert.equal(p.hand.fire('touchmove', finger).defaultPrevented, false, 'the drag is over');
});

test('keeps the finger of a drag even once the page has drawn the card it touched anew', async () => {
  const p = await page();
  const touched = p.card('KS');
  p.hand.fire('touchstart', { target: touched });
  p.down('KS');
  p.move(p.centre(2));

  // The browser goes on telling the element the finger came down on, though it has left the page.
  assert.equal(touched.fire('touchmove', { cancelable: true }).defaultPrevented, true);
});
