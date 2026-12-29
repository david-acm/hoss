// Keeps the screen on during a game (Components/ScreenAwake, docs/away.md): a phone that locks itself while the others play
// would count as leaving. Not for ever: ten minutes without a touch and the screen may turn off as the player has set it, so a
// phone put down and forgotten doesn't run its battery empty.
//
// The browser's screen wake lock goes by itself whenever the page leaves the screen, and can be refused (a low battery, or a
// browser that wants a touch first), so it is asked for again when the page is back and at every touch. A browser without one
// (Safari before iOS 16.4) keeps to the phone's own setting. In the iOS app the host has its own switch: `host` (a .NET object
// with HoldScreen(on)) is asked instead.

const untouched = 10 * 60_000;

/** Keeps the screen on until the handle's stop(). */
export function keepOn(host) {
  let wanted = false;
  let lock = null;
  let asking = false;
  let timer = 0;

  async function hold() {
    if (host) {
      host.invokeMethodAsync("HoldScreen", true).catch(() => {});
      return;
    }
    if (lock || asking || document.hidden || !navigator.wakeLock) return;
    asking = true;
    try {
      const got = await navigator.wakeLock.request("screen");
      if (wanted) {
        lock = got;
        got.addEventListener("release", () => {
          if (lock === got) lock = null;
        });
      } else {
        await got.release();
      }
    } catch {
      // Refused: the next touch asks again.
    } finally {
      asking = false;
    }
  }

  function letGo() {
    wanted = false;
    if (host) host.invokeMethodAsync("HoldScreen", false).catch(() => {});
    const held = lock;
    lock = null;
    held?.release().catch(() => {});
  }

  function touched() {
    const again = !wanted;
    wanted = true;
    clearTimeout(timer);
    timer = setTimeout(letGo, untouched);
    if (!host || again) hold();
  }

  function visible() {
    if (!document.hidden) touched();
  }

  document.addEventListener("pointerup", touched);
  document.addEventListener("keydown", touched);
  document.addEventListener("visibilitychange", visible);
  touched();
  return {
    stop() {
      document.removeEventListener("pointerup", touched);
      document.removeEventListener("keydown", touched);
      document.removeEventListener("visibilitychange", visible);
      clearTimeout(timer);
      if (wanted) letGo();
    },
  };
}
