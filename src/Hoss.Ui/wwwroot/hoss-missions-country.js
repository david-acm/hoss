// The mission path with the wooden table: a country road at dusk, past fields and fences, to a barn where a real game waits; and
// its rewards on the table's own felt (hoss-missions.js). Wood, cards, felt and brass are the table's; grass, leaves and the road
// have tiles of their own, made the same way (tools/textures/render.py).
import { FACE, RED, THEM, US, at, both, burst, cardOf, clamp, crown, dice, flag, into, letters, made, mix, n, out, part, roadEdges, roadShape, spring, suit, tile, times, wide } from './hoss-missions-art.js';

const INK = '#F6EEDC', WOOD = '#24160D', GOLD = '#FFEDB8', BRASS = '#D4A548', NAVY = '#1E3A5F', PINK = '#FF9C8F';

/** Light and shade over a shape, from `stops` of place, colour and how much of it. */
const fade = (id, stops, line = 'x1="0" y1="0" x2="0" y2="1"', kind = 'linear') =>
  `<${kind}Gradient id="${id}" ${line}>${stops.map(([offset, colour, o = 1]) => `<stop offset="${offset}" stop-color="${colour}"${o < 1 ? ` stop-opacity="${o}"` : ''}/>`).join('')}</${kind}Gradient>`;
const ROUND = 'cx=".36" cy=".26" r=".8"', ACROSS = 'x1="0" y1="0" x2="1" y2="0"';

// What both the road and the rewards are made of. The brass is the table's: its buttons' face, and its logo's rim.
const shared = tile('m-stock', 'card-stock') + tile('m-planks', 'walnut-planks', { scale: .5 }) + tile('m-felt', 'felt')
  + fade('m-light', [[0, '#FFF', .45], [.4, '#FFF', 0], [.62, '#5A3A1A', 0], [1, '#5A3A1A', .07]], 'x1=".37" y1="0" x2=".63" y2="1"')
  + fade('m-brass', [[0, '#FFE7A6'], [.46, '#EAC46C'], [.54, '#D2A44A'], [1, '#E0B962']])
  + fade('m-plate', [[0, GOLD], [.22, BRASS], [.55, '#9C7536'], [.8, BRASS], [1, '#9C7536']], 'x1="0" y1="0" x2=".35" y2="1"')
  + fade('m-letter', [[0, GOLD], [.42, '#F0C866'], [.58, BRASS], [1, '#CC9A3E']])
  + fade('m-rivet', [[0, GOLD], [.35, BRASS], [1, '#6E4A18']], 'cx=".38" cy=".32" r=".75"', 'radial')
  + fade('m-shade', [[0, '#04120B', .6], [.55, '#04120B', .34], [1, '#04120B', 0]], '', 'radial')
  + fade('m-cloth', [[0, '#000', .2], [.12, '#FFF', .16], [.34, '#000', .1], [.56, '#FFF', .2], [.78, '#000', .15], [1, '#FFF', .05]], 'x1="0" y1="0" x2="1" y2=".12"')
  + fade('m-satin', [[0, '#FFF', .5], [.3, '#FFF', .16], [.55, '#12324C', .1], [1, '#12324C', .5]])
  + fade('m-pole', [[0, '#3A2416', .5], [.35, '#FFF', .3], [1, '#3A2416', .55]], ACROSS)
  + tile('m-nap', 'felt', { scale: .056 });

const defs = `<defs>${shared}
  ${tile('m-grass-1', 'grass', { scale: .27 })}${tile('m-grass-2', 'grass', { scale: .42 })}${tile('m-grass-3', 'grass', { scale: .6 })}${tile('m-grass-4', 'grass', { scale: .82 })}
  ${tile('m-leaves', 'leaves')}${tile('m-leaves-far', 'leaves', { scale: .3 })}${tile('m-dirt', 'dirt', { scale: .7 })}${tile('m-boards', 'walnut-planks', { scale: .2, turn: 90 })}${tile('m-cast', 'asphalt', { scale: .5 })}
  ${fade('m-sky', [[0, '#17304F'], [.5, '#4A5878'], [.74, '#9A7468'], [.88, '#DA935A'], [1, '#F6D080']])}
  ${fade('m-sun', [[0, '#FFF6D2'], [.3, '#FFE7A4'], [.36, '#FFDF9A', .55], [.6, '#FFC97A', .2], [1, '#FFC97A', 0]], '', 'radial')}
  ${fade('m-cloud', [[0, '#FFC79A', .75], [.5, '#E59A78', .35], [1, '#C97F74', 0]], '', 'radial')}
  ${fade('m-haze', [[0, '#F3B877', 0], [1, '#F3B877', .5]], 'gradientUnits="userSpaceOnUse" x1="0" y1="255" x2="0" y2="165"')}
  ${[[1, 205, 290], [2, 285, 400], [3, 430, 560], [4, 600, 780]].map(([i, y1, y2]) => fade(`m-brow-${i}`, [[0, '#FFDD8A', .5], [.28, '#C9D67A', .16], [.6, '#0B2018', 0], [1, '#0B2018', .42]], `gradientUnits="userSpaceOnUse" x1="0" y1="${y1}" x2="0" y2="${y2}"`)).join('')}
  ${fade('m-glow', [[0, '#FFF3C4', .95], [.52, '#FFE08A', .8], [.72, '#FFD45C', .3], [1, '#FFD45C', 0]], '', 'radial')}
  ${fade('m-door', [[0, '#FFE9B0', .6], [1, '#FFD98A', 0]])}
  ${fade('m-road', [[0, '#F0CF94'], [1, '#B58A58']])}
  ${fade('m-bough', [[0, '#F2E39A', .5], [.35, '#A9C56A', .12], [.62, '#0A2016', .18], [1, '#06150E', .72]], ROUND, 'radial')}
  ${fade('m-silo', [[0, '#FFF', .25], [.3, '#FFF', .1], [.62, '#2A1F18', .28], [1, '#1A120D', .7]], ACROSS)}
  ${fade('m-iron', [[0, '#A4ADA5'], [.3, '#6E7A72'], [.6, '#4A544E'], [.8, '#76827A'], [1, '#434C47']], 'x1="0" y1="0" x2=".35" y2="1"')}
</defs>`;

// Its shadow is soft, as the table's is (CardShadow).
const card = cardOf({ stock: 'm-stock', light: 'm-light', band: .12, shadow: [[7, 6, .035], [7, 4.5, .04], [6, 3, .045], [6, 1.5, .05], [5, 0, .06], [3, .5, .07], [1.5, .5, .14]] });

// ---- The road ----

/** What stands on the ground darkens it, most of all at its foot. */
const ground = (x, y, rx, ry) => `<ellipse cx="${x}" cy="${y}" rx="${rx}" ry="${ry}" fill="url(#m-shade)"/>`;

const BOUGHS = [[-13, -24, 12], [13, -23, 12], [0, -22, 13], [-9, -38, 13], [11, -36, 12], [1, -46, 12]];
const TREETOP = `M${BOUGHS.map(([x, y, r]) => `${x - r} ${y}a${r} ${r} 0 1 1 ${2 * r} 0a${r} ${r} 0 1 1 ${-2 * r} 0`).join('M')}`;
const tree = (x, y, s) => at(x, y, ground(9, 1, 34, 8) + made('path d="M-3.4 1C-2 -6 -2.6 -12 -3 -20H3C2.6 -12 2.6 -6 4.2 1Z"', '#5A3A22', 'm-boards', .7)
  + `<path d="${TREETOP}" fill="#234F34" stroke="#234F34" stroke-width="3" stroke-dasharray="2 2.4" stroke-linecap="round"/>` + made(`path d="${TREETOP}"`, '#2F6340', 'm-leaves', .95) + BOUGHS.map(([bx, by, r]) => `<circle cx="${bx}" cy="${by}" r="${r}" fill="url(#m-bough)" opacity=".3"/>`).join('') + `<path d="${TREETOP}" fill="url(#m-bough)" opacity=".75"/>`, { s });

const fence = (x, y, count, s, slope) => at(x, y, [-14, -7].map(d => `<path d="M0 ${d + .9}L${(count - 1) * 22 + 4} ${n(d + .9 + (count - 1) * slope)}" stroke="#4A3423" stroke-width="3"/><path d="M0 ${d}L${(count - 1) * 22 + 4} ${n(d + (count - 1) * slope)}" stroke="#DCCDAB" stroke-width="2.6"/>`).join('')
  + times(count, i => { const py = n(-18 + i * slope); return ground(i * 22 + 5, py + 20, 8, 2.4) + made(`path d="M${i * 22} ${py + 1.4}L${i * 22 + 2} ${py}L${i * 22 + 4} ${py + 1.4}V${py + 20}H${i * 22}Z"`, '#EFE4C8', 'm-boards', .3) + `<path d="M${i * 22 + 3.3} ${py + 1.4}V${py + 20}" stroke="#4A3423" stroke-width="1.3" opacity=".5"/>`; }), { s });

/** Boards side by side: the seams between them, each with an edge in the light. */
const seams = (from, to, step, top, foot) => times(Math.floor((to - from) / step) + 1, i => `<path d="M${n(from + i * step)} ${top}V${foot}" stroke="#3E140C" stroke-width=".8" opacity=".75"/><path d="M${n(from + i * step + .8)} ${top}V${foot}" stroke="#FFB08A" stroke-width=".5" opacity=".28"/>`);
const WALL = 'M-38 28V-6L-26 -24L0 -36L26 -24L38 -6V28Z', ROOF = 'M-43 -4L-29 -27L0 -41L29 -27L43 -4L37 -2L25 -22L0 -34L-25 -22L-37 -2Z';
const barn = lit => at(270, 168, `${ground(6, 30, 74, 10)}
  <clipPath id="m-wall"><path d="${WALL}"/></clipPath><path d="M34 -34h18v62h-18z" fill="#B9B3A2"/>${times(10, i => `<path d="M34 ${-29 + i * 6}q9 2.4 18 0" fill="none" stroke="#5E5648" stroke-width=".7" opacity=".7"/>`)}<path d="M34 -34h18v62h-18z" fill="url(#m-silo)"/><path d="M34 -34a9 9 0 0 1 18 0z" fill="#8A5A3A"/><path d="M34 -34a9 9 0 0 1 18 0z" fill="url(#m-silo)"/>
  ${made(`path d="${WALL}"`, '#B2432C', 'm-boards', .42)}<g clip-path="url(#m-wall)">${seams(-36, 36, 4.5, -38, 28)}<path d="M-40 -2L-26 -22L0 -33L26 -22L40 -2V-10L26 -32L0 -44L-26 -32L-40 -10Z" fill="#1E0A06" opacity=".45"/><path d="M12 -40H40V30H12Z" fill="#1E0A06" opacity=".22"/></g>
  ${made(`path d="${ROOF}"`, '#4A372B', 'm-boards', .5)}<path d="M-43 -4L-29 -27L0 -41L29 -27" fill="none" stroke="#FFD9A0" stroke-width="1" opacity=".55"/>
  <circle cy="-13" r="9.6" fill="#1E0A06" opacity=".4"/><circle cy="-13.4" r="9" fill="#FBF4E2"/><path d="M0 -21.4L2 -15.4L8 -13.4L2 -11.4L0 -5.4L-2 -11.4L-8 -13.4L-2 -15.4Z" fill="${NAVY}"/>
  ${lit ? '<rect x="-13" y="2" width="26" height="26" fill="#FFD98A"/>' : made('rect x="-13" y="2" width="26" height="26"', '#7A2A1B', 'm-boards', .5)}<path d="M-13 2L13 28M13 2L-13 28M0 2V28M-13 2H13V28H-13Z" fill="none" stroke="${lit ? '#8A5A24' : '#F3E9D2'}" stroke-width="1.6"/>
  ${[-29, 21].map(x => `<rect x="${x - 1}" y="3" width="10" height="11" fill="#F3E9D2"/><rect x="${x}" y="4" width="8" height="9" fill="#FFD98A"/><path d="M${x + 4} 4v9M${x} 8.5h8" stroke="#8A5A24" stroke-width=".9"/>`).join('')}
  ${lit ? '<path d="M-13 28L-40 74H40L13 28Z" fill="url(#m-door)"/><rect x="-22" y="-7" width="44" height="44" rx="20" fill="url(#m-glow)" opacity=".35"/>' : ''}`, { s: .92 });

/** A field on a hill: its grass the finer the farther, the last of the sun along its brow, and blades against the field behind. */
const field = (i, d, fill, o) => `<path d="${d}" fill="none" stroke="${fill}" stroke-width="${i * 1.5 + 1}" stroke-dasharray="${[.5, .9, .8, 1.4, .4, .7, .6, 1.9].map(d => n(d * (.7 + i * .35))).join(' ')}"/>${made(`path d="${d}V1100H-240Z"`, fill, `m-grass-${i}`, o)}<path d="${d}V1100H-240Z" fill="url(#m-brow-${i})"/>`;

const far = `<path d="M-240 190Q-120 166 0 196Q60 160 128 184T262 172T390 190T630 178V320H-240Z" fill="#50627A"/><path d="M-240 190Q-120 166 0 196Q60 160 128 184T262 172T390 190T630 178V320H-240Z" fill="url(#m-haze)"/>
  ${made('path d="M-240 216Q-100 190 0 212Q90 176 190 204T390 196T630 206V340H-240Z"', '#41685A', 'm-grass-1', .3)}<path d="M-240 216Q-100 190 0 212Q90 176 190 204T390 196T630 206V340H-240Z" fill="url(#m-haze)" opacity=".7"/>
  ${field(1, 'M-240 240Q-100 214 0 236Q120 196 250 196T390 216T630 224', '#5A8A52', .5)}`;
const near = `${field(2, 'M-240 322Q-100 300 0 330Q110 282 230 318Q320 330 390 308T630 312', '#3A6B45', .6)}
  ${field(3, 'M-240 456Q-100 440 0 470Q140 420 270 462Q330 474 390 456T630 458', '#2B5A3C', .62)}
  ${field(4, 'M-240 626Q-100 608 0 640Q120 590 240 626Q320 636 390 616T630 622', '#1F4D3A', .6)}
  ${tree(-62, 470, .9)}${tree(446, 420, .8)}${tree(-54, 720, 1.4)}${tree(440, 620, 1.2)}`;

/** A line along the road, at a share of its width either side of the middle. */
const along = (share, look) => { const { left, right } = roadEdges(0, share); return [left, right].map(side => `<path d="M${side.join('L')}" fill="none" ${look}/>`).join(''); };

/** Blades that stand at the road's edges and lean over them, taller the nearer they are. */
const tufts = (seed, colour, width) => {
  const edges = Object.values(roadEdges(.6)), count = edges[0].length - 1;
  return `<path d="${times(330, i => {
    const side = edges[i % 2], u = dice(i + seed) * count, [x, y] = side[Math.floor(u)].split(' ').map(Number), [x2, y2] = side[Math.floor(u) + 1].split(' ').map(Number), k = u % 1, tall = mix(1.6, 6.4, clamp((y - 190) / 570)) * (.7 + dice(i + seed + 90) * .7), lean = (dice(i + seed + 40) - .5) * tall;
    return `M${n(mix(x, x2, k))} ${n(mix(y, y2, k) + 1)}q${n(lean * .2)} ${n(-tall * .6)} ${n(lean)} ${n(-tall)}`;
  })}" fill="none" stroke="${colour}" stroke-width="${width}" stroke-linecap="round"/>`;
};

/** The road: earth, packed in two tracks by the wheels, the grass growing over its edges. */
const road = `<path d="${roadShape(3)}" fill="#1B3A27" opacity=".45"/><path d="${roadShape(1.2)}" fill="#5E4328" opacity=".7"/>${made(`path d="${roadShape(0)}"`, 'url(#m-road)', 'm-dirt', .72)}`
  + along(.5, 'stroke="#6B4727" stroke-width="5" stroke-linecap="round" opacity=".2"') + along(.5, 'stroke="#6B4727" stroke-width="2" opacity=".16"')
  + along(.93, 'stroke="#4A3423" stroke-width="2.6" opacity=".35"')
  + tufts(0, '#1F4A30', 1.25) + tufts(300, '#4C8350', 1) + tufts(600, '#86AE60', .8);

const clouds = [[250, 92, 150, 7], [330, 118, 120, 5], [40, 112, 130, 6], [150, 140, 170, 5], [-120, 84, 170, 8], [520, 96, 180, 7], [-420, 110, 240, 8], [860, 120, 260, 8]].map(([x, y, rx, ry]) => `<ellipse cx="${x}" cy="${y}" rx="${rx}" ry="${ry}" fill="url(#m-cloud)"/><ellipse cx="${x + rx * .3}" cy="${y + ry}" rx="${n(rx * .6)}" ry="${n(ry * .7)}" fill="url(#m-cloud)"/>`).join('');

/** The land, wider and taller than the path: on a tablet, on a desktop, and on a tall phone, there is more of it to see. */
const scenery = lit => `<rect x="-1110" y="-400" width="2610" height="660" fill="#17304F"/><rect x="-1110" y="-60" width="2610" height="320" fill="url(#m-sky)"/>
  ${times(70, i => `<circle cx="${n(-1100 + dice(i) * 2590)}" cy="${n(-380 + dice(i + 200) * 420)}" r="${n(.5 + dice(i + 400) * .7)}" fill="#FFF6E0" opacity="${n(.2 + dice(i + 600) * .4)}"/>`)}
  <circle cx="92" cy="186" r="100" fill="url(#m-sun)"/>${clouds}
  ${wide('m-far', far)}
  ${times(16, i => { const row = `M${n(-102 + i * 15)} ${n(243 - i * 2.4)}L${n(-194 + i * 21)} ${n(321 - i * 3)}`; return `<path d="${row}" stroke="#14301F" stroke-width="4.4" opacity=".4" transform="translate(1.8 .8)"/><path d="${row}" stroke="#4C7C43" stroke-width="3.6"/><path d="${row}" stroke="url(#m-leaves-far)" stroke-width="3.6" opacity=".8"/><path d="${row}" stroke="#DCE08E" stroke-width="1.1" opacity=".4" transform="translate(-1 0)"/>`; })}
  ${barn(lit)}
  ${wide('m-near', near)}
  ${road}
  ${tree(362, 352, .62)}${tree(22, 372, .7)}${tree(366, 486, .9)}${tree(24, 556, 1)}${tree(352, 690, 1.3)}${fence(296, 612, 9, .9, -2)}${fence(-96, 458, 9, .62, -1)}`;

// A keystone, for Pennsylvania: the signs of its back roads.
const KEYSTONE = 'M-26 -31H26V-25H31L25 31H-25L-31 -25H-26Z';
const LOCK = '<rect x="-11" y="-3" width="22" height="18" rx="3" fill="#C9CFC8"/><path d="M-7 -3V-9a7 7 0 0 1 14 0V-3" fill="none" stroke="#C9CFC8" stroke-width="4"/><circle cy="5" r="3" fill="#48524C"/>';
const ICONS = [
  (won = 'AD') => at(0, 1, [-14, -5, 4, 13].map((r, i) => at(i * 4 - 6, 0, card(['10D', 'QD', '9D', won][i], 21), { r })).join('')),
  at(0, 5, suit('H', 0, 3, 34, PINK)) + crown(0, -5, 24, 'url(#m-letter)', '#3A2610'),
  flag(-8, 22, 42, '3', { fill: US, pole: INK, ink: WOOD, cloth: 'm-cloth' }),
  `<path d="M-6 22V4L-2 0" stroke="${INK}" stroke-width="3.4" fill="none"/>` + at(3, 3, `<path d="M0 0L22 12" stroke="${INK}" stroke-width="3.4"/>` + at(11, 6, `<path d="M0 0L-5 15L13 21L17 8Z" fill="${THEM}"/>` + letters('4', 6, 15, 11, WOOD))),
  [[-9, -8, 'JD'], [9, 8, 'JH']].map(([x, r, c]) => at(x, 2, card(c, 26), { r })).join(''),
];

// Made as the logo is (Components/Logo): a rim of brass, its field, a thin line in it, and rivets; one still locked is bare iron.
const stop = (i, state, won) => ground(4, 33, 36, 9)
  + `<path d="${KEYSTONE}" fill="url(#m-${state === 'later' ? 'iron' : 'plate'})" stroke="${state === 'later' ? '#2A312D' : '#6E4A18'}" stroke-width=".8"/>`
  + (state === 'later' ? `<path d="${KEYSTONE}" fill="url(#m-cast)" opacity=".4"/><path d="${KEYSTONE}" transform="scale(.86)" fill="#3C4741"/><path d="${KEYSTONE}" transform="scale(.86)" fill="url(#m-cast)" opacity=".35"/>` : `<path d="${KEYSTONE}" transform="scale(.86)" fill="${NAVY}"/>`)
  + `<path d="${KEYSTONE}" transform="scale(.77)" fill="none" stroke="${state === 'later' ? '#76827A' : '#F2D27E'}" stroke-width=".9" opacity=".8"/>${[[-20, -19], [20, -19], [-17, 21], [17, 21]].map(([x, y]) => `<circle cx="${x}" cy="${y}" r="1.3" fill="${state === 'later' ? '#9AA39B' : 'url(#m-rivet)'}"/>`).join('')}${state === 'later' ? LOCK : i ? ICONS[i] : ICONS[0](won)}`;

/** The light behind the next one. */
const glow = '<circle r="58" fill="url(#m-glow)"/>';

const marker = letter => `${ground(0, 24, 12, 3)}<path d="M0 22L-7 12H7Z" fill="${BRASS}" stroke="#3A2610" stroke-width="1.5"/><circle r="17" fill="url(#m-plate)" stroke="#3A2610" stroke-width="2"/><circle r="13.5" fill="url(#m-brass)"/><path d="M-12.4 -2A12.5 12.5 0 0 1 12.4 -2" fill="none" stroke="#FFF6D6" stroke-width="1.4"/><path d="M-12.4 2.4A12.5 12.5 0 0 0 12.4 2.4" fill="none" stroke="#A57A32" stroke-width="1.6"/>${letters(letter, 0, 6, 16, WOOD)}`;

// ---- The rewards ----

const rays = (t, x, y, fill = GOLD) => at(x, y, times(12, i => `<path d="M0 0L-60 -860H60Z" transform="rotate(${i * 30})" fill="${fill}"/>`), { r: t / 60, o: .09 });
const shadow = ground(200, 444, 168, 22);
const cloth = 'm-cloth', wood = 'm-pole';
/** Of polished brass: a band with rivets, and a ball on each point. */
const BIG_CROWN = `<g transform="translate(0 6)"><path d="M-40 0L-48 -46L-23 -22L0 -62L23 -22L48 -46L40 0Z" fill="#04120B" opacity=".35" transform="translate(0 6)"/><path d="M-40 0L-48 -46L-23 -22L0 -62L23 -22L48 -46L40 0Z" fill="url(#m-plate)" stroke="#3A2610" stroke-width="2.4" stroke-linejoin="round"/><path d="M-43 -38L-22 -15L0 -52L22 -15L43 -38" fill="none" stroke="#FFF6D6" stroke-width="1.8" opacity=".75" stroke-linejoin="round"/><path d="M-41.6 -9H41.6L40 1.5H-40Z" fill="url(#m-brass)" stroke="#3A2610" stroke-width="2" stroke-linejoin="round"/>${[[-48, -48], [0, -65], [48, -48]].map(([x, y]) => `<circle cx="${x}" cy="${y}" r="5.4" fill="url(#m-rivet)" stroke="#3A2610" stroke-width="1.6"/>`).join('')}${[-28, -14, 0, 14, 28].map(x => `<circle cx="${x}" cy="-3.8" r="2" fill="url(#m-rivet)" stroke="#6E4A18" stroke-width=".6"/>`).join('')}</g>`;
// The logo itself (Components/Logo), about its middle.
const PLAQUE = at(0, 0, `<g transform="translate(-200 -160)"><path d="M82 58H318V74H334L310 262H90L66 74H82Z" fill="url(#m-plate)" stroke="#6E4A18" stroke-width="2"/><path d="M91 67H309V83H323.8L302.1 253H97.9L76.2 83H91Z" fill="${NAVY}"/><path d="M101 77H299V93H312.4L293.3 243H106.7L87.6 93H101Z" fill="none" stroke="#F2D27E" stroke-width="1.5"/>${[[101, 107], [299, 107], [117, 232], [283, 232]].map(([x, y]) => `<circle cx="${x}" cy="${y}" r="3.2" fill="url(#m-rivet)" stroke="#3A2610" stroke-width=".6"/>`).join('')}${suit('S', 200, 96, 30, 'url(#m-letter)')}<path d="M129 182H271" stroke="#F2D27E" stroke-width="2"/></g>${letters('HOSS', 0, 7, 62, 'url(#m-letter)')}<text y="46" font-family="var(--hoss-font-label)" font-weight="700" font-size="15.5" letter-spacing="2.4" fill="#F2D27E" text-anchor="middle">BID BIG. GO HOSS.</text>`, { s: .9 });

/** Satin: light down the middle of each loop and tail, and a shadow on the cards under it. */
const LOOPS = ['M-4 4L-26 56L-15 49L-8 52L2 8Z', 'M4 4L26 56L17 49L10 54L-2 8Z', 'M0 0C-52 -42 -74 -10 -58 10C-46 26 -14 12 0 0Z', 'M0 0C52 -42 74 -10 58 10C46 26 14 12 0 0Z'];
const BOW = `${LOOPS.map(d => `<path d="${d}" fill="#000" opacity=".2" transform="translate(0 4)"/><path d="${d}" fill="${US}"/><path d="${d}" fill="url(#m-satin)"/>`).join('')}<path d="M-46 0Q-26 -4 -9 0M46 0Q26 -4 9 0M-44 7Q-26 6 -9 2M44 7Q26 6 9 2" stroke="#2E5A7C" stroke-width="1.6" fill="none" opacity=".45" stroke-linecap="round"/><rect x="-11" y="-12" width="22" height="25" rx="8" fill="${US}"/><rect x="-11" y="-12" width="22" height="25" rx="8" fill="url(#m-satin)"/><path d="M-5 -10V11M5 -10V11" stroke="#2E5A7C" stroke-width="1.3" opacity=".35"/>`;

const rewards = [
  (t, word, won = 'AD') => {   // four cards fly in and are tied up: one trick, yours
    const all = ['10D', 'QD', '9D', won], from = [[-60, 60], [450, 80], [-60, 560], [450, 600]], up = spring(part(t, 1250, 1900)), tie = out(part(t, 900, 1250));
    return rays(t, 195, 260) + at(195, 260, all.map((c, i) => { const k = out(part(t, i * 130, 520 + i * 130)); return at(mix(from[i][0] - 195, (i - 1.5) * 25, k), mix(from[i][1] - 260, 0, k), card(c, 132), { r: mix(160 * (i % 2 ? 1 : -1), (i - 1.5) * 9, k) }); }).join('')
      + (tie > 0 ? `<rect x="${n(-112 * tie)}" y="29" width="${n(224 * tie)}" height="24" rx="2" fill="#000" opacity=".22"/><rect x="${n(-112 * tie)}" y="25" width="${n(224 * tie)}" height="24" rx="1.5" fill="${US}"/><rect x="${n(-112 * tie)}" y="25" width="${n(224 * tie)}" height="24" rx="1.5" fill="url(#m-satin)"/>` : '')
      + at(0, 37, BOW, { s: up }), { s: 1 + .06 * Math.sin(part(t, 1250, 1600) * Math.PI) })
      + burst(t - 1300, 195, 280, 26, [US, GOLD, FACE]);
  },
  t => {   // the nine of hearts hops on the king of spades, tips it over and is crowned
    const hop = part(t, 250, 800), tip = into(part(t, 800, 1250)), home = both(part(t, 1150, 1550)), bloom = out(part(t, 1450, 2200)), cap = part(t, 1500, 1850);
    const x = mix(mix(80, 205, hop), 195, home), y = mix(mix(400, 242, hop) - Math.sin(hop * Math.PI) * 150, 285, home);
    return rays(t, 195, 270, PINK) + at(195, 285, suit('H', 0, 7, 430, '#04120B'), { s: bloom, o: .3 }) + at(195, 285, suit('H', 0, 0, 430, RED) + `<g opacity=".42">${suit('H', 0, 0, 430, 'url(#m-nap)')}</g>`, { s: bloom, o: .92 }) + at(mix(250, 330, tip), mix(270, 420, tip), card('KS', 128), { r: tip * 96, o: 1 - part(t, 1300, 1700) * .55 })
      + at(x, y, card('9H', 120, true), { s: mix(.8, 1.15, home), r: mix(-16, 0, home) }) + (cap > 0 ? at(195, mix(10, 198, out(cap)) - Math.abs(Math.sin(part(t, 1850, 2150) * Math.PI)) * 16, BIG_CROWN) : '')
      + burst(t - 1800, 195, 220, 26, [RED, GOLD, PINK]);
  },
  t => {   // three tricks light up, and your flag climbs its pole
    const up = both(part(t, 1000, 1800));
    return rays(t, 195, 260) + shadow + flag(178, 420, 300, '3', { fill: US, pole: INK, ink: WOOD, t, up, cloth, wood })
      + times(3, i => `<rect x="${90.5 + i * 70}" y="398.5" width="67" height="43" rx="8" fill="url(#m-plate)" stroke="#3A2610"/><rect x="${93.5 + i * 70}" y="401.5" width="61" height="37" rx="6" fill="${WOOD}"/>` + at(124 + i * 70, 420, `<rect x="-28" y="-16" width="56" height="32" rx="5" fill="${US}"/><rect x="-28" y="-16" width="56" height="32" rx="5" fill="url(#m-satin)" opacity=".6"/><path d="M-11 1L-3 9L12 -8" stroke="${NAVY}" stroke-width="6" fill="none" stroke-linecap="round" stroke-linejoin="round"/>`, { s: spring(part(t, 150 + i * 280, 600 + i * 280)) }))
      + burst(t - 1800, 240, 180, 30, [US, GOLD, FACE]);
  },
  (t, word) => {   // your ace snaps the pole of their flag
    const fly = part(t, 250, 650), fall = part(t, 650, 1250), drop = into(fall), hit = part(t, 650, 950), shake = hit > 0 && hit < 1 ? Math.sin(hit * 40) * 7 * (1 - hit) : 0, stamp = part(t, 1400, 1650), size = word.length > 4 ? 36 : 54, wide = word.length * size * .37 + 18;
    return rays(t, 195, 260, THEM) + at(shake, 0, shadow + [INK, `url(#${wood})`].map(fill => `<path d="M149.5 442V${fall > 0 ? '318L153 311L156 319L159 306L162.5 320V442' : '296H162.5V442'}Z" fill="${fill}"/>`).join('')
      + at(mix(156, 176, drop), mix(308, 400, drop), flag(0, 0, 200, '4', { fill: THEM, pole: INK, ink: WOOD, t: fall ? 0 : t, width: 13, cloth, wood }), { r: drop * 82 - Math.sin(part(t, 1250, 1450) * Math.PI) * 6 })
      + at(mix(-90, 112, out(fly)) - part(t, 650, 1000) * 22, mix(466, 296, out(fly)) + into(part(t, 700, 1150)) * 92, card('AD', 92), { r: mix(-260, -14, out(fly)) }))
      + burst(t - 650, 158, 308, 18, [INK, '#C9B58E'], { power: 210 })
      + at(word.length > 4 ? 200 : 232, 176, `<rect x="${-wide}" y="-33" width="${2 * wide}" height="80" rx="10" fill="#04120B" opacity=".4"/>${made(`rect x="${-wide}" y="-40" width="${2 * wide}" height="80" rx="10"`, WOOD, 'm-planks', .95)}<rect x="${-wide}" y="-40" width="${2 * wide}" height="80" rx="10" fill="none" stroke="${PINK}" stroke-width="7"/><rect x="${-wide - 2.4}" y="-42.4" width="${2 * wide + 4.8}" height="84.8" rx="12" fill="none" stroke="#FFF" stroke-width="1" opacity=".5"/>${letters(word, 0, size * .36, size, PINK)}`, { r: -9, s: stamp > 0 ? mix(2.4, 1, out(stamp)) : 0, o: clamp(stamp * 2) });
  },
  t => {   // six winners fan out, both red jacks rise, and the sign slams down
    const hand = ['AS', 'KS', 'JH', 'JD', 'KH', 'AH'], slam = into(part(t, 1250, 1550)), ring = part(t, 1550, 2100), jolt = t > 1550 && t < 1850 ? Math.sin((t - 1550) / 14) * 6 * (1850 - t) / 300 : 0;
    return rays(t, 195, 240) + at(jolt, 0, hand.map((c, i) => { const k = out(part(t, i * 90, 480 + i * 90)), lift = c[0] === 'J' ? out(part(t, 850, 1150)) * 46 : 0, a = (i - 2.5) * 15; return at(195, 540, at(0, mix(260, -148 - lift, k), card(c, 104, 'HD'.includes(c[1]))), { r: a * k }); }).join('')
      + (ring > 0 && ring < 1 ? `<circle cx="195" cy="180" r="${n(90 + ring * 190)}" fill="none" stroke="${GOLD}" stroke-width="${n(14 * (1 - ring))}" opacity="${n(1 - ring)}"/>` : '')
      + at(195, 178, PLAQUE, { s: slam > 0 ? mix(3, 1, slam) : 0, o: clamp(slam * 3), r: mix(-12, 0, slam) }))
      + burst(t - 1550, 195, 200, 44, [BRASS, GOLD, US, PINK], { power: 420, piece: (i, colour) => suit('SHDC'[i % 4], 0, 0, 15, colour) });
  },
];

export const country = { defs, scenery, stop, glow, marker, rewards, stage: `<defs>${shared}</defs>` };   // the felt itself is the page's (MissionReward.razor.css)
