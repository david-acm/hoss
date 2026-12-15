// LEARN TO PLAY's coach bubble (Components/Coach/CoachBubble): it sits over the felt's middle-top, just under the
// partner's badge and their bid or card, so the partner stays in view. Where that is depends on the table's layout
// and on what lies in the partner's spot (a card, a crown above it), so it is measured: the felt gets --coach-top,
// the bubble's top in the felt's own coordinates. Measured again on every render and when the window changes size.
const gap = 6;
let watched = null;

export function place(bubble) {
  const felt = bubble?.closest('.felt');
  if (!felt) return;
  const top = felt.getBoundingClientRect().top;
  let bottom = top;
  const partner = [
    ...document.querySelectorAll('[data-testid=table-seat-top] [data-testid^=seat-badge]'),
    ...felt.querySelectorAll('[data-place=top]'),
  ];
  for (const e of partner) {
    const r = e.getBoundingClientRect();
    if (r.height > 0) bottom = Math.max(bottom, r.bottom);
  }
  felt.style.setProperty('--coach-top', `${Math.round(bottom - top + gap)}px`);

  if (watched !== bubble) {
    watched = bubble;
    window.addEventListener('resize', () => watched?.isConnected && place(watched));
  }
}
