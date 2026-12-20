// hoss-connection.js, the device's network for the upfront connection status (Layout/ConnectionBanner, issue 332):
// answers whether the device has a network now, and tells the banner when it goes offline, comes back, or the page is
// visible again after the background.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { browser } from './browser.mjs';
import { fresh } from './fresh.mjs';

async function watched(online = true) {
  const page = browser();
  navigator.onLine = online;
  const connection = await fresh('hoss-connection.js');
  const calls = [];
  const banner = { invokeMethodAsync: (method, arg) => (calls.push([method, arg]), Promise.resolve()) };
  const now = await connection.watch(banner);
  return { page, connection, calls, now };
}

test('answers whether the device has a network now', async () => {
  assert.equal((await watched(true)).now, true);
  assert.equal((await watched(false)).now, false);
});

test('tells the banner when the device goes offline and comes back', async () => {
  const { page, calls } = await watched(true);
  navigator.onLine = false;
  page.page.fire('offline');
  navigator.onLine = true;
  page.page.fire('online');
  await page.settle();
  assert.deepEqual(calls, [['BrowserOnlineChanged', false], ['BrowserOnlineChanged', true]]);
});

test('tells the banner when the page is visible again, not when it is hidden', async () => {
  const { page, calls } = await watched(true);
  page.hide();
  page.show();
  await page.settle();
  assert.deepEqual(calls, [['PageVisible', undefined]]);
});

test('stops telling the banner once unwatched', async () => {
  const { page, connection, calls } = await watched(true);
  connection.unwatch();
  navigator.onLine = false;
  page.page.fire('offline');
  page.show();
  await page.settle();
  assert.deepEqual(calls, []);
});
