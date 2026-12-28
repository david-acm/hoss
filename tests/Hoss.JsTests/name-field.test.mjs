// hoss-name-field.js: the landing page's name field. Done (Enter) submits it, a name wiped by mistake comes back, and a
// name that was changed slides from the field into the welcome line. (The slide on screen is E2E: GreetingShould.)
import { test } from 'node:test';
import assert from 'node:assert/strict';
import { fresh } from './fresh.mjs';

/** A name field and its line as the script reads them, and the page's own events on them. */
function nameField({ name = '', greeted = false, zoom = 1 } = {}) {
  const listeners = {};
  const classes = new Set(greeted ? ['greeted'] : []);
  const properties = {};
  const heard = [];
  let finish;
  const field = {
    value: name, blurred: 0,
    blur() { this.blurred++; page.leave(); },
    dispatchEvent(e) { heard.push([e.type, this.value]); return true; },
    getBoundingClientRect: () => ({ left: 34 * zoom, top: 390 * zoom, height: 58 * zoom }),
  };
  const span = {
    style: {},
    getBoundingClientRect() {
      const shift = this.style.transform === 'translateX(100px)' ? 100 : 0;
      return { left: (240 + shift) * zoom, top: 408 * zoom, height: 26 * zoom };
    },
  };
  const block = {
    dataset: {},
    classList: { contains: c => classes.has(c) },
    style: { setProperty: (k, v) => { properties[k] = v; }, removeProperty: k => { delete properties[k]; } },
    querySelector: s => ({ '#name': field, '.greeting-name': classes.has('greeted') ? span : null })[s] ?? null,
    addEventListener: (type, heardBy) => { listeners[type] = heardBy; },
    removeEventListener: (type, heardBy) => { if (listeners[type] === heardBy) delete listeners[type]; },
    getAnimations: () => [{ finished: new Promise(done => { finish = done; }) }],
  };
  const observers = [];
  globalThis.MutationObserver = class {
    constructor(changed) { this.changed = changed; }
    observe() { observers.push(this); }
    disconnect() { observers.splice(observers.indexOf(this), 1); }
  };
  globalThis.getComputedStyle = e => (e === field ? { fontSize: '21px', paddingLeft: '14px' } : { fontSize: '20px' });
  const page = {
    block, field, span, properties, heard, listeners,
    landing: { querySelector: s => (s === '.name-block' ? block : null) },
    focus() { listeners.focusin?.({ target: field }); },
    leave() { listeners.focusout?.({ target: field }); },
    press(key, more = {}) { listeners.keydown?.({ key, target: field, ...more }); },
    /** The server's answer: the line stands over the field, or makes way for it. */
    greet(on = true) {
      if (on) classes.add('greeted'); else classes.delete('greeted');
      for (const o of [...observers]) o.changed();
    },
    async finish() { finish?.(); await new Promise(r => setImmediate(r)); },
  };
  return page;
}

async function watching(page) {
  const { watchName } = await fresh('hoss-name-field.js');
  return watchName(page.landing);
}

test('Done leaves the field, so the keyboard goes and the name is submitted', async () => {
  const page = nameField();
  await watching(page);
  page.focus();
  page.field.value = 'Dee';

  page.press('Enter');

  assert.equal(page.field.blurred, 1);
});

test('other keys, and an Enter that picks a word being composed, leave the field alone', async () => {
  const page = nameField();
  await watching(page);
  page.focus();

  page.press('a');
  page.press('Enter', { isComposing: true });

  assert.equal(page.field.blurred, 0);
});

test('a new name slides from the field into the line', async () => {
  const page = nameField();
  await watching(page);
  page.focus();
  page.field.value = 'Dee';
  page.leave();

  page.greet();

  assert.equal(page.block.dataset.nameMotion, 'in');
  assert.equal(page.properties['--name-from-x'], '-192px');   // the text's left edge, 34 + 14, seen from the line's 240
  assert.equal(page.properties['--name-from-y'], '-2px');     // the field's middle, 419, seen from the name's, 421
  assert.equal(page.properties['--name-from-scale'], '1.05');
  assert.equal(page.span.style.transform, '');
});

test('on a page drawn larger the name still starts where it was typed', async () => {
  const page = nameField({ zoom: 1.3 });
  await watching(page);
  page.focus();
  page.field.value = 'Dee';
  page.leave();

  page.greet();

  assert.equal(page.properties['--name-from-x'], '-192px');
});

test('the slide leaves nothing behind once it is over', async () => {
  const page = nameField();
  await watching(page);
  page.focus();
  page.field.value = 'Dee';
  page.leave();
  page.greet();

  await page.finish();

  assert.equal(page.block.dataset.nameMotion, undefined);
  assert.deepEqual(page.properties, {});
});

test('a name that was not changed brings the line back without a slide', async () => {
  const page = nameField({ name: 'Dee', greeted: true });
  await watching(page);
  page.focus();
  page.greet(false);
  page.leave();

  page.greet();

  assert.equal(page.block.dataset.nameMotion, undefined);
});

test('a name wiped by mistake comes back, and the page hears of it', async () => {
  const page = nameField({ name: 'Dee', greeted: true });
  await watching(page);
  page.focus();
  page.greet(false);
  page.field.value = '  ';

  page.leave();
  page.greet();

  assert.equal(page.field.value, 'Dee');
  assert.deepEqual(page.heard, [['input', 'Dee']]);
  assert.equal(page.block.dataset.nameMotion, undefined);
});

test('an empty field that was always empty stays empty', async () => {
  const page = nameField();
  await watching(page);
  page.focus();

  page.leave();

  assert.equal(page.field.value, '');
  assert.deepEqual(page.heard, []);
});

test('the field taking the focus again before the server answers gets no slide over what is being typed', async () => {
  const page = nameField();
  await watching(page);
  page.focus();
  page.field.value = 'Dee';
  page.leave();
  page.focus();

  page.greet();

  assert.equal(page.block.dataset.nameMotion, undefined);
});

test('the field taking the focus again ends the slide at once', async () => {
  const page = nameField();
  await watching(page);
  page.focus();
  page.field.value = 'Dee';
  page.leave();
  page.greet();

  page.focus();

  assert.equal(page.block.dataset.nameMotion, undefined);
});

test('the server never hears a tap on the field: it would answer with a late focus that brings the keyboard back', async () => {
  const page = nameField();
  await watching(page);
  let stopped = 0;

  page.listeners.click({ target: page.field, stopPropagation() { stopped++; } });

  assert.equal(stopped, 1);
});

test('nothing is left listening once the page is let go', async () => {
  const page = nameField();
  const letGo = await watching(page);

  letGo();

  assert.deepEqual(page.listeners, {});
});
