// The first game (Pages/Learn): each step asks for one tap, so the focus goes to that one control as it comes. A keyboard's
// Enter and a screen reader's double tap then answer the step; a finger notices nothing (no scroll, no ring).
export function focusTarget(root) {
  const target = root?.querySelector('button[data-coach="focus"]:not(:disabled)');
  if (target && document.activeElement !== target) target.focus({ preventScroll: true });
}

/** Whether the device asks for less motion: the timeline is then stepped by hand (Components/GameTimeline). */
export const reducedMotion = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

/** The timeline's board opens under its WATCH button: the page scrolls so all of it shows. */
export const bringIntoView = root => root?.scrollIntoView({ block: 'center', behavior: reducedMotion() ? 'auto' : 'smooth' });

// ---- What the words are about ----

const TAP = 'button[data-coach="focus"]:not(:disabled)';
const HAND = 62;   // how far the drawn hand reaches from its tip (Components/FirstGame/PointingHand)

/** The box round all of them, or null when none is on the page. */
export function around(boxes) {
  const seen = boxes.filter(b => b.width > 0 && b.height > 0);
  if (!seen.length) return null;
  const [x, y] = [Math.min(...seen.map(b => b.left)), Math.min(...seen.map(b => b.top))];
  return { x, y, w: Math.max(...seen.map(b => b.right)) - x, h: Math.max(...seen.map(b => b.bottom)) - y };
}

/**
 * Where the fingertip goes on a box: near its foot, so the box can still be read, coming from below; or, where the hand would
 * cover the words (or leave the screen), near its top, coming from above.
 */
export function tipOn(box, { words, height }) {
  const tall = box.h > 60;
  const x = box.x + box.w * (box.w > 150 ? .5 : .62);
  const y = box.y + box.h - (tall ? box.h * .3 : box.h * .25);
  const foot = words && box.y + box.h <= words.y + 1 ? words.y : height;
  return y + HAND > foot + (tall ? 30 : 0) ? { x, y: box.y + box.h * (tall ? .3 : .25), down: true } : { x, y, down: false };
}

const rounded = ({ x, y, w, h }, r) =>
  `M${x + r} ${y}h${w - 2 * r}a${r} ${r} 0 0 1 ${r} ${r}v${h - 2 * r}a${r} ${r} 0 0 1 ${-r} ${r}h${2 * r - w}a${r} ${r} 0 0 1 ${-r} ${-r}v${2 * r - h}a${r} ${r} 0 0 1 ${r} ${-r}z`;

/** The whole screen but the boxes, as a path: what is darkened. */
export const allBut = (boxes, width, height) =>
  `path(evenodd, "M0 0h${width}v${height}h${-width}z${boxes.map(b => rounded(b, Math.min(8, b.w / 2, b.h / 2))).join('')}")`;

const wider = (b, by) => ({ x: b.x - by, y: b.y - by, w: b.w + 2 * by, h: b.h + 2 * by });

let letGo = () => {};

/**
 * Points at what a step is about: `looks` are selectors, each ringed; with `tap` the finger goes to the thing to tap (which has a
 * glow of its own), otherwise to the first of them, and the rest of the screen darkens. Nothing to point at takes it all away.
 * The cards may still be landing, so it all follows them for a moment, and again when the screen turns.
 */
export function point(root, looks, tap) {
  letGo();
  letGo = () => {};
  const layer = root?.querySelector('[data-testid="learn-pointing"]');
  if (!layer) return;
  const [dim, rings, finger] = layer.children;
  layer.dataset.on = tap ? 'tap' : looks.length ? 'look' : '';
  rings.replaceChildren(...looks.map(() => document.createElement('i')));
  if (!layer.dataset.on) return;

  const words = root.querySelector('[data-words]');
  let [frame, tip] = [0, ''];
  const place = () => {
    // The layer covers the screen; its own size says what a pixel is worth where the page is zoomed.
    const own = layer.getBoundingClientRect(), k = (layer.offsetWidth || own.width) / (own.width || 1);
    const find = (where, selector) => {
      const box = around([...where.querySelectorAll(selector)].map(e => e.getBoundingClientRect()));
      return box && { x: (box.x - own.left) * k, y: (box.y - own.top) * k, w: box.w * k, h: box.h * k };
    };
    const [width, height] = [own.width * k, own.height * k];
    const boxes = looks.map(selector => find(root, selector));
    const panel = find(root, '[data-words], [data-words] > button');
    boxes.forEach((box, i) => {
      const ring = rings.children[i];
      ring.hidden = !box;
      if (box) Object.assign(ring.style, { left: `${box.x - 2}px`, top: `${box.y - 2}px`, width: `${box.w + 4}px`, height: `${box.h + 4}px` });
    });
    if (!tap) dim.style.clipPath = allBut([...boxes.filter(Boolean).map(b => wider(b, 2)), panel && wider(panel, 3)].filter(Boolean), width, height);

    const target = tap ? find(root, TAP) : boxes[0];
    finger.toggleAttribute('hidden', !target);
    if (!target) return;
    const { x, y, down } = tipOn(target, { words: panel, height });
    const next = `${Math.round(x)}px ${Math.round(y)}px`;
    if (next === tip) return;
    if (!tip) {
      // It sets off from the underlined words.
      const start = words && (find(words, '[data-from]') ?? panel);
      if (start) {
        finger.style.transition = 'none';
        finger.style.translate = `${Math.round(start.x + start.w / 2)}px ${Math.round(start.y + start.h)}px`;
        finger.getBoundingClientRect();
        finger.style.transition = '';
      }
    }
    tip = next;
    finger.style.translate = next;
    finger.toggleAttribute('data-down', down);
  };

  const until = performance.now() + 1500;
  const follow = () => {
    place();
    if (performance.now() < until) frame = requestAnimationFrame(follow);
  };
  follow();
  window.addEventListener('resize', place);
  letGo = () => {
    cancelAnimationFrame(frame);
    window.removeEventListener('resize', place);
  };
}
