// hoss-card-motion.js: a taken trick's cards curve to the winner's seat, and nothing else happens there: the "+1 TRICK"
// goes to the race for the bid (Components/TrickRace), not to the player.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { fresh } from './fresh.mjs';

function makeElement({ rect = { left: 0, top: 0, width: 100, height: 100 }, dataset = {}, styleProps = {}, matches = () => false, querySelector = () => null, querySelectorAll = () => [] } = {}) {
  const attrs = new Map();
  const styles = new Map(Object.entries(styleProps));
  const children = [];
  const el = {
    nodeType: 1,
    dataset: { ...dataset },
    offsetLeft: 0,
    offsetTop: 0,
    offsetWidth: rect.width,
    offsetHeight: rect.height,
    className: '',
    textContent: '',
    children,
    style: {
      setProperty: (k, v) => styles.set(k, v),
      getPropertyValue: k => styles.get(k) ?? '',
    },
    getBoundingClientRect: () => rect,
    setAttribute: (k, v) => attrs.set(k, String(v)),
    removeAttribute: k => attrs.delete(k),
    getAttribute: k => attrs.get(k) ?? null,
    hasAttribute: k => attrs.has(k),
    matches,
    closest: () => null,
    querySelector,
    querySelectorAll,
    appendChild: child => {
      child.parentNode = el;
      children.push(child);
      return child;
    },
    remove: () => {
      if (el.parentNode) {
        const idx = el.parentNode.children.indexOf(el);
        if (idx >= 0) el.parentNode.children.splice(idx, 1);
      }
    },
  };
  return el;
}

async function setupMotion({ reducedMotion = false } = {}) {
  const observers = [];
  const timers = [];
  const badge = makeElement({ rect: { left: 320, top: 10, width: 90, height: 32 } });
  const spot = makeElement({
    rect: { left: 320, top: 10, width: 90, height: 32 },
    querySelector: sel => (sel.includes('seat-badge-') ? badge : null),
  });
  const docEl = makeElement({ rect: { left: 0, top: 0, width: 400, height: 600 } });

  globalThis.window = {
    matchMedia: () => ({ matches: reducedMotion }),
    addEventListener: () => {},
  };
  globalThis.document = {
    hidden: false,
    documentElement: docEl,
    addEventListener: () => {},
    querySelector: sel => (sel === '[data-testid=table-seat-right]' ? spot : sel.includes('seat-badge-') ? badge : null),
    querySelectorAll: () => [],
    createElement: tag => {
      const node = makeElement({ rect: { left: 0, top: 0, width: 60, height: 20 } });
      node.tagName = tag.toUpperCase();
      return node;
    },
  };
  globalThis.getComputedStyle = el => ({
    getPropertyValue: name => {
      if (el === docEl) {
        if (name === '--hoss-motion-trick-collect') return '572ms';
        if (name === '--hoss-motion-card-play') return '546ms';
        return '';
      }
      return el.style.getPropertyValue(name);
    },
  });
  globalThis.MutationObserver = class {
    constructor(cb) { this.cb = cb; observers.push(this); }
    observe() {}
  };
  const origSetTimeout = globalThis.setTimeout;
  globalThis.setTimeout = (fn, delay) => {
    timers.push({ fn, delay });
    return timers.length;
  };

  try {
    await fresh('hoss-card-motion.js');
    return { observers, timers, badge, restore: () => { globalThis.setTimeout = origSetTimeout; } };
  } catch (e) {
    globalThis.setTimeout = origSetTimeout;
    throw e;
  }
}

for (const reducedMotion of [false, true]) {
  test(`gathers a taken trick to its winner and leaves the winner's badge alone (reduced motion: ${reducedMotion})`, async () => {
    const { observers, timers, badge, restore } = await setupMotion({ reducedMotion });
    try {
      const card = makeElement({ rect: { left: 150, top: 200, width: 60, height: 84 } });
      const layer = makeElement({
        rect: { left: 100, top: 150, width: 200, height: 200 },
        dataset: { collectTo: 'right' },
        styleProps: { '--collect-delay': '1150ms' },
        matches: sel => sel.includes('[data-collect-to]'),
        querySelectorAll: sel => (sel === '.card-motion' ? [card] : []),
      });

      observers[0].cb([{ addedNodes: [layer], removedNodes: [], target: layer }]);

      assert.equal(layer.hasAttribute('data-armed'), true);
      assert.notEqual(card.style.getPropertyValue('--arc-x'), '', 'curved arc --arc-x should be set');
      assert.notEqual(card.style.getPropertyValue('--arc-y'), '', 'curved arc --arc-y should be set');
      assert.equal(timers.length, 0, 'nothing is scheduled for the badge');
      assert.equal(badge.hasAttribute('data-trick-won'), false);
      assert.equal(badge.children.length, 0);
    } finally {
      restore();
    }
  });
}

test('drops the +1 from the middle of the felt, in the zoomed strip\'s own pixels', async () => {
  const { observers, restore } = await setupMotion();
  try {
    const plus = makeElement({ styleProps: { '--hoss-zoom': '1.3' }, matches: sel => sel === '[data-testid=trick-plus]' });
    plus.closest = sel => (sel === '[data-testid=table]' ? makeElement({ rect: { left: 0, top: 0, width: 780, height: 650 } }) : null);

    observers[0].cb([{ addedNodes: [plus], removedNodes: [], target: plus }]);

    assert.equal(plus.style.getPropertyValue('--rise'), '250px');
  } finally {
    restore();
  }
});

// Your hand: five cards of a six-card hand close the gap the sixth left.
async function handOf({ reducedMotion = false, lefts }) {
  const motion = await setupMotion({ reducedMotion });
  const animated = new Map();
  const cards = Object.keys(lefts).map(name => {
    const card = makeElement({ dataset: { testid: `card-${name}` } });
    card.getBoundingClientRect = () => ({ left: lefts[name], top: 500, width: 50, height: 70 });
    card.animate = (frames, timing) => animated.set(name, { frames, timing });
    return card;
  });
  const hand = makeElement({ matches: sel => sel === '[data-testid=hand]' });
  hand.cards = cards;
  globalThis.document.querySelectorAll = sel => (sel.startsWith('[data-testid=hand] >') ? hand.cards : []);
  const change = removed => motion.observers[0].cb([{ addedNodes: [], removedNodes: removed, target: hand }]);
  change([]);   // the hand is on the page: where its cards sit is remembered
  return { ...motion, animated, hand, change };
}

test('slides the cards that are left together when one leaves the hand', async () => {
  const lefts = { KS: 10, QS: 66, AH: 122 };
  const { animated, hand, change, restore } = await handOf({ lefts });
  try {
    const [gone] = hand.cards.splice(1, 1);
    Object.assign(lefts, { KS: 38, AH: 94 });
    change([gone]);

    assert.deepEqual(animated.get('KS').frames, [{ translate: '-28px 0' }, { translate: '0 0' }]);
    assert.deepEqual(animated.get('AH').frames, [{ translate: '28px 0' }, { translate: '0 0' }]);
  } finally {
    restore();
  }
});

test('leaves the hand still when nothing left it, and under reduced motion', async () => {
  for (const reducedMotion of [false, true]) {
    const lefts = { KS: 10, QS: 66 };
    const { animated, hand, change, restore } = await handOf({ reducedMotion, lefts });
    try {
      lefts.KS = 40;
      change(reducedMotion ? [hand.cards[1]] : []);
      assert.equal(animated.size, 0);
    } finally {
      restore();
    }
  }
});

test('leaves a hand being dragged to the drag script, and slides it when that script asks', async () => {
  const lefts = { KS: 10, QS: 66 };
  const { animated, hand, change, restore } = await handOf({ lefts });
  try {
    hand.setAttribute('data-dragging', '');
    lefts.KS = 40;
    change([hand.cards[1]]);
    assert.equal(animated.size, 0);

    window.hossMotion.slideHand(new Map([['card-KS', { left: 90, dy: -20 }], ['card-QS', { left: 66, dy: 0 }]]));
    assert.deepEqual(animated.get('KS').frames, [{ translate: '50px -20px' }, { translate: '0 0' }]);
    assert.equal(animated.has('QS'), false, 'a card already in its place stays still');
  } finally {
    restore();
  }
});
