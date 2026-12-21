// hoss-card-motion.js Option B tests (issue #349): curved arc variables, winner SeatBadge bold pop + floating
// "+1 TRICK" badge on arrival, and prefers-reduced-motion: reduce fallback.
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

test('sets curved arc variables and triggers winner SeatBadge pop and +1 TRICK badge on arrival', async () => {
  const { observers, timers, badge, restore } = await setupMotion({ reducedMotion: false });
  try {
    const card = makeElement({ rect: { left: 150, top: 200, width: 60, height: 84 } });
    const layer = makeElement({
      rect: { left: 100, top: 150, width: 200, height: 200 },
      dataset: { collectTo: 'right', trickPlus: '+1 TRICK' },
      styleProps: { '--collect-delay': '1150ms' },
      matches: sel => sel.includes('[data-collect-to]'),
      querySelectorAll: sel => (sel === '.card-motion' ? [card] : []),
    });

    observers[0].cb([{ addedNodes: [layer], removedNodes: [], target: docElOr(layer) }]);

    assert.equal(layer.hasAttribute('data-armed'), true);
    assert.notEqual(card.style.getPropertyValue('--arc-x'), '', 'curved arc --arc-x should be set');
    assert.notEqual(card.style.getPropertyValue('--arc-y'), '', 'curved arc --arc-y should be set');
    assert.ok(timers.length >= 1, 'should schedule winner badge arrival pop');

    // Fire arrival timer
    timers[0].fn();
    assert.equal(badge.getAttribute('data-trick-won'), 'pop');
    assert.equal(badge.children.length, 1);
    assert.equal(badge.children[0].textContent, '+1 TRICK');
    assert.equal(badge.children[0].getAttribute('data-testid'), 'trick-plus');

    // Fire cleanup timer
    assert.ok(timers.length >= 2, 'should schedule badge cleanup');
    timers[1].fn();
    assert.equal(badge.hasAttribute('data-trick-won'), false);
    assert.equal(badge.children.length, 0);
  } finally {
    restore();
  }
});

test('uses reduced-motion instant highlight without floating +1 travel when prefers-reduced-motion is reduce', async () => {
  const { observers, timers, badge, restore } = await setupMotion({ reducedMotion: true });
  try {
    const card = makeElement({ rect: { left: 150, top: 200, width: 60, height: 84 } });
    const layer = makeElement({
      rect: { left: 100, top: 150, width: 200, height: 200 },
      dataset: { collectTo: 'right', trickPlus: '+1 TRICK' },
      styleProps: { '--collect-delay': '1150ms' },
      matches: sel => sel.includes('[data-collect-to]'),
      querySelectorAll: sel => (sel === '.card-motion' ? [card] : []),
    });

    observers[0].cb([{ addedNodes: [layer], removedNodes: [], target: docElOr(layer) }]);
    assert.ok(timers.length >= 1, 'should schedule reduced-motion highlight');

    timers[0].fn();
    assert.equal(badge.getAttribute('data-trick-won'), 'reduced');
    assert.equal(badge.children.length, 0, 'no floating +1 travel in reduced motion');
  } finally {
    restore();
  }
});

function docElOr(node) { return node; }
