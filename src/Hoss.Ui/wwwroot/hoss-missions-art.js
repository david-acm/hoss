// What both looks of the mission path draw with (hoss-missions-country.js, hoss-missions-vegas.js): numbers in, SVG text out, and
// nothing else, so a picture at any moment can be tested and looked at without a browser. Cards, teams and letters take the table's
// own colours and fonts (var(--hoss-*)), and what the table is made of is drawn with the table's own tiles (TILES); a landscape's
// colours are its own, as a texture's are.

export const clamp = (v, low = 0, high = 1) => Math.min(high, Math.max(low, v));
/** How far `t` is between two moments, 0 to 1. */
export const part = (t, from, to) => clamp((t - from) / (to - from));
export const out = k => 1 - (1 - k) ** 3;
export const into = k => k ** 3;
export const both = k => k < .5 ? 4 * k ** 3 : 1 - (2 - 2 * k) ** 3 / 2;
export const spring = k => k <= 0 ? 0 : k >= 1 ? 1 : 1 - Math.cos(k * 9) * (1 - k) ** 2.2;
export const mix = (a, b, k) => a + (b - a) * k;
export const n = v => +v.toFixed(2);
/** A number from 0 to 1 that is always the same for the same `i`: stars and confetti that don't jump between two pictures. */
export const dice = i => { const v = Math.sin(i * 127.1 + 311.7) * 43758.5453; return v - Math.floor(v); };
export const times = (count, draw) => Array.from({ length: count }, (_, i) => draw(i)).join('');

export const US = 'var(--hoss-team-us)', THEM = 'var(--hoss-team-them)', FACE = 'var(--hoss-card-face)', RED = 'var(--hoss-suit-red)', BLACK = 'var(--hoss-suit-black)';

const SUITS = {
  S: 'M12 2C12 2 3 9 3 14C3 17 5.2 18.8 7.6 18.8C9.3 18.8 10.7 17.9 11.3 16.6C11 18.8 10 20.6 8.5 22H15.5C14 20.6 13 18.8 12.7 16.6C13.3 17.9 14.7 18.8 16.4 18.8C18.8 18.8 21 17 21 14C21 9 12 2 12 2Z',
  H: 'M12 21C12 21 3 14.5 3 8.6C3 5.6 5.3 3.5 8 3.5C9.8 3.5 11.2 4.5 12 6C12.8 4.5 14.2 3.5 16 3.5C18.7 3.5 21 5.6 21 8.6C21 14.5 12 21 12 21Z',
  D: 'M12 2L20 12L12 22L4 12Z',
  C: 'M8.09 9.24A4.5 4.5 0 1 1 15.91 9.24A4.5 4.5 0 1 1 13.99 16.95L14.9 22H9.1L10.01 16.95A4.5 4.5 0 1 1 8.09 9.24Z',
};
export const suitPath = suit => SUITS[suit];

/** A group moved, turned and sized about its own middle; nothing at all once it can't be seen. */
export const at = (x, y, inner, { r = 0, s = 1, o = 1 } = {}) =>
  o <= 0 || s <= 0 ? '' : `<g transform="translate(${n(x)} ${n(y)}) rotate(${n(r)}) scale(${n(s)})"${o < 1 ? ` opacity="${n(o)}"` : ''}>${inner}</g>`;

export const suit = (kind, x, y, size, fill = 'HD'.includes(kind) ? RED : BLACK) =>
  `<path d="${SUITS[kind]}" fill="${fill}" transform="translate(${n(x - size / 2)} ${n(y - size / 2)}) scale(${n(size / 24)})"/>`;

/** Letters in the look's display font, `size` as in the wooden table's: neon's are wider, so smaller. */
export const letters = (text, x, y, size, fill) =>
  `<text x="${n(x)}" y="${n(y)}" font-family="var(--hoss-font-display)" font-size="${n(size)}" fill="${fill}" text-anchor="middle">${text}</text>`;

/** The textures (tools/textures/render.py) at their size in the drawing: the wooden table's own, then the land's, which the table has none of. */
export const TILES = { 'walnut-planks': [720, 672], felt: [256, 256], 'card-stock': [128, 128], grass: [256, 256], leaves: [96, 96], dirt: [160, 160], sand: [192, 192], asphalt: [128, 128] };

/** A texture as a fill, `url(#id)`: `scale` is how near it is, `turn` which way it lies. */
export function tile(id, name, { scale = 1, turn = 0 } = {}) {
  const [w, h] = TILES[name];
  // A hair larger than its place, so no line shows where two meet.
  return `<pattern id="${id}" patternUnits="userSpaceOnUse" width="${w}" height="${h}" patternTransform="rotate(${turn}) scale(${scale})"><image href="/_content/Hoss.Ui/textures/${name}.webp" x="-.3" y="-.3" width="${w + .6}" height="${h + .6}" preserveAspectRatio="none"/></pattern>`;
}

/** A shape in a colour, with a texture over it: the more of it, the nearer or the rougher. `more` goes on both. */
export const made = (shape, fill, texture, o = .5, more = '') => `<${shape} fill="${fill}" ${more}/><${shape} fill="url(#${texture})" opacity="${o}" ${more}/>`;

/** What a look's cards are drawn with: the table's card (Components/PlayingCard) about its middle, on `stock` where it has one; a
    `trump` card has the table's band along its foot, `band` of its width high. */
export const cardOf = ({ stock = '', light = '', shadow, band }) => function card(code, w = 52, trump = false) {
  const h = w * 1.4, kind = code.at(-1), rank = code.slice(0, -1), ink = 'HD'.includes(kind) ? RED : BLACK, ten = rank === '10', edge = w / 30, near = w > 40;
  const box = (grow, x = 0, y = 0) => `x="${n(-w / 2 - grow + x)}" y="${n(-h / 2 - grow + y)}" width="${n(w + 2 * grow)}" height="${n(h + 2 * grow)}" rx="${n(w / 7 + grow)}"`;
  const r = w / 7 - edge / 2, x = w / 2 - edge, foot = h / 2 - edge, top = foot - w * band;
  const left = ten ? -w * .22 : -w * .29;
  return shadow.map(([y, grow, o]) => `<rect ${box(grow * w / 56, 0, y * w / 56)} fill="#000" opacity="${o}"/>`).join('')
    + `<rect ${box(-edge / 2)} fill="${FACE}"/>${near && stock ? `<rect ${box(-edge / 2)} fill="url(#${stock})"/><rect ${box(-edge / 2)} fill="url(#${light})"/>` : ''}${trump ? `<path d="M${n(-x)} ${n(top)}H${n(x)}V${n(foot - r)}Q${n(x)} ${n(foot)} ${n(x - r)} ${n(foot)}H${n(r - x)}Q${n(-x)} ${n(foot)} ${n(-x)} ${n(foot - r)}Z" fill="var(--hoss-trump-band)"/><path d="M${n(-x)} ${n(top)}H${n(x)}" stroke="var(--hoss-trump-band-edge)" stroke-width="${n(w / 56)}"/>` : ''}<rect ${box(-edge / 2)} fill="none" stroke="var(--hoss-card-edge)" stroke-width="${n(edge)}"/>`
    + `<text x="${n(left)}" y="${n(-h * .24)}" font-family="var(--hoss-font-rank)" font-weight="var(--hoss-rank-weight)" font-size="${n(w * .34)}" fill="${ink}" text-anchor="middle"${ten ? ` textLength="${n(w * .36)}" lengthAdjust="spacingAndGlyphs"` : ''}>${rank}</text>`
    + suit(kind, left, -w * .145, w * .21) + suit(kind, 0, w * .25, w * .53);
};

const CROWN = 'M1 4l5 5 5-8 5 8 5-5-2 13H3z';
export const crown = (x, y, w, fill, edge, how) =>
  at(x, y, `<path transform="scale(${n(w / 22)}) translate(-11 -18)" d="${CROWN}" fill="${fill}" stroke="${edge}" stroke-width="1" stroke-linejoin="round"/>`, how);

/** A promise's flag on a pole `tall` high, `up` of the way to its top. */
export function flag(x, y, tall, label, { fill, pole, ink, t = 0, up = 1, width = Math.max(2.6, tall * .035), size = 1, cloth = '', wood = '' }) {
  const w = tall * .56, h = tall * .4, top = -tall + (1 - up) * (tall - h - 2), wave = Math.sin(t / 180) * h * .09, font = h * .74 * size;
  const d = `M0 ${n(top)}Q${n(w * .35)} ${n(top - h * .14 + wave)} ${n(w * .6)} ${n(top + wave)}T${n(w)} ${n(top - wave)}L${n(w * .84)} ${n(top + h / 2)}L${n(w)} ${n(top + h - wave)}Q${n(w * .8)} ${n(top + h * 1.1)} ${n(w * .6)} ${n(top + h + wave)}T0 ${n(top + h)}Z`;
  const stick = `<rect x="${n(-width / 2)}" y="${n(-tall - width / 2)}" width="${n(width)}" height="${n(tall + width / 2)}" rx="${n(width / 2)}" fill=`;
  return at(x, y, `${stick}"${pole}"/>${wood && `${stick}"url(#${wood})"/>`}`
    + `<path d="${d}" fill="${fill}"/>${cloth && `<path d="${d}" fill="url(#${cloth})"/>`}`
    + letters(label, w * .42, top + h * .5 + font * .36, font, ink));
}

/** Confetti from one point, `t` after it bursts: pieces of paper, or what `piece(i)` draws. */
export function burst(t, x, y, count, colours, { power = 300, piece } = {}) {
  if (t <= 0 || t > 1900) return '';
  const k = t / 1000;
  return times(count, i => {
    const a = dice(i) * Math.PI * 2, v = power * (.35 + dice(i + 50) * .75);
    const px = x + Math.cos(a) * v * k * (1 - k * .22), py = y + Math.sin(a) * v * k * .9 - 90 * k + 260 * k * k, colour = colours[i % colours.length];
    return at(px, py, piece ? piece(i, colour) : `<rect x="-5" y="-3" width="10" height="6" rx="1" fill="${colour}"/>`, { r: dice(i + 9) * 360 + t * (dice(i + 3) - .5), o: clamp((1900 - t) / 600) });
  });
}

// ---- The road: the same way in both looks, so the page's buttons lie over either (Components/FirstGame/MissionPath.razor.css) ----

/** The five stops and the end, and how big each is: the farther, the smaller. */
export const STOPS = [[104, 640], [284, 546], [106, 452], [276, 364], [124, 290], [246, 214]];
export const SIZES = [1.1, 1.02, .94, .86, .78, .6];
const ROAD = [[215, 1000], [200, 745], ...STOPS, [262, 190]];

/** Where the road is, `u` of its points along (the first stop is 2): a smooth line through them. */
export function along(u) {
  const i = clamp(Math.floor(u), 0, ROAD.length - 2), k = u - i, p = j => ROAD[clamp(j, 0, ROAD.length - 1)];
  return [0, 1].map(a => {
    const [p0, p1, p2, p3] = [i - 1, i, i + 1, i + 2].map(j => p(j)[a]);
    return .5 * (2 * p1 + (p2 - p0) * k + (2 * p0 - 5 * p1 + 4 * p2 - p3) * k * k + (3 * p1 - p0 - 3 * p2 + p3) * k ** 3);
  });
}

/** The road's two edges, `grow` outside it (or at a `share` of its width, for what runs along it), as lists of points from the near end to the far one. */
export function roadEdges(grow = 0, share = 1) {
  const left = [], right = [], last = ROAD.length - 1;
  for (let u = 0; u <= last + .001; u += .05) {
    const [x, y] = along(u), [x2, y2] = along(Math.min(last, u + .02)), [x1, y1] = along(Math.max(0, u - .02));
    const length = Math.hypot(x2 - x1, y2 - y1) || 1, w = mix(8, 30, clamp((y - 190) / 570, 0, 1.4)) * share + grow;
    const nx = -(y2 - y1) / length * w, ny = (x2 - x1) / length * w * .62;
    left.push(`${n(x + nx)} ${n(y + ny)}`);
    right.push(`${n(x - nx)} ${n(y - ny)}`);
  }
  return { left, right };
}
export const roadShape = grow => { const { left, right } = roadEdges(grow); return `M${left.join('L')}L${right.reverse().join('L')}Z`; };

/** A piece of the land, drawn from 240 left of the path to 240 right of it, and the same again mirrored on each side, where a wide screen shows more. */
export const wide = (id, land) => `${[-479, 1259].map(x => `<use href="#${id}" transform="translate(${x} 0) scale(-1 1)"/>`).join('')}<g id="${id}">${land}</g>`;

/** Where the learner's marker stands, `stop` stops along: 0 at the first mission, 5 at the end; a fraction while it walks. */
export function markerAt(stop) {
  const [x, y] = along(2 + stop), size = mix(1, .62, stop / 5);
  return { x: n(x), y: n(y - 46 * size), size: n(size * 1.05) };
}
export const placeMarker = stop => { const { x, y, size } = markerAt(stop); return `translate(${x} ${y}) scale(${size})`; };
