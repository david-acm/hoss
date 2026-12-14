import { chromium } from 'playwright-core';
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import { execFileSync } from 'node:child_process';
const root = path.resolve(process.argv[2]);
const outDir = path.join(root, 'renders');
fs.mkdirSync(outDir, { recursive: true });
const server = http.createServer((req, res) => {
  const p = path.join(root, decodeURIComponent(req.url.split('?')[0]));
  if (!p.startsWith(root) || !fs.existsSync(p)) { res.writeHead(404); return res.end(); }
  res.writeHead(200, { 'content-type': p.endsWith('.js') ? 'text/javascript' : 'text/html' });
  fs.createReadStream(p).pipe(res);
}).listen(0);
const port = server.address().port;
const browser = await chromium.launch({ executablePath: '/usr/bin/microsoft-edge', args: ['--autoplay-policy=no-user-gesture-required'] });
const page = await browser.newPage();
page.on('console', m => console.log('page:', m.text()));
page.on('pageerror', e => console.log('pageerror:', e.message));
await page.goto(`http://localhost:${port}/render.html`);
await page.waitForFunction(() => window.ready);
function save(name, b64, { mp3 = true, keepWav = false, bitrate = '128k' } = {}) {
  const w = path.join(outDir, name + '.wav');
  fs.writeFileSync(w, Buffer.from(b64, 'base64'));
  if (mp3) execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-i', w, '-codec:a', 'libmp3lame', '-b:a', bitrate, path.join(outDir, name + '.mp3')]);
  if (!keepWav) fs.unlinkSync(w);
}
const cues = ['deal', 'card', 'collect', 'bid', 'count', 'turn', 'success', 'fail', 'hoss', 'successbig', 'failbig', 'fanfare', 'fall'];
const alts = ['turn (alt: counter bell)', 'turn (alt: dulcimer pair)', 'count (alt: chip clink)', 'bid (alt: knock)'];
const slug = s => s.replace(/[^a-z0-9]+/gi, '-').replace(/-$/, '');
for (const set of ['today', 'wood', 'neon']) {
  fs.mkdirSync(path.join(outDir, 'cues', set), { recursive: true });
  for (const n of [...cues, ...(set === 'wood' ? alts : [])]) save(`cues/${set}/${slug(n)}`, await page.evaluate(([s, n]) => renderCue(s, n), [set, n]), { keepWav: true });
  save(`reel-${set}-all-cues`, await page.evaluate(([s, c]) => renderReel(s, c), [set, cues]));
}
save('reel-wood-alternatives', await page.evaluate(([c]) => renderReel('wood', c), [alts]));
const stats = {};
for (const t of ['woodWaltz', 'woodAir', 'neonNight', 'neonLounge']) {
  const r = await page.evaluate(t => renderLoop(t), t);
  stats[t] = { loopSeconds: r.loopSeconds, renderMs: Math.round(r.renderMs), renderedSeconds: r.renderedSeconds };
  save(`music-${t}-loop`, r.data, { keepWav: true, bitrate: '160k' });
  const w = path.join(outDir, `music-${t}-loop.wav`);
  for (const [ext, args] of [['ogg', ['-c:a', 'libopus', '-b:a', '64k']], ['m4a', ['-c:a', 'aac', '-b:a', '96k']]])
    execFileSync('ffmpeg', ['-y', '-loglevel', 'error', '-i', w, ...args, path.join(outDir, `music-${t}-loop.${ext}`)]);
  stats[t].sizes = Object.fromEntries(['wav', 'mp3', 'ogg', 'm4a'].map(x => [x, fs.statSync(path.join(outDir, `music-${t}-loop.${x}`)).size]));
}
for (const [set, t] of [['wood', 'woodWaltz'], ['wood', 'woodAir'], ['neon', 'neonNight'], ['neon', 'neonLounge']])
  save(`scene-${t}-with-${set}-cues`, await page.evaluate(([s, t]) => renderScene(s, t), [set, t]));
fs.writeFileSync(path.join(outDir, 'stats.json'), JSON.stringify(stats, null, 2));
console.log(JSON.stringify(stats, null, 2));
await browser.close();
server.close();
