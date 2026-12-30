// The themed reconnect UI (ReconnectModal.razor), after the .NET 10 template: open while Blazor reconnects,
// keep trying while the server is unreachable (a deploy rolling, a phone back from sleep), and reload when the
// server answers but no longer knows this circuit, so the page comes back with a fresh one.
import { start as startWaiting, stop as stopWaiting } from "../hoss-waiting.js";

const modal = document.getElementById("components-reconnect-modal");
const retryEvery = 5000;
let retryTimer = 0;

modal.addEventListener("components-reconnect-state-changed", event => {
  // Blazor's first try (said right after "show") is held for as long as the server takes to wake. A second one means the
  // first failed: there is no server to wait for, and the card's own words say that better.
  const { state, currentAttempt } = event.detail;
  if (state === "show" || (state === "retrying" && currentAttempt === 1)) startWaiting(modal);
  else stopWaiting();
  switch (event.detail.state) {
    case "show":
    case "retrying":
    case "paused":
      if (!modal.open) modal.showModal();
      break;
    case "hide":
      stopRetrying();
      modal.close();
      break;
    case "failed":
      if (!modal.open) modal.showModal();
      startRetrying();
      break;
    case "rejected":       // the server is back but no longer knows this circuit
    case "resume-failed":
      location.reload();
      break;
  }
});

document.getElementById("components-reconnect-button").addEventListener("click", retry);
document.getElementById("components-resume-button").addEventListener("click", resume);

function startRetrying() {
  stopRetrying();
  retryTimer = setInterval(retry, retryEvery);
  document.addEventListener("visibilitychange", retryWhenVisible);
}

function stopRetrying() {
  clearInterval(retryTimer);
  document.removeEventListener("visibilitychange", retryWhenVisible);
}

async function retry() {
  try {
    // true: back on the same circuit. false: the server answered but the circuit is gone. Throws: unreachable.
    if (await Blazor.reconnect()) {
      stopRetrying();
      return;
    }
    stopRetrying();
    await resume();
  } catch {
    // Still unreachable: the timer tries again.
  }
}

async function resume() {
  try {
    if (await Blazor.resumeCircuit()) {
      modal.close();
      return;
    }
  } catch {
    // Fall through to a fresh page.
  }
  location.reload();
}

function retryWhenVisible() {
  if (document.visibilityState === "visible") retry();
}
