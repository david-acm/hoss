// hoss-reminder.js, the idle reminder's clock (Components/IdleReminder): 15, 30 and 60 s into your move's wait, never
// more than three, a tap or key starting the wait over, nothing while the page is hidden, a poke giving the next one now.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { browser } from './browser.mjs';
import { fresh } from './fresh.mjs';

const SCHEDULE = [15000, 30000, 60000];

async function waiting() {
  const page = browser();
  const reminder = await fresh('hoss-reminder.js');
  const nudges = [];
  const dotnet = { invokeMethodAsync: (method, n) => (nudges.push({ method, n, at: page.clock.now }), Promise.resolve()) };
  return { page, reminder, nudges, dotnet };
}

test('reminds 15, 30 and 60 s into the wait, then stops', async () => {
  const { page, reminder, nudges, dotnet } = await waiting();
  reminder.remind(dotnet, SCHEDULE);
  page.clock.advance(10 * 60000);
  assert.deepEqual(nudges, [
    { method: 'Nudged', n: 1, at: 15000 },
    { method: 'Nudged', n: 2, at: 30000 },
    { method: 'Nudged', n: 3, at: 60000 },
  ]);
  assert.equal(page.clock.pending, 0);
});

test('takes the schedule in any order', async () => {
  const { page, reminder, nudges, dotnet } = await waiting();
  reminder.remind(dotnet, [60000, 15000, 30000]);
  page.clock.advance(60000);
  assert.deepEqual(nudges.map(n => n.at), [15000, 30000, 60000]);
});

test('starts the wait over on a tap, keeping the reminders already given', async () => {
  const { page, reminder, nudges, dotnet } = await waiting();
  reminder.remind(dotnet, SCHEDULE);
  page.clock.advance(20000);   // the first, at 15 s
  page.tap();
  page.clock.advance(29999);
  assert.equal(nudges.length, 1, 'the second waits its 30 s from the tap');
  page.clock.advance(1);
  assert.deepEqual(nudges.map(n => [n.n, n.at]), [[1, 15000], [2, 50000]]);
  page.clock.advance(60000);
  assert.deepEqual(nudges.map(n => n.n), [1, 2, 3], 'never a fourth');
});

test('starts the wait over on a key too', async () => {
  const { page, reminder, nudges, dotnet } = await waiting();
  reminder.remind(dotnet, SCHEDULE);
  page.clock.advance(14000);
  page.key();
  page.clock.advance(14999);
  assert.equal(nudges.length, 0);
  page.clock.advance(1);
  assert.deepEqual(nudges.map(n => n.at), [29000]);
});

test('never ticks while the page is hidden, and starts the wait over when it is shown', async () => {
  const { page, reminder, nudges, dotnet } = await waiting();
  reminder.remind(dotnet, SCHEDULE);
  page.clock.advance(10000);
  page.hide();
  page.clock.advance(5 * 60000);
  assert.equal(nudges.length, 0);
  page.show();
  page.clock.advance(15000);
  assert.deepEqual(nudges.map(n => n.n), [1]);
});

test('does not start counting on a page that is already hidden', async () => {
  const { page, reminder, nudges, dotnet } = await waiting();
  page.hide();
  reminder.remind(dotnet, SCHEDULE);
  page.clock.advance(60000);
  assert.equal(nudges.length, 0);
});

test('stops when the move is made', async () => {
  const { page, reminder, nudges, dotnet } = await waiting();
  reminder.remind(dotnet, SCHEDULE);
  page.clock.advance(16000);
  reminder.stop();
  page.tap();
  page.hide();
  page.show();
  page.clock.advance(5 * 60000);
  assert.equal(nudges.length, 1);
  assert.equal(page.clock.pending, 0);
});

test('a new move starts its own count of three', async () => {
  const { page, reminder, nudges, dotnet } = await waiting();
  reminder.remind(dotnet, SCHEDULE);
  page.clock.advance(60000);
  reminder.remind(dotnet, SCHEDULE);
  page.clock.advance(15000);
  assert.deepEqual(nudges.map(n => n.n), [1, 2, 3, 1]);
});

test('a poke gives the next reminder now and starts the wait over', async () => {
  const { page, reminder, nudges, dotnet } = await waiting();
  reminder.remind(dotnet, SCHEDULE);
  page.clock.advance(5000);
  reminder.poke();
  assert.deepEqual(nudges.map(n => [n.n, n.at]), [[1, 5000]]);
  page.clock.advance(30000);
  assert.deepEqual(nudges.map(n => [n.n, n.at]), [[1, 5000], [2, 35000]]);
});

test('a poke after the three gives nothing more', async () => {
  const { page, reminder, nudges, dotnet } = await waiting();
  reminder.remind(dotnet, SCHEDULE);
  page.clock.advance(60000);
  reminder.poke();
  assert.equal(nudges.length, 3);
});

test('a poke with no move waiting does nothing', async () => {
  const { reminder, nudges } = await waiting();
  reminder.poke();
  assert.equal(nudges.length, 0);
});

test('never throws when the page is gone', async () => {
  const { page, reminder } = await waiting();
  const gone = { invokeMethodAsync: () => { throw new Error('disposed'); } };
  const failing = { invokeMethodAsync: () => Promise.reject(new Error('circuit gone')) };
  reminder.remind(gone, SCHEDULE);
  assert.doesNotThrow(() => page.clock.advance(15000));
  reminder.remind(failing, SCHEDULE);
  assert.doesNotThrow(() => page.clock.advance(15000));
  await page.settle();
});
