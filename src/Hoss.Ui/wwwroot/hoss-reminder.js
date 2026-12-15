// The idle reminder (Components/IdleReminder, docs/sound-and-haptics.md): while your move waits, call the page back
// 15, 30 and 60 s into the wait. Any tap or key on the page shows the player is there, so the wait starts over from 0;
// reminders already given stay given (the ones left keep their times, counted from the tap), so a move never gets
// more than the schedule's three. A hidden page never ticks: its timers stop, and showing it again starts the wait
// over. What a reminder does (the tick-tock, the banner's breath) is the page's; this module only keeps time and
// never throws.

let state = null;

function clear() {
  if (!state) return;
  state.timers.forEach(clearTimeout);
  state.timers = [];
}

function nudge() {
  if (!state || state.given >= state.schedule.length) return;
  state.given += 1;
  try {
    state.page.invokeMethodAsync('Nudged', state.given).catch(() => {});
  } catch {
    // The page is gone.
  }
}

// The reminders still due, each at its time from now (the start of the wait).
function arm() {
  clear();
  if (!state || document.hidden) return;
  state.schedule.slice(state.given).forEach(at => state.timers.push(setTimeout(nudge, at)));
}

function restart() {
  if (state) arm();
}

function visibility() {
  if (!state) return;
  if (document.hidden) clear();
  else arm();
}

['pointerdown', 'keydown'].forEach(type => addEventListener(type, restart, { capture: true, passive: true }));
document.addEventListener('visibilitychange', visibility);

/** Starts counting for a new move: `page` (a .NET object with Nudged(n)) is called back at each time of `schedule` (ms). */
export function remind(page, schedule) {
  stop();
  state = { page, schedule: [...schedule].sort((a, b) => a - b), given: 0, timers: [] };
  arm();
}

/** Someone said "Your turn!": the next reminder of this move now (one of the schedule's three, never a fourth). */
export function poke() {
  nudge();
  arm();
}

/** Your move is over (made, or no longer yours): no more reminders. */
export function stop() {
  clear();
  state = null;
}
