// The first game's script (wwwroot/hoss-first-game.js): where the focus goes, and how the timeline comes into view.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { fresh } from './fresh.mjs';

const { bringIntoView, focusTarget } = await fresh('hoss-first-game.js');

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
