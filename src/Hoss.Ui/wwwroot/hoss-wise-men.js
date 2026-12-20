// The wise men's two passes (Components/Season/WiseMen): the walk alternates a high pass just below the landing page's
// logo with a low one by their star (the owner's ask). CSS draws both; this only measures where "just below the logo"
// is on this screen and hands it over as custom properties on the procession's root, kept up to date as the page's
// column changes (a font loading, a card shown or dismissed, the window resized):
//   --lift          how far the high pass rides above the low one (0px: no high pass, both keep to the low band);
//   --still-x/-lift where the procession stands under reduced motion: on the high pass, beside the logo, where the
//                   three fit to its left; else on the low band, as the walk would leave them.
// The high pass rides with its feet halfway between the plaque's foot and whatever follows it, beside the plaque and
// behind it; where the page's column comes down to the low band (no ground there), both passes walk high
// (data-passes="high"; on a phone the star and its cross rise with them, --wise-men-star-lift). Where that would put the riders behind the corner bar (a short phone, whose small sign sits beside the
// bar), behind what stands above the sign (BACK TO YOUR GAME) or off the top of the screen, there is no ground up there
// and both passes keep to the low band.
// Nothing is read from a sensor and nothing leaves the page.

const placed = new Map();

function px(value) {
  return `${Math.round(value)}px`;
}

// The low band's riders, sized to its ground: between the page's column and the foot on a desktop or tablet (the foot
// fixed in the corner, out of the column), under the foot on a phone (in the column, at its end). Where the column
// comes down close to the band (a short screen with every link on, or something on top) the riders walk smaller
// rather than behind its last line, never below --min-size; where even that does not fit, there is no ground down
// there (roomy: false) and the riders keep their size for the high pass.
function fit(root, logo) {
  const style = root.style;
  style.removeProperty('--size');
  const css = getComputedStyle(root);
  const size = parseFloat(css.getPropertyValue('--size')) || 76;
  const column = logo?.parentElement;
  if (!column)
    return { size, roomy: true };
  const content = [...column.children]
    .filter(e => getComputedStyle(e).position !== 'fixed')
    .map(e => e.getBoundingClientRect())
    .filter(r => r.height >= 1);
  const end = Math.max(0, ...content.map(r => r.bottom));
  const ground = root.getBoundingClientRect().bottom - end - 4;
  const least = parseFloat(css.getPropertyValue('--min-size')) || size;
  if (ground < least)
    return { size, roomy: false };
  const fitted = Math.floor(Math.min(size, ground));
  if (fitted < size)
    style.setProperty('--size', px(fitted));
  return { size: fitted, roomy: true };
}

// How far the star (and the cross under it) rise with the procession when both passes walk high on a phone, whose
// star stands on the riders' own line: read by SeasonCross's CSS from the page's root.
function liftStar(lift) {
  document.documentElement.style.setProperty('--wise-men-star-lift', px(lift));
}

function place(root) {
  const logo = document.querySelector('h1:has([data-testid=logo])');
  const style = root.style;
  if (!logo) {
    style.removeProperty('--size');
    liftStar(0);
    style.setProperty('--lift', '0px');
    style.setProperty('--still-x', '0px');
    style.setProperty('--still-lift', '0px');
    root.dataset.passes = '1';
    return;
  }

  const { size, roomy } = fit(root, logo);
  const sign = logo.getBoundingClientRect();
  // What follows the plaque on screen (the page may reorder its column, as BACK TO YOUR GAME does): the nearest of its
  // neighbours that starts below it.
  const neighbours = [...(logo.parentElement?.children ?? [])]
    .filter(e => e !== logo)
    .map(e => e.getBoundingClientRect())
    .filter(r => r.height >= 1);
  const tops = neighbours.filter(r => r.top >= sign.bottom - 1).map(r => r.top);
  const below = tops.length ? Math.min(...tops) : sign.bottom;
  // And what sits above it (BACK TO YOUR GAME), which the riders' heads must clear as well as the corner bar.
  const above = Math.max(0, ...neighbours.filter(r => r.bottom <= sign.top + 1).map(r => r.bottom));
  const feet = sign.bottom + Math.max(0, (below - sign.bottom) / 2);

  const low = root.getBoundingClientRect().bottom;
  const bar = document.querySelector('[data-testid=corner-bar]')?.getBoundingClientRect();
  const clear = Math.max(bar ? bar.bottom : 0, above) + 4;
  const high = feet - size >= clear && feet < low - size;
  const lift = high ? low - feet : 0;

  // Reduced motion: standing still on the high pass, centred in the ground left of the plaque, where the three fit.
  const width = size * 2.66;
  const beside = high && sign.left >= width + 16;
  style.setProperty('--lift', px(lift));
  style.setProperty('--still-x', px(beside ? sign.left / 2 - innerWidth / 2 : 0));
  style.setProperty('--still-lift', px(beside ? lift : 0));
  // No ground for the low band (the column comes down to it): both passes walk high, where there is ground up there.
  const highOnly = high && !roomy;
  liftStar(highOnly && !matchMedia('(min-width: 720px)').matches ? lift : 0);
  // No ground anywhere (a short phone whose way back fills the column down to its foot): they stay out.
  root.dataset.passes = highOnly ? 'high' : high ? '2' : roomy ? '1' : 'none';
}

export function start(root) {
  if (!root || placed.has(root))
    return;
  let frame = 0;
  const watch = new ResizeObserver(() => soon());
  const watched = new Set();
  // The page's column may still be on its way (the theme is read before anything paints) or change later (a card
  // shown or dismissed): every change to the page or its size places the passes again, at most once a frame.
  function soon() {
    cancelAnimationFrame(frame);
    frame = requestAnimationFrame(() => {
      for (const e of [document.documentElement, document.querySelector('.landing'), document.querySelector('h1:has([data-testid=logo])')])
        if (e && !watched.has(e)) {
          watched.add(e);
          watch.observe(e);
        }
      place(root);
    });
  }
  const changes = new MutationObserver(soon);
  changes.observe(document.body, { childList: true, subtree: true });
  addEventListener('resize', soon);
  document.fonts?.ready.then(soon);
  place(root);
  soon();
  placed.set(root, () => {
    cancelAnimationFrame(frame);
    liftStar(0);
    watch.disconnect();
    changes.disconnect();
    removeEventListener('resize', soon);
  });
}

export function stop(root) {
  placed.get(root)?.();
  placed.delete(root);
}
