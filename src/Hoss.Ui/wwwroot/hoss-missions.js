// The mission path and its rewards (Components/FirstGame/MissionPath and MissionReward): puts the pictures on the page and runs
// their clock. What they show is in hoss-missions-country.js (the wooden table) and hoss-missions-vegas.js (neon).
import { STOPS, SIZES, at, both, placeMarker } from './hoss-missions-art.js';
import { country } from './hoss-missions-country.js';
import { vegas } from './hoss-missions-vegas.js';

const LOOKS = { country, vegas };
const lookOf = name => LOOKS[name] ?? country;

/** How long a reward moves, and the moment that stands for it where nothing may move. */
export const LASTS = 3700, STILL = 2700;

/** The road with `done` of its five missions finished and the marker `at` stops along. `won` is the card the first trick was won with. */
export function roadPicture(name, { done = 0, at: stop = done, letter = '', won = 'AD' } = {}) {
  const look = lookOf(name), all = done >= 5;
  const stops = STOPS.slice(0, 5).map(([x, y], i) => `${i === done ? `<g data-light="">${at(x, y, look.glow, { s: SIZES[i] })}</g>` : ''}<g data-stop="${i + 1}">${at(x, y, look.stop(i, i < done ? 'done' : i === done ? 'now' : 'later', won), { s: SIZES[i] })}</g>`).join('');
  return `<svg viewBox="0 0 390 760">${look.defs}${look.scenery(all)}${stops}<g data-marker="" transform="${placeMarker(stop)}">${look.marker(letter)}</g></svg>`;
}

/** What moves in a reward, `t` milliseconds in: mission 1 to 5. `stamp` is the one word drawn in the person's language, `won` the card they won the first trick with. */
const moves = (name, mission, t, stamp, won) => lookOf(name).rewards[mission - 1](t, stamp, won);
/** A reward's whole picture at that moment, over the table's own felt or grid (MissionReward.razor.css). */
export const rewardPicture = (name, mission, t, stamp = 'SET', won = 'AD') => `<svg viewBox="0 0 390 520">${lookOf(name).stage}<g data-moves="">${moves(name, mission, t, stamp, won)}</g></svg>`;

const still = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;
const runs = new WeakMap();

/** Stops what moves in `host`. */
export function stop(host) {
  runs.get(host)?.();
  runs.delete(host);
}

/** Calls `draw` with 0 to 1 over `ms`, a frame at a time; the promise answers true at the end, or false as something else takes its place. */
function over(host, ms, draw) {
  stop(host);
  return new Promise(done => {
    const began = performance.now();
    let frame = 0;
    runs.set(host, () => { cancelAnimationFrame(frame); done(false); });
    const step = () => {
      const k = Math.min(1, (performance.now() - began) / ms);
      draw(k);
      if (k < 1) frame = requestAnimationFrame(step);
      else { runs.delete(host); done(true); }
    };
    step();
  });
}

export function drawRoad(host, name, state) {
  if (!host) return;
  stop(host);
  host.innerHTML = roadPicture(name, state);
}

/** The next mission in view: on a short screen the path scrolls. */
export const bringToStop = map => (map?.querySelector('[data-state="now"]') ?? map?.querySelector('[data-testid="a-real-game"]'))?.scrollIntoView({ block: 'center' });

/** The sign just earned jumps, then the marker walks on to the next stop. */
export async function walk(host, from, to) {
  const marker = host?.querySelector('[data-marker]');
  if (!marker) return;
  if (!still()) {
    const [x, y] = STOPS[from], sign = host.querySelector(`[data-stop="${from + 1}"]`);
    const jumped = await over(host, 420, k => { const s = 1 + .22 * Math.sin(k * Math.PI); sign?.setAttribute('transform', `translate(${x} ${y}) scale(${s}) translate(${-x} ${-y})`); });
    if (!jumped || !await over(host, 1200, k => marker.setAttribute('transform', placeMarker(from + (to - from) * both(k))))) return;
  }
  marker.setAttribute('transform', placeMarker(to));
}

/** Plays a mission's reward once; its last picture stays. The textures stay put between frames, so the browser loads each once. */
export function playReward(host, name, mission, stamp, won = 'AD') {
  if (!host) return;
  stop(host);
  const began = still() ? STILL : 0;
  host.innerHTML = rewardPicture(name, mission, began, stamp, won);
  const moving = host.querySelector('[data-moves]');
  if (!began) over(host, LASTS, k => { moving.innerHTML = moves(name, mission, k * LASTS, stamp, won); });
}
