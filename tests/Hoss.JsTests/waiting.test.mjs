// hoss-waiting.js, the waiting lines of the web's reconnect card (Layout/ReconnectModal): while the server wakes, the page
// is cut off from it, so this script changes the lines, which the card carries from the first HTML.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { browser } from './browser.mjs';
import { fresh } from './fresh.mjs';

const card = count => {
  const lines = Array.from({ length: count }, () => ({ hidden: true }));
  return { dataset: {}, lines, querySelectorAll: () => lines, shown: () => lines.findIndex(l => !l.hidden) };
};

async function waiting(count = 3) {
  const page = browser();
  navigator.onLine = true;
  const { start, stop } = await fresh('hoss-waiting.js');
  return { page, start, stop, modal: card(count) };
}

test('leaves a short drop to the words that were there', async () => {
  const { page, start, stop, modal } = await waiting();
  start(modal);
  page.clock.advance(2400);
  assert.equal('waiting' in modal.dataset, false);
  stop();
  page.clock.advance(60000);
  assert.equal('waiting' in modal.dataset, false);
});

test('tells one line at a time and stays with the last', async () => {
  const { page, start, modal } = await waiting();
  start(modal);
  page.clock.advance(2500);
  assert.equal('waiting' in modal.dataset, true);
  const seen = [modal.shown()];
  for (let i = 0; i < 3; i++) {
    page.clock.advance(3000);
    assert.equal(modal.lines.filter(l => !l.hidden).length, 1);
    seen.push(modal.shown());
  }
  assert.deepEqual(seen, [0, 1, 2, 2]);
  assert.equal(page.clock.timers.size, 0, 'nothing is left to change');
});

test('starts over for the next wait', async () => {
  const { page, start, stop, modal } = await waiting();
  start(modal);
  page.clock.advance(6000);
  assert.equal(modal.shown(), 1);
  stop();
  assert.equal('waiting' in modal.dataset, false);
  start(modal);
  start(modal);   // the same wait, said twice
  page.clock.advance(2500);
  assert.equal(modal.shown(), 0);
  assert.equal(page.clock.timers.size, 1);
});

test('leaves a card without lines as it was', async () => {   // the WaitingMessages flag is off
  const { page, start, modal } = await waiting(0);
  start(modal);
  page.clock.advance(10000);
  assert.equal('waiting' in modal.dataset, false);
  assert.equal(page.clock.timers.size, 0);
});

test('says nothing of a table being set on a device with no network', async () => {
  const { page, start, modal } = await waiting();
  navigator.onLine = false;
  start(modal);
  page.clock.advance(10000);
  assert.equal('waiting' in modal.dataset, false);
});
