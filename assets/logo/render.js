// Renders the Hoss logo's PNGs and outlined SVG icons from the masters in this folder, with the self-hosted fonts.
// Needs Node and the Playwright package (with a Chromium or Edge), not part of the build. From the repository root:
//   NODE_PATH=$(npm root -g) node assets/logo/render.js [path-to-chromium]
const { chromium } = require('playwright');
const fs = require('fs');
const path = require('path');

const root = path.resolve(__dirname, '..', '..');
const fonts = path.join(root, 'src', 'Hoss.Ui', 'wwwroot', 'fonts');
const icons = path.join(root, 'src', 'Hoss.Web', 'wwwroot', 'icons');
const shell = path.join(root, 'src', 'Hoss.Shell', 'Resources');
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
// origin, y from the baseline (up is negative). The masters carry the outline (no font, so every renderer agrees),
// placed by its ink box: the glyph's own bounds are centred on the plaque's face at (50, 50), not its advance or
// baseline (Alfa Slab One's cap height sat the H 2.7 units low; Press Start 2P's advance pulled it 2.9 left).
const glyphs = {
  wood: { size: 60, points: [
    [20, -778], [398, -778], [398, -614], [350, -614], [350, -462], [490, -462], [490, -614], [442, -614], [442, -778],
    [820, -778], [820, -614], [770, -614], [770, -164], [820, -164], [820, 0], [442, 0], [442, -164], [490, -164],
    [490, -329], [350, -329], [350, -164], [398, -164], [398, 0], [20, 0], [20, -164], [70, -164], [70, -614], [20, -614]] },
  neon: { size: 46.8, points: [
    [0, -1000], [250, -1000], [250, -625], [625, -625], [625, -1000], [875, -1000], [875, -125], [625, -125],
    [625, -500], [250, -500], [250, -125], [0, -125]] },
};

const centre = 50;
const outlineH = theme => {
  const { size, points } = glyphs[theme];
  const s = size / 1000, xs = points.map(p => p[0]), ys = points.map(p => p[1]);
  const x0 = centre - (Math.min(...xs) + Math.max(...xs)) * s / 2, y0 = centre - (Math.min(...ys) + Math.max(...ys)) * s / 2;
  const n = v => +v.toFixed(2);
  return `M${points.map(([x, y]) => `${n(x0 + x * s)},${n(y0 + y * s)}`).join(' L')}Z`;
};

// A master with its H outline (every <path class="h…">) traced again, written back so the masters stay the source.
const master = theme => {
  const file = path.join(here, `icon-${theme}.svg`);
  const svg = fs.readFileSync(file, 'utf8').trim().replace(/(<path class="h[^"]*" d=")[^"]*"/g, `$1${outlineH(theme)}"`) + '\n';
  fs.writeFileSync(file, svg);
  return svg;
};
// iOS: square outer corners and no dark outer edge (the plaque fills the square; Apple applies its own mask).
const fullBleed = svg => svg.replace(/<rect class="edge"[^>]*\/>/, '')
  .replace('<rect width="100" height="100" rx="22"', '<rect width="100" height="100"');
// The favicon (16 to 32 px): the same brass without the hairlines (the outer edge, the H's dark outline).
const simple = svg => svg.replace(/<rect class="edge"[^>]*\/>/, '').replace(/<path class="h detail"[^>]*\/>/, '');
// The app's copies (Hoss.Shell): MAUI names an asset after its file and rejects a hyphen, so they can't be the site's.
const shellCopy = (svg, size, note) => `<?xml version="1.0" encoding="UTF-8"?>\n<!-- ${note} Written by assets/logo/render.js. -->\n` +
  svg.replace('<svg ', `<svg width="${size}" height="${size}" `);

// The Christmas icon (in season with the Christmas flag on: Hoss.Ui's SeasonIcons): the same plaque with snow resting on
// its top edge (with the app's snow volume: a soft shadow, a cool shade and a highlight) and a sprig of holly on the snow's left end, in the Christmas logo's colours (marker-wood-christmas.svg)
// and its holly leaf (Hoss.Ui's SeasonArt.HollyLeaf). Drawn under the H (the H stays the last path; nothing overlaps it).
const hollyLeaf = 'M0 0C3-3.4 5.6-2.2 7.3-5.4 8.1-2.9 10.6-2.6 12.4-5.1 13.1-2.4 15.8-1.7 18-4 18.3-1.6 20.2-.4 22 0 ' +
  '20.2.4 18.3 1.6 18 4 15.8 1.7 13.1 2.4 12.4 5.1 10.6 2.6 8.1 2.9 7.3 5.4 5.6 2.2 3 3.4 0 0z';
const snowUnderside = 'C97,17 93,19.5 90,15.5 C86,18.5 81,14.6 76,17.4 C71,14.4 65,17.8 59,15.6 C55,18.4 45,18.4 41,15.6 ' +
  'C35,17.8 29,14.4 24,17.4 C19,14.6 14,18.5 10,15.5 C7,19.5 3,17 0.6,21Z';
const christmas = (svg, { square = false } = {}) => {
  const top = square ? 'M0.6,21 L0.6,0.6 L99.4,0.6 L99.4,21 ' : 'M0.6,21 A21.4,21.4 0 0 1 22,0.6 L78,0.6 A21.4,21.4 0 0 1 99.4,21 ';
  // The snow with volume, as in the app (--hoss-xmas-snow-volume): a soft shadow on the plaque, a cool shade under the
  // drift's rounded underside, the drift (white at the top, cooler underneath), and a highlight along its top.
  const drift = `${top}${snowUnderside}`;
  const shine = square ? 'M3,2.8 L97,2.8' : 'M3.2,19 A18.8,18.8 0 0 1 22,2.8 L78,2.8 A18.8,18.8 0 0 1 96.8,19';
  const snow = '<defs><filter id="xmas-snow-soft" x="-5%" y="-20%" width="110%" height="160%"><feGaussianBlur stdDeviation=".9"/></filter>' +
    '<linearGradient id="xmas-snow-body" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#FFFFFF"/>' +
    '<stop offset=".55" stop-color="#FBF8F1"/><stop offset="1" stop-color="#D5DEE8"/></linearGradient></defs>' +
    `<path class="snow-soft" d="${drift}" fill="#0D141F" opacity=".35" transform="translate(0 2)" filter="url(#xmas-snow-soft)"/>` +
    `<path class="snow-shade" d="${drift}" fill="#9DB0C4" transform="translate(0 1.4)"/>` +
    `<path class="snow" d="${drift}" fill="url(#xmas-snow-body)" stroke="#C3CDD8" stroke-width="1" stroke-linejoin="round"/>` +
    `<path class="snow-shine" d="${shine}" fill="none" stroke="#FFFFFF" stroke-width="1.3" stroke-linecap="round"/>`;
  const holly = '<g class="holly" transform="translate(3 1)" stroke="#1F5A2C">' +
    `<path transform="translate(19 16) rotate(198)" d="${hollyLeaf}" fill="#3D8A4A" stroke-width=".9"/>` +
    `<path transform="translate(21 16) rotate(-22)" d="${hollyLeaf}" fill="#1F5A2C" stroke-width=".9"/>` +
    '<g fill="#C9332A" stroke-width=".6"><circle class="berry" cx="17.6" cy="17.4" r="2.7"/>' +
    '<circle class="berry" cx="22.6" cy="17.6" r="2.7"/><circle class="berry" cx="20.1" cy="13.6" r="2.7"/></g></g>';
  return svg.replace('aria-label="Hoss"', 'aria-label="Hoss, dressed for Christmas"')
    .replace('<path class="h', `${snow}${holly}<path class="h`);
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

  const wood = master('wood'), neon = master('neon'), ios = fullBleed(wood), favicon = simple(wood);
  fs.writeFileSync(path.join(icons, 'favicon.svg'), favicon);
  fs.writeFileSync(path.join(icons, 'icon-wood.svg'), wood);
  fs.writeFileSync(path.join(icons, 'icon-neon.svg'), neon);
  fs.writeFileSync(path.join(icons, 'icon-ios.svg'), ios);
  fs.writeFileSync(path.join(shell, 'AppIcon', 'appicon.svg'), shellCopy(ios, 1024,
    'The app icon: src/Hoss.Web/wwwroot/icons/icon-ios.svg (full-bleed; iOS rounds the corners) with a size.'));
  fs.writeFileSync(path.join(shell, 'Splash', 'splash.svg'), shellCopy(wood, 128,
    'The launch mark: src/Hoss.Web/wwwroot/icons/icon-wood.svg (rounded) with a size, on the wooden table\'s ground (MauiSplashScreen Color in Hoss.Shell.csproj).'));

  await shoot(favicon, path.join(icons, 'favicon-32.png'), 32, 32, { transparent: true });
  for (const size of [192, 512, 1024])
    await shoot(wood, path.join(icons, `icon-${size}.png`), size, size, { transparent: true });
  // Apple's: opaque, square corners; the plaque fills the square and iOS applies its own mask.
  await shoot(ios, path.join(icons, 'apple-touch-icon.png'), 180, 180);
  await shoot(ios, path.join(icons, 'icon-1024-ios.png'), 1024, 1024);

  // The Christmas set (icons/christmas, the same files) and the iOS app's alternate icon (Seasonal.xcassets).
  const xmas = path.join(icons, 'christmas');
  fs.mkdirSync(xmas, { recursive: true });
  const xmasWood = christmas(wood), xmasIos = christmas(ios, { square: true }), xmasFavicon = christmas(favicon);
  fs.writeFileSync(path.join(xmas, 'favicon.svg'), xmasFavicon);
  fs.writeFileSync(path.join(xmas, 'icon-wood.svg'), xmasWood);
  fs.writeFileSync(path.join(xmas, 'icon-ios.svg'), xmasIos);
  await shoot(xmasFavicon, path.join(xmas, 'favicon-32.png'), 32, 32, { transparent: true });
  for (const size of [192, 512, 1024])
    await shoot(xmasWood, path.join(xmas, `icon-${size}.png`), size, size, { transparent: true });
  await shoot(xmasIos, path.join(xmas, 'apple-touch-icon.png'), 180, 180);
  await shoot(xmasIos, path.join(xmas, 'icon-1024-ios.png'), 1024, 1024);
  const alternate = path.join(root, 'src', 'Hoss.Shell', 'Platforms', 'iOS', 'Resources', 'Seasonal.xcassets');
  fs.mkdirSync(path.join(alternate, 'AppIconChristmas.appiconset'), { recursive: true });
  fs.copyFileSync(path.join(xmas, 'icon-1024-ios.png'), path.join(alternate, 'AppIconChristmas.appiconset', 'icon-1024.png'));

  // The masters as pictures, with the real fonts (marker 1600x1200 with its post, transparent).
  await shoot(fs.readFileSync(path.join(here, 'marker-wood.svg'), 'utf8'), path.join(here, 'marker-wood.png'), 1600, 1200, { transparent: true });
  await shoot(fs.readFileSync(path.join(here, 'marker-neon.svg'), 'utf8'), path.join(here, 'marker-neon.png'), 1600, 1200,
    { transparent: true, style: glow });
  await shoot(neon, path.join(here, 'icon-neon-1024.png'), 1024, 1024, { transparent: true });

  await browser.close();
})();
