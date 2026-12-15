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

  // The masters as pictures, with the real fonts (marker 1600x1200 with its post, transparent).
  await shoot(fs.readFileSync(path.join(here, 'marker-wood.svg'), 'utf8'), path.join(here, 'marker-wood.png'), 1600, 1200, { transparent: true });
  await shoot(fs.readFileSync(path.join(here, 'marker-neon.svg'), 'utf8'), path.join(here, 'marker-neon.png'), 1600, 1200,
    { transparent: true, style: glow });
  await shoot(neon, path.join(here, 'icon-neon-1024.png'), 1024, 1024, { transparent: true });

  await browser.close();
})();
