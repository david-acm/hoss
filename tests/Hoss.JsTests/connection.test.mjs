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

// The script's own display of the banner (issue 332, review of PR #339): on the web the page runs on the server, and
// while the browser is offline the circuit cannot send a render, so the script shows and hides the banner element
// itself. A fake banner element, a fake MutationObserver (called by the test, as a Blazor render would change the
// element) and a fetch whose answer the test decides.

function bannerElement() {
  const attributes = new Map();
  const text = { textContent: "" };
  const classes = new Set();
  return {
    hidden: true,
    dataset: {
      offlineEn: "You're offline — Hoss will be ready to play once you're back online",
      offlineEs: "Estás sin conexión",
      reconnectingEn: "Reconnecting...",
      reconnectingEs: "Reconectando...",
    },
    classList: { toggle: (name, on) => (on ? classes.add(name) : classes.delete(name)), has: name => classes.has(name) },
    setAttribute: (name, value) => attributes.set(name, value),
    removeAttribute: name => attributes.delete(name),
    getAttribute: name => attributes.get(name) ?? null,
    querySelector: selector => (selector === ".connection-text" ? text : null),
    get text() {
      return text.textContent;
    },
  };
}

const observers = [];
class FakeMutationObserver {
  constructor(callback) {
    this.callback = callback;
    this.active = false;
  }
  observe() {
    this.active = true;
    if (!observers.includes(this)) observers.push(this);
  }
  disconnect() {
    this.active = false;
  }
}

/** A Blazor render of the banner as "nothing to say": hidden, no state. */
function blazorRendersNothing(element) {
  element.hidden = true;
  element.removeAttribute("data-testid");
  element.dataset.state = "none";
  for (const observer of observers) if (observer.active) observer.callback([]);
}

async function watchedBanner({ online = true, lang = "en" } = {}) {
  const page = browser();
  navigator.onLine = online;
  observers.length = 0;
  globalThis.MutationObserver = FakeMutationObserver;
  globalThis.location = { href: "http://localhost/", origin: "http://localhost" };
  document.documentElement = { lang };
  const server = { reachable: true, checks: 0 };
  globalThis.fetch = async () => {
    server.checks++;
    if (!server.reachable) throw new TypeError("Failed to fetch");
    return { ok: true };
  };
  const element = bannerElement();
  const connection = await fresh("hoss-connection.js");
  const calls = [];
  const banner = { invokeMethodAsync: (method, arg) => (calls.push([method, arg]), Promise.resolve()) };
  await connection.watch(banner, element, "http://localhost/health/live");
  const goOffline = async () => {
    navigator.onLine = false;
    page.page.fire("offline");
    await page.settle();
  };
  const comeOnline = async () => {
    navigator.onLine = true;
    page.page.fire("online");
    await page.settle();
  };
  return { page, connection, element, server, calls, goOffline, comeOnline };
}

test("shows the offline notice itself when the device goes offline, in the page's language", async () => {
  const { element, goOffline } = await watchedBanner();
  assert.equal(element.hidden, true, "nothing to say while online");
  await goOffline();
  assert.equal(element.hidden, false);
  assert.equal(element.dataset.state, "offline");
  assert.equal(element.getAttribute("data-testid"), "connection-status");
  assert.equal(element.text, "You're offline — Hoss will be ready to play once you're back online");

  const spanish = await watchedBanner({ lang: "es" });
  await spanish.goOffline();
  assert.equal(spanish.element.text, "Estás sin conexión");
});

test("shows the offline notice itself when the page opens with the device offline", async () => {
  const { element } = await watchedBanner({ online: false });
  assert.equal(element.hidden, false);
  assert.equal(element.dataset.state, "offline");
});

test("puts the offline notice back when a Blazor render hides it while the device is offline", async () => {
  const { element, goOffline } = await watchedBanner();
  await goOffline();
  blazorRendersNothing(element);
  assert.equal(element.hidden, false, "the script still decides while the device is offline");
  assert.equal(element.dataset.state, "offline");
  assert.equal(element.getAttribute("data-testid"), "connection-status");
});

test("says it is reconnecting when the network comes back, then clears once the server answers", async () => {
  const { element, goOffline, comeOnline } = await watchedBanner();
  await goOffline();
  let answer;
  globalThis.fetch = () => new Promise(resolve => (answer = resolve));
  await comeOnline();
  assert.equal(element.hidden, false);
  assert.equal(element.dataset.state, "reconnecting");
  assert.equal(element.text, "Reconnecting...");
  answer({ ok: true });
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(element.hidden, true, "the server answered: handed back to Blazor");
  assert.equal(element.getAttribute("data-testid"), null);
});

test("keeps checking, and clears by itself, when the network is back but the server does not answer yet", async () => {
  const { page, element, server, goOffline, comeOnline } = await watchedBanner();
  await goOffline();
  server.reachable = false;
  await comeOnline();
  assert.equal(element.hidden, false);
  assert.equal(element.dataset.state, "offline", "back online, but the server is not reached yet");

  const before = server.checks;
  page.clock.advance(5000);
  await page.settle();
  assert.ok(server.checks > before, "the script checks the server again while it holds the notice");

  server.reachable = true;
  page.clock.advance(5000);
  await page.settle();
  assert.equal(element.hidden, true, "the server answers again: the notice clears without another offline/online cycle");
  assert.equal(element.getAttribute("data-testid"), null);

  const checks = server.checks;
  page.clock.advance(60000);
  await page.settle();
  assert.equal(server.checks, checks, "once cleared, the script stops checking");
  blazorRendersNothing(element);
  assert.equal(element.hidden, true, "and no longer puts the notice back");
});

test("checks again as soon as the page is visible again while the server is not reached", async () => {
  const { page, element, server, goOffline, comeOnline } = await watchedBanner();
  await goOffline();
  server.reachable = false;
  await comeOnline();
  server.reachable = true;
  page.show();
  await page.settle();
  assert.equal(element.hidden, true);
});

test("stops checking when the device goes offline again, and when the page stops watching", async () => {
  const { page, connection, server, goOffline, comeOnline } = await watchedBanner();
  await goOffline();
  server.reachable = false;
  await comeOnline();
  await goOffline();
  let checks = server.checks;
  page.clock.advance(60000);
  await page.settle();
  assert.equal(server.checks, checks, "offline: the retry waits for the network to come back");

  await comeOnline();
  connection.unwatch();
  checks = server.checks;
  page.clock.advance(60000);
  await page.settle();
  assert.equal(server.checks, checks, "unwatched: no retry is left");
  assert.equal(page.clock.pending, 0, "no timer is left");
});
