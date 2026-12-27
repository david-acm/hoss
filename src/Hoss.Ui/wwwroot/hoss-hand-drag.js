// Arranging your hand (Components/Hand): drag a card with a mouse, a finger or a pen and drop it in a new place. One path of
// pointer events for all three and the iOS app's web view (HTML5 drag-and-drop doesn't work on touch). A press only becomes
// a drag once it has moved a little, so a tap stays a tap, and the click that ends a drag is swallowed: a drag never chooses
// or plays a card. The cards are moved with `translate` alone (their states use `transform`), so the page keeps its layout
// until the drop has landed; then .NET is told the new order (Hand.Arrange), and as Blazor draws the cards in it, the
// translates are taken off in the same frame. While a hand is dragged (data-dragging) hoss-card-motion.js leaves it alone.

const slack = { mouse: 5, touch: 10, pen: 10 };   // how far a press moves before it is a drag, px
const above = { mouse: 6, touch: 22, pen: 6 };    // the lifted card sits this far above its press, so a finger doesn't hide it
const margin = 4;                                 // and this far inside the screen's edges, so nothing ever scrolls
const forgetClick = 400;                          // ms after a drop in which its click may still come
const patience = 2000;                            // ms the page has to answer a drop: it never does if the connection was lost under it
// The cards' entrances (PlayingCard.razor.css, the last one under reduced motion); Blazor adds the scope to their names.
const entrances = /^card-(deal|receive|fade)\b/;

const names = cards => cards.map(card => card.dataset.testid);
const same = (a, b) => a.length === b.length && a.every((name, i) => name === b[i]);

/** Makes the cards of `hand` movable; `owner` (the Hand component) hears of each new order. Returns { dispose }. */
export function attach(hand, owner) {
  const reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
  const slot = [...hand.children].find(el => el.dataset.testid === 'hand-slot');
  const listening = new AbortController();
  let press = null;     // a card held down that isn't in the air: it hasn't moved enough yet, or can't be lifted yet
  let drag = null;      // the card in the air, or just dropped and waiting for the page to draw it in its place
  let swallow = false;  // the click that ends a drag, or any press that moved, is no tap
  let forget = 0;
  const late = new Set();   // the orders the page was told and didn't answer in time: it may still draw them

  const cardsOf = () => [...hand.children].filter(el => el.dataset.testid?.startsWith('card-'));
  // Being dealt, or landing from the partner: it isn't in the hand yet. (The coach's glow is no reason to wait: it never ends.)
  const flying = card => card.getAnimations().some(a => entrances.test(a.animationName) && a.playState === 'running');
  // Where card i lies while the lifted one would land at drag.to: the ones between make room by one place.
  const placeOf = i => {
    const { from, to } = drag;
    return i === from ? to : i > from && i <= to ? i - 1 : i < from && i >= to ? i + 1 : i;
  };
  const offsetOf = i => (i === drag.from && !drag.dropped ? drag.at : { x: drag.lefts[placeOf(i)] - drag.lefts[i], y: 0 });

  function lift(e) {
    const cards = cardsOf();
    const from = names(cards).indexOf(press.name);
    if (from < 0 || cards.some(flying)) return;
    const box = hand.getBoundingClientRect();
    drag = {
      id: press.id, pointer: press.pointer, x: press.x, y: press.y, from, to: from, at: { x: 0, y: 0 }, dropped: false,
      names: names(cards), lefts: cards.map(card => card.offsetLeft),
      left: box.left, top: box.top + cards[from].offsetTop, width: cards[from].offsetWidth, height: cards[from].offsetHeight,
    };
    press = null;
    // The moves keep coming to the hand, wherever the pointer goes and even as Blazor replaces the card under it.
    try { hand.setPointerCapture(drag.id); } catch { /* the pointer has just gone: its end comes by itself */ }
    hand.dataset.dragging = '';
    Object.assign(slot.style, { top: `${cards[from].offsetTop}px`, width: `${drag.width}px`, height: `${drag.height}px` });
    follow(e);
  }

  function follow(e) {
    const within = (value, low, high) => Math.max(low, Math.min(high, value));
    drag.at = {
      x: within(e.clientX - drag.x, margin - drag.left - drag.lefts[drag.from], window.innerWidth - margin - drag.width - drag.left - drag.lefts[drag.from]),
      y: within(e.clientY - drag.y - (above[drag.pointer] ?? above.touch), margin - drag.top, window.innerHeight - margin - drag.height - drag.top),
    };
    drag.to = nearest();
    draw();
  }

  function nearest() {
    const x = drag.lefts[drag.from] + drag.at.x;
    return drag.lefts.reduce((best, left, i) => (Math.abs(left - x) < Math.abs(drag.lefts[best] - x) ? i : best), 0);
  }

  /** The page drew the same cards in another order under the drag: it goes on from there, the card where it is on the screen. */
  function goOnFrom(cards) {
    const { names: were, lefts, from } = drag;
    drag.names = names(cards);
    drag.lefts = cards.map(card => card.offsetLeft);
    drag.from = drag.names.indexOf(were[from]);
    const shift = drag.lefts[drag.from] - lefts[from];
    drag.x += shift;
    drag.at.x -= shift;
    if (!drag.dropped) drag.to = nearest();
    draw();
  }

  /** Puts every card where the drag has it. The cards may be new elements: Blazor draws them anew as your turn comes. */
  function draw() {
    cardsOf().forEach((card, i) => {
      const { x, y } = offsetOf(i);
      card.style.translate = x || y ? `${x}px ${y}px` : '';
      if (i === drag.from) card.dataset.lifted = drag.dropped ? 'landing' : '';
    });
    slot.style.left = `${drag.lefts[drag.to]}px`;
  }

  /** Lets go of the card over place `to`: it glides there, and once it has landed the page hears of a new order. */
  function drop(to) {
    const dropped = drag;
    dropped.to = to;
    dropped.dropped = true;
    draw();
    forgetSoon();
    const glide = reduced.matches ? 0 : parseFloat(getComputedStyle(document.documentElement).getPropertyValue('--hoss-motion-quick')) || 0;
    setTimeout(() => {
      if (drag !== dropped) return;   // the hand changed meanwhile
      if (to === dropped.from) return end();
      const order = [];
      dropped.names.forEach((name, i) => { order[placeOf(i)] = name.slice('card-'.length); });
      // Drawn in its new order before the answer comes (changed); if it wasn't, the page didn't take it.
      const back = () => { if (drag === dropped) slideFromHere(); };
      const told = String(order.map(name => `card-${name}`));
      late.delete(told);
      setTimeout(() => {
        if (drag !== dropped) return;
        late.add(told);
        back();
      }, patience);
      owner.invokeMethodAsync('Arrange', order).then(back, back);
    }, glide);
  }

  /** Takes the drag off the hand: the cards lie where the page has them. */
  function end() {
    drag = null;
    delete hand.dataset.dragging;
    cardsOf().forEach(card => {
      card.style.translate = '';
      delete card.dataset.lifted;
    });
  }

  /** Ends the drag, each card sliding from where it was on the screen (none that is already in its place). */
  function slideFromHere() {
    const from = new Map(drag.names.map((name, i) => {
      const { x, y } = offsetOf(i);
      return [name, { left: drag.left + drag.lefts[i] + x, dy: y }];
    }));
    end();
    window.hossMotion?.slideHand(from);
  }

  const noTap = () => {
    swallow = true;
    clearTimeout(forget);
  };
  const forgetSoon = () => {
    clearTimeout(forget);
    forget = setTimeout(() => { swallow = false; }, forgetClick);
  };
  const release = () => {
    if (press?.moved) forgetSoon();
    press = null;
  };

  const cancel = () => {
    release();
    if (drag && !drag.dropped) drop(drag.from);
  };

  const on = (target, type, fn, options) => target.addEventListener(type, fn, { ...options, signal: listening.signal });

  on(window, 'pointerdown', e => {
    if (!e.isPrimary) return;   // a second finger changes nothing
    swallow = false;
    cancel();   // a drag whose end never came
    const card = e.button === 0 && hand.contains(e.target) ? e.target.closest('[data-testid^="card-"]') : null;
    if (card) press = { id: e.pointerId, pointer: e.pointerType, name: card.dataset.testid, x: e.clientX, y: e.clientY };
  }, { capture: true });

  on(window, 'pointermove', e => {
    if (drag && !drag.dropped && e.pointerId === drag.id) return follow(e);
    if (press?.id !== e.pointerId) return;
    if (!press.moved && Math.hypot(e.clientX - press.x, e.clientY - press.y) > (slack[press.pointer] ?? slack.touch)) {
      press.moved = true;
      noTap();
    }
    // Not while the last drop is on its way to the page: the card is lifted as soon as it is there.
    if (press.moved && !drag) lift(e);
  });

  on(window, 'pointerup', e => {
    if (press?.id === e.pointerId) release();
    if (drag && !drag.dropped && e.pointerId === drag.id) drop(drag.to);
  });

  // The finger of a drag is the drag's alone: else the browser takes a quick one for a flick and swallows the tap after it.
  // Asked of the touched card too: its moves go on coming to it, and only to it, when Blazor has replaced it.
  const keep = e => {
    if ((press?.moved || drag && !drag.dropped) && e.cancelable) e.preventDefault();
  };
  on(hand, 'touchmove', keep, { passive: false });
  on(hand, 'touchstart', e => on(e.target, 'touchmove', keep, { passive: false }), { passive: true });

  const lost = e => {
    if (e.pointerId === press?.id || e.pointerId === drag?.id) cancel();
  };
  on(window, 'pointercancel', lost);
  // The hand's own: a finger is captured by the card it touched, which loses it to the hand as the drag starts.
  on(hand, 'lostpointercapture', e => { if (e.target === hand) lost(e); });
  on(window, 'blur', cancel);
  on(document, 'visibilitychange', () => { if (document.hidden) cancel(); });
  on(window, 'keydown', e => { if (e.key === 'Escape') cancel(); });
  on(window, 'resize', () => {
    release();
    if (drag) end();   // every place has moved
  });

  on(window, 'click', e => {
    if (!swallow) return;
    e.preventDefault();
    e.stopImmediatePropagation();
  }, { capture: true });

  // The page drew the hand anew. The same cards in the same order (your turn came, so they take taps now): the drag goes on.
  // So it does under a late answer to a drop before it. Otherwise it is over: the order it asked for is there, or a card came
  // or went.
  const changes = new MutationObserver(() => {
    const cards = cardsOf();
    const answered = late.delete(String(names(cards)));
    if (!drag) return;
    if (same(names(cards), drag.names)) draw();
    else if (answered && same(names(cards).sort(), [...drag.names].sort())) goOnFrom(cards);
    else slideFromHere();
  });
  changes.observe(hand, { childList: true });

  // The page rewrites a card's style as its motion ends (the deal's, once the bidding is over), and the drag's offset goes with
  // it: put it back before anything is painted. Only an offset that is gone is, so the drag's own writing starts no round of its own.
  const styles = new MutationObserver(() => {
    if (drag && cardsOf().some((card, i) => !card.style.translate && (offsetOf(i).x || offsetOf(i).y))) draw();
  });
  styles.observe(hand, { subtree: true, attributes: true, attributeFilter: ['style'] });

  return {
    dispose() {
      listening.abort();
      changes.disconnect();
      styles.disconnect();
      clearTimeout(forget);
      if (drag) end();
    },
  };
}
