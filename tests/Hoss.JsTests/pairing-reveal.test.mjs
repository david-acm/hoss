import assert from 'node:assert/strict';
import test from 'node:test';
import { play, stop } from '../../src/Hoss.Ui/wwwroot/hoss-pairing-reveal.js';

function fakeRect(left, top, width, height) {
  return { left, top, width, height, right: left + width, bottom: top + height };
}

function makeFakeEnv({ reduced = false, enter = '20ms', move = '20ms' } = {}) {
  const listeners = new Map();
  const chips = [
    { dataset: { seatSpot: 'bottom' }, rect: fakeRect(140, 300, 80, 32), vars: {} },
    { dataset: { seatSpot: 'top' }, rect: fakeRect(240, 300, 80, 32), vars: {} },
    { dataset: { seatSpot: 'left' }, rect: fakeRect(140, 360, 80, 32), vars: {} },
    { dataset: { seatSpot: 'right' }, rect: fakeRect(240, 360, 80, 32), vars: {} },
  ].map(c => ({
    ...c,
    getBoundingClientRect: () => c.rect,
    style: { setProperty: (k, v) => { c.vars[k] = v; } },
  }));

  const targets = {
    '[data-testid=my-badge]': { getBoundingClientRect: () => fakeRect(40, 580, 90, 28) },
    '[data-testid=table-seat-top] [data-testid^="seat-badge-"]': { getBoundingClientRect: () => fakeRect(160, 60, 80, 28) },
    '[data-testid=table-seat-left] [data-testid^="seat-badge-"]': { getBoundingClientRect: () => fakeRect(10, 240, 70, 28) },
    '[data-testid=table-seat-right] [data-testid^="seat-badge-"]': { getBoundingClientRect: () => fakeRect(310, 240, 70, 28) },
  };

  const layer = {
    dataset: { phase: 'hold' },
    querySelectorAll: () => chips,
  };

  globalThis.window = {
    matchMedia: () => ({ matches: reduced }),
  };
  globalThis.getComputedStyle = () => ({
    getPropertyValue: name => (name === '--hoss-motion-enter' ? enter : name === '--hoss-motion-move' ? move : ''),
  });
  globalThis.document = {
    documentElement: {},
    querySelector: sel => targets[sel] ?? null,
    addEventListener: (type, fn) => listeners.set(type, fn),
    removeEventListener: (type, fn) => { if (listeners.get(type) === fn) listeners.delete(type); },
  };

  return { layer, chips, listeners };
}

test('pairing reveal measures each seat badge and flies all four chips to their seats', async () => {
  const { layer, chips } = makeFakeEnv();
  const outcome = await play(layer);

  assert.equal(outcome, 'done');
  assert.equal(layer.dataset.phase, 'fly');
  assert.equal(layer.dataset.reducedMotion, undefined);
  for (const chip of chips) {
    assert.ok(chip.vars['--to-x'], `${chip.dataset.seatSpot} has --to-x`);
    assert.ok(chip.vars['--to-y'], `${chip.dataset.seatSpot} has --to-y`);
    assert.ok(chip.vars['--to-scale'], `${chip.dataset.seatSpot} has --to-scale`);
  }
});

test('pairing reveal marks reduced motion and does not compute chip flight vectors', async () => {
  const { layer, chips } = makeFakeEnv({ reduced: true });
  const outcome = await play(layer);

  assert.equal(outcome, 'done');
  assert.equal(layer.dataset.reducedMotion, 'true');
  assert.equal(layer.dataset.phase, 'fly');
  for (const chip of chips) {
    assert.equal(chip.vars['--to-x'], undefined);
  }
});

test('pairing reveal dismisses immediately on pointerdown or Escape', async () => {
  const { layer, listeners } = makeFakeEnv({ enter: '5000ms', move: '5000ms' });
  const pending = play(layer);
  listeners.get('pointerdown')();
  assert.equal(await pending, 'dismissed');

  const second = makeFakeEnv({ enter: '5000ms', move: '5000ms' });
  const pendingKey = play(second.layer);
  second.listeners.get('keydown')({ key: 'Escape' });
  assert.equal(await pendingKey, 'dismissed');
  stop();
});
