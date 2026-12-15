// The page's way back when the game on it has stopped (#211; Layout/ErrorCard.razor). A classic script, loaded right
// after the card, in the web host's App and the iOS app's index.html. Blazor shows #blazor-error-ui when its app on the
// page fails, and from then on the page does nothing (blazor.webview.js and blazor.web.js stop it on purpose). Most often
// in the iOS app back from a long pause, when iOS has ended the web view's process and the page was loaded again; a
// fresh page then just works. So the first time, the script hides the card and reloads the page by itself, the table
// URL (and SeatMemory) bringing the player back to their seat. Not more than once a minute: a page that stops again
// within the minute shows the card instead, and TRY AGAIN reloads it. The time of the last reload is kept for the tab
// only (sessionStorage hoss-recover, docs/privacy-inventory.md); a page that cannot keep it never reloads by itself.
(function () {
  'use strict';

  var Key = 'hoss-recover';
  var Quiet = 60 * 1000;

  var card = document.getElementById('blazor-error-ui');
  if (!card || card.dataset.watched === 'true')
    return;
  card.dataset.watched = 'true';
  var retry = card.querySelector('[data-testid=recover-retry]');
  var handled = false;

  function shown() {
    return card.style.display !== '' && card.style.display !== 'none';
  }

  // True when the page may reload by itself now (and the time is kept); false when it did so within the minute, or
  // cannot keep the time.
  function mayReload() {
    try {
      var now = Date.now();
      var last = Number(sessionStorage.getItem(Key)) || 0;
      if (Math.abs(now - last) < Quiet)
        return false;
      sessionStorage.setItem(Key, String(now));
      return true;
    } catch (e) {
      return false;
    }
  }

  function onChange() {
    if (handled || !shown())
      return;
    handled = true;
    if (mayReload()) {
      card.style.display = 'none';
      location.reload();
      return;
    }
    if (retry)
      retry.focus();
  }

  if (retry)
    retry.addEventListener('click', function (e) {
      e.preventDefault();
      location.reload();
    });
  new MutationObserver(onChange).observe(card, { attributes: true, attributeFilter: ['style'] });
  onChange();
})();
