// The mission path with neon: a boulevard through the desert at night, past signs and palms in glass tubes, to a casino where a
// real game waits; its rewards are signs too, over the neon table's own grid (hoss-missions.js). The sand and the asphalt have
// tiles of their own (tools/textures/render.py). Every sign here is made up. Nothing flashes more than twice in a
// second (WCAG 2.3.1): a sign that fails dims, and then is dark.
import { FACE, RED, THEM, US, along, at, both, burst, cardOf, clamp, dice, into, letters, made, mix, n, out, part, roadEdges, roadShape, spring, suit, suitPath, tile, times, wide } from './hoss-missions-art.js';

const NIGHT = '#0A0A1A', DARK = '#16123A', YELLOW = '#FFE600', PINK = '#FF2D6B', CYAN = '#00E5FF', GREEN = '#39FF88', ORANGE = '#FF9A3D', VIOLET = '#9B5CFF', WHITE = '#FFF6FF';

// Flat cards with a hard shadow, as the table's are (CardShadow).
const card = cardOf({ shadow: [[3, 0, .35]], band: .08 });

/** A glass tube: its glow, its colour, and the white of the gas; `lit` 1 is on, 0 is a dark tube. */
const tube = (d, colour, width = 3, { lit = 1, more = '' } = {}) => {
  const line = `d="${d}" fill="none" stroke-linecap="round" stroke-linejoin="round" ${more}`;
  return `<path ${line} stroke="#3A3466" stroke-width="${n(width)}"/>`
    + (lit > 0 ? `<g opacity="${n(lit)}"><path ${line} stroke="${colour}" stroke-width="${n(width * 3.6)}" opacity=".16"/><path ${line} stroke="${colour}" stroke-width="${n(width * 2.1)}" opacity=".32"/><path ${line} stroke="${colour}" stroke-width="${n(width)}"/><path ${line} stroke="${WHITE}" stroke-width="${n(width * .32)}" opacity=".85"/></g>` : '');
};
const suitTube = (kind, x, y, size, colour, width = 3, lit = 1) => at(x, y, `<g transform="translate(-12 -12)">${tube(suitPath(kind), colour, width / (size / 24), { lit })}</g>`, { s: size / 24 });
const box = (w, h, r) => `M${-w / 2 + r} ${-h / 2}H${w / 2 - r}A${r} ${r} 0 0 1 ${w / 2} ${-h / 2 + r}V${h / 2 - r}A${r} ${r} 0 0 1 ${w / 2 - r} ${h / 2}H${-w / 2 + r}A${r} ${r} 0 0 1 ${-w / 2} ${h / 2 - r}V${-h / 2 + r}A${r} ${r} 0 0 1 ${-w / 2 + r} ${-h / 2}Z`;
const ring = r => `M${-r} 0A${r} ${r} 0 1 1 ${r} 0A${r} ${r} 0 1 1 ${-r} 0Z`;

/** A sign's box of painted metal: lit from above, its edge turned. */
const plate = (d, o = 1) => `<g opacity="${n(o)}"><path d="${d}" fill="${DARK}"/><path d="${d}" fill="url(#v-metal)"/><path d="${d}" fill="none" stroke="#6B5FB8" stroke-width="1.2" opacity=".55"/></g>`;

/** HOSS in four bent tubes, each letter 26 by 40, about the middle. */
const HOSS = ['M0 0V40M24 0V40M0 20H24', 'M12 0C-4 0 -4 40 12 40S28 0 12 0Z', 'M23 6C18 -3 1 -2 1 10S23 18 23 30S5 43 0 33', 'M23 6C18 -3 1 -2 1 10S23 18 23 30S5 43 0 33'];
const hossSign = (size, colour, width, lit = () => 1) => at(0, 0, HOSS.map((d, i) => `<g transform="translate(${-70 + i * 38} -20)">${tube(d, colour, width, { lit: lit(i) })}</g>`).join(''), { s: size });

/** Bulbs along a box's edge; they light in turn, slowly, as the sign's `t` goes on. */
const bulbs = (w, h, step, t, on = 1) => {
  const across = Math.round(w / step), down = Math.round(h / step), spots = [];
  for (let i = 0; i < across; i++) spots.push([-w / 2 + i * w / across, -h / 2]);
  for (let i = 0; i < down; i++) spots.push([w / 2, -h / 2 + i * h / down]);
  for (let i = 0; i < across; i++) spots.push([w / 2 - i * w / across, h / 2]);
  for (let i = 0; i < down; i++) spots.push([-w / 2, h / 2 - i * h / down]);
  return spots.map(([x, y], i) => {
    const light = on * (.35 + .65 * Math.max(0, Math.cos((i / 3 - t / 900) * Math.PI * 2)));
    return `<circle cx="${n(x)}" cy="${n(y)}" r="3.4" fill="#4A3A1E"/><circle cx="${n(x)}" cy="${n(y)}" r="6.5" fill="${YELLOW}" opacity="${n(light * .25)}"/><circle cx="${n(x)}" cy="${n(y)}" r="3" fill="#FFF3A8" opacity="${n(light)}"/>`;
  }).join('');
};

/** A clay chip: its edge spots, a turned rim, the inlay sunk in the middle. */
const chip = (r, colour, rim = WHITE) => `<circle r="${r}" fill="${colour}"/>${times(6, i => `<path d="M${n(-r * .2)} ${n(-r * .98)}H${n(r * .2)}L${n(r * .15)} ${n(-r * .7)}H${n(-r * .15)}Z" fill="${rim}" transform="rotate(${i * 60})"/>`)}<circle r="${r}" fill="url(#v-clay)" opacity=".2"/><circle r="${r}" fill="url(#v-round)"/><circle r="${n(r * .96)}" fill="none" stroke="#FFF" stroke-width="${n(r * .03)}" opacity=".4"/><circle r="${n(r * .75)}" fill="#000" opacity=".4"/><circle r="${n(r * .72)}" fill="${NIGHT}"/><circle r="${n(r * .72)}" fill="none" stroke="${rim}" stroke-width="${n(r * .05)}" opacity=".7"/>`;

const fade = (id, stops, line = 'x1="0" y1="0" x2="0" y2="1"', kind = 'linear') =>
  `<${kind}Gradient id="${id}" ${line}>${stops.map(([offset, colour, o = 1]) => `<stop offset="${offset}" stop-color="${colour}"${o < 1 ? ` stop-opacity="${o}"` : ''}/>`).join('')}</${kind}Gradient>`;
// What both the road and the rewards are made of.
const shared = fade('v-metal', [[0, '#8C7BE0', .38], [.08, '#6A5AC0', .2], [.5, '#3A2F80', .05], [1, '#000', .35]])
  + fade('v-round', [[0, '#FFF', .38], [.45, '#FFF', 0], [.75, '#000', .1], [1, '#000', .5]], 'cx=".4" cy=".28" r=".78"', 'radial')
  + fade('v-side', [[0, '#000', .55], [.25, '#FFF', .22], [.5, '#FFF', 0], [1, '#000', .6]], 'x1="0" y1="0" x2="1" y2="0"')
  + fade('v-drum', [[0, '#000', .62], [.3, '#000', .08], [.5, '#FFF', .12], [.7, '#000', .08], [1, '#000', .62]])
  + fade('v-case', [[0, '#C9A6FF', .5], [.1, '#FFF', .1], [.5, '#000', 0], [1, '#000', .45]])
  + fade('v-chrome', [[0, '#F4F1FF'], [.4, '#A8A2D8'], [.55, '#5E588E'], [1, '#C9C3F0']])
  + fade('v-pool', [[0, '#9B5CFF', .42], [.6, '#9B5CFF', .16], [1, '#9B5CFF', 0]], '', 'radial');

const POOLS = [PINK, GREEN, CYAN, YELLOW, '#000'];
const defs = `<defs>${shared}${POOLS.map((colour, i) => fade(`v-pool-${i}`, [[0, colour], [.45, colour, .5], [1, colour, 0]], '', 'radial')).join('')}
  ${tile('v-sand-1', 'sand', { scale: .34 })}${tile('v-sand-2', 'sand', { scale: .5 })}${tile('v-sand-3', 'sand', { scale: .72 })}${tile('v-sand-4', 'sand')}${tile('v-tar', 'asphalt', { scale: .7 })}${tile('v-clay', 'asphalt', { scale: .4 })}
  ${[[2, 290, 420], [3, 436, 580], [4, 606, 800]].map(([i, y1, y2]) => fade(`v-brow-${i}`, [[0, '#FF6FC0', .34], [.22, '#9B5CFF', .14], [.6, '#08041A', 0], [1, '#08041A', .55]], `gradientUnits="userSpaceOnUse" x1="0" y1="${y1}" x2="0" y2="${y2}"`)).join('')}
  ${fade('v-wall', [[0, '#5B46B8', .5], [.5, '#2A1A66', .25], [1, '#D23A78', .34]])}${fade('v-dusk', [[0, '#FF5EA8', 0], [.06, '#FF5EA8', .34], [1, '#FF5EA8', 0]])}${fade('v-door', [[0, '#FFF3A8', .6], [1, '#FFF3A8', 0]])}${fade('v-glow', [[0, '#FFF9B0', .9], [.55, YELLOW, .6], [.75, YELLOW, .2], [1, YELLOW, 0]], '', 'radial')}
  <linearGradient id="v-sky" gradientUnits="userSpaceOnUse" x1="0" y1="-60" x2="0" y2="222"><stop offset="0" stop-color="${NIGHT}"/><stop offset=".55" stop-color="#26104E"/><stop offset=".85" stop-color="#6A1B73"/><stop offset="1" stop-color="#D23A78"/></linearGradient>
  <linearGradient id="v-sand" gradientUnits="userSpaceOnUse" x1="0" y1="205" x2="0" y2="760"><stop offset="0" stop-color="#3A1650"/><stop offset=".25" stop-color="#22123F"/><stop offset="1" stop-color="#100C26"/></linearGradient>
  <linearGradient id="v-road" gradientUnits="userSpaceOnUse" x1="0" y1="190" x2="0" y2="760"><stop offset="0" stop-color="#4A3566"/><stop offset=".5" stop-color="#2B2450"/><stop offset="1" stop-color="#1F1B3E"/></linearGradient>
  <linearGradient id="v-gold" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FFF9B0"/><stop offset=".5" stop-color="${YELLOW}"/><stop offset="1" stop-color="#FFB200"/></linearGradient>
  <linearGradient id="v-beam" x1="0" y1="1" x2="0" y2="0"><stop offset="0" stop-color="${CYAN}" stop-opacity=".42"/><stop offset="1" stop-color="${CYAN}" stop-opacity="0"/></linearGradient>
</defs>`;

// ---- The boulevard ----

const stars = times(240, i => `<circle cx="${n(-1100 + dice(i) * 2590)}" cy="${n(-380 + dice(i + 200) * 500)}" r="${n(.6 + dice(i + 400) * 1.1)}" fill="${WHITE}" opacity="${n(.35 + dice(i + 600) * .6)}"/>`);

/** What a tube throws on the sand: a pool of its own colour. */
const pool = (x, y, rx, ry, colour, o = .5) => `<ellipse cx="${x}" cy="${y}" rx="${rx}" ry="${ry}" fill="url(#v-pool-${POOLS.indexOf(colour)})" opacity="${o}"/>`;

/** A hotel on the skyline: dark, its windows lit here and there, a tube along its roof. */
const hotel = (x, w, h, colour, seed) => `<path d="M${x} 216V${216 - h}H${x + w}V216Z" fill="#1A1140"/><path d="M${x} 216V${216 - h}H${x + w}V216Z" fill="url(#v-wall)"/><path d="M${x + w - 4} 216V${216 - h}h4V216Z" fill="#000" opacity=".3"/>${times(Math.floor(w / 6) * Math.floor(h / 8), i => {
  const row = Math.floor(i / Math.floor(w / 6)), col = i % Math.floor(w / 6);
  return dice(i + seed) > .5 ? `<rect x="${n(x + 2 + col * 6)}" y="${n(216 - h + 5 + row * 8)}" width="2.6" height="3.6" fill="${['#FFD98A', '#FF8FC2', '#8FE9FF'][Math.floor(dice(i + seed + 9) * 3)]}" opacity=".8"/>` : '';
})}${tube(`M${x} ${216 - h}H${x + w}`, colour, 1.8)}`;

const wheel = at(66, 168, `<path d="M-15 48L0 0L15 48" stroke="#4A3A80" stroke-width="3" fill="none"/>${times(8, i => `<path d="M0 0V-32" stroke="#6B57B0" stroke-width="1" transform="rotate(${i * 45 + 10})"/>`)}${tube(ring(32), VIOLET, 2)}${times(8, i => `<circle cy="-32" r="3.4" fill="${[PINK, CYAN, YELLOW, GREEN][i % 4]}" transform="rotate(${i * 45 + 10})"/>`)}<circle r="4" fill="${YELLOW}"/>`);

const palm = (x, y, s) => at(x, y, `${pool(2, 2, 30, 7, PINK)}${tube('M0 0C-3 -18 2 -34 0 -52', ORANGE, 3)}${['M0 -52C-10 -66 -24 -62 -28 -48', 'M0 -52C-14 -56 -22 -46 -20 -34', 'M0 -52C10 -66 24 -62 28 -48', 'M0 -52C14 -56 22 -46 20 -34', 'M0 -52C-2 -64 4 -70 10 -72'].map(d => tube(d, GREEN, 2.6)).join('')}`, { s });
const cactus = (x, y, s) => at(x, y, `${pool(2, 2, 28, 7, GREEN)}${tube('M0 0V-46M0 -16H-13V-30M0 -24H13V-38', GREEN, 4.4)}`, { s });
/** A roadside sign on a post: an arrow of bulbs and a suit in tubes. */
const arrowSign = (x, y, s, kind, colour) => at(x, y, `${pool(0, 2, 36, 8, colour)}<path d="M-3 0V-60H3V0Z" fill="#3A3466"/><g transform="translate(0 -62)">${plate(box(56, 42, 7))}${tube(box(56, 42, 7), colour, 2.4)}${suitTube(kind, 0, 0, 27, YELLOW, 2.2)}</g>${tube('M-22 -92H10M2 -99L11 -92L2 -85', CYAN, 2.4)}`, { s });
const dicePair = (x, y, s) => at(x, y, [[-13, -12, -12, PINK, [[-5, -5], [5, 5], [0, 0]]], [13, -11, 14, CYAN, [[-5, -5], [5, 5], [5, -5], [-5, 5]]]].map(([dx, dy, r, colour, pips]) =>
  at(dx, dy, `${plate(box(22, 22, 4))}${tube(box(22, 22, 4), colour, 2)}${pips.map(([px, py]) => `<circle cx="${px}" cy="${py}" r="2" fill="${WHITE}"/>`).join('')}`, { r })).join(''), { s });

/** The end of the road: lit, its doors are open and its lights sweep the sky. */
const casino = lit => at(270, 168, `
  ${lit ? `<path d="M-26 -10L-96 -190H-46Z" fill="url(#v-beam)"/><path d="M26 -10L96 -190H46Z" fill="url(#v-beam)"/>` : ''}
  <path d="M-62 30V-4H62V30Z" fill="#241452"/><path d="M-62 -4L-50 -14H50L62 -4Z" fill="#3A1F78"/>
  <path d="M-34 -14C-34 -46 34 -46 34 -14Z" fill="#2E1766"/>${tube('M-34 -14C-34 -46 34 -46 34 -14', PINK, 2.4, { lit: lit ? 1 : .8 })}
  ${suitTube('S', 0, -25, 17, YELLOW, 1.7, lit ? 1 : .85)}
  ${tube('M-62 -4H62', CYAN, 2, { lit: lit ? 1 : .8 })}
  ${times(6, i => `<path d="M${-55 + i * 19 + (i > 2 ? 15 : 0)} 30V2" stroke="#5B3FA8" stroke-width="3"/>`)}
  <rect x="-11" y="6" width="22" height="24" rx="2" fill="${lit ? '#FFF3A8' : '#0F0A24'}"/>${tube('M-11 30V6H11V30', YELLOW, 1.6, { lit: lit ? 1 : .7 })}
  ${times(11, i => `<circle cx="${-55 + i * 11}" cy="-9" r="1.7" fill="#FFF3A8" opacity="${lit ? 1 : .5}"/>`)}
  ${lit ? '<path d="M-11 30L-40 76H40L11 30Z" fill="url(#v-door)"/>' : ''}`, { s: 1.06 });

const dashes = times(34, i => {
  const u = .2 + i * .2, [x, y] = along(u), [x2, y2] = along(u + .09), w = mix(1.2, 4, clamp((y - 190) / 570));
  return `<path d="M${n(x)} ${n(y)}L${n(x2)} ${n(y2)}" stroke="${YELLOW}" stroke-width="${n(w)}" stroke-linecap="round" opacity=".8"/>`;
});

/** The edges' tubes, thinner as they go. */
const edges = (() => {
  const { left, right } = roadEdges(2);
  return [[left, CYAN], [right, PINK]].map(([points, colour]) => times(4, i => {
    const from = Math.floor(i * points.length / 4), some = points.slice(from, Math.floor((i + 1) * points.length / 4) + 1);
    return tube(`M${some.join('L')}`, colour, 4 - i * .7);
  })).join('');
})();

/** A dune: rippled sand, the finer the farther, the city's light along its brow. */
const ridge = (i, d, fill, colour) => `${made(`path d="${d}V1100H-240Z"`, fill, `v-sand-${i}`, .42)}<path d="${d}V1100H-240Z" fill="url(#v-brow-${i})"/><path d="${d}" fill="none" stroke="${colour}" stroke-width="1.6" opacity=".55"/>`;

/** The tubes' light on the tar beside them. */
const shine = [[CYAN, 0], [PINK, 1]].map(([colour, side]) => [.9, .78].map(share => { const e = roadEdges(0, share); return `<path d="M${(side ? e.right : e.left).join('L')}" fill="none" stroke="${colour}" stroke-width="7" opacity=".09"/>`; }).join('')).join('');

const skyline = `<path d="M-240 222V176L-170 130L-110 168L-50 120L10 172L60 138L120 184L190 142L240 176L320 124L390 170L450 132L520 176L630 128V222Z" fill="#1E0F45"/><path d="M-240 176L-170 130L-110 168L-50 120L10 172L60 138L120 184L190 142L240 176L320 124L390 170L450 132L520 176L630 128" fill="none" stroke="${VIOLET}" stroke-width="1.4" opacity=".6"/>
  ${hotel(-190, 44, 70, PINK, 1)}${hotel(-132, 36, 104, CYAN, 2)}${hotel(-76, 52, 62, YELLOW, 3)}${hotel(-16, 30, 88, PINK, 4)}${hotel(104, 34, 74, GREEN, 5)}${hotel(146, 30, 102, CYAN, 6)}${hotel(182, 26, 56, ORANGE, 7)}${hotel(338, 30, 84, PINK, 8)}${hotel(374, 40, 116, VIOLET, 9)}${hotel(424, 50, 68, CYAN, 10)}${hotel(488, 38, 96, YELLOW, 11)}`;
const desert = `${made('rect x="-240" y="210" width="870" height="900"', 'url(#v-sand)', 'v-sand-1', .3)}
  ${ridge(2, 'M-240 322Q-100 300 0 330Q110 282 230 318Q320 330 390 308T630 312', '#2A1450', VIOLET)}
  ${ridge(3, 'M-240 456Q-100 440 0 470Q140 420 270 462Q330 474 390 456T630 458', '#201043', VIOLET)}
  ${ridge(4, 'M-240 626Q-100 608 0 640Q120 590 240 626Q320 636 390 616T630 622', '#170C33', VIOLET)}
  ${palm(446, 430, .9)}${palm(-58, 730, 1.4)}${cactus(440, 640, 1.2)}`;

const scenery = lit => `<rect x="-1110" y="-400" width="2610" height="640" fill="url(#v-sky)"/>${stars}
  ${wide('v-skyline', skyline)}${wheel}${wide('v-desert', desert)}<rect x="-1110" y="208" width="2610" height="60" fill="url(#v-dusk)"/>
  ${casino(lit)}
  ${made(`path d="${roadShape(0)}"`, 'url(#v-road)', 'v-tar', .5)}${shine}${dashes}${edges}
  ${palm(364, 356, .62)}${dicePair(24, 378, .8)}${arrowSign(364, 498, .82, 'D', PINK)}${cactus(24, 560, .95)}${palm(356, 704, 1.15)}${palm(40, 420, .5)}${arrowSign(-62, 486, 1, 'H', CYAN)}`;

const LOCK = '<rect x="-10" y="-3" width="20" height="16" rx="3" fill="#A8A2D8"/><path d="M-6 -3V-8a6 6 0 0 1 12 0V-3" fill="none" stroke="#A8A2D8" stroke-width="3.6"/><circle cy="5" r="2.6" fill="#26204A"/>';
const ICONS = [
  (won = 'AD') => at(0, 1, [-14, -5, 4, 13].map((r, i) => at(i * 4 - 6, 0, card(['10D', 'QD', '9D', won][i], 19), { r })).join('')),
  suitTube('H', 0, 1, 30, PINK, 2.8),
  tube('M-7 15V-15L10 -9L-7 -2', US, 2.8),
  tube('M-5 16V2L-1 -2', THEM, 2.6) + tube('M4 2L13 7L9 17L-1 12Z', THEM, 2.2),
  [[-8, -8, 'JD'], [8, 8, 'JH']].map(([x, r, c]) => at(x, 1, card(c, 21), { r })).join(''),
];
const COLOURS = ['#0091C7', '#C4164A', '#1C8F4E', '#B0268A', '#8A5B00'];

const stop = (i, state, won) => `${pool(0, 33, 40, 9, state === 'later' ? '#000' : state === 'now' ? YELLOW : CYAN, .7)}`
  + chip(32, state === 'later' ? '#4B4580' : COLOURS[i], state === 'later' ? '#8D86C4' : WHITE) + (state === 'later' ? LOCK : i ? ICONS[i] : ICONS[0](won));

/** The light behind the next one. */
const glow = '<circle r="54" fill="url(#v-glow)"/>';

const marker = letter => `<path d="M0 23L-7 12H7Z" fill="${YELLOW}"/><circle r="21" fill="${YELLOW}" opacity=".22"/><circle r="17" fill="url(#v-gold)" stroke="${NIGHT}" stroke-width="2"/><circle r="16" fill="url(#v-round)" opacity=".7"/>${letters(letter, 1, 7, 15, NIGHT)}`;

// ---- The rewards ----

const sweep = (t, colour) => at(195, 930, times(5, i => `<path d="M-10 0L-120 -1400H120L10 0Z" fill="${colour}" opacity=".065" transform="rotate(${n((i - 2) * 24 + Math.sin(t / 1100 + i * 1.7) * 9)})"/>`));
const floor = (y = 446) => `<ellipse cx="195" cy="${y}" rx="190" ry="24" fill="url(#v-pool)"/>`;
/** A stack of chips, `up` of the way from under the words. */
const stack = (x, y, count, colour, up) => up <= 0 ? '' : at(x, y + (1 - up) * 190, times(count, i => `<g transform="translate(0 ${-i * 11})"><path d="M-34 0V9A34 11 0 0 0 34 9V0Z" fill="${colour}"/>${[-22, 0, 22].map(px => `<path d="M${px - 5} ${n(9.5 - Math.abs(px) * .16)}V${n(18.5 - Math.abs(px) * .16)}H${px + 5}V${n(9.5 - Math.abs(px) * .16)}Z" fill="${WHITE}" opacity=".85"/>`).join('')}<ellipse rx="34" ry="11" fill="${colour}"/><path d="M-34 0V9A34 11 0 0 0 34 9V0A34 11 0 0 1 -34 0Z" fill="url(#v-side)"/><ellipse rx="34" ry="11" fill="none" stroke="${WHITE}" stroke-width="1" opacity=".5"/>${i === count - 1 ? `<ellipse rx="21" ry="6.5" fill="${NIGHT}"/>` : ''}</g>`));
const coins = (i, colour) => i % 3 ? `<circle r="6" fill="${colour}"/><circle r="3.4" fill="none" stroke="${NIGHT}" stroke-width="1.2" opacity=".6"/>` : `<rect x="-5" y="-3" width="10" height="6" rx="1" fill="${colour}"/>`;
/** A firework: sparks out from one point, then falling and fading. */
const firework = (t, x, y, colour, size = 1) => t <= 0 || t > 1500 ? '' : at(x, y, times(14, i => {
  const a = i / 14 * Math.PI * 2, far = out(t / 1500) * 120 * size, near = far * clamp(.3 + t / 1500), drop = (t / 1000) ** 2 * 26;
  return `<path d="M${n(Math.cos(a) * near)} ${n(Math.sin(a) * near + drop * .8)}L${n(Math.cos(a) * far)} ${n(Math.sin(a) * far + drop)}" stroke="${i % 2 ? colour : WHITE}" stroke-width="3" stroke-linecap="round"/>`;
}), { o: clamp((1500 - t) / 800) });
/** A tube coming on: one dip on the way, and then it holds. */
const comesOn = k => k <= 0 ? 0 : k < .35 ? k / .35 * .8 : k < .55 ? mix(.8, .25, (k - .35) / .2) : mix(.25, 1, clamp((k - .55) / .3));

const rewards = [
  (t, word, won = 'AD') => {   // four cards land inside a sign of running lights, and the chips pile up beside them: one trick, yours
    const all = ['10D', 'QD', '9D', won], from = [[-80, 60], [470, 80], [-80, 560], [470, 600]], lit = comesOn(part(t, 950, 1500));
    return sweep(t, CYAN) + floor()
      + at(195, 236, `${plate(box(264, 260, 20), .9 * part(t, 700, 1000))}${tube(box(244, 240, 14), US, 4, { lit })}${part(t, 700, 1000) >= 1 ? bulbs(272, 268, 22, t, lit) : ''}`)
      + at(195, 236, all.map((c, i) => { const k = out(part(t, i * 130, 520 + i * 130)); return at(mix(from[i][0] - 195, (i - 1.5) * 19, k), mix(from[i][1] - 236, 0, k), card(c, 118), { r: mix(160 * (i % 2 ? 1 : -1), (i - 1.5) * 9, k) }); }).join(''), { s: 1 + .06 * Math.sin(part(t, 1400, 1750) * Math.PI) })
      + stack(66, 430, 4, '#C4164A', spring(part(t, 1150, 1750))) + stack(146, 444, 6, '#0091C7', spring(part(t, 1250, 1850))) + stack(226, 444, 5, '#1C8F4E', spring(part(t, 1350, 1950))) + stack(308, 430, 7, '#B0268A', spring(part(t, 1450, 2050)))
      + burst(t - 1450, 195, 270, 30, [US, YELLOW, FACE], { piece: coins });
  },
  t => {   // the nine of hearts hops on the king of spades and knocks it over; a heart lights up behind it, and a crown
    const hop = part(t, 250, 800), tip = into(part(t, 800, 1250)), home = both(part(t, 1150, 1550)), lit = comesOn(part(t, 1450, 2000)), cap = part(t, 1500, 1850);
    const x = mix(mix(80, 205, hop), 195, home), y = mix(mix(400, 242, hop) - Math.sin(hop * Math.PI) * 150, 290, home);
    return sweep(t, PINK) + floor() + at(195, 275, suit('H', 0, 0, 390, RED), { o: lit * .35 }) + (t > 1100 ? at(0, 0, suitTube('H', 195, 275, 410, PINK, 7, lit), { o: part(t, 1100, 1450) }) : '')
      + at(mix(250, 330, tip), mix(270, 420, tip), card('KS', 128), { r: tip * 96, o: 1 - part(t, 1300, 1700) * .55 })
      + at(x, y, card('9H', 112, true), { s: mix(.8, 1.15, home), r: mix(-16, 0, home) })
      + (cap > 0 ? at(195, mix(0, 196, out(cap)) - Math.abs(Math.sin(part(t, 1850, 2150) * Math.PI)) * 16, tube('M-42 0L-50 -48L-22 -26L0 -62L22 -26L50 -48L42 0Z', YELLOW, 5) + [[-50, -48], [0, -62], [50, -48]].map(([bx, by]) => `<circle cx="${bx}" cy="${by}" r="6" fill="#FFF3A8"/>`).join('')) : '')
      + burst(t - 1800, 195, 220, 30, [PINK, YELLOW, FACE], { piece: coins });
  },
  t => {   // a slot machine: three reels stop one after another, each on a trick, and your flag lights up on top
    const ends = [900, 1300, 1700], lit = comesOn(part(t, 1750, 2200)), pull = Math.sin(part(t, 0, 500) * Math.PI);
    const reel = (i, x) => {
      // What goes by, and last of all the tick; the strip slows down and stops on it.
      const k = out(part(t, 150, ends[i])), strip = k * 12, top = Math.floor(strip), won = t >= ends[i];
      const sign = j => j === 12 ? tube('M-17 2L-5 15L19 -14', US, 6) : suit('SHDC'[(j + i) % 4], 0, 0, 44, 'HD'.includes('SHDC'[(j + i) % 4]) ? RED : '#14142B');
      const clip = `v-reel-${i}`;
      return at(x, 0, `<clipPath id="${clip}"><rect x="-32" y="-42" width="64" height="84" rx="6"/></clipPath><rect x="-32" y="-42" width="64" height="84" rx="6" fill="${won ? '#0F2A4A' : FACE}"/><g clip-path="url(#${clip})">${[0, 1].map(j => top + j <= 12 ? at(0, (strip - top - j) * 84, sign(top + j)) : '').join('')}</g><rect x="-32" y="-42" width="64" height="84" rx="6" fill="url(#v-drum)"/>${won ? tube(box(64, 84, 6), US, 3) : `<rect x="-32" y="-42" width="64" height="84" rx="6" fill="none" stroke="#5B3FA8" stroke-width="3"/>`}`);
    };
    return sweep(t, CYAN) + floor(456)
      + at(195, 330, `<path d="M-132 118L-120 -74H120L132 118Z" fill="#4A1F8C"/><path d="M-132 118L-120 -74H120L132 118Z" fill="url(#v-case)"/><path d="M-120 -74H120L124 -10H-124Z" fill="#6A2DB8"/><path d="M-120 -74H120L124 -10H-124Z" fill="url(#v-case)"/><path d="M-131 112H131L132 118H-132Z" fill="url(#v-chrome)"/><path d="${box(234, 120, 15)}" fill="url(#v-chrome)"/><path d="${box(226, 112, 12)}" fill="${NIGHT}"/>${reel(0, -72)}${reel(1, 0)}${reel(2, 72)}<path d="M-101 73H101V101H-101Z" fill="url(#v-chrome)"/><path d="M-98 76H98V98H-98Z" fill="${NIGHT}"/>${times(12, i => `<circle cx="${-88 + i * 16}" cy="87" r="4" fill="${YELLOW}" opacity="${n(.3 + .7 * Math.max(0, Math.cos((i / 3 - t / 900) * Math.PI * 2)))}"/>`)}
        <path d="M128 30H150V${n(-30 + pull * 50)}" fill="none" stroke="#5E588E" stroke-width="9" stroke-linejoin="round"/><path d="M128 29H149V${n(-30 + pull * 50)}" fill="none" stroke="#C9C3F0" stroke-width="3.4" stroke-linejoin="round"/>${[PINK, 'url(#v-round)'].map(fill => `<circle cx="150" cy="${n(-38 + pull * 50)}" r="13" fill="${fill}"/>`).join('')}`)
      + at(195, 250, `${plate('M-108 6C-108 -60 108 -60 108 6Z')}${tube('M-108 6C-108 -60 108 -60 108 6', YELLOW, 4, { lit: mix(.35, 1, lit) })}`)
      + at(160, 226, tube('M0 0V-150', WHITE, 4, { lit: mix(.3, 1, lit) }) + tube('M0 -146C30 -160 48 -130 92 -144L80 -112L92 -82C50 -68 30 -98 0 -84', US, 5, { lit: mix(.12, 1, lit) }) + at(40, -101, letters('3', 0, 0, 34, US), { o: mix(.15, 1, lit) }))
      + burst(t - 1800, 215, 120, 34, [US, YELLOW, FACE], { piece: coins });
  },
  (t, word) => {   // your ace flies into their sign: it dims, goes dark and hangs by one corner
    const fly = part(t, 250, 650), swing = into(part(t, 1050, 1450)), sway = swing >= 1 ? Math.sin((t - 1450) / 170) * 7 * clamp(1 - (t - 1450) / 1100) : 0, stamp = part(t, 1600, 1850), hit = part(t, 650, 950), shake = hit > 0 && hit < 1 ? Math.sin(hit * 40) * 6 * (1 - hit) : 0;
    const lit = t < 650 ? 1 : t < 850 ? mix(1, .2, (t - 650) / 200) : t < 1050 ? mix(.2, .6, (t - 850) / 200) : mix(.6, 0, part(t, 1050, 1250)), size = word.length > 4 ? 24 : 40, wide = word.length * size / 2 + 18;
    return sweep(t, THEM) + floor() + at(shake, 0, `<path d="M104 446L110 150H122L128 446Z" fill="#3A3466"/><path d="M116 160H214" stroke="#3A3466" stroke-width="9" stroke-linecap="round"/>`
      + at(212, 166, at(-62, 72, `${plate(box(128, 128, 12))}${tube(box(112, 112, 8), THEM, 4, { lit })}${at(0, 27, letters('4', 3, 0, 56, THEM), { o: .16 + .84 * lit })}${bulbs(128, 128, 22, t, lit)}`), { r: swing * -38 + sway })
      + at(mix(-90, 128, out(fly)) - part(t, 650, 1100) * 50, mix(470, 262, out(fly)) + into(part(t, 700, 1250)) * 170, card('AD', 88), { r: mix(-300, -14, out(fly)) - part(t, 650, 1250) * 60 }))
      + burst(t - 650, 136, 250, 22, [YELLOW, WHITE, ORANGE], { power: 230, piece: (i, colour) => `<path d="M0 -7V7" stroke="${colour}" stroke-width="2.6" stroke-linecap="round"/>` })
      + at(word.length > 4 ? 205 : 256, 366, `${plate(box(2 * wide, 84, 12))}${tube(box(2 * wide, 84, 12), PINK, 5)}${letters(word, 2, size / 2, size, '#FF7FA4')}`, { r: -7, s: stamp > 0 ? mix(2.2, 1, out(stamp)) : 0, o: clamp(stamp * 2) });
  },
  t => {   // six winners fan out, both red jacks rise, and the big sign comes down and lights, letter by letter, under fireworks
    const hand = ['AS', 'KS', 'JH', 'JD', 'KH', 'AH'], drop = spring(part(t, 1000, 1700));
    return sweep(t, YELLOW) + firework(t - 1750, 70, 90, CYAN) + firework(t - 2050, 325, 70, PINK, 1.1) + firework(t - 2200, 195, 20, GREEN, .9) + firework(t - 1900, 340, 300, YELLOW, .7) + firework(t - 2150, 46, 290, VIOLET, .7)
      + hand.map((c, i) => { const k = out(part(t, i * 90, 480 + i * 90)), lift = c[0] === 'J' ? out(part(t, 850, 1150)) * 46 : 0, a = (i - 2.5) * 15; return at(195, 540, at(0, mix(260, -148 - lift, k), card(c, 104, 'HD'.includes(c[1]))), { r: a * k }); }).join('')
      + (t > 1000 ? at(195, mix(-160, 180, drop), `<path d="M-90 -400V-62M90 -400V-62" stroke="#3A3466" stroke-width="5"/>${plate(box(286, 136, 20))}${tube(box(266, 116, 12), PINK, 4, { lit: comesOn(part(t, 1500, 1900)) })}${bulbs(294, 144, 21, t, comesOn(part(t, 1600, 2000)))}${hossSign(1.5, YELLOW, 4.4, i => comesOn(part(t, 1450 + i * 130, 1800 + i * 130)))}`) : '')
      + burst(t - 1750, 195, 200, 40, [YELLOW, PINK, CYAN, GREEN], { power: 420, piece: coins });
  },
];

export const vegas = { defs, scenery, stop, glow, marker, rewards, stage: `<defs>${shared}</defs>` };   // the grid itself is the page's (MissionReward.razor.css)
