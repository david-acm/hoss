// Hoss card motion: the part CSS can't do on its own. The table renders the motion as attributes
// (TrickArea: data-arrive-from on a card new on the felt, data-collect-to on a trick taken); this script
// sees those elements the moment Blazor inserts them (a MutationObserver runs before the browser paints),
// measures where the card really comes from or goes to — your hand card, a seat's card backs or badge —
// writes that into the CSS variables the animations use, and arms them (data-armed). It also slides your
// remaining hand cards together when one leaves (FLIP), and jolts the felt when the right bar slams down on it
// (data-slam). Timings are the theme's --hoss-motion-* tokens.
(() => {
  const handCards = '[data-testid=hand] > [data-testid^="card-"]';
  const handRects = new Map();
  const reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
  // Asked by the table (Game.razor) once: under reduced motion a deal only fades in, so the bidding waits less.
  window.hossMotion = { reduced: () => reduced.matches };

  const shown = el => (el && el.getBoundingClientRect().width > 0 ? el : null);
  const centre = r => ({ x: r.left + r.width / 2, y: r.top + r.height / 2, w: r.width });
  const px = v => `${Math.round(v)}px`;
  const variable = name => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
  const token = name => variable(`--hoss-motion-${name}`);

  // Where a seat sits on screen: you are your hand (or your name when it is empty); the others are their
  // card backs (desktop) or their badge (phone).
  function seat(place) {
    if (place === 'bottom')
      return shown(document.querySelector('[data-testid=hand]')) ?? shown(document.querySelector('[data-testid=my-badge]'));
    const spot = document.querySelector(`[data-testid=table-seat-${place}]`);
    return shown(spot?.querySelector('[data-testid^="card-backs-"]')) ?? shown(spot?.querySelector('[data-testid^="seat-badge-"]'));
  }

  // A card's resting centre on the felt, unaffected by any animation on it (layout offsets, not transforms).
  function restingCentre(motion) {
    const slot = motion.closest('.slot');
    if (!slot) return centre(motion.getBoundingClientRect());
    const r = slot.getBoundingClientRect();
    return { x: r.left + motion.offsetLeft + motion.offsetWidth / 2, y: r.top + motion.offsetTop + motion.offsetHeight / 2, w: motion.offsetWidth };
  }

  function arrive(motion) {
    const to = restingCentre(motion);
    const place = motion.dataset.arriveFrom;
    const card = motion.querySelector('[data-testid^="card-"]');
    const held = place === 'bottom' && card ? handRects.get(card.dataset.testid) : null;
    const from = held ? centre(held) : seat(place) && centre(seat(place).getBoundingClientRect());
    if (from && to.w > 0) {
      motion.style.setProperty('--from-x', px(from.x - to.x));
      motion.style.setProperty('--from-y', px(from.y - to.y));
      if (held) motion.style.setProperty('--from-scale', (held.width / to.w).toFixed(3));
    }
    motion.setAttribute('data-armed', '');
    if (motion.hasAttribute('data-slam')) shake(motion);
  }

  // The right bar hits the felt: the felt jolts down, rocks and settles, as the card lands (its arrival delay plus a
  // card's flight) for the impact's time, --hoss-slam-shake at most. Never with reduced motion.
  function shake(motion) {
    const felt = motion.closest('[data-testid=table]');
    if (!felt || reduced.matches) return;
    const delay = (parseFloat(getComputedStyle(motion).getPropertyValue('--arrive-delay')) || 0) + (parseFloat(token('card-play')) || 0);
    const duration = parseFloat(token('slam-impact')) || 0;
    const d = parseFloat(variable('--hoss-slam-shake')) || 0;
    if (duration <= 0 || d <= 0) return;
    const at = (x, y) => ({ translate: `${px(x * d)} ${px(y * d)}` });
    felt.animate([at(0, 0), at(0, 1), at(-.7, -.45), at(.5, .3), at(-.25, -.1), at(0, 0)], { duration, delay, easing: 'ease-out' });
  }

  function winnerBadge(place) {
    if (place === 'bottom')
      return shown(document.querySelector('[data-testid=my-badge]'));
    return shown(document.querySelector(`[data-testid=table-seat-${place}] [data-testid^="seat-badge-"]`));
  }

  function celebrateWinnerBadge(layer) {
    const place = layer.dataset.collectTo;
    const badge = winnerBadge(place);
    if (!badge) return;
    const delay = parseFloat(getComputedStyle(layer).getPropertyValue('--collect-delay')) || 0;
    const collectMs = parseFloat(token('trick-collect')) || 0;
    const arriveAt = reduced.matches ? delay : delay + collectMs;
    const plusText = layer.dataset.trickPlus || '+1 TRICK';

    setTimeout(() => {
      if (reduced.matches) {
        badge.setAttribute('data-trick-won', 'reduced');
        setTimeout(() => badge.removeAttribute('data-trick-won'), 680);
        return;
      }
      badge.setAttribute('data-trick-won', 'pop');
      const plus = document.createElement('span');
      plus.className = 'trick-plus';
      plus.setAttribute('data-testid', 'trick-plus');
      plus.setAttribute('aria-hidden', 'true');
      plus.textContent = plusText;
      badge.appendChild(plus);
      setTimeout(() => {
        badge.removeAttribute('data-trick-won');
        plus.remove();
      }, 680);
    }, arriveAt);
  }

  function collect(layer) {
    const area = centre(layer.getBoundingClientRect());
    const target = seat(layer.dataset.collectTo);
    const to = target ? centre(target.getBoundingClientRect()) : null;
    layer.querySelectorAll('.card-motion').forEach((motion, i, all) => {
      const at = restingCentre(motion);
      // A loose pile in the middle: each card a little off the centre, turned a little.
      const fan = i - (all.length - 1) / 2;
      motion.style.setProperty('--gather-x', px(area.x - at.x + fan * at.w * .12));
      motion.style.setProperty('--gather-y', px(area.y - at.y + fan * at.w * .04));
      motion.style.setProperty('--gather-rot', `${(fan * 7).toFixed(1)}deg`);
      if (to) {
        const dx = to.x - area.x;
        const dy = to.y - area.y;
        const dist = Math.hypot(dx, dy) || 1;
        // Curved arc midpoint bowed gently upward/outward perpendicular to the travel vector.
        const bend = Math.min(34, Math.max(18, dist * .14));
        const nx = -dy / dist;
        const ny = dx / dist;
        const sign = ny <= 0 ? 1 : -1;
        motion.style.setProperty('--to-x', px(dx));
        motion.style.setProperty('--to-y', px(dy));
        motion.style.setProperty('--arc-x', px(dx * .55 + nx * bend * sign));
        motion.style.setProperty('--arc-y', px(dy * .55 + ny * bend * sign));
      }
    });
    layer.setAttribute('data-armed', '');
    celebrateWinnerBadge(layer);
  }

  // Your hand after a card left it: each card starts where it was and slides into its new place.
  function closeGap() {
    if (reduced.matches) return;
    const duration = parseFloat(token('hand-close')) || 0;
    const easing = token('card-ease') || 'ease-out';
    document.querySelectorAll(handCards).forEach(card => {
      const before = handRects.get(card.dataset.testid);
      if (!before) return;
      const dx = before.left - card.getBoundingClientRect().left;
      if (Math.abs(dx) > .5)
        card.animate([{ translate: `${dx}px 0` }, { translate: '0 0' }], { duration, easing });
    });
  }

  function rememberHand() {
    handRects.clear();
    document.querySelectorAll(handCards).forEach(card => handRects.set(card.dataset.testid, card.getBoundingClientRect()));
  }

  const within = (node, selector) =>
    node.nodeType !== 1 ? [] : [...(node.matches(selector) ? [node] : []), ...node.querySelectorAll(selector)];

  new MutationObserver(records => {
    const added = records.flatMap(r => [...r.addedNodes]);
    // An element can be added and inside another added one in the same batch: each is armed once.
    new Set(added.flatMap(n => within(n, '[data-collect-to]:not([data-armed])'))).forEach(collect);
    new Set(added.flatMap(n => within(n, '[data-arrive-from]:not([data-armed])'))).forEach(arrive);
    if (records.some(r => r.removedNodes.length > 0 && r.target.nodeType === 1 && r.target.matches('[data-testid=hand]')))
      closeGap();
    rememberHand();
  }).observe(document.documentElement, { childList: true, subtree: true });

  // The play itself starts with a tap: remember the hand as it is right then.
  document.addEventListener('pointerdown', rememberHand, true);
  window.addEventListener('resize', rememberHand);
})();

// While the page is hidden (another app, another tab) <html> carries data-page-hidden, so the background decorations'
// CSS animations (the wise men's walk) pause instead of running unseen.
(() => {
  const mark = () => {
    if (document.hidden) document.documentElement.dataset.pageHidden = '';
    else delete document.documentElement.dataset.pageHidden;
  };
  document.addEventListener('visibilitychange', mark);
  mark();
})();

// A shout by a seat (TableReactions): its bubble goes by that seat's badge, wherever the layout has put it, so it reads
// as said by that seat. The side seats and you: just above the badge, its tail pointing down at it, centred on it but
// kept on the table. The seat across: beside its badge, on the side its card backs are not, the tail pointing back at
// it, clear of the trick in the middle of the felt; where the row has no room for the shout, under the badge and to the
// right of the trick's top card, the tail reaching up to the badge.
// Placed as the bubble is inserted (before it is painted), and again when the window changes size. Without this
// script the bubbles keep the CSS's own spots.
(() => {
  const edge = 4;   // a bubble keeps this far inside the shouts' layer
  const reach = 9;  // the tail's length plus a hair: the gap between a bubble and its badge
  const bubbles = '[data-testid=reaction].seat';

  function badgeOf(spot) {
    const badge = spot === 'bottom'
      ? document.querySelector('[data-testid=my-badge]')
      : document.querySelector(`[data-testid=table-seat-${spot}] [data-testid^="seat-badge-"]`);
    return badge && badge.getBoundingClientRect().width > 0 ? badge : null;
  }

  // Whether a bubble's words run past its inside (its tail, drawn outside it, doesn't count). Offset sizes, so the pop
  // it starts with doesn't count either.
  function overflows(bubble) {
    const words = bubble.querySelector('.words');
    const style = getComputedStyle(bubble);
    return !!words && words.offsetWidth > bubble.clientWidth - parseFloat(style.paddingLeft) - parseFloat(style.paddingRight);
  }

  function place(bubble) {
    const layer = bubble.closest('[data-testid=reactions]');
    const badge = badgeOf(bubble.dataset.spot);
    if (!layer || !badge) return;
    bubble.style.maxWidth = '';
    bubble.style.minWidth = '';
    const l = layer.getBoundingClientRect();
    const b = badge.getBoundingClientRect();
    const width = layer.clientWidth;
    const x = b.left + b.width / 2 - l.left;
    const set = (name, value) => bubble.style.setProperty(name, `${Math.round(value)}px`);
    const centred = w => Math.min(Math.max(edge, x - w / 2), width - edge - w);

    if (bubble.dataset.spot === 'top') {
      // Beside the badge, on the side its seat has nothing else on (a desktop draws the card backs to its right).
      const things = [...(badge.closest('[data-testid=table-seat-top]') ?? badge).children]
        .map(e => e.getBoundingClientRect()).filter(r => r.width > 0 && r.left >= b.right - 1);
      const rightOf = things.length === 0;
      // Its lean and its pop take a little more than the edge at the side it grows towards.
      const room = rightOf ? width - 2 * edge - (b.right - l.left + reach) : b.left - l.left - reach - 2 * edge;
      bubble.dataset.placed = rightOf ? 'right-of' : 'left-of';
      // Beside it only on one or two lines: a taller bubble would hang down over the felt's corner.
      bubble.style.whiteSpace = 'nowrap';
      const line = bubble.offsetHeight;
      bubble.style.whiteSpace = '';
      bubble.style.maxWidth = `${Math.max(0, Math.floor(room))}px`;
      if (room > 0 && !overflows(bubble) && bubble.offsetHeight <= line * 1.8) {
        const top = b.top - l.top - 2;
        set('--bubble-left', rightOf ? b.right - l.left + reach : b.left - l.left - reach - bubble.offsetWidth);
        set('--bubble-top', top);
        set('--tail-at', b.top + b.height / 2 - l.top - top);
        return;
      }

      // No room beside it: under the badge, to the right of the trick's top card, the tail reaching up to the badge.
      const felt = document.querySelector('[data-testid=table]');
      const f = felt?.getBoundingClientRect();
      const card = (felt && parseFloat(getComputedStyle(felt).getPropertyValue('--trick-card-w'))) || 60;
      const left = (f ? f.left + f.width / 2 - l.left : x) + card / 2 + 10;
      bubble.dataset.placed = 'below';
      bubble.style.maxWidth = `${Math.max(0, Math.floor(width - 3 * edge - left))}px`;
      // A word too long for that room widens the bubble, which then reaches back over the card's edge.
      bubble.style.minWidth = 'min-content';
      const w = bubble.offsetWidth;
      const from = Math.max(edge, Math.min(left, width - 3 * edge - w));
      set('--bubble-left', from);
      set('--bubble-top', b.bottom - l.top + reach);
      set('--tail-at', Math.max(12, Math.min(b.right - l.left - 16 - from, w - 12)));
      return;
    }

    bubble.dataset.placed = 'above';   // first: its width follows the spot (a side seat's bubble keeps to its strip)
    const w = bubble.offsetWidth;
    // Yours goes above the whole status line, whose words may stand taller than your badge.
    const over = bubble.dataset.spot === 'bottom' ? Math.min(b.top, (badge.closest('.status-line') ?? badge).getBoundingClientRect().top) : b.top;
    set('--bubble-left', centred(w));
    set('--bubble-bottom', l.bottom - over + reach);
    set('--tail-at', x - centred(w));
  }

  const within = node => node.nodeType !== 1 ? [] : [...(node.matches(bubbles) ? [node] : []), ...node.querySelectorAll(bubbles)];

  new MutationObserver(records => records.flatMap(r => [...r.addedNodes]).flatMap(within).forEach(place))
    .observe(document.documentElement, { childList: true, subtree: true });
  window.addEventListener('resize', () => document.querySelectorAll(bubbles).forEach(place));
})();
