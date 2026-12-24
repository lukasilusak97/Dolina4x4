// Spustí webové moduly v skrytom prehliadači Edge a výsledky uloží do Unity projektu. Použitie: node prenes.mjs [časť ...]
// Časti: obrazky, teren, priroda, stavby, naklad, auta, jazda. Bez zadania všetky. Samostatne sa dajú spustiť aj ikony.
import http from 'node:http';
import { readFile, writeFile, mkdir } from 'node:fs/promises';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { chromium } from 'playwright-core';

const TU = path.dirname(fileURLToPath(import.meta.url)), KOREN = path.resolve(TU, '../..'), WEB = path.join(KOREN, 'web'), VON = path.join(KOREN, 'Assets/Dolina');
const TYP = { '.js': 'text/javascript', '.mjs': 'text/javascript', '.json': 'application/json', '.webp': 'image/webp', '.html': 'text/html' };
// webové moduly nevracajú všetko, čo treba na prenos; zdroj vo web/ ostáva nezmenený, doplní sa až pri podaní prehliadaču
const nahrad = (s, a, b) => { if (!s.includes(a)) throw new Error('Vo webovom zdroji chýba: ' + a); return s.replace(a, b); };
const UPRAVY = {
  'model.js': s => nahrad(s, 'return { D, car, AX,', 'return { SR, relay, column, sways, fly, jack, outR, outF, D, car, AX,'),
  'auto.js': s => nahrad(s, 'return { car, cart,', 'return { ch, car, cart,'),
  'kabiny.js': s => nahrad(s, 'return { g, meshes, inner,', 'return { spin, g, meshes, inner,'),
  'priroda.js': s => nahrad(s, 'const PAS =', 'window.__les = rt; const PAS =')
};
const STRANKA = `<!doctype html><meta charset="utf-8"><script type="importmap">{"imports":{"three":"/three/build/three.module.js","three/addons/":"/three/examples/jsm/"}}</script><canvas id="c"></canvas><script type="module" src="/stranka.js"></script>`;

const server = http.createServer(async (q, o) => {
  try {
    const u = new URL(q.url, 'http://x'), p = decodeURIComponent(u.pathname);
    if (q.method === 'POST' && p === '/uloz') {
      const m = u.searchParams.get('f'), kde = m.startsWith('@/') ? path.join(TU, 'von') : VON, f = path.resolve(kde, m.replace('@/', '')); if (!f.startsWith(kde + path.sep)) throw new Error('mimo projektu');
      const casti = []; for await (const c of q) casti.push(c); const d = Buffer.concat(casti);
      await mkdir(path.dirname(f), { recursive: true }); await writeFile(f, d); console.log(`${path.relative(kde, f)}  ${(d.length / 1024).toFixed(0)} kB`); o.end('ok'); return;
    }
    if (p === '/') { o.setHeader('content-type', 'text/html'); o.end(STRANKA); return; }
    const f = p.startsWith('/three/') ? path.join(TU, 'node_modules/three', p.slice(7)) : p.startsWith('/web/') ? path.join(WEB, p.slice(5)) : path.join(TU, p.slice(1));
    let d = await readFile(f); const uprav = p.startsWith('/web/') && UPRAVY[path.basename(f)]; if (uprav) d = uprav(d.toString('utf8'));
    o.setHeader('content-type', TYP[path.extname(f)] || 'application/octet-stream'); o.end(d);
  } catch (e) { if (!/favicon|worker/.test(q.url)) console.error(q.url, e.message); o.statusCode = 404; o.end(); }
});
await new Promise(r => server.listen(0, '127.0.0.1', r));
const b = await chromium.launch({ channel: 'msedge', headless: true, args: ['--enable-unsafe-swiftshader'] });
let zle = false;
try {
  const s = await b.newPage(); s.on('console', m => console.log('  ' + m.text())); s.on('pageerror', e => { zle = true; console.error(e.stack || e); });
  await s.goto(`http://127.0.0.1:${server.address().port}/`); await s.waitForFunction('window.prenes', null, { timeout: 60000 });
  const chyba = await s.evaluate(async c => { try { await window.prenes(c); } catch (e) { return e.stack || String(e); } }, process.argv.slice(2)); if (chyba) { zle = true; console.error(chyba); }
} finally { await b.close(); server.close(); }
process.exit(zle ? 1 : 0);
