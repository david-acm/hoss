// Whether the player's page is on screen (Components/PagePresence, docs/away.md): the server counts a player who closed or
// minimized the game for too long as having left. Says so at once, and again each time the page is hidden or shown. It keeps
// saying it until the page has answered: back from the background the connection may be gone for a moment, and a "shown" that
// got lost would cost the player their seat. Back online it says so once more: that has a lost connection tried again at once
// (GameHubClient.ShowPageAsync).

const again = 1000;

/** Watches the page for `page` (a .NET object with PageShown(shown)); the handle's stop() ends it. */
export function watch(page) {
  let told = null;
  let timer = 0;
  let over = false;

  async function tell() {
    clearTimeout(timer);
    const shown = !document.hidden;
    if (over || shown === told) return;
    told = null;   // until it is answered, the page's last word is not known to have arrived
    timer = setTimeout(tell, again);
    try {
      await page.invokeMethodAsync("PageShown", shown);
    } catch {
      return;   // no connection: the timer says it again
    }
    told = shown;
    if (shown === !document.hidden) clearTimeout(timer);
  }

  function online() {
    told = null;
    tell();
  }

  document.addEventListener("visibilitychange", tell);
  window.addEventListener("online", online);
  tell();
  return {
    stop() {
      over = true;
      clearTimeout(timer);
      document.removeEventListener("visibilitychange", tell);
      window.removeEventListener("online", online);
    },
  };
}
