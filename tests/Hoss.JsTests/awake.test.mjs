// hoss-awake.js, the screen kept on during a game (Components/ScreenAwake, docs/away.md): the browser's wake lock, asked for again
// when the page is back and at a touch, let go after ten minutes without one; the iOS app's own switch in its place.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { browser } from './browser.mjs';
import { fresh } from './fresh.mjs';

const minutes = 60_000;

/** A game's page with a browser that has a wake lock; `phone.refuses`: it says no. */
async function playing({ hidden = false } = {}) {
  const page = browser();
  document.hidden = hidden;
  const phone = { refuses: false, on: false, asked: 0 };
  let current = null;
  phone.takeBack = () => current?.release();   // the browser does, when the page leaves the screen
  navigator.wakeLock = {
    request: async kind => {
      assert.equal(kind, 'screen');
      phone.asked++;
      if (phone.refuses || document.hidden) throw new Error('NotAllowedError');
      const listeners = [];
      let held = true;
      phone.on = true;
      return (current = {
        addEventListener: (_, listener) => listeners.push(listener),
        release: async () => {
          if (!held) return;
          held = false;
          phone.on = false;
          listeners.forEach(listener => listener());
        },
      });
    },
  };
  const awake = await fresh('hoss-awake.js');
  const handle = awake.keepOn(null);
  await page.settle();
  return { page, phone, handle, touch: async () => { page.document.fire('pointerup'); await page.settle(); } };
}

test('keeps the screen on from the start, and lets it go at the end', async () => {
  const { page, phone, handle } = await playing();
  assert.equal(phone.on, true);

  handle.stop();
  await page.settle();
  assert.equal(phone.on, false);
  assert.equal(page.clock.pending, 0);
});

test('keeps it on again when the page is back on screen', async () => {
  const { page, phone } = await playing();
  page.hide();
  await phone.takeBack();
  await page.settle();
  assert.equal(phone.on, false);

  page.show();
  await page.settle();
  assert.equal(phone.on, true);
});

test('lets it go after ten minutes without a touch, until the next one', async () => {
  const { page, phone, touch } = await playing();
  page.clock.advance(9 * minutes);
  await touch();
  page.clock.advance(9 * minutes);
  await page.settle();
  assert.equal(phone.on, true, 'touched nine minutes ago');

  page.clock.advance(1 * minutes);
  await page.settle();
  assert.equal(phone.on, false, 'put down and forgotten');

  await touch();
  assert.equal(phone.on, true);
  assert.equal(phone.asked, 2, 'asked once while it is held');
});

test('asks again at a touch when the browser refused', async () => {
  const { phone, page, touch } = await playing({ hidden: true });
  assert.equal(phone.asked, 0, 'nothing to keep on behind another tab');
  phone.refuses = true;
  page.show();
  await page.settle();
  assert.equal(phone.on, false);

  phone.refuses = false;
  await touch();
  assert.equal(phone.on, true);
});

test('gives back a lock that arrives after the game', async () => {
  const page = browser();
  let arrive;
  let released = 0;
  navigator.wakeLock = { request: () => new Promise(resolve => { arrive = resolve; }) };
  const awake = await fresh('hoss-awake.js');
  const handle = awake.keepOn(null);
  handle.stop();
  arrive({ addEventListener: () => {}, release: async () => { released++; } });
  await page.settle();
  assert.equal(released, 1);
});

test('does nothing in a browser that has no wake lock', async () => {
  const page = browser();
  const awake = await fresh('hoss-awake.js');
  const handle = awake.keepOn(null);
  page.document.fire('pointerup');
  await page.settle();
  handle.stop();
});

test('asks the app in place of the browser', async () => {
  const page = browser();
  const said = [];
  navigator.wakeLock = { request: () => assert.fail('the app has its own switch') };
  const host = { invokeMethodAsync: async (method, on) => { said.push([method, on]); } };
  const awake = await fresh('hoss-awake.js');
  awake.keepOn(host);
  page.document.fire('pointerup');
  assert.deepEqual(said, [['HoldScreen', true]]);

  page.clock.advance(10 * minutes);
  assert.deepEqual(said.at(-1), ['HoldScreen', false]);
  page.document.fire('pointerup');
  assert.deepEqual(said.at(-1), ['HoldScreen', true]);
});
