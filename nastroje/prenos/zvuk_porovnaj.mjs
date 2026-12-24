// Prehrá otáčky a záťaž z Build/zvuk/<vozidlo>.csv pôvodným webovým prehrávačom a porovná hlasitosť a farbu zvuku s Build/zvuk/<vozidlo>.wav.
// Najprv: pwsh nastroje/unity.ps1 Dolina.Editor.Nahraj.Jazdu, potom: node nastroje/prenos/zvuk_porovnaj.mjs
import http from 'node:http'; import { readFile } from 'node:fs/promises'; import path from 'node:path'; import { fileURLToPath } from 'node:url'; import { chromium } from 'playwright-core';
const K = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..');
const server = http.createServer(async (q, o) => { const p = decodeURIComponent(new URL(q.url, 'http://x').pathname); if (p === '/') { o.setHeader('content-type', 'text/html'); return o.end('<!doctype html>'); } try { const f = path.resolve(K, p.slice(1)); if (!f.startsWith(K + path.sep)) throw 0; const d = await readFile(f); o.setHeader('content-type', p.endsWith('.js') ? 'text/javascript' : 'application/octet-stream'); o.end(d); } catch { o.statusCode = 404; o.end(); } });
await new Promise(r => server.listen(0, '127.0.0.1', r)); const b = await chromium.launch({ channel: 'msedge', headless: true });
try {
  const s = await b.newPage(); s.on('pageerror', e => console.error(e)); await s.goto(`http://127.0.0.1:${server.address().port}/`);
  for (const id of ['4x4', '6x6']) console.log(await s.evaluate(async id => {
    const { nacitaj, ZvukVozidla, vystup } = await import('/web/zvuk.js'), { zostav } = await import('/web/profily.js'), fs = 48000, N = 30, p = zostav(id), ctx = new OfflineAudioContext(1, fs * N, fs), B = await nacitaj(ctx, new URL('/web/zvuky/', location), [p.motor]);
    const csv = (await (await fetch(`/Build/zvuk/${id}.csv`)).text()).trim().split('\n').slice(1).map(r => r.split(',').map(Number)); let V, n = 0;
    const krok = i => { if (!V) { V = new ZvukVozidla(ctx, vystup(ctx), B, p); for (const q of [V.hore, V.dole]) { const f = q.novy.bind(q); q.novy = (...a) => (n++, f(...a)); } } V.krok({ rpm: csv[i][1], zataz: csv[i][2], tlak: 0, v: 0 }); };
    for (let i = 1; i < csv.length; i++) ctx.suspend(i / 60).then(() => { krok(i); ctx.resume(); });
    const w = (await ctx.startRendering()).getChannelData(0), u = new DataView(await (await fetch(`/Build/zvuk/${id}.wav`)).arrayBuffer()), g = new Float32Array(fs * N); for (let i = 0; i < g.length; i++) g[i] = u.getInt16(44 + i * 2, true) / 32768;
    const rms = (d, a, b, f) => { let s = 0, l = 0, k = f ? 1 - Math.exp(-2 * Math.PI * f / fs) : 1; for (let i = a * fs | 0; i < b * fs; i++) { l += (d[i] - l) * k; s += l * l; } return 10 * Math.log10(s / ((b - a) * fs) + 1e-12); };
    // najsilnejšia perióda = zapaľovanie, z nej otáčky
    const cyk = (d, t, r) => { const L = fs >> 1, a = (t * fs) | 0, P = 120 / r * fs; let best = 0, bp = 0; for (let q = P * .93 | 0; q < P * 1.07; q++) { let c = 0; for (let i = 0; i < L; i += 3) c += d[a + i] * d[a + i + q]; if (c > best) { best = c; bp = q; } } return bp ? Math.round(120 * fs / bp) : 0; };
    const r = [`${id} ${p.motor}: prechodov web ${n}`]; for (const [m, a, b] of [['voľnobeh', 3.5, 5], ['rozjazd', 5.5, 8], ['jazda', 11, 15], ['dobeh', 16, 19]]) r.push(`  ${m.padEnd(9)} web ${rms(w, a, b).toFixed(1)} dB, hra ${rms(g, a, b).toFixed(1)} dB | pod 300 Hz: ${rms(w, a, b, 300).toFixed(1)}, ${rms(g, a, b, 300).toFixed(1)} | otáčky chcené ${csv[(a + .5) * 60 | 0][1]}, web ${cyk(w, a + .25, csv[(a + .5) * 60 | 0][1])}, hra ${cyk(g, a + .25, csv[(a + .5) * 60 | 0][1])}`); return r.join('\n');
  }, id));
} finally { await b.close(); server.close(); }