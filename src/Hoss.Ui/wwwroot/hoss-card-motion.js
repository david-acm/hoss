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
        motion.style.setProperty('--to-x', px(to.x - area.x));
        motion.style.setProperty('--to-y', px(to.y - area.y));
      }
    });
    layer.setAttribute('data-armed', '');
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
