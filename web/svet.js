// Terén 2048 x 2048 m. Svet je štvorstrom: blízko kamery sú malé chunky s hustou sieťou, ďaleko veľké s riedkou (CDLOD).
// Výšky a povrchy sa sťahujú po dlaždiciach v štyroch rozlíšeniach (1, 2, 4, 8 m na bod) a v pamäti ostáva len pevný počet dlaždíc.
import * as THREE from 'three';
import { T, loadTile } from './dlazdica.js';
import { RIP } from './voda.js';
import { Klip, KLIP } from './povrch.js';
export const SIZE = 2048, HALF = 1024, GRID = 32, LAYERS = 44, LEAF = 8, TOP = 8; // najmenší chunk 8 m, najväčší 2048 m
const { min, max, abs, floor, hypot, exp } = Math, clamp = (v, a, b) => min(b, max(a, v));

/* ---------- šum, ktorý počíta rovnako procesor aj grafika ---------- */
const NN = 256, NOISE = new Uint8Array(NN * NN);
{ let s = 9; const r = () => (s = (s * 16807) % 2147483647) / 2147483647, g = new Float32Array(NN * NN).map(r); // jemne vyhladený, aby nemal hrany
  for (let j = 0; j < NN; j++) for (let i = 0; i < NN; i++) { let v = 0; for (const [a, b, w] of [[0, 0, .4], [1, 0, .15], [-1, 0, .15], [0, 1, .15], [0, -1, .15]]) v += w * g[((j + b) & 255) * NN + ((i + a) & 255)]; NOISE[j * NN + i] = clamp((v - .5) * 1.7 + .5, 0, 1) * 255; } }
const noise = (x, z) => { x -= .5; z -= .5; const i = floor(x), j = floor(z); let a = x - i, b = z - j; a = floor(a * 256 + .5) / 256; b = floor(b * 256 + .5) / 256; const p = (j & 255) * NN, q = ((j + 1) & 255) * NN, u = i & 255, v = (i + 1) & 255;
  return ((NOISE[p + u] * (1 - a) + NOISE[p + v] * a) * (1 - b) + (NOISE[q + u] * (1 - a) + NOISE[q + v] * a) * b) / 255; };
export const noiseTex = new THREE.DataTexture(NOISE, NN, NN, THREE.RedFormat); noiseTex.wrapS = noiseTex.wrapT = THREE.RepeatWrapping; noiseTex.magFilter = THREE.LinearFilter; noiseTex.minFilter = THREE.LinearMipmapLinearFilter; noiseTex.generateMipmaps = true; noiseTex.needsUpdate = true;

/* ---------- jemný reliéf: koľaje, výtlky, hrbole. Tá istá funkcia je dole v GLSL. ---------- */
export const soggy = (x, z) => { const t = clamp((noise(x / 19 + 3.7, z / 19 + 8.1) - .38) / .24, 0, 1); return t * t * (3 - 2 * t); }; // najmokrejšie miesta močiara
const gs = (x, w) => exp(-(x * x) / (w * w));
function detail(x, z, mud, track, lat) {
  const n1 = noise(x / 1.1, z / 1.1), n2 = noise(x / 4.3 + 31.5, z / 4.3 + 7.5), n3 = noise(x / 13 + 5.5, z / 13 + 61.5), d = abs(lat), on = track * (1 - clamp((d - 2.6) / 1.2, 0, 1));
  const rut = gs(d - .80, .33) - .36 * gs(d - .26, .22) - .42 * gs(d - 1.32, .26);
  const wide = track * clamp((mud - .4) * 3, 0, 1) * clamp((n3 - .34) * 4, 0, 1), side = gs(d - 2.75, .36) - .4 * gs(d - 3.35, .26) - .4 * gs(d - 2.1, .24) + gs(d - 4.45, .38) - .4 * gs(d - 5.05, .26); // v širokom blate sú vyjazdené aj obchádzky
  return -rut * on * (.025 + .145 * mud) * (.35 + 1.1 * n2) - side * wide * .15 * (.3 + 1.1 * n2) + (n1 - .5) * (.05 - .034 * track * (1 - mud) + .13 * mud) - clamp((n2 - .66) * 5, 0, 1) * .045 * track * (1 - mud);
}
export const GLSL = `
uniform highp sampler2DArray tH; uniform sampler2DArray tA, tB; uniform sampler2D tN, tR; uniform vec2 uRut;
float gs(float x, float w) { return exp(-(x * x) / (w * w)); }
float ns(vec2 p) { return texture2D(tN, p / 256.).r; }
float detailH(vec2 p, vec4 b) {
  float n1 = ns(p / 1.1), n2 = ns(p / 4.3 + vec2(31.5, 7.5)), n3 = ns(p / 13. + vec2(5.5, 61.5)), d = abs(b.a * 12. - 6.), on = b.g * (1. - clamp((d - 2.6) / 1.2, 0., 1.));
  float rut = gs(d - .80, .33) - .36 * gs(d - .26, .22) - .42 * gs(d - 1.32, .26);
  float wide = b.g * clamp((b.r - .4) * 3., 0., 1.) * clamp((n3 - .34) * 4., 0., 1.), side = gs(d - 2.75, .36) - .4 * gs(d - 3.35, .26) - .4 * gs(d - 2.1, .24) + gs(d - 4.45, .38) - .4 * gs(d - 5.05, .26);
  return -rut * on * (.025 + .145 * b.r) * (.35 + 1.1 * n2) - side * wide * .15 * (.3 + 1.1 * n2) + (n1 - .5) * (.05 - .034 * b.g * (1. - b.r) + .13 * b.r) - clamp((n2 - .66) * 5., 0., 1.) * .045 * b.g * (1. - b.r);
}
float rutH(vec2 p) { vec2 d = abs(p - uRut); return max(d.x, d.y) < 31. ? (texture2D(tR, p / 64.).r - .50196) : 0.; }
`;

/* ---------- vyjazdené stopy: okno 64 x 64 m okolo auta, ktoré sa posúva s ním ---------- */
const BK = 32, SL = 16, sst = (a, b, x) => { x = clamp((x - a) / (b - a), 0, 1); return x * x * (3 - 2 * x); };
export class Ruts { // výška stopy v metroch, bod 12,5 cm. Bloky 4 x 4 m, z ktorých okno odíde, sa uložia, takže stopy na mape ostanú.
  constructor() { this.f = new Float32Array(512 * 512); this.u = new Uint8Array(512 * 512).fill(128); this.x = this.z = 1e9; this.dirty = false; this.own = new Array(SL * SL).fill(null); this.mod = new Uint8Array(SL * SL); this.zmen = new Uint8Array(SL * SL); /* štvorce 32 x 32 bodov, ktoré grafika ešte nemá */ this.store = new Map(); this.zmeny = null; this.kapacita = 4000; this.sleduj = false; this.nove = new Set(); this.vsetko = false; /* políčka 2 x 2 m so zmenenou stopou pre povrch.js */ // zmeny: v spoločnej hre zoznam štvorcov 1 x 1 m, ktoré treba poslať ostatným
    const t = this.tex = new THREE.DataTexture(this.u, 512, 512, THREE.RedFormat); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.magFilter = t.minFilter = THREE.LinearFilter; t.needsUpdate = true; this.pos = new THREE.Vector2(1e9, 1e9); }
  center(x, z) { const cx = floor(x / 4) * 4, cz = floor(z / 4) * 4; if (cx === this.x && cz === this.z) return; this.x = cx; this.z = cz; this.pos.set(cx, cz); this.dirty = true;
    for (let b = cz / 4 - 8; b < cz / 4 + 8; b++) for (let a = cx / 4 - 8; a < cx / 4 + 8; a++) { const si = a & 15, sj = b & 15, s = sj * SL + si, key = (b + 1000) * 4096 + a + 1000; if (this.own[s] === key) continue;
      if (this.mod[s]) { const d = new Int8Array(BK * BK); for (let j = 0; j < BK; j++) for (let i = 0; i < BK; i++) d[j * BK + i] = this.u[(sj * BK + j) * 512 + si * BK + i] - 128; this.store.set(this.own[s], d); if (this.store.size > this.kapacita) this.store.delete(this.store.keys().next().value); }
      const d = this.store.get(key); this.zmen[s] = 1; this.own[s] = key; this.mod[s] = d ? 1 : 0; if (d && this.sleduj) for (let q = 0; q < 4; q++) this.oznac(a * 4 + 1 + (q & 1) * 2, b * 4 + 1 + (q >> 1) * 2); for (let j = 0; j < BK; j++) for (let i = 0; i < BK; i++) { const k = (sj * BK + j) * 512 + si * BK + i, v = d ? d[j * BK + i] : 0; this.f[k] = v / 255; this.u[k] = 128 + v; } } }
  oznac(x, z) { this.nove.add((floor((z + HALF) / 2) << 12) + floor((x + HALF) / 2)); }
  at(x, z) { if (max(abs(x - this.x), abs(z - this.z)) >= 31) return 0; const u = x * 8 - .5, v = z * 8 - .5, i = floor(u), j = floor(v), a = u - i, b = v - j, f = this.f, p = (j & 511) * 512, q = ((j + 1) & 511) * 512, s = i & 511, t = (i + 1) & 511; return (f[p + s] * (1 - a) + f[p + t] * a) * (1 - b) + (f[q + s] * (1 - a) + f[q + t] * a) * b; }
  stamp(x, z, dx, dz, depth, k, berm = .34, g = 1) { // koleso vtlačí pôdu a po bokoch ju vyhrnie; dno aj okraje kopírujú tvar pneumatiky
    for (let j = floor((z - .65 * g) * 8); j <= (z + .65 * g) * 8; j++) for (let i = floor((x - .65 * g) * 8); i <= (x + .65 * g) * 8; i++) { const px = ((i + .5) / 8 - x) / g, pz = ((j + .5) / 8 - z) / g, l = abs(px * dx + pz * dz), s = abs(-px * dz + pz * dx); if (l > .40 || s > .62) continue;
      const q = (j & 511) * 512 + (i & 511), v = this.f[q], in1 = 1 - sst(.13, .29, s), e = (s - .40) / .13, up = berm * depth * exp(-e * e), t = up - (max(0, depth - (.42 - Math.sqrt(.1764 - l * l)) * g) + up) * in1, w = k; let n = v; if (t < v && in1 > .02) n = v + (t - v) * w; else if (t > v && in1 < .3) n = v + (t - v) * w * .5; if (n === v) continue;
      this.f[q] = n; this.u[q] = clamp(128 + n * 255 + .5, 0, 255); { const b = ((j >> 5) & 15) * SL + ((i >> 5) & 15); this.mod[b] = this.zmen[b] = 1; } if (this.zmeny) { const c = ((j >> 3) + 1024) * 2048 + (i >> 3) + 1024; if (!this.zmeny.has(c)) this.zmeny.set(c, 0); } }
    this.dirty = true; if (this.sleduj) for (let q = 0; q < 4; q++) this.oznac(x + (q & 1 ? .6 : -.6) * g, z + (q > 1 ? .6 : -.6) * g); }
  // spoločná hra: koľaje sa čítajú a zapisujú po štvorcoch 1 x 1 m (8 x 8 bodov), číslo štvorca je (z + 1024) * 2048 + x + 1024
  kde(c) { const x = (c & 2047) - 1024, z = (c >> 11) - 1024, a = x >> 2, b = z >> 2, s = (b & 15) * SL + (a & 15), key = (b + 1000) * 4096 + a + 1000; return { x, z, s, key, okno: this.own[s] === key }; }
  citaj(c, o) { const { x, z, key, okno } = this.kde(c), d = okno ? null : this.store.get(key); for (let j = 0; j < 8; j++) for (let i = 0; i < 8; i++) o[j * 8 + i] = okno ? this.u[((z * 8 + j) & 511) * 512 + ((x * 8 + i) & 511)] - 128 : d ? d[((z & 3) * 8 + j) * BK + (x & 3) * 8 + i] : 0; return o; }
  // ako: 'prepis' platí novšie, 'vacsi' ostane hlbšia stopa (dvaja naraz na jednom mieste, u oboch vyjde to isté)
  zapis(c, d, ako) { const { x, z, s, key, okno } = this.kde(c); let q = null; if (!okno && !(q = this.store.get(key))) { this.store.set(key, q = new Int8Array(BK * BK)); if (this.store.size > this.kapacita) this.store.delete(this.store.keys().next().value); } let zm = false;
    for (let j = 0; j < 8; j++) for (let i = 0; i < 8; i++) { const k = okno ? ((z * 8 + j) & 511) * 512 + ((x * 8 + i) & 511) : ((z & 3) * 8 + j) * BK + (x & 3) * 8 + i, bolo = okno ? this.u[k] - 128 : q[k]; let v = d[j * 8 + i]; if (ako === 'vacsi' && (abs(bolo) > abs(v) || abs(bolo) === abs(v) && bolo < v)) v = bolo; if (v === bolo) continue; zm = true; if (okno) { this.u[k] = v + 128; this.f[k] = v / 255; } else q[k] = v; }
    if (zm && okno) { this.mod[s] = this.zmen[s] = 1; this.dirty = true; if (this.sleduj) this.oznac(x + .5, z + .5); } if (zm) this.prislo?.(x, z); return zm; }
  vsetky() { const o = [], blok = (a, b, je) => { for (let j = 0; j < 4; j++) for (let i = 0; i < 4; i++) if (je(i, j)) o.push((b * 4 + j + 1024) * 2048 + a * 4 + i + 1024); }, d = new Int8Array(64), test = (a, b) => blok(a, b, (i, j) => this.citaj((b * 4 + j + 1024) * 2048 + a * 4 + i + 1024, d).some(v => v)), bolo = new Set();
    for (let s = 0; s < SL * SL; s++) if (this.own[s] !== null) { bolo.add(this.own[s]); if (this.mod[s]) test(this.own[s] % 4096 - 1000, floor(this.own[s] / 4096) - 1000); } for (const key of this.store.keys()) if (!bolo.has(key)) test(key % 4096 - 1000, floor(key / 4096) - 1000); return o; }
  vymaz() { this.store.clear(); this.f.fill(0); this.u.fill(128); this.mod.fill(0); this.zmen.fill(1); this.dirty = this.vsetko = true; this.prislo?.(); }
  upload() { if (this.dirty) { this.tex.needsUpdate = true; this.dirty = false; this.zmen.fill(0); } }
  // slabšie zariadenia: do grafiky idú len zmenené štvorce, nie celá textúra
  posli(ren) { if (!this.dirty) return; const t = ren.properties.get(this.tex).__webglTexture; if (!t || this.tex.version !== ren.properties.get(this.tex).__version) return this.upload(); const gl = ren.getContext(); this.dirty = false; ren.state.bindTexture(gl.TEXTURE_2D, t); for (const [k, v] of [[gl.UNPACK_FLIP_Y_WEBGL, false], [gl.UNPACK_PREMULTIPLY_ALPHA_WEBGL, false], [gl.UNPACK_ALIGNMENT, 1], [gl.UNPACK_ROW_LENGTH, 512]]) gl.pixelStorei(k, v);
    for (let j = 0; j < SL; j++) for (let i = 0; i < SL; i++) { if (!this.zmen[j * SL + i]) continue; let w = 0; while (i + w < SL && this.zmen[j * SL + i + w]) this.zmen[j * SL + i + w++] = 0; gl.texSubImage2D(gl.TEXTURE_2D, 0, i * BK, j * BK, w * BK, BK, gl.RED, gl.UNSIGNED_BYTE, this.u, j * BK * 512 + i * BK); i += w; }
    gl.pixelStorei(gl.UNPACK_ROW_LENGTH, 0); gl.pixelStorei(gl.UNPACK_ALIGNMENT, 4); ren.state.unbindTexture(); }
}

const BA = new Float64Array(4), BB = new Float64Array(4), bs = x => { x = abs(x); return x < 1 ? 2 / 3 - x * x + x * x * x / 2 : x < 2 ? (2 - x) ** 3 / 6 : 0; };

/* ---------- sťahovanie dlaždíc ---------- */
export function waterLevels(map) { // výška hladiny na mriežke 4 m: R hladina - 44, G smer x, B smer z prúdu
  const n = 512, d = new Float32Array(n * n * 4).fill(0), best = new Float32Array(n * n).fill(1e9); for (let i = 0; i < n * n; i++) d[i * 4] = -40;
  const L = map.lake.p, box = [1e9, 1e9, -1e9, -1e9]; for (const p of L) { box[0] = min(box[0], p[0]); box[1] = min(box[1], p[1]); box[2] = max(box[2], p[0]); box[3] = max(box[3], p[1]); }
  for (let j = max(0, floor((box[1] + 1000) / 4)); j <= min(n - 1, (box[3] + 1048) / 4); j++) for (let i = max(0, floor((box[0] + 1000) / 4)); i <= min(n - 1, (box[2] + 1048) / 4); i++) { const x = i * 4 - 1022, z = j * 4 - 1022; let ins = false, dd = 1e9; for (let a = 0, b = L.length - 1; a < L.length; b = a++) { const p = L[a], q = L[b]; if ((p[1] > z) !== (q[1] > z) && x < (q[0] - p[0]) * (z - p[1]) / (q[1] - p[1]) + p[0]) ins = !ins; dd = min(dd, hypot(p[0] - x, p[1] - z)); } if (ins || dd < 16) { const k = j * n + i; d[k * 4] = map.lake.level - 44; best[k] = ins ? 0 : dd; } }
  for (const r of map.rivers) r.forEach((p, m) => { const a = r[max(0, m - 1)], b = r[min(r.length - 1, m + 1)], l = hypot(b[0] - a[0], b[1] - a[1]), w = p[3] + 9; for (let j = max(0, floor((p[1] - w + 1024) / 4)); j <= min(n - 1, (p[1] + w + 1024) / 4); j++) for (let i = max(0, floor((p[0] - w + 1024) / 4)); i <= min(n - 1, (p[0] + w + 1024) / 4); i++) { const e = hypot(p[0] - i * 4 + 1022, p[1] - j * 4 + 1022), k = j * n + i; if (e < w && e < best[k]) { best[k] = e; d[k * 4] = p[2] - 44; const f = 1.2 * clamp(1.25 - (e / p[3]) ** 2, .1, 1); d[k * 4 + 1] = (b[0] - a[0]) / l * f; d[k * 4 + 2] = (b[1] - a[1]) / l * f; } } });
  const h = new Uint16Array(n * n * 4); for (let i = 0; i < h.length; i++) h[i] = THREE.DataUtils.toHalfFloat(d[i]); const t = new THREE.DataTexture(h, n, n, THREE.RGBAFormat, THREE.HalfFloatType); t.magFilter = t.minFilter = THREE.LinearFilter; t.needsUpdate = true;
  return { tex: t, flow(x, z, o) { const k = (clamp(floor((z + 1024) / 4), 0, n - 1) * n + clamp(floor((x + 1024) / 4), 0, n - 1)) * 4; o[0] = d[k + 1]; o[1] = d[k + 2]; return o; } };
}
export class World {
  constructor(map, base) {
    this.map = map; this.base = base; this.tiles = new Map(); this.free = Array.from({ length: LAYERS }, (_, i) => i); this.queue = new Map(); this.busy = 0; this.tick = 0; this.stats = { loaded: 0, chunks: 0, tris: 0, bytes: 0 };
    const arr = (d, f, t, filt) => { const x = new THREE.DataArrayTexture(d, T, T, LAYERS); x.format = f; x.type = t; x.magFilter = x.minFilter = filt; x.generateMipmaps = false; x.unpackAlignment = 1; x.needsUpdate = true; return x; };
    this.H = arr(new Float32Array(T * T * LAYERS), THREE.RedFormat, THREE.FloatType, THREE.NearestFilter); this.A = arr(new Uint8Array(T * T * 4 * LAYERS), THREE.RGBAFormat, THREE.UnsignedByteType, THREE.LinearFilter); this.B = arr(new Uint8Array(T * T * 4 * LAYERS), THREE.RGBAFormat, THREE.UnsignedByteType, THREE.LinearFilter);
    this.ruts = new Ruts(); this.wl = waterLevels(map); this.wait = new Map(); this.id = 0; this.workers = [];
    try { for (let i = 0; i < 2; i++) { const w = new Worker(new URL('./dlazdica-worker.js', import.meta.url), { type: 'module' }); w.onmessage = e => { if (e.data.ready) { w.ok = true; return; } const p = this.wait.get(e.data.id); this.wait.delete(e.data.id); e.data.error ? p?.no(new Error(e.data.error)) : p?.ok(e.data); }; w.onerror = () => { w.ok = false; w.dead = true; }; this.workers.push(w); } } catch { this.workers = []; }
  }
  fetchTile(L, x, z) { const url = new URL(`tiles/${L}_${x}_${z}.webp`, this.base).href, w = this.workers.filter(w => w.ok)[this.id % 2]; if (!w) return loadTile(url, L, this.map.y0);
    const id = ++this.id; return new Promise((ok, no) => { this.wait.set(id, { ok, no }); w.postMessage({ id, url, level: L, y0: this.map.y0 }); setTimeout(() => { if (this.wait.delete(id)) loadTile(url, L, this.map.y0).then(ok, no); }, 9000); }); }
  key(L, x, z) { return L * 4096 + z * 64 + x; }
  get(L, x, z) { const t = this.tiles.get(this.key(L, x, z)); if (t?.ready) { t.used = this.tick; return t; } return null; }
  want(L, x, z, pri) { const n = 8 >> L; if (x < 0 || z < 0 || x >= n || z >= n) return; const k = this.key(L, x, z), t = this.tiles.get(k); if (t) { t.used = this.tick; return; } const q = this.queue.get(k); if (!q || q.pri > pri) this.queue.set(k, { L, x, z, pri }); }
  async load({ L, x, z }) { const k = this.key(L, x, z), t = { L, x, z, used: this.tick, ready: false, fails: 0 }; this.tiles.set(k, t); this.busy++;
    try { const d = await this.fetchTile(L, x, z); let layer = this.free.pop();
      if (layer === undefined) { let old = null; for (const o of this.tiles.values()) if (o.ready && o.L < 3 && (!old || o.used < old.used)) old = o; if (!old || old.used >= this.tick - 1) { this.tiles.delete(k); this.busy--; return; } layer = old.layer; this.tiles.delete(this.key(old.L, old.x, old.z)); this.stats.loaded--; }
      const n = T * T; this.H.image.data.set(d.h, layer * n); this.A.image.data.set(d.a, layer * n * 4); this.B.image.data.set(d.b, layer * n * 4); for (const q of [this.H, this.A, this.B]) { q.addLayerUpdate(layer); q.needsUpdate = true; }
      t.layer = layer; t.step = 1 << L; t.X = x * 256 * t.step - HALF; t.Z = z * 256 * t.step - HALF; t.ho = layer * n; t.ready = true; t.born = performance.now(); this.stats.loaded++; this.last = null; this.nova?.(t);
      if (L === 3) this.bounds(t);
    } catch (e) { this.tiles.delete(k); this.fail = (this.fail || 0) + 1; this.failAt = performance.now(); console.warn(e); } this.busy--; }
  pump() { this.tick++; if (this.busy < 4 && this.queue.size && !(this.fail && performance.now() - this.failAt < 800)) { const l = [...this.queue.values()].sort((a, b) => a.pri - b.pri); while (this.busy < 4 && l.length) this.load(l.shift()); } this.queue.clear(); }
  bounds(t) { // najnižší a najvyšší bod každého chunku, aby sa dalo rýchlo zistiť, či ho kamera vidí
    this.mm = []; let n = 64, a = new Float32Array(n * n), b = new Float32Array(n * n); const h = this.H.image.data;
    for (let j = 0; j < n; j++) for (let i = 0; i < n; i++) { let lo = 1e9, hi = -1e9; for (let q = 0; q <= 4; q++) for (let p = 0; p <= 4; p++) { const v = h[t.ho + (j * 4 + q) * T + i * 4 + p]; lo = min(lo, v); hi = max(hi, v); } a[j * n + i] = lo - 5; b[j * n + i] = hi + 5; }
    this.mm[2] = { n, a, b }; for (let l = 3; l <= TOP; l++) { const m = n / 2, c = new Float32Array(m * m), d = new Float32Array(m * m); for (let j = 0; j < m; j++) for (let i = 0; i < m; i++) { const k = [0, 1, n, n + 1].map(o => j * 2 * n + i * 2 + o); c[j * m + i] = min(...k.map(k => a[k])); d[j * m + i] = max(...k.map(k => b[k])); } a = c; b = d; n = m; this.mm[l] = { n, a, b }; } }
  range(l, i, j) { const s = l < 2 ? 2 - l : 0, m = this.mm[max(l, 2)], k = (j >> s) * m.n + (i >> s); return [m.a[k], m.b[k]]; }
  tileAt(x, z, maxL = 3) { let t = this.last; if (t && t.L === 0 && x >= t.X && z >= t.Z && x <= t.X + 256 && z <= t.Z + 256) return t;
    for (let L = 0; L <= maxL; L++) { const s = 256 << L, t = this.get(L, clamp(floor((x + HALF) / s), 0, (8 >> L) - 1), clamp(floor((z + HALF) / s), 0, (8 >> L) - 1)); if (t) { if (!L) this.last = t; return t; } } return null; }
  fine(x, z) { return !!this.get(0, clamp(floor((x + HALF) / 256), 0, 7), clamp(floor((z + HALF) / 256), 0, 7)); }
  height(x, z) { const t = this.tileAt(x, z); if (!t) return 0; const u = clamp((x - t.X) / t.step, 0, 255.999), v = clamp((z - t.Z) / t.step, 0, 255.999), i = u | 0, j = v | 0, a = u - i, b = v - j, k = t.ho + j * T + i, h = this.H.image.data; return (h[k] * (1 - a) + h[k + 1] * a) * (1 - b) + (h[k + T] * (1 - a) + h[k + T + 1] * a) * b; }
  surf(x, z, o) { // povrch v bode: blato, cesta, skala, vzdialenosť od osi, slnko, les
    const t = this.tileAt(x, z); if (!t) return o.fill(0); const u = clamp((x - t.X) / t.step, 0, 255.999), v = clamp((z - t.Z) / t.step, 0, 255.999), i = u | 0, j = v | 0, a = u - i, b = v - j, k = (t.ho + j * T + i) * 4, B = this.B.image.data, A = this.A.image.data, w0 = (1 - a) * (1 - b) / 255, w1 = a * (1 - b) / 255, w2 = (1 - a) * b / 255, w3 = a * b / 255, q = T * 4;
    for (let c = 0; c < 4; c++) o[c] = B[k + c] * w0 + B[k + 4 + c] * w1 + B[k + q + c] * w2 + B[k + q + 4 + c] * w3; if (o[1] > .05 && !t.L) { // vzdialenosť od osi je uložená po 5 cm; hladké váhy (B-splajn) z nej spravia plynulú koľaj bez schodíkov, ktoré by trhali volantom
      let s = 0, W = 0; for (let p1 = -1; p1 <= 2; p1++) { BA[p1 + 1] = bs(p1 - a); BB[p1 + 1] = bs(p1 - b); } for (let q1 = -1; q1 <= 2; q1++) for (let p1 = -1; p1 <= 2; p1++) { const ii = i + p1, jj = j + q1; if (ii < 0 || jj < 0 || ii > 256 || jj > 256) continue; const w = BA[p1 + 1] * BB[q1 + 1]; s += w * B[(t.ho + jj * T + ii) * 4 + 3]; W += w; } const e = s / W / 255; if (abs(e - o[3]) < .06) o[3] = e; }
    o[3] = o[3] * 12 - 6; o[4] = A[k + 2] / 255; o[5] = A[k + 3] / 255; return o; }
  // stupne podľa mapy vlhkosti: do .5 plytké, do .75 hlboké, vyššie bahnisko
  mudDepth(x, z, mud, track) { const w = mud + (soggy(x, z) - .5) * .10; return w < .24 ? 0 : w < .5 ? (w - .24) * .38 : w < .75 ? .10 + (w - .5) * .60 : min(.52, .25 + (w - .75) * 1.35); } // koľko mäkkého blata je nad pevným dnom (m)
  ground(x, z, o = O) { this.surf(x, z, o); return this.height(x, z) + detail(x, z, o[0], o[1], o[3]) + this.ruts.at(x, z); } // presne to, čo sa kreslí a po čom idú kolesá
}
const O = [0, 0, 0, 0, 0, 0];

/* ---------- vzhľad povrchu: do diffuse farby c, sklonu gN, drsnosti gRough a slnka gSun. So ZLOZ sa skladá do textúr (povrch.js). ---------- */
const SUR = `
      vec2 tu = (vW.xz - vT.yz) / vT.w / 257. + .5 / 257.; vec4 A = texture(tA, vec3(tu, vT.x)), B = texture(tB, vec3(tu, vT.x)); 
      #ifndef ZLOZ
      float nr = 1. - smoothstep(30., 90., length(vW - cameraPosition));
      #endif

      vec3 wn = vec3(A.r * 2. - 1., 0., A.g * 2. - 1.); wn.y = sqrt(max(.04, 1. - dot(wn, wn))); gSun = A.b;
      float n1 = ns(vW.xz / 7.3), n2 = ns(vW.xz / 41. + .37), n3 = ns(vW.xz / 1.7);
      vec2 P = vW.xz / 2.6; float D = detailH(vW.xz, B), R = rutH(vW.xz) * vF; // blízky a vzdialený vzor sa miešajú, aby nebolo vidno opakovanie
      vec4 g = mt(P * .8, 0.), g2 = mt(P * .13 + .3, 0.); g =
      vec4(mix(g.rgb, g2.rgb, .30 + .5 * (1. - nr)), g.a * nr + .5 * (1. - nr));
      g.rgb *= mix(vec3(.98, .90, .70), vec3(.60, .74, .52), smoothstep(.3, .72, n2 * .7 + n1 * .3)) * 1.02; // suchá a zelená tráva
      vec4 f; { f = mt(P * .7, 4.); f.rgb = mix(f.rgb, mt(P * .11 + .2, 4.).rgb, .35) *
      (.70 + .6 * n1); f.rgb = mix(f.rgb, g.rgb * vec3(.52, .72, .36), smoothstep(.55, .75, n1 * .6 + n2 * .4) * .75); } // mach v lese
      vec4 c = mix(g, f, smoothstep(.25, .6, A.a + (f.a - g.a) * .25 + (n1 - .5) * .3)); float rough = 1., bump = c.a * .035;
      if (B.b > .02) { vec4 r = mt((abs(wn.x) > abs(wn.z) ? vW.zy : vW.xy) / 5.5 * step(wn.y, .8) + vW.xz / 5.5 * step(.8, wn.y), 3.); float w = smoothstep(.35, .65, B.b + (r.a - c.a) * .35); r.rgb *= .75 + .5 * n1; c = mix(c, r, w); bump = mix(bump, r.a * .10, w); rough = mix(rough, .82, w); }
      if (B.g > .02) { 
      vec4 r = mt(P * .95, 1.); r.rgb = mix(r.rgb, mt(P * .17, 1.).rgb, .4) *
      (.74 + .5 * n1); float mid = gs(abs(B.a * 12. - 6.), .34) * (1. - B.r) * smoothstep(.35, .6, n1) * .8; float w = smoothstep(.3, .62, B.g + (r.a - c.a) * .3 - mid); c = mix(c, r, w); bump = mix(bump, r.a * .022, w); rough = mix(rough, .88, w); }
      float sog = smoothstep(.38, .62, ns(vW.xz / 19. + vec2(3.7, 8.1))), hum = B.r * (1. - B.g) * (1. - smoothstep(.10, .5, sog + (n1 - .5) * .5)); // trsy trávy medzi bahnom
      c.rgb *= mix(vec3(1.), vec3(.60, .66, .58), smoothstep(.04, .30, B.r + (n1 - .5) * .1)); // vlhká zem je tmavšia
      float mw = smoothstep(.20, .46, B.r + (n3 - .5) * .28 + clamp(-R * 5., 0., .5) - hum * .85); float wet = 0.;
      if (mw > .01) { vec4 r = mt(P * .62, 2.);
      r.rgb = mix(r.rgb, mt(P * .09, 2.).rgb, .45);
      float w = smoothstep(.2, .75, mw + (.5 - c.a) * .35); wet = smoothstep(.30, .80, B.r + (n1 - .5) * .35) * (.45 + .55 * sog) + clamp(-R * 3., 0., .35); r.rgb = mix(vec3(dot(r.rgb, vec3(.4, .5, .1))) * vec3(1.22, 1., .74), r.rgb, .55) * mix(1.38, .66, wet) * (.8 + .4 * n2);
        c = mix(c, r, w); bump = mix(bump, r.a * .055, w); rough = mix(rough, mix(.86, mix(.62, .33, nr), wet), w); wet *= w; }
      // mláky v koľajach a priehlbinách
      float low = -(D + R * .8) - .035 - .05 * (1. - B.r) + max(0., B.r - .72) * .20; /* v bahnisku stojí voda */ float pud = smoothstep(0., .035, low + (n2 - .45) * .20 * (1. - B.g * .6) + (sog - .55) * .10 - hum * .2) * smoothstep(.38, .62, B.r) * step(.9, wn.y); pud *= mix(.55, 1., nr);
      c.rgb = mix(c.rgb * (1. + clamp(D + R, -.25, .1) * 1.6), vec3(.040, .032, .022), pud * .88); rough = mix(rough, .05, pud); // voda na ceste po daždi
      float rp = smoothstep(.0, .02, -D - .030 + (n2 - .52) * .10) * B.g * (1. - B.r) * step(.97, wn.y) * nr; c.rgb = mix(c.rgb, c.rgb * .32, rp); rough = mix(rough, .07, rp * .95); pud = max(pud, rp * .9); bump *= 1. - pud; 
      #ifndef ZLOZ
      bump *= 1. - .85 * smoothstep(.006, .026, length(fwidth(vW.xz)));
      #endif
      // jemný reliéf len tam, kde je bod displeja menší než zrno, inak by povrch vyzeral kockato
      gB = ((D + R) * vF * (1. - pud) * .0 + bump) * nr; gRough = rough; gN = wn; float wl = texture(tW, (vW.xz + 1024.) / 2048.).r + 44. - vW.y;
      // sklon koľají priamo z reliéfu
      if (nr > .01) { float e = .09; vec2 dx = vec2(e, 0.), dz = vec2(0., e); vec4 Bx = texture(tB, vec3(tu + dx / vT.w / 257., vT.x)), Bz = texture(tB, vec3(tu + dz / vT.w / 257., vT.x));
        vec2 sl = vec2(detailH(vW.xz + dx, Bx) + rutH(vW.xz + dx) * vF - D - R, detailH(vW.xz + dz, Bz) + rutH(vW.xz + dz) * vF - D - R) / e; gN = normalize(wn - vec3(sl.x, 0., sl.y) * nr * (1. - pud)); 
      #ifndef ZLOZ
      if (pud > .2 && nr > .5) { vec3 rp = rip(vW.xz); gN = normalize(gN - vec3(rp.x, 0., rp.y) * pud * 1.5); }
      #endif
      }
      // breh a dno: mokrý pás, ktorý hladina oblizuje, a voda, ktorá s hĺbkou berie svetlo
      if (wl > -.6) { float lap = .05 * sin(uTime * .9 + n1 * 9.) + n3 * .16, wb = smoothstep(-.34, -.04, wl - lap + .1); c.rgb *= mix(1., .48, wb); gRough = mix(gRough, .42, wb * (1. - smoothstep(0., .1, wl)) * nr);
        if (wl > 0.) { c = mix(c, vec4(mix(mt(P * .9, 1.).rgb, mt(P * .3, 3.).rgb, .5) * vec3(.62, .58, .42), 1.), smoothstep(.05, .4, wl) * .7); float ca = abs(ns(vW.xz / .55 + uTime * .9) - ns(vW.xz / .62 - uTime * .7 + 9.)); c.rgb *= 1. + nr * (exp(-ca * 14.) * 1.3 - .3) * smoothstep(.02, .2, wl) * exp(-wl * 1.2); c.rgb *= exp(-wl * vec3(1.5, 1.05, 1.25)); gRough = 1.; gN = normalize(mix(gN, wn, .5)); } }
      #ifndef ZLOZ
      if (nr > .01) { vec3 nx = dFdx(gN), nz = dFdy(gN); gRough = sqrt(clamp(gRough * gRough + min(.5, (dot(nx, nx) + dot(nz, nz)) * 1.2), 0., 1.)); } // drobné ostré hrany by inak na displeji iskrili
      #endif
`;

/* ---------- kreslenie ---------- */
export function makeTerrain(world, mats, env, rip) {
  const N = GRID, V = [], I = [], id = (i, j) => j * (N + 1) + i; // mriežka 32 x 32 so zvislým lemom proti škáram
  for (let j = 0; j <= N; j++) for (let i = 0; i <= N; i++) V.push(i, 0, j);
  for (let j = 0; j < N; j++) for (let i = 0; i < N; i++) { const a = id(i, j), b = a + 1, c = a + N + 1, d = c + 1; (i + j) & 1 ? I.push(a, c, b, b, c, d) : I.push(a, c, d, a, d, b); }
  const rim = []; for (let i = 0; i < N; i++) rim.push([i, 0]); for (let i = 0; i < N; i++) rim.push([N, i]); for (let i = N; i > 0; i--) rim.push([i, N]); for (let i = N; i > 0; i--) rim.push([0, i]);
  const s0 = V.length / 3; rim.forEach(([i, j]) => V.push(i, 1, j)); rim.forEach(([i, j], k) => { const m = (k + 1) % rim.length, a = id(i, j), b = id(...rim[m]), c = s0 + k, d = s0 + m; I.push(a, b, c, b, d, c); });
  const g = new THREE.InstancedBufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(V, 3)); g.setIndex(I); const CAP = 420;
  const node = new THREE.InstancedBufferAttribute(new Float32Array(CAP * 4), 4).setUsage(THREE.DynamicDrawUsage), tile = new THREE.InstancedBufferAttribute(new Float32Array(CAP * 4), 4).setUsage(THREE.DynamicDrawUsage); g.setAttribute('aNode', node); g.setAttribute('aTile', tile); g.instanceCount = 0;
  const U = { tH: { value: world.H }, tA: { value: world.A }, tB: { value: world.B }, tN: { value: noiseTex }, tR: { value: world.ruts.tex }, uRut: { value: world.ruts.pos }, tM: { value: mats }, tW: { value: world.wl.tex }, uCam: { value: new THREE.Vector4() }, uLod: { value: 0 }, uTime: env.uTime, tRip: { value: rip.tex }, uRip: { value: rip.pos } };
  // lacný: slabšie zariadenia, povrch sa číta už zložený z textúr v povrch.js, bez mapy prostredia
  let klip = null;
  const material = lacny => { const m = lacny ? new THREE.MeshLambertMaterial({ color: '#fff' }) : new THREE.MeshStandardMaterial({ color: '#fff', roughness: 1, metalness: 0 }); if (lacny) { m.defines = { LACNE: 1, HMLA_V: 1 }; m.customProgramCacheKey = () => 'teren-lacny'; }
  m.onBeforeCompile = sh => { Object.assign(sh.uniforms, U, lacny && klip.U);
    sh.vertexShader = `attribute vec4 aNode, aTile; uniform vec4 uCam; varying vec3 vW; varying vec4 vT; varying float vF, vL;\n` + sh.vertexShader.replace('#include <common>', '#include <common>\n' + GLSL + `
      float hAt(vec2 p) { vec2 u = clamp((p - aTile.yz) / aTile.w, 0., 256.); ivec2 i = min(ivec2(u), ivec2(255)); vec2 f = u - vec2(i); int l = int(aTile.x);
        float a = texelFetch(tH, ivec3(i, l), 0).r, b = texelFetch(tH, ivec3(i + ivec2(1, 0), l), 0).r, c = texelFetch(tH, ivec3(i + ivec2(0, 1), l), 0).r, d = texelFetch(tH, ivec3(i + 1, l), 0).r; return mix(mix(a, b, f.x), mix(c, d, f.x), f.y); }`)
      .replace('#include <beginnormal_vertex>', 'vec3 objectNormal = vec3(0., 1., 0.);')
      .replace('#include <begin_vertex>', `float st = aNode.z / ${N}.; vec2 q = position.xz, p = aNode.xy + q * st; float ds = length(vec3(p - uCam.xz, uCam.w));
        float mo = clamp((ds / aNode.w - .68) / .28, 0., 1.); p -= mod(q, 2.) * st * mo; // plynulý prechod do redšej siete
        float h = hAt(p); vF = 1. - smoothstep(26., 38., ds); if (vF > 0.) { vec4 b = texture(tB, vec3((p - aTile.yz) / aTile.w / 257. + .5 / 257., aTile.x)); h += (detailH(p, b) + rutH(p)) * vF; }
        vW = vec3(p.x, h, p.y); vT = aTile; vL = log2(aNode.z / ${LEAF}.); vec3 transformed = vec3(p.x, h - position.y * st * 1.5, p.y);`);
    sh.fragmentShader = `varying vec3 vW; varying vec4 vT; varying float vF, vL; uniform sampler2DArray tM; uniform sampler2D tW; uniform float uLod, uTime;\n` + sh.fragmentShader.replace('#include <common>', '#include <common>\n' + (lacny ? RIP + KLIP : GLSL + RIP) + `
      vec4 mt(vec2 p, float l) { return texture(tM, vec3(p, l)); } float gRough, gSun; vec3 gN; float gB;`)
      .replace('#include <map_fragment>', lacny ? `vec4 kA, kB; povrch(vW.xz, kA, kB); gRough = kA.a; gSun = kB.b; gN = vec3(kB.x * 2. - 1., 0., kB.y * 2. - 1.); gN.y = sqrt(max(.04, 1. - dot(gN, gN))); diffuseColor.rgb = kA.rgb * kA.rgb;
      { vec2 dk = abs(vW.xz - cameraPosition.xz); float bl = 1. - smoothstep(9., 26., max(dk.x, dk.y)); if (bl > 0.) diffuseColor.rgb *= mix(1., .58 + .84 * texture(tM, vec3(vW.xz / 1.9, 2.)).a, bl * smoothstep(.1, .5, gRough)); } // zrno zblízka: jemnejšie než bod zloženej textúry
      if (gRough < .2) { vec3 rp = rip(vW.xz); gN = normalize(gN - vec3(rp.x, 0., rp.y) * smoothstep(.2, .06, gRough) * 1.5); } vec4 A = vec4(kB.a);` : `
${SUR}      diffuseColor.rgb = c.rgb;
      if (uLod > .5) { vec3 k = .5 + .5 * cos(6.283 * (vL * .17 + vec3(0., .33, .67))); vec2 e = abs(fract(vW.xz / (8. * exp2(vL))) - .5); vec2 g2 = abs(fract(vW.xz / (exp2(vL) * .25)) - .5); diffuseColor.rgb = mix(diffuseColor.rgb * .6, k, .45); float wl = fwidth(vW.x) + fwidth(vW.z); if (max(e.x, e.y) > .5 - wl / (8. * exp2(vL))) diffuseColor.rgb = vec3(1.); else if (max(g2.x, g2.y) > .5 - .6 * wl / (exp2(vL) * .25)) diffuseColor.rgb *= .55; }`)
      .replace('#include <roughnessmap_fragment>', 'float roughnessFactor = gRough;')
      .replace('#include <normal_fragment_maps>', lacny ? 'normal = normalize((viewMatrix * vec4(gN, 0.)).xyz);' : `{ vec3 vn = normalize((viewMatrix * vec4(gN, 0.)).xyz), sx = dFdx(-vViewPosition), sy = dFdy(-vViewPosition), r1 = cross(sy, vn), r2 = cross(vn, sx); float dt = dot(sx, r1); vec3 gr = sign(dt) * (clamp(dFdx(gB), -.05, .05) * r1 + clamp(dFdy(gB), -.05, .05) * r2); normal = normalize(abs(dt) * vn - gr * 1.1); }`)
      .replace('#include <aomap_fragment>', `reflectedLight.directDiffuse *= gSun; reflectedLight.directSpecular = min(reflectedLight.directSpecular * gSun * (gRough < .1 ? 1. : .3), vec3(.9)); float ao = mix(1., .62, A.a); reflectedLight.indirectDiffuse *= ao; reflectedLight.indirectSpecular *= ao * smoothstep(.0, .5, 1.05 - gRough);
      #ifdef LACNE
      { vec3 wV = normalize(vFog * mat3(viewMatrix)), rr = reflect(wV, gN); float w = smoothstep(.6, .06, gRough), F = .03 + .97 * pow(1. - clamp(dot(gN, -wV), 0., 1.), 5.); reflectedLight.indirectDiffuse += diffuseColor.rgb * ao * vec3(.15, .165, .17) + skyBase(normalize(vec3(rr.x, abs(rr.y) + .02, rr.z))) * F * w * .8; }
      #endif`); }; return m; };
  const drahy = material(false); let lacny = null;
  const mesh = new THREE.Mesh(g, drahy); mesh.frustumCulled = false; mesh.receiveShadow = true; mesh.renderOrder = 1;
  const fr = new THREE.Frustum(), pm = new THREE.Matrix4(), box = new THREE.Box3(); let count = 0;
  const cam = { x: 0, z: 0, a: 0 }, self = { mesh, U, detail: 1, get klip() { return klip; }, lacny(v, ren) { world.ruts.sleduj = v; if (v && !klip) { klip = new Klip(world, U, { GLSL, SUR }); world.nova = t => { if (mesh.material === lacny) klip.nova(t); }; } if (v && mesh.material !== lacny) klip.zrus(); self.ren = ren; mesh.material = v ? lacny ??= material(true) : drahy; } };
  const R = l => l >= TOP - 1 ? 1e9 : 20 * self.detail * 2 ** l;
  const near = (x, z, s) => { const dx = max(x - cam.x, 0, cam.x - x - s), dz = max(z - cam.z, 0, cam.z - z - s); return hypot(dx, dz, cam.a); };
  function pick(l, i, j) { const s = LEAF * 2 ** l, x = i * s - HALF, z = j * s - HALF, [lo, hi] = world.range(l, i, j); box.min.set(x, lo, z); box.max.set(x + s, hi, z + s); if (!fr.intersectsBox(box)) return;
    const d = near(x, z, s); if (l > 0 && d < R(l - 1)) { for (let q = 0; q < 4; q++) pick(l - 1, i * 2 + (q & 1), j * 2 + (q >> 1)); return; }
    const want = clamp(l - 3, 0, 3); let t = null; for (let L = want; L <= 3 && !t; L++) { const w = 256 << L; const a = floor((x + HALF) / w), b = floor((z + HALF) / w); t = world.get(L, a, b); if (!t) world.want(L, a, b, d + L * 60); }
    if (!t || count >= CAP) return; node.array.set([x, z, s, R(l)], count * 4); tile.array.set([t.layer, t.X, t.Z, t.step], count * 4); count++; }
  self.update = camera => { cam.x = camera.position.x; cam.z = camera.position.z; const h = world.height(cam.x, cam.z); cam.a = max(0, camera.position.y - h); U.uCam.value.set(cam.x, camera.position.y, cam.z, cam.a);
    world.want(3, 0, 0, -1); if (world.mm) { for (let j = -1; j <= 1; j++) for (let i = -1; i <= 1; i++) { const x = cam.x + i * 110, z = cam.z + j * 110; world.want(0, floor((x + HALF) / 256), floor((z + HALF) / 256), hypot(i, j) * 40); }
      pm.multiplyMatrices(camera.projectionMatrix, camera.matrixWorldInverse); fr.setFromProjectionMatrix(pm); count = 0; pick(TOP, 0, 0); g.instanceCount = count; node.needsUpdate = tile.needsUpdate = true; world.stats.chunks = count; world.stats.tris = count * I.length / 3; }
    world.pump(); if (mesh.material !== lacny) world.ruts.upload(); };
  self.sklad = () => { if (klip && mesh.material === lacny) klip.update(self.ren, cam.x, cam.z); };
  return self;
}

/* ---------- kopce za okrajom mapy ---------- */
export function makeHorizon(world) {
  const P = [], C = [], I = [], M = 65 * 4 - 4, RG = 12, c = new THREE.Color(), e = i => { const s = floor(i / 64) % 4, t = (i % 64) / 64 * SIZE - HALF; return [[t, -HALF], [HALF, t], [-t, HALF], [-HALF, -t]][s]; }, n = 256;
  for (let r = 0; r < RG; r++) for (let i = 0; i < n; i++) { const [x, z] = e(i), k = 1 + (r / (RG - 1)) ** 1.6 * 1.6, X = x * k, Z = z * k, w = min(1, r / 3), big = noise(X / 170 + 9, Z / 170 + 3), sm = noise(X / 60, Z / 60), h = world.height(x, z); P.push(X, r ? h * (1 - w) + w * (45 + r * 6 + big * 190 * min(1, r / 5) + sm * 40) : h - .3, Z); c.setRGB(.030 + .03 * sm, .040 + .03 * sm, .022).lerp(new THREE.Color(.15, .13, .07), clamp((big * .5 + sm * .5 - .55) * 4, 0, .7)); C.push(c.r, c.g, c.b); }
  for (let r = 0; r < RG - 1; r++) for (let i = 0; i < n; i++) { const a = r * n + i, b = r * n + (i + 1) % n; I.push(a, b, a + n, b, b + n, a + n); }
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('color', new THREE.Float32BufferAttribute(C, 3)); g.setIndex(I); g.computeVertexNormals(); const m = new THREE.Mesh(g, new THREE.MeshLambertMaterial({ vertexColors: true, side: THREE.DoubleSide })); m.frustumCulled = false; return m;
}
