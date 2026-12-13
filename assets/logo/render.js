// Renders the Hoss logo's PNGs and outlined SVG icons from the masters in this folder, with the self-hosted fonts.
// Needs Node and the Playwright package (with a Chromium or Edge), not part of the build. From the repository root:
//   NODE_PATH=$(npm root -g) node assets/logo/render.js [path-to-chromium]
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');

const root = path.resolve(__dirname, '..', '..');
const fonts = path.join(root, 'src', 'Hoss.Ui', 'wwwroot', 'fonts');
const icons = path.join(root, 'src', 'Hoss.Web', 'wwwroot', 'icons');
const here = __dirname;

const face = (family, weight, file) =>
  `@font-face{font-family:'${family}';font-weight:${weight};src:url(data:font/woff2;base64,${
    fs.readFileSync(path.join(fonts, file)).toString('base64')}) format('woff2')}`;
const fontCss = [
  face('Alfa Slab One', 400, 'alfa-slab-one-latin-400-normal.woff2'),
  face('Zilla Slab', 700, 'zilla-slab-latin-700-normal.woff2'),
  face('Press Start 2P', 400, 'press-start-2p-latin-400-normal.woff2'),
  face('VT323', 400, 'vt323-latin-400-normal.woff2'),
].join('');

// The icon's single H as outlines, traced from each face at 1000px (both glyphs are straight-edged): x from the pen's
// origin, y from the baseline (up is negative), with the glyph's advance for text-anchor="middle".
const glyphs = {
  wood: { size: 60, advance: 840, points: [
    [20, -778], [398, -778], [398, -614], [350, -614], [350, -462], [490, -462], [490, -614], [442, -614], [442, -778],
    [820, -778], [820, -614], [770, -614], [770, -164], [820, -164], [820, 0], [442, 0], [442, -164], [490, -164],
    [490, -329], [350, -329], [350, -164], [398, -164], [398, 0], [20, 0], [20, -164], [70, -164], [70, -614], [20, -614]] },
  neon: { size: 46.8, advance: 1000, points: [
    [0, -1000], [250, -1000], [250, -625], [625, -625], [625, -1000], [875, -1000], [875, -125], [625, -125],
    [625, -500], [250, -500], [250, -125], [0, -125]] },
};

const outlinedH = (theme, fill, y0) => {
  const { size, advance, points } = glyphs[theme];
  const s = size / 1000, x0 = 50 - advance * s / 2;
  const n = v => +v.toFixed(2);
  return `<path fill="${fill}" d="M${points.map(([x, y]) => `${n(x0 + x * s)},${n(y0 + y * s)}`).join(' L')}Z"/>`;
};

// The wooden table (the wood theme's Background), behind the plaque on Apple's full-bleed icons.
const table = '#3A2416';
// Apple masks its icons with rounded corners (about 22% of the side): the plaque's square bottom corners stay inside
// that mask when the plaque is drawn at 84% in the middle of the square.
const iosPlaque = 'translate(8 8) scale(0.84)';

// icon-wood.svg / icon-neon.svg with the <text> H replaced by its outline (at the master's baseline); fullBleed sets
// the arched plaque, smaller, on an opaque square of the table's colour (iOS).
const outlinedIcon = (theme, fullBleed = false) => {
  let svg = fs.readFileSync(path.join(here, `icon-${theme}.svg`), 'utf8').trim();
  const text = svg.match(/<text[^>]*>H<\/text>/)[0];
  const fill = text.match(/fill="([^"]+)"/)[1], baseline = +text.match(/ y="([^"]+)"/)[1];
  svg = svg.replace(text, outlinedH(theme, fill, baseline));
  if (fullBleed) {
    const open = svg.indexOf('>') + 1;
    const plaque = svg.slice(open, svg.lastIndexOf('</svg>')).replace(/(<(?:path|circle)\b[^>]*?)(\/?>)/g,
      (_, element, end) => `${element} transform="${iosPlaque}"${end}`);
    svg = `${svg.slice(0, open)}<rect width="100" height="100" fill="${table}"/>${plaque}</svg>`;
  }
  return svg + '\n';
};

const glow = 'filter:drop-shadow(0 0 3px #FF2D6B) drop-shadow(0 0 9px #FF2D6B66)';

(async () => {
  const browser = await chromium.launch({ executablePath: process.argv[2] || undefined });

  const shoot = async (svg, file, width, height, { transparent = false, style = '' } = {}) => {
    const page = await browser.newPage({ viewport: { width, height } });
    const sized = svg.replace('<svg ', `<svg width="${width}" height="${height}" style="display:block;${style}" `);
    await page.setContent(`<style>${fontCss} body{margin:0;background:transparent}</style>${sized}`);
    await page.evaluate(() => document.fonts.ready);
    await page.screenshot({ path: file, omitBackground: transparent });
    await page.close();
  };

  const wood = outlinedIcon('wood'), neon = outlinedIcon('neon'), ios = outlinedIcon('wood', true);
  fs.writeFileSync(path.join(icons, 'favicon.svg'), wood);
  fs.writeFileSync(path.join(icons, 'icon-wood.svg'), wood);
  fs.writeFileSync(path.join(icons, 'icon-neon.svg'), neon);
  fs.writeFileSync(path.join(icons, 'icon-ios.svg'), ios);

  await shoot(wood, path.join(icons, 'favicon-32.png'), 32, 32, { transparent: true });
  for (const size of [192, 512, 1024])
    await shoot(wood, path.join(icons, `icon-${size}.png`), size, size, { transparent: true });
  // Apple's: opaque, square corners; the plaque fills the square and iOS applies its own mask.
  await shoot(ios, path.join(icons, 'apple-touch-icon.png'), 180, 180);
  await shoot(ios, path.join(icons, 'icon-1024-ios.png'), 1024, 1024);

  // The masters as pictures, with the real fonts (marker 1600x1200 with its post, transparent).
  await shoot(fs.readFileSync(path.join(here, 'marker-wood.svg'), 'utf8'), path.join(here, 'marker-wood.png'), 1600, 1200, { transparent: true });
  await shoot(fs.readFileSync(path.join(here, 'marker-neon.svg'), 'utf8'), path.join(here, 'marker-neon.png'), 1600, 1200,
    { transparent: true, style: glow });
  await shoot(neon, path.join(here, 'icon-neon-1024.png'), 1024, 1024, { transparent: true });

  await browser.close();
})();
