// The mission path with the wooden table: a country road at dusk, past fields and fences, to a barn where a real game waits; and
// its rewards on a stage of the signs' blue (hoss-missions.js).
import { FACE, RED, THEM, US, at, both, burst, card, clamp, crown, flag, into, letters, mix, n, out, part, roadShape, spring, suit, times } from './hoss-missions-art.js';

const INK = '#F6EEDC', WOOD = '#24160D', GOLD = '#FFEDB8', BRASS = '#D4A548', NAVY = '#1E3A5F', PINK = '#FF9C8F';

const defs = `<defs>
  <linearGradient id="m-brass" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FFE7A6"/><stop offset=".46" stop-color="#EAC46C"/><stop offset=".54" stop-color="#D2A44A"/><stop offset="1" stop-color="#E0B962"/></linearGradient>
  <linearGradient id="m-sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#17304F"/><stop offset=".62" stop-color="#55627F"/><stop offset=".86" stop-color="#D08A58"/><stop offset="1" stop-color="#F3CB78"/></linearGradient>
  <radialGradient id="m-stage" gradientUnits="userSpaceOnUse" cx="195" cy="270" r="560"><stop offset="0" stop-color="#2F6E8F"/><stop offset=".55" stop-color="#1E3A5F"/><stop offset="1" stop-color="#101F35"/></radialGradient>
  <linearGradient id="m-road" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#E9C88C"/><stop offset="1" stop-color="#B98D5A"/></linearGradient>
  <linearGradient id="m-plate" x1="0" y1="0" x2=".35" y2="1"><stop offset="0" stop-color="#FFEDB8"/><stop offset=".3" stop-color="#D4A548"/><stop offset=".6" stop-color="#9C7536"/><stop offset=".8" stop-color="#D4A548"/><stop offset="1" stop-color="#9C7536"/></linearGradient>
  <linearGradient id="m-iron" x1="0" y1="0" x2=".35" y2="1"><stop offset="0" stop-color="#9AA39B"/><stop offset=".5" stop-color="#5F6B64"/><stop offset="1" stop-color="#48524C"/></linearGradient>
</defs>`;

// ---- The road ----

const tree = (x, y, s) => at(x, y, `<ellipse cx="12" cy="1" rx="24" ry="5" fill="#0B2018" opacity=".45"/><rect x="-3" y="-16" width="6" height="17" fill="#4A2E1B"/><circle cy="-34" r="20" fill="#234F34"/><circle cx="-11" cy="-26" r="13" fill="#234F34"/><circle cx="11" cy="-25" r="13" fill="#17392B"/><path d="M-20 -30a20 20 0 0 1 24 -23a22 22 0 0 0 -24 23z" fill="#5E8A4C"/>`, { s });
const fence = (x, y, count, s, slope) => at(x, y, times(count, i => `<rect x="${i * 22}" y="${n(-18 + i * slope)}" width="4" height="20" fill="#E9DDC0"/>`)
  + [-14, -7].map(d => `<path d="M0 ${d}L${(count - 1) * 22 + 4} ${n(d + (count - 1) * slope)}" stroke="#E9DDC0" stroke-width="2.6"/>`).join(''), { s });
const barn = lit => at(270, 168, `<ellipse cx="8" cy="30" rx="66" ry="7" fill="#0B2018" opacity=".4"/>
  <rect x="34" y="-34" width="18" height="62" rx="2" fill="#B9B3A2"/><path d="M43 -34h9v62h-9z" fill="#8E8878"/><path d="M34 -34a9 9 0 0 1 18 0z" fill="#6B5236"/>
  <path d="M-38 28V-6L-26 -24L0 -36L26 -24L38 -6V28Z" fill="#9E3A26"/><path d="M10 28V-32L26 -24L38 -6V28Z" fill="#7A2E1F"/>
  <path d="M-43 -4L-29 -27L0 -41L29 -27L43 -4L37 -2L25 -22L0 -34L-25 -22L-37 -2Z" fill="#3B2A22"/>
  <circle cy="-13" r="9" fill="#FBF4E2"/><path d="M0 -21L2 -15L8 -13L2 -11L0 -5L-2 -11L-8 -13L-2 -15Z" fill="${NAVY}"/>
  <rect x="-13" y="2" width="26" height="26" fill="${lit ? '#FFD98A' : '#4A1F14'}"/><path d="M-13 2L13 28M13 2L-13 28M0 2V28" stroke="${lit ? '#B8862F' : '#FBF4E2'}" stroke-width="1.6"/>
  ${[-29, 21].map(x => `<rect x="${x}" y="4" width="8" height="9" fill="#FFD98A"/>`).join('')}
  ${lit ? '<path d="M-13 28L-46 66H46L13 28Z" fill="#FFD98A" opacity=".32"/>' : ''}`, { s: .92 });

const hill = (d, fill, lip, light) => `<path d="${d}V1100H-240Z" fill="${fill}"/><path d="${lip}Z" fill="${light}" opacity=".6"/>`;

/** The land, wider and taller than the path: on a tablet, and on a tall phone, there is more of it to see. */
const scenery = lit => `<rect x="-240" y="-400" width="870" height="660" fill="#17304F"/><rect x="-240" y="-60" width="870" height="320" fill="url(#m-sky)"/>
  <circle cx="92" cy="186" r="34" fill="#FFE9B0"/><circle cx="92" cy="186" r="52" fill="#FFE9B0" opacity=".2"/>
  <path d="M-240 190Q-120 166 0 196Q60 160 128 184T262 172T390 190T630 178V320H-240Z" fill="#5B6B7C"/><path d="M-240 216Q-100 190 0 212Q90 176 190 204T390 196T630 206V340H-240Z" fill="#41685A"/>
  <path d="M-240 240Q-100 214 0 236Q120 196 250 196T390 216T630 224V440H-240Z" fill="#4F7F52"/>
  ${times(16, i => `<path d="M${n(-101 + i * 15)} ${n(243 - i * 2.4)}L${n(-193 + i * 21)} ${n(321 - i * 3)}" stroke="#7FA163" stroke-width="3" opacity=".7"/>`)}
  ${barn(lit)}
  ${hill('M-240 322Q-100 300 0 330Q110 282 230 318T390 300T630 312', '#3A6B45', 'M-240 322Q-100 300 0 330Q110 282 230 318T390 300T630 312V324T390 312T230 330T0 342T-240 334', '#5E8A4C')}
  ${hill('M-240 456Q-100 440 0 470Q140 420 270 462T390 444T630 458', '#2B5A3C', 'M-240 456Q-100 440 0 470Q140 420 270 462T390 444T630 458V470T390 456T270 474T0 482T-240 468', '#4C7A47')}
  ${hill('M-240 626Q-100 608 0 640Q120 590 240 626T390 606T630 622', '#1F4D3A', 'M-240 626Q-100 608 0 640Q120 590 240 626T390 606T630 622V636T390 620T240 640T0 654T-240 640', '#3C6B46')}
  <path d="${roadShape(3)}" fill="#6E4D31"/><path d="${roadShape(0)}" fill="url(#m-road)"/>
  ${tree(362, 352, .62)}${tree(22, 372, .7)}${tree(366, 486, .9)}${tree(24, 556, 1)}${tree(352, 690, 1.3)}${tree(-62, 470, .9)}${tree(446, 420, .8)}${tree(-54, 720, 1.4)}${tree(440, 620, 1.2)}${fence(296, 612, 9, .9, -2)}${fence(-96, 458, 9, .62, -1)}`;

// A keystone, for Pennsylvania: the signs of its back roads.
const KEYSTONE = 'M-26 -31H26V-25H31L25 31H-25L-31 -25H-26Z';
const LOCK = '<rect x="-11" y="-3" width="22" height="18" rx="3" fill="#C9CFC8"/><path d="M-7 -3V-9a7 7 0 0 1 14 0V-3" fill="none" stroke="#C9CFC8" stroke-width="4"/><circle cy="5" r="3" fill="#48524C"/>';
const ICONS = [
  at(0, 1, [-14, -5, 4, 13].map((r, i) => at(i * 4 - 6, 0, card(['10D', 'QD', '9D', 'AD'][i], 21), { r })).join('')),
  at(0, 5, suit('H', 0, 3, 34, PINK)) + crown(0, -5, 24, GOLD, '#3A2610'),
  flag(-8, 22, 42, '3', { fill: US, pole: INK, ink: WOOD }),
  `<path d="M-6 22V4L-2 0" stroke="${INK}" stroke-width="3.4" fill="none"/>` + at(3, 3, `<path d="M0 0L22 12" stroke="${INK}" stroke-width="3.4"/>` + at(11, 6, `<path d="M0 0L-5 15L13 21L17 8Z" fill="${THEM}"/>` + letters('4', 6, 15, 11, WOOD))),
  [[-9, -8, 'JD'], [9, 8, 'JH']].map(([x, r, c]) => at(x, 2, card(c, 26), { r })).join(''),
];

const stop = (i, state) => `<ellipse cx="4" cy="33" rx="30" ry="6" fill="#0B2018" opacity=".4"/>`
  + (state === 'now' ? `<path d="${KEYSTONE}" transform="scale(1.2)" fill="none" stroke="${GOLD}" stroke-width="3.5"/>` : '')
  + `<path d="${KEYSTONE}" fill="url(#m-${state === 'later' ? 'iron' : 'plate'})"/><path d="${KEYSTONE}" transform="scale(.86)" fill="${state === 'later' ? '#3C4741' : NAVY}"/>${state === 'later' ? LOCK : ICONS[i]}`;

const marker = letter => `<path d="M0 22L-7 12H7Z" fill="${GOLD}"/><circle r="17" fill="url(#m-brass)" stroke="#3A2610" stroke-width="2"/><circle r="12.5" fill="none" stroke="#A57A32" stroke-width="1.5"/>${letters(letter, 0, 6, 16, WOOD)}`;

// ---- The rewards ----

const rays = (t, x, y, fill = GOLD) => at(x, y, times(12, i => `<path d="M0 0L-60 -860H60Z" transform="rotate(${i * 30})" fill="${fill}"/>`), { r: t / 60, o: .09 });
const shadow = '<ellipse cx="200" cy="444" rx="150" ry="16" fill="#0B1728" opacity=".6"/>';
const PLAQUE = `<path fill="url(#m-plate)" d="M-118 -102H118V-86H134L110 102H-110L-134 -86H-118Z"/><path fill="${NAVY}" d="M-109 -93H109V-77H123.8L102 93H-102L-123.8 -77H-109Z"/><path d="M-99 -83H99V-67H112L93 83H-93L-112 -67H-99Z" fill="none" stroke="#F2D27E" stroke-width="2"/>${suit('S', 0, -48, 40, BRASS)}${letters('HOSS', 0, 40, 64, 'url(#m-brass)')}<path d="M-70 56H70" stroke="#F2D27E" stroke-width="2"/>`;

const rewards = [
  t => {   // four cards fly in and are tied up: one trick, yours
    const all = ['10D', 'QD', '9D', 'AD'], from = [[-60, 60], [450, 80], [-60, 560], [450, 600]], up = spring(part(t, 1250, 1900)), tie = out(part(t, 900, 1250));
    return rays(t, 195, 260) + at(195, 260, all.map((c, i) => { const k = out(part(t, i * 130, 520 + i * 130)); return at(mix(from[i][0] - 195, (i - 1.5) * 17, k), mix(from[i][1] - 260, 0, k), card(c, 132), { r: mix(160 * (i % 2 ? 1 : -1), (i - 1.5) * 9, k) }); }).join('')
      + (tie > 0 ? `<rect x="${n(-112 * tie)}" y="26" width="${n(224 * tie)}" height="22" fill="${US}"/><rect x="${n(-112 * tie)}" y="42" width="${n(224 * tie)}" height="6" fill="#5F93B8"/>` : '')
      + at(0, 37, `<path d="M0 0C-52 -42 -74 -10 -58 10C-46 26 -14 12 0 0Z" fill="${US}"/><path d="M0 0C52 -42 74 -10 58 10C46 26 14 12 0 0Z" fill="#7FB3D6"/><path d="M-4 4L-26 56L-8 48L2 8Z" fill="${US}"/><path d="M4 4L26 56L10 50L-2 8Z" fill="#7FB3D6"/><circle r="12" fill="#C5E3F7"/>`, { s: up }), { s: 1 + .06 * Math.sin(part(t, 1250, 1600) * Math.PI) })
      + burst(t - 1300, 195, 280, 26, [US, GOLD, FACE]);
  },
  t => {   // the nine of hearts hops on the king of spades, tips it over and is crowned
    const hop = part(t, 250, 800), tip = into(part(t, 800, 1250)), home = both(part(t, 1150, 1550)), bloom = out(part(t, 1450, 2200)), cap = part(t, 1500, 1850);
    const x = mix(mix(80, 205, hop), 195, home), y = mix(mix(400, 242, hop) - Math.sin(hop * Math.PI) * 150, 285, home);
    return rays(t, 195, 270, PINK) + at(195, 285, suit('H', 0, 0, 430, RED), { s: bloom, o: .75 }) + at(mix(250, 330, tip), mix(270, 420, tip), card('KS', 128), { r: tip * 96, o: 1 - part(t, 1300, 1700) * .55 })
      + at(x, y, card('9H', 120), { s: mix(.8, 1.15, home), r: mix(-16, 0, home) }) + (cap > 0 ? crown(195, mix(10, 198, out(cap)) - Math.abs(Math.sin(part(t, 1850, 2150) * Math.PI)) * 16, 96, 'url(#m-brass)', '#3A2610') : '')
      + burst(t - 1850, 195, 220, 26, [RED, GOLD, PINK]);
  },
  t => {   // three tricks light up, and your flag climbs its pole
    const up = both(part(t, 1000, 1800));
    return rays(t, 195, 260) + shadow + flag(178, 420, 300, '3', { fill: US, pole: INK, ink: WOOD, t, up })
      + times(3, i => `<rect x="${92 + i * 70}" y="400" width="64" height="40" rx="7" fill="#15283F" stroke="${BRASS}" stroke-width="3"/>` + at(124 + i * 70, 420, `<rect x="-28" y="-16" width="56" height="32" rx="5" fill="${US}"/><path d="M-11 1L-3 9L12 -8" stroke="${NAVY}" stroke-width="6" fill="none" stroke-linecap="round" stroke-linejoin="round"/>`, { s: spring(part(t, 150 + i * 280, 600 + i * 280)) }))
      + burst(t - 1800, 240, 180, 30, [US, GOLD, FACE]);
  },
  (t, word) => {   // your ace snaps the pole of their flag
    const fly = part(t, 250, 650), fall = part(t, 650, 1250), drop = into(fall), hit = part(t, 650, 950), shake = hit > 0 && hit < 1 ? Math.sin(hit * 40) * 7 * (1 - hit) : 0, stamp = part(t, 1400, 1650), size = word.length > 4 ? 36 : 54, wide = word.length * size * .37 + 18;
    return rays(t, 195, 260, THEM) + at(shake, 0, shadow + `<path d="M150 442V${fall > 0 ? '318L157 308L163 320V442' : '296H163V442'}Z" fill="${INK}"/>`
      + at(mix(156, 176, drop), mix(308, 400, drop), flag(0, 0, 200, '4', { fill: THEM, pole: INK, ink: WOOD, t: fall ? 0 : t, width: 13 }), { r: drop * 82 - Math.sin(part(t, 1250, 1450) * Math.PI) * 6 })
      + at(mix(-90, 112, out(fly)) - part(t, 650, 1000) * 22, mix(466, 296, out(fly)) + into(part(t, 700, 1150)) * 92, card('AD', 92), { r: mix(-260, -14, out(fly)) }))
      + burst(t - 650, 158, 308, 18, [INK, '#C9B58E'], { power: 210 })
      + at(word.length > 4 ? 200 : 232, 176, `<rect x="${-wide}" y="-40" width="${2 * wide}" height="80" rx="10" fill="${WOOD}" stroke="${PINK}" stroke-width="7"/>${letters(word, 0, size * .36, size, PINK)}`, { r: -9, s: stamp > 0 ? mix(2.4, 1, out(stamp)) : 0, o: clamp(stamp * 2) });
  },
  t => {   // six winners fan out, both red jacks rise, and the sign slams down
    const hand = ['AS', 'KS', 'JH', 'JD', 'KH', 'AH'], slam = into(part(t, 1250, 1550)), ring = part(t, 1550, 2100), jolt = t > 1550 && t < 1850 ? Math.sin((t - 1550) / 14) * 6 * (1850 - t) / 300 : 0;
    return rays(t, 195, 240) + at(jolt, 0, hand.map((c, i) => { const k = out(part(t, i * 90, 480 + i * 90)), lift = c[0] === 'J' ? out(part(t, 850, 1150)) * 46 : 0, a = (i - 2.5) * 15; return at(195, 540, at(0, mix(260, -148 - lift, k), card(c, 104)), { r: a * k }); }).join('')
      + (ring > 0 && ring < 1 ? `<circle cx="195" cy="180" r="${n(90 + ring * 190)}" fill="none" stroke="${GOLD}" stroke-width="${n(14 * (1 - ring))}" opacity="${n(1 - ring)}"/>` : '')
      + at(195, 178, PLAQUE, { s: slam > 0 ? mix(3, 1, slam) : 0, o: clamp(slam * 3), r: mix(-12, 0, slam) }))
      + burst(t - 1550, 195, 200, 44, [BRASS, GOLD, US, PINK], { power: 420, piece: (i, colour) => suit('SHDC'[i % 4], 0, 0, 15, colour) });
  },
];

export const country = { defs, scenery, stop, marker, rewards, stage: '<rect x="-900" y="-700" width="2190" height="2000" fill="url(#m-stage)"/>' };
