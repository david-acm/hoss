// hoss-code-field.js: a way in tapped without a name puts the focus in the name field within the tap itself, the only
// focus a phone's browser opens its keyboard for. (The code field's move is E2E: JoinByCodeShould.)
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { fresh } from './fresh.mjs';

/** A landing page as the script reads it: its classes, its two fields and who listens to it. */
function landing({ name = '', classes = [] } = {}) {
  const listeners = {};
  const field = { value: name, focused: 0, focus() { this.focused++; } };
  const code = { addEventListener() {}, removeEventListener() {} };
  return {
    field,
    dataset: {},
    classList: { contains: c => classes.includes(c) },
    querySelector: s => ({ '.code-join': code, '#name': field })[s] ?? null,
    addEventListener: (type, heard) => { listeners[type] = heard; },
    removeEventListener: (type, heard) => { if (listeners[type] === heard) delete listeners[type]; },
    /** A tap on something inside the element that `selector` names. */
    tap: selector => listeners.click?.({ target: { closest: s => (s.split(',').some(part => part.trim() === selector) ? {} : null) } }),
  };
}

async function watching(page) {
  globalThis.window = { addEventListener() {}, removeEventListener() {}, innerHeight: 844, scrollY: 0 };
  globalThis.MutationObserver = class { observe() {} disconnect() {} };
  const script = await fresh('hoss-code-field.js');
  script.watch(page);
  return script;
}

for (const wayIn of ['.tile', '.learn-link']) {
  test(`${wayIn} tapped without a name focuses the name field in the tap`, async () => {
    const page = landing({ name: '  ' });
    await watching(page);

    page.tap(wayIn);

    assert.equal(page.field.focused, 1);
  });
}

test('a way in tapped with a name leaves the field alone', async () => {
  const page = landing({ name: 'Dee' });
  await watching(page);

  page.tap('.tile');

  assert.equal(page.field.focused, 0);
});

test('a tap elsewhere on the page leaves the field alone', async () => {
  const page = landing();
  await watching(page);

  page.tap('.foot');

  assert.equal(page.field.focused, 0);
});

test('with a game to go back to, the question comes first and no keyboard covers it', async () => {
  const page = landing({ classes: ['resuming'] });
  await watching(page);

  page.tap('.tile');

  assert.equal(page.field.focused, 0);
});

test('nothing is left listening once the page is let go', async () => {
  const page = landing();
  const script = await watching(page);

  script.unwatch(page);
  page.tap('.tile');

  assert.equal(page.field.focused, 0);
});
