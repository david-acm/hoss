// hoss-presence.js, what the page tells the server of itself (Components/PagePresence, docs/away.md): on screen or not, at once
// and at every change, and again every second until the page has answered.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { browser } from './browser.mjs';
import { fresh } from './fresh.mjs';

/** The page watched, with every call it made; `connected` false: calls fail, as they do while the circuit is gone. */
async function watched({ hidden = false } = {}) {
  const page = browser();
  document.hidden = hidden;
  const presence = await fresh('hoss-presence.js');
  const told = [];
  const connection = { up: true };
  const dotnet = {
    invokeMethodAsync: async (method, shown) => {
      if (!connection.up) throw new Error('no connection');
      told.push([method, shown]);
    },
  };
  const handle = presence.watch(dotnet);
  await page.settle();
  return { page, handle, told, connection };
}

test('says at once whether the page is on screen', async () => {
  assert.deepEqual((await watched()).told, [['PageShown', true]]);
  assert.deepEqual((await watched({ hidden: true })).told, [['PageShown', false]], 'opened in a tab behind another');
});

test('says so when the page is hidden and when it is back', async () => {
  const { page, told } = await watched();
  page.hide();
  await page.settle();
  page.show();
  await page.settle();
  assert.deepEqual(told, [['PageShown', true], ['PageShown', false], ['PageShown', true]]);
});

test('says it once, however long nothing changes', async () => {
  const { page, told } = await watched();
  page.clock.advance(60_000);
  await page.settle();
  assert.equal(told.length, 1);
  assert.equal(page.clock.pending, 0, 'no timer runs once the page has answered');
});

test('says it is back until that arrives, when the connection was lost in the background', async () => {
  const { page, told, connection } = await watched();
  page.hide();
  await page.settle();
  connection.up = false;
  page.show();
  await page.settle();
  page.clock.advance(1000);
  await page.settle();
  assert.deepEqual(told.at(-1), ['PageShown', false], 'nothing got through yet');

  connection.up = true;
  page.clock.advance(1000);
  await page.settle();
  assert.deepEqual(told.at(-1), ['PageShown', true]);
  assert.equal(page.clock.pending, 0);
});

test('says it is on screen once more when the network is back', async () => {
  const { page, handle, told } = await watched();
  page.page.fire('online');
  await page.settle();
  assert.deepEqual(told, [['PageShown', true], ['PageShown', true]], 'a lost connection is tried again at once');

  handle.stop();
  page.page.fire('online');
  await page.settle();
  assert.equal(told.length, 2);
});

test('ends on the page as it is now after a quick hide and show', async () => {
  const { page, told } = await watched();
  page.hide();
  page.show();
  await page.settle();
  page.clock.advance(5000);
  await page.settle();
  assert.deepEqual(told.at(-1), ['PageShown', true]);
});

test('says nothing once stopped', async () => {
  const { page, handle, told, connection } = await watched();
  connection.up = false;
  page.hide();
  await page.settle();
  handle.stop();
  connection.up = true;
  page.show();
  page.clock.advance(5000);
  await page.settle();
  assert.equal(told.length, 1);
});

test('keeps watching for the table when the lobby before it stops', async () => {
  const page = browser();
  const presence = await fresh('hoss-presence.js');
  const told = [];
  const dotnet = name => ({ invokeMethodAsync: async (_, shown) => { told.push([name, shown]); } });
  const lobby = presence.watch(dotnet('lobby'));
  presence.watch(dotnet('table'));
  lobby.stop();
  await page.settle();
  told.length = 0;
  page.hide();
  await page.settle();
  assert.deepEqual(told, [['table', false]]);
});
