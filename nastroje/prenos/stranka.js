// Beží v prehliadači: postaví svet a autá webovou verziou a výsledné siete zapíše v súradniciach Unity (z je otočené, trojuholníky tiež).
// Súbor .bytes: u32 dĺžka JSON, JSON doplnený medzerami na násobok 4, binárne dáta. Vrchol má 32 bajtov: poloha 3 x f32, normála 4 x s8, farba 4 x u8 (sRGB),
// údaje 4 x u8 (vrstva materiálu + 1, svetlo, lesk, bez blata), uv 2 x f32.
import * as THREE from 'three';
import { mergeVertices } from 'three/addons/utils/BufferGeometryUtils.js';
import { MeshoptSimplifier as Z } from '/web/zjednodus.js';
import { World, Ruts } from '/web/svet.js';
import { T, loadTile, pixels } from '/web/dlazdica.js';
import { PODVOZKY } from '/web/podvozky.js';
import { KABINY, OBRYS } from '/web/kabiny.js';
import { loadSkins, DRUHY } from '/web/laky.js';
import { makeNature } from '/web/priroda.js';
import { makeBuildings } from '/web/stavby.js';
import { makeSklady, buildKorba, balik } from '/web/korby.js';
import { KORBY, BEZ, MATERIALY, IKONY, telesa } from '/web/naklad.js';

const WEB = new URL('/web/', location.href), LESK = { kov: .8, odliatok: .3, plat: .2, lak: .15, chladic: .3, ryhy: .5 }, SVETLA = ['lamp', 'far', 'tail', 'rev', 'amber', 'bowl', 'bowlF'];
const uloz = async (f, d) => { const r = await fetch('/uloz?f=' + encodeURIComponent(f), { method: 'POST', body: d }); if (!r.ok) throw new Error('uloženie ' + f); };
const r5 = v => Math.round(v * 1e5) / 1e5;

/* ---------- zápis sietí ---------- */
class Balik {
  constructor() { this.v = []; this.i = []; this.nv = 0; this.ni = 0; this.siete = []; this.extra = {}; }
  // casti: [{ g, m (Matrix4 do sústavy uzla), farba, vrstva, em, lesk, cisty, uv }]
  pridaj(info, casti, presnost) {
    const v0 = this.nv, i0 = this.ni; let nv = 0, ni = 0;
    for (const c of casti) { const s = zjednodus(c, presnost), n = s.p.length / 3, b = new ArrayBuffer(n * 32), F = new Float32Array(b), S = new Int8Array(b), U = new Uint8Array(b); if (!s.i.length) continue;
      const f = c.farba || [1, 1, 1], fs = new THREE.Color().setRGB(...f).convertLinearToSRGB().toArray().map(q => Math.round(Math.min(1, Math.max(0, q)) * 255));
      for (let k = 0; k < n; k++) { F[k * 8] = s.p[k * 3]; F[k * 8 + 1] = s.p[k * 3 + 1]; F[k * 8 + 2] = -s.p[k * 3 + 2]; const q = k * 32; S[q + 12] = Math.round(s.n[k * 3] * 127); S[q + 13] = Math.round(s.n[k * 3 + 1] * 127); S[q + 14] = Math.round(-s.n[k * 3 + 2] * 127);
        for (let a = 0; a < 3; a++) U[q + 16 + a] = s.c ? Math.round(Math.min(1, new THREE.Color(s.c[k * 3] * f[0], s.c[k * 3 + 1] * f[1], s.c[k * 3 + 2] * f[2]).convertLinearToSRGB().toArray()[a]) * 255) : fs[a]; U[q + 19] = 255;
        U[q + 20] = c.vrstva + 1; U[q + 21] = c.em || 0; U[q + 22] = Math.round((c.lesk || 0) * 255); U[q + 23] = c.cisty ? 255 : 0; F[k * 8 + 6] = s.u ? s.u[k * 2] : 0; F[k * 8 + 7] = s.u ? s.u[k * 2 + 1] : 0; }
      const I = new Uint32Array(s.i.length); for (let k = 0; k < I.length; k += 3) { I[k] = s.i[k] + nv; I[k + 1] = s.i[k + 2] + nv; I[k + 2] = s.i[k + 1] + nv; }
      this.v.push(U); this.i.push(I); nv += n; ni += I.length; }
    if (!ni) return; this.nv += nv; this.ni += ni; this.siete.push({ ...info, v0, nv, i0, ni }); }
  async uloz(meno, udaje) { const f = `@/${meno}.bytes`; if (udaje) await uloz(`Resources/${udaje}.json`, JSON.stringify(this.extra)); let j = JSON.stringify({ vrcholov: this.nv, indexov: this.ni, siete: this.siete, uzly: this.extra.uzly }); const enc = new TextEncoder(); let b = enc.encode(j); while (b.length % 4) { j += ' '; b = enc.encode(j); }
    const o = new Uint8Array(4 + b.length + this.nv * 32 + this.ni * 4); new DataView(o.buffer).setUint32(0, b.length, true); o.set(b, 4); let p = 4 + b.length; for (const v of this.v) { o.set(v, p); p += v.length; } for (const i of this.i) { o.set(new Uint8Array(i.buffer), p); p += i.byteLength; }
    await uloz(f, o); console.log(`${f}: ${this.siete.length} sietí, ${(this.ni / 3 / 1000).toFixed(1)} tis. trojuholníkov`); }
}
const pam = new Map();
function zjednodus({ g, m, uv }, presnost) { // presnosť v metroch; 0 nechá tvar, len spojí rovnaké vrcholy
  let q = new THREE.BufferGeometry(); q.setAttribute('position', g.attributes.position.clone()); if (!g.attributes.normal) { g = g.clone(); g.computeVertexNormals(); } q.setAttribute('normal', g.attributes.normal.clone()); if (uv && g.attributes.uv) q.setAttribute('uv', g.attributes.uv.clone()); const maFarbu = g.attributes.color && !g.isInstancedBufferGeometry; if (maFarbu) q.setAttribute('color', g.attributes.color.clone()); if (g.index) q.setIndex(g.index.clone()); if (m) q.applyMatrix4(m);
  q = mergeVertices(q, 2e-5); const zrkadlo = m && m.determinant() < 0; let I = new Uint32Array(q.index.array), P = new Float32Array(q.attributes.position.array), N = new Float32Array(q.attributes.normal.array), U = q.attributes.uv && new Float32Array(q.attributes.uv.array), C = q.attributes.color && new Float32Array(q.attributes.color.array);
  if (zrkadlo) for (let k = 0; k < I.length; k += 3) { const t = I[k]; I[k] = I[k + 1]; I[k + 1] = t; }
  if (presnost && !uv && !C) { const [J] = Z.simplifyWithAttributes(I, P, 3, N, 3, [.02, .02, .02], null, 0, presnost, ['ErrorAbsolute', 'Permissive', 'Prune']); I = J; }
  const [mapa, n] = Z.compactMesh(I), ber = (A, s) => { const o = new Float32Array(n * s); mapa.forEach((d, k) => { if (d !== 0xffffffff) for (let a = 0; a < s; a++) o[d * s + a] = A[k * s + a]; }); return o; };
  return { p: ber(P, 3), n: ber(N, 3), u: U && ber(U, 2), c: C && ber(C, 3), i: I }; }

/* ---------- obrázky ---------- */
const hotove = new Map();
async function obrazok(tex, meno) { // CanvasTexture alebo Texture -> PNG so spodným riadkom ako v Unity
  if (hotove.has(tex)) return hotove.get(tex); const im = tex.image, c = document.createElement('canvas'); c.width = im.width; c.height = im.height; const x = c.getContext('2d'); if (!tex.flipY) { x.translate(0, c.height); x.scale(1, -1); } x.drawImage(im, 0, 0);
  await uloz(`Textury/${meno}.png`, await new Promise(r => c.toBlob(r, 'image/png'))); hotove.set(tex, meno); return meno; }
async function pngZ(u8, w, h, f) { const c = document.createElement('canvas'); c.width = w; c.height = h; const x = c.getContext('2d'), d = x.createImageData(w, h); for (let y = 0; y < h; y++) d.data.set(u8.subarray(y * w * 4, (y + 1) * w * 4), (h - 1 - y) * w * 4); x.putImageData(d, 0, 0); await uloz(f, await new Promise(r => c.toBlob(r, 'image/png'))); }
async function zbal(u8) { const s = new Blob([u8]).stream().pipeThrough(new CompressionStream('deflate-raw')); return new Uint8Array(await new Response(s).arrayBuffer()); }

/* ---------- svet z najjemnejších dlaždíc, všetkých 64 naraz ---------- */
let W = null;
async function svet() { if (W) return W; const map = await (await fetch(new URL('map.json', WEB))).json(), w = new World(map, WEB); w.fetchTile = () => new Promise(() => { }); const n = T * T;
  w.H = { image: { data: new Float32Array(n * 64) } }; w.A = { image: { data: new Uint8Array(n * 256) } }; w.B = { image: { data: new Uint8Array(n * 256) } }; w.tiles.clear();
  await Promise.all(Array.from({ length: 64 }, async (_, l) => { const x = l % 8, z = l >> 3, d = await loadTile(new URL(`tiles/0_${x}_${z}.webp`, WEB).href, 0, map.y0); w.H.image.data.set(d.h, l * n); w.A.image.data.set(d.a, l * n * 4); w.B.image.data.set(d.b, l * n * 4); w.tiles.set(w.key(0, x, z), { L: 0, x, z, used: 0, ready: true, layer: l, step: 1, X: x * 256 - 1024, Z: z * 256 - 1024, ho: l * n }); }));
  w.decks = []; w.solids = []; w.waterAt = voda(map); W = w; return w; }
function voda(map) { // hladina v bode, inak -99 (tá istá funkcia ako waterIndex v hra.js)
  const { floor, hypot } = Math, H = new Map(), k = (i, j) => i * 4096 + j; for (const r of map.rivers) for (const p of r) { const i = floor(p[0] / 16), j = floor(p[1] / 16); for (let a = -1; a <= 1; a++) for (let b = -1; b <= 1; b++) { const q = k(i + a, j + b); H.has(q) || H.set(q, []); H.get(q).push(p); } }
  const L = map.lake.p, c = L.reduce((a, p) => [a[0] + p[0] / L.length, a[1] + p[1] / L.length], [0, 0]);
  return (x, z) => { let best = 1e9, y = -99; const l = H.get(k(floor(x / 16), floor(z / 16))); if (l) for (const p of l) { const d = hypot(p[0] - x, p[1] - z); if (d < best && d < p[3] + 2) { best = d; y = p[2]; } } if (y > -99) return y;
    if (hypot(x - c[0], z - c[1]) < 330) { let ins = false; for (let i = 0, j = L.length - 1; i < L.length; j = i++) { const a = L[i], b = L[j]; if ((a[1] > z) !== (b[1] > z) && x < (b[0] - a[0]) * (z - a[1]) / (b[1] - a[1]) + a[0]) ins = !ins; } if (ins) return map.lake.level; } return -99; }; }

async function teren() { // 2049 x 2049 bodov: výška u16, slnko, les, povrch (blato, cesta, skala, vzdialenosť od osi)
  const w = await svet(), S = 2049, h = new Uint16Array(S * S), sl = new Uint8Array(S * S), le = new Uint8Array(S * S), pv = new Uint8Array(S * S * 4), n = T * T, D = w.H.image.data, A = w.A.image.data, B = w.B.image.data;
  for (let l = 0; l < 64; l++) for (let j = 0; j < T; j++) for (let i = 0; i < T; i++) { const k = ((l >> 3) * 256 + j) * S + (l & 7) * 256 + i, q = l * n + j * T + i; h[k] = Math.round((D[q] - w.map.y0) * 256); sl[k] = A[q * 4 + 2]; le[k] = A[q * 4 + 3]; for (let c = 0; c < 4; c++) pv[k * 4 + c] = B[q * 4 + c]; }
  // rozdiely susedov sa balia lepšie; kanály idú za sebou
  const pl = 8, o = new Uint8Array(S * S * pl), daj = (c, f) => { let p = c * S * S; for (let j = 0; j < S; j++) { let a = 0; for (let i = 0; i < S; i++) { const v = f(j * S + i); o[p++] = v - a; a = v; } } }, dh = new Uint16Array(S * S); for (let j = 0; j < S; j++) { let a = 0; for (let i = 0; i < S; i++) { const v = h[j * S + i]; dh[j * S + i] = v - a; a = v; } }
  for (let i = 0; i < S * S; i++) { o[i] = dh[i] & 255; o[S * S + i] = dh[i] >> 8; } daj(2, k => sl[k]); daj(3, k => le[k]); for (let c = 0; c < 4; c++) daj(4 + c, k => pv[k * 4 + c]); await uloz('Resources/teren.bytes', await zbal(o)); }

/* ---------- príroda a stavby ---------- */
const nacitaj = async (f, o = {}) => { const im = await createImageBitmap(await (await fetch(new URL(f, WEB))).blob(), { imageOrientation: 'flipY', premultiplyAlpha: 'none' }), t = new THREE.Texture(im); t.flipY = false; t.colorSpace = THREE.SRGBColorSpace; t.wrapS = t.wrapT = THREE.RepeatWrapping; Object.assign(t, o); t.needsUpdate = true; return t; };
let TX = null; async function textury() { if (TX) return TX; const leaf = await nacitaj('listy.webp'), all = await nacitaj('drevo.webp'), cut = (x, w) => { const c = document.createElement('canvas'); c.width = w; c.height = 512; c.getContext('2d').drawImage(all.image, x, 0, w, 512, 0, 0, w, 512); const t = new THREE.CanvasTexture(c); t.flipY = false; t.wrapS = t.wrapT = THREE.RepeatWrapping; return t; }; TX = { leaf, wood: cut(0, 1024), plank: cut(512, 512) }; hotove.set(TX.leaf, 'listy'); return TX; }
const matica = m => m.elements.map(r5);
let PR = null; async function priroda1() { if (PR) return PR; const w = await svet(), tx = await textury(), ren = new THREE.WebGLRenderer({ canvas: document.getElementById('c') }), scene = new THREE.Scene(), uTime = { value: 0 };
  scene.add(new THREE.HemisphereLight()); const mats = new THREE.DataArrayTexture(new Uint8Array(4 * 5), 1, 1, 5), n = await makeNature(ren, scene, w, { uTime, sun: new THREE.DirectionalLight() }, { ...tx, mats }, WEB); PR = { n, ren, scene }; return PR; }
async function priroda() { const w = await svet(), tx = await textury(), { n, ren } = await priroda1(), b = new Balik(), C = n.near.children, mena = ['smrek_listy', 'smrek_kmen', 'osika_listy', 'osika_kmen', 'suchar_listy', 'suchar_kmen', 'krik', 'balvan', 'balvan_hruby', 'kmen_lezi'];
  await obrazok(tx.wood, 'drevo'); await obrazok(tx.plank, 'dosky'); await obrazok(n.grass.material.map, 'trava'); await obrazok(n.litter.L.material.map, 'listie');
  mena.forEach((meno, i) => b.pridaj({ meno }, [{ g: C[i].geometry, vrstva: -1, uv: true, farba: C[i].material.color.toArray() }], 0)); b.pridaj({ meno: 'konar' }, [{ g: n.litter.S.geometry, vrstva: -1, uv: true, farba: n.litter.S.material.color.toArray() }], 0);
  const bloky = [], vz = {}; for (const o of n.cliffs.group.children) { const k = o.geometry.userData.vzor; if (!(k in vz)) { vz[k] = 1; b.pridaj({ meno: 'skala' + k }, [{ g: o.geometry, vrstva: -1, uv: false }], 0); } }
  const M = new THREE.Matrix4(); for (const o of n.cliffs.group.children) for (let i = 0; i < o.count; i++) { o.getMatrixAt(i, M); bloky.push({ vzor: o.geometry.userData.vzor, svetlo: r5(o.geometry.attributes.aL.array[i * 2]), m: matica(M) }); }
  b.extra = { bloky }; await b.uloz('priroda', 'skaly');
  { const rt = window.__les, p = new Uint8Array(rt.width * rt.height * 4); ren.readRenderTargetPixels(rt, 0, 0, rt.width, rt.height, p); await pngZ(p, rt.width, rt.height, 'Textury/les.png'); }
  // stromy: po štvorcoch 128 m, bez tých, čo by rástli zo skaly
  const { T: S } = n, N = S.x.length, o = new Uint8Array(4 + 256 * 4 + N * 16), d = new DataView(o.buffer); d.setUint32(0, N, true); w.map.trees.forEach((c, i) => d.setUint32(4 + i * 4, c, true)); for (let i = 0; i < N; i++) { const q = 4 + 1024 + i * 16; d.setFloat32(q, S.x[i] > 9e4 ? 1e5 : S.x[i], true); d.setFloat32(q + 4, S.y[i], true); d.setFloat32(q + 8, S.z[i], true); o[q + 12] = Math.round(S.h[i] * 10); o[q + 13] = S.k[i]; o[q + 14] = Math.round(S.l[i] * 255); o[q + 15] = Math.round(S.r[i] / (2 * Math.PI) * 255); } await uloz('Resources/stromy.bytes', o); }

async function zbierajStaticke(b, grp, predpona) { grp.updateMatrixWorld(true); const by = new Map(); grp.traverse(o => { if (!o.isMesh) return; const m = o.material, k = m.uuid; if (!by.has(k)) by.set(k, { m, l: [] }); by.get(k).l.push(o); }); let i = 0;
  for (const { m, l } of by.values()) { const druh = m.userData.druh, tex = !druh && m.map, obr = tex ? await obrazok(m.map, hotove.get(m.map) || predpona + i) : ''; i++;
    b.pridaj({ meno: predpona, typ: tex ? 'obr' : 'telo', obr, drsnost: r5(m.roughness), priehladne: m.transparent ? 1 : 0 }, l.map(o => ({ g: o.geometry, m: o.matrixWorld, farba: m.color.toArray(), vrstva: druh ? DRUHY.indexOf(druh) : -1, lesk: LESK[druh] || 0, uv: !!tex, cisty: true })), 0); } }
async function stavby() { const w = await svet(), tx = await textury(), { n } = await priroda1(), scene = new THREE.Scene(); await obrazok(tx.plank, 'dosky'); await obrazok(tx.wood, 'drevo'); const st = makeBuildings(scene, w, { wood: tx.wood, plank: tx.plank }), b = new Balik(), draty = scene.children.find(o => o.isLineSegments);
  await loadSkins(new URL('laky.webp', WEB)); const sk = makeSklady(scene, w, { wood: tx.wood, plank: tx.plank }, st.solids, (x, z, r, f) => n.each(x, z, r, i => { if (n.T.k[i] !== 3) f(i); })); sk.sklady.forEach(s => sk.update(s.x, s.z));
  await zbierajStaticke(b, st.group, 'stavby'); for (const s of sk.sklady) { const g = new THREE.Group(); for (const o of sk.vsetky) if (Math.hypot(o.x - s.x, o.z - s.z) < 60) { o.g.visible = true; g.add(o.g); } await zbierajStaticke(b, g, 'sklad_' + s.site); }
  const pev = (l, zvuk) => l.map(s => ({ p: s.p.map(r5), h: s.h.map(r5), ry: r5(s.ry), zvuk: s.zvuk || zvuk }));
  b.extra = { pevne: [...pev(st.solids, 4), ...pev(sk.solids, 4), ...pev(n.cliffs.solids, 3)], mosty: st.decks.map(d => Object.fromEntries(Object.entries(d).map(([k, v]) => [k, r5(v)]))), sklady: sk.sklady.map(({ site, nazov, ma, x, z, r, sx, sz }) => ({ site, nazov, ma, x, z, r, sx, sz })), draty: Array.from(draty.geometry.attributes.position.array, r5) }; await b.uloz('stavby', 'stavby');
  // mapa v tvare, ktorý číta JsonUtility (bez vnorených polí)
  const m = w.map, body = l => l.flat().map(r5); await uloz('Resources/mapa.json', JSON.stringify({ y0: m.y0, slnko: m.sun, hladina: m.lake.level, jazero: body(m.lake.p), rieky: m.rivers.map(p => ({ p: body(p) })), cesty: m.roads.map(r => ({ nazov: r.name, druh: r.kind, p: body(r.p) })), miesta: Object.entries(m.sites).filter(([k]) => k !== 'bridges').map(([id, s]) => ({ id, nazov: s.name, x: s.x, z: s.z, y: s.y || 0, r: s.r || 10 })).concat([{ id: 'swamp', nazov: 'Močiar', x: -230, z: 330, y: 0, r: 10 }, { id: 'ford', nazov: 'Brod', x: -520, z: -230, y: 0, r: 10 }]), odpocivadla: body(m.bays) })); }

/* ---------- náklad: každý materiál je jeden uzol, obrázky idú do von/obrazky a dovoz.py nájde tie, ktoré už projekt má ---------- */
async function naklad() { const tx = await textury(); await loadSkins(new URL('laky.webp', WEB)); const { M } = buildKorba({ id: '6x6', D: { k: 1, F: 0 }, body: new THREE.Group(), tex: { wood: tx.wood, plank: tx.plank } }), b = new Balik(), mena = Object.keys(MATERIALY); hotove.clear(); let zatial = 0;
  for (const [u, v] of mena.entries()) { const g = balik(M, v), skup = new Map(); g.updateMatrixWorld(true); const l = []; g.traverse(o => o.isMesh && l.push(o));
    for (const o of l) { const m = o.material, druh = m.userData.druh, tex = !druh && m.map; let obr = ''; if (tex) { const kluc = Object.keys(M).find(k => M[k].map === m.map); obr = hotove.get(m.map); if (!obr) { obr = 'naklad_' + kluc; const c = document.createElement('canvas'), im = m.map.image; c.width = im.width; c.height = im.height; const x = c.getContext('2d'); if (!m.map.flipY) { x.translate(0, c.height); x.scale(1, -1); } x.drawImage(im, 0, 0); await uloz(`@/obrazky/${obr}.png`, await new Promise(r => c.toBlob(r, 'image/png'))); hotove.set(m.map, obr); } }
      if (!skup.has(obr)) skup.set(obr, []); skup.get(obr).push({ g: o.geometry, m: o.matrixWorld, farba: m.color.toArray(), vrstva: druh ? DRUHY.indexOf(druh) : -1, lesk: LESK[druh] || 0, uv: !!tex }); }
    for (const [obr, c] of skup) b.pridaj({ uzol: u, meno: v, typ: obr ? 'obr' : 'telo', obr, priehladne: obr === 'naklad_napis' ? 1 : 0 }, c, .0025); }
  b.extra = { uzly: mena.map((meno, i) => ({ meno, rodic: -1, m: matica(new THREE.Matrix4().makeTranslation(-(i % 5) * 5, 0, (i / 5 | 0) * 4)) })) }; await b.uloz('naklad'); }

/* ---------- autá ---------- */
let B3 = null; const box3d = async () => B3 ??= await (await import('/web/box3d.js')).default();
const stav = () => ({ speed: 0, steer: 0, tc: '2H', lf: false, lr: false, f: 1, neutral: false, nbrk: 0, coast: true });
async function auto(id, S = stav()) { const w = await svet(), tx = await textury(); await loadSkins(new URL('laky.webp', WEB)); const { makeCar } = await import('/web/auto.js'), g = new THREE.Group(); return { g, S, A: makeCar(await box3d(), g, w, S, PODVOZKY[id], { wood: tx.wood, plank: tx.plank }) }; }
async function auta() { await textury(); await obrazok(TX.plank, 'dosky'); await obrazok(TX.wood, 'drevo'); for (const id of Object.keys(PODVOZKY)) await jednoAuto(id); }
async function jednoAuto(id) { const { g, A } = await auto(id), { ch } = A, w = await svet(); w.near = () => { }; A.spawn(-670.8, 654.4, -.626); for (let i = 0; i < 90; i++) { A.step(1 / 60); A.pose(1 / 60); } g.updateMatrixWorld(true); // usadí sa na pružinách, až potom majú nápravy a kolesá správnu polohu
  const uzly = [], kam = new Map(), uzol = (meno, o) => { if (!o) return; kam.set(o, uzly.length); uzly.push({ meno, o }); }; uzol('ram', ch.body); uzol('zotrvacnik', ch.fly); uzol('hriadel', ch.jack); uzol('vystupZ', ch.outR); uzol('vystupP', ch.outF); uzol('stlpik', ch.column.children[0]); uzol('volant', A.cab.spin); uzol('relay', ch.relay);
  ch.AX.forEach((X, a) => { uzol(`os${a}`, X.g); uzol(`pastorok${a}`, X.pin); if (X.thr) uzol(`priebezny${a}`, X.thr); if (X.outY) uzol(`vystup${a}`, X.outY); [0, 1].forEach(i => { uzol(`cap${a}${i}`, X.kn[i]); uzol(`koleso${a}${i}`, X.hub[i]); uzol(`polos${a}${i}`, X.side[i]); if (X.cj) uzol(`kriz${a}${i}`, X.cj[i]); uzol(`tlmicD${a}${i}`, X.shocks[i].lo); uzol(`tlmicH${a}${i}`, X.shocks[i].hi); }); X.links.forEach((l, i) => uzol(`rameno${a}${i}`, l.o)); uzol(`kardanK${a}0`, X.prop.c1); uzol(`kardanK${a}1`, X.prop.c2); uzol(`kardanR${a}0`, X.prop.s1); uzol(`kardanR${a}1`, X.prop.s2); });
  ch.SR.forEach((s, q) => { uzol(`paka${q}`, s.pitman); uzol(`tahadlo${q}`, s.drag); uzol(`spojovacka${q}`, s.tie); uzol(`tlmicRD${q}`, s.damp.lo); uzol(`tlmicRH${q}`, s.damp.hi); }); ch.sways.forEach((s, a) => { uzol(`stabil${a}`, s.bar); [0, 1].forEach(i => { uzol(`stabilR${a}${i}`, s.arm[i]); uzol(`stabilT${a}${i}`, s.link[i]); }); });
  const jedn = new THREE.Vector3(1, 1, 1), tuha = o => { const p = new THREE.Vector3(), q = new THREE.Quaternion(), s = new THREE.Vector3(); o.matrixWorld.decompose(p, q, s); return new THREE.Matrix4().compose(p, q, jedn); }, predok = o => { for (let p = o; p; p = p.parent) if (kam.has(p)) return p; return null; };
  const b = new Balik(), skup = new Map(), ziari = new Map(Object.entries(A.cab.mats).map(([k, m]) => [m, SVETLA.indexOf(k) + 1])), vidno = o => { for (let p = o; p && p !== g; p = p.parent) if (!p.visible) return false; return true; }, korby = KORBY[id].slice(), vsetky = [];
  const zober = async (o, meno = '') => { if (!o.isMesh || o.isInstancedMesh || o.userData.coil || !vidno(o)) return; const m = o.material; if (!m || m.isShaderMaterial || !m.isMeshStandardMaterial) return; const n = predok(o); if (!n) { console.warn('bez uzla', o.userData.key); return; }
    let typ = 'telo', obr = ''; if (m.name === 'pneu') typ = 'pneu'; else if (m.map && !m.userData.druh) { if (o.geometry.type === 'RingGeometry') return; typ = 'obr'; obr = await obrazok(m.map, hotove.get(m.map) || (o.userData.key === 'cab' ? 'znacky_' + id : 'korba_' + hotove.size)); } else if (m.transparent) typ = 'sklo';
    const kluc = [kam.get(n), typ, obr, meno].join('|'); if (!skup.has(kluc)) skup.set(kluc, { info: { uzol: kam.get(n), typ, obr, meno, drobne: o.userData.key && ['disc', 'ujoint', 'sway', 'damper', 'bump'].includes(o.userData.key) ? 1 : 0 }, l: [], n });
    skup.get(kluc).l.push({ g: o.geometry, m: tuha(n).invert().multiply(o.matrixWorld), farba: m.color.toArray(), vrstva: m.map && m.userData.druh ? DRUHY.indexOf(m.userData.druh) : -1, em: ziari.get(m) || 0, lesk: LESK[m.userData.druh] || 0, uv: typ === 'obr', cisty: !!o.userData.clean }); };
  A.kor.uloz({ miest: 0, typ: 'bez' }, []); const zoz = []; g.traverse(o => zoz.push(o)); for (const o of zoz) await zober(o);
  for (const k of korby) { A.kor.uloz(k, []); g.updateMatrixWorld(true); const l = []; A.kor.g.traverse(o => l.push(o)); for (const o of l) await zober(o, 'korba_' + k.id); }
  for (const { info, l } of skup.values()) b.pridaj(info, l, info.typ === 'pneu' ? .003 : .0025);
  // uzly majú polohu voči rodičovi, najvyššie voči bodu na zemi pod rámom
  const D = ch.D, sk = (() => { const p = new THREE.Vector3().setFromMatrixPosition(ch.body.matrixWorld), x = new THREE.Vector3().setFromMatrixColumn(ch.body.matrixWorld, 0); p.y = w.height(p.x, p.z); return new THREE.Matrix4().makeRotationY(Math.atan2(-x.z, x.x)).setPosition(p); })(); // počiatok je na zemi pod rámom
  b.extra = { id, k: D.k, pitY: D.pitY, uzly: uzly.map(({ meno, o }) => { const r = predok(o.parent), R = r ? tuha(r) : sk.clone(); return { meno, rodic: r ? kam.get(r) : -1, m: matica(R.invert().multiply(tuha(o))) }; }), farba: KABINY[id].farba, trup: KABINY[id].hull.map(p => ({ h: p })), svetlomet: A.cab.beam, koncove: A.cab.tail, korby: korby.map(k => ({ id: k.id, nazov: k.nazov, miest: k.miest, kg: k.kg, telesa: telesa(id, k, []).map(h => ({ h })) })),
    stabil: ch.sways.map(s => ({ x: s.x, y: s.y, SL: s.SL, AL: s.AL })) }; await b.uloz(`vozidla/${id}`, `vozidla/${id}`); A.car.free(); }

/* ---------- referenčné jazdy: rovnaký vstup dostane fyzika v C#, výsledky sa porovnajú ---------- */
async function jazda() { const w = await svet(), { n } = await priroda1(), scene = new THREE.Scene(), tx = await textury(); const st = makeBuildings(scene, w, { wood: tx.wood, plank: tx.plank }); w.solids = st.solids.concat(n.cliffs.solids); w.near = (x, z, r, f) => { n.solidLogs(x, z, r, f); n.each(x, z, r, i => n.T.k[i] !== 6 && f(n.T.x[i], n.T.y[i], n.T.z[i], n.T.h[i], n.T.k[i])); };
  const START = [-670.8, 654.4, -.626], blato = [-230, 330, 0], scen = [];
  for (const id of Object.keys(PODVOZKY)) scen.push({ meno: id + '_stoji', id, start: START, kroky: [[4, 0, 0, '2H', 0]] }, { meno: id + '_rovno', id, start: START, kroky: [[1, 0, 0, '2H', 0], [10, 8, 0, '2H', 0], [4, 0, 0, '2H', 1]] }, { meno: id + '_zakruta', id, start: START, kroky: [[1, 0, 0, '4H', 0], [3, 5, 0, '4H', 0], [4, 5, .5, '4H', 0], [3, 5, -.5, '4H', 0]] }, { meno: id + '_blato', id, start: blato, kroky: [[1, 0, 0, '4L', 0], [10, 3, 0, '4L', 0]] });
  const von = []; for (const s of scen) { w.ruts = new Ruts(); const { A, S } = await auto(s.id); A.spawn(...s.start); const z = []; let t = 0; for (const [cas, v, steer, tc, brk] of s.kroky) for (let i = 0; i < cas * 60; i++) { S.tc = tc; S.lf = S.lr = tc[1] === 'L'; S.steer = steer; S.coast = !v && !brk; S.nbrk = brk; S.speed = v ? Math.min(v, S.speed + 3.6 / 60) : brk ? Math.max(0, S.speed - 9 / 60) : 0; A.step(1 / 60); A.pose(1 / 60); if (Math.round(++t) % 15 === 0) { const b = A.car.bodies[0], O = A.car.org; z.push(b.p[0] + O[0], b.p[1], b.p[2] + O[1], ...b.q, A.car.v, ...A.car.N); } } A.car.free(); console.log(s.meno, 'koniec', z.slice(-(8 + A.car.N.length)).map(v => +v.toFixed(3)).join(' ')); von.push({ meno: s.meno, id: s.id, start: s.start, sirka: 8 + A.car.N.length, kroky: s.kroky.map(([cas, v, steer, tc, brzda]) => ({ cas, v, steer, tc, brzda })), z: z.map(r5) }); }
  // funkcie terénu v náhodných bodoch
  w.ruts = new Ruts(); const body = [], o = [0, 0, 0, 0, 0, 0]; let q = 11; const r = () => (q = (q * 16807) % 2147483647) / 2147483647; for (let i = 0; i < 400; i++) { const x = r() * 2000 - 1000, z = r() * 2000 - 1000; body.push(x, z, w.height(x, z), w.ground(x, z, o), ...o, w.mudDepth(x, z, o[0], o[1]), w.waterAt(x, z)); }
  await uloz('Editor/Skuska/jazdy.json', JSON.stringify({ body: body.map(r5), jazdy: von })); }

/* ---------- textúry povrchov a ikony tlačidiel ---------- */
const CRC = Uint32Array.from({ length: 256 }, (_, n) => { for (let k = 0; k < 8; k++) n = n & 1 ? 0xedb88320 ^ (n >>> 1) : n >>> 1; return n >>> 0; });
async function png(d, w, h, f) { // plátno by pri priehľadných bodoch pokazilo farbu, preto sa PNG skladá priamo z bodov
  const r = new Uint8Array(h * (w * 4 + 1)); for (let y = 0; y < h; y++) r.set(d.subarray(y * w * 4, (y + 1) * w * 4), y * (w * 4 + 1) + 1);
  const z = new Uint8Array(await new Response(new Blob([r]).stream().pipeThrough(new CompressionStream('deflate'))).arrayBuffer()), kus = (t, b) => { const o = new Uint8Array(b.length + 12), v = new DataView(o.buffer); v.setUint32(0, b.length); o.set(new TextEncoder().encode(t), 4); o.set(b, 8); let c = ~0; for (let i = 4; i < b.length + 8; i++) c = CRC[(c ^ o[i]) & 255] ^ (c >>> 8); v.setUint32(b.length + 8, ~c); return o; };
  const hl = new Uint8Array(13), v = new DataView(hl.buffer); v.setUint32(0, w); v.setUint32(4, h); hl.set([8, 6, 0, 0, 0], 8); await uloz(f, new Blob([new Uint8Array([137, 80, 78, 71, 13, 10, 26, 10]), kus('IHDR', hl), kus('IDAT', z), kus('IEND', new Uint8Array(0))])); }
async function obrazky() { await povrchy(); await ikony(); }
async function povrchy() { // vrstvy ležia vedľa seba, riadky sú otočené, aby v Unity sedeli súradnice s webom
  const N = 512, nac = async f => pixels(await (await fetch(new URL(f, WEB))).blob());
  { const p = await nac('povrchy.webp'), w = p.w, L = 5, o = new Uint8Array(N * N * 4 * L); for (let y = 0; y < N; y++) for (let x = 0; x < N * L; x++) { const a = (y * w + x) * 4, q = ((N - 1 - y) * N * L + x) * 4; o[q] = p[a]; o[q + 1] = p[a + 1]; o[q + 2] = p[a + 2]; o[q + 3] = p[((y + N) * w + x) * 4]; } await png(o, N * L, N, 'Textury/povrchy.png'); }
  { const p = await nac('laky.webp'), w = p.w, L = DRUHY.length, o = new Uint8Array(N * N * 4 * L); for (let y = 0; y < N; y++) for (let x = 0; x < N * L; x++) { const a = (y * w + x) * 4, q = ((N - 1 - y) * N * L + x) * 4; o[q] = p[a]; o[q + 1] = p[a + 1]; o[q + 2] = p[a + 2]; o[q + 3] = 255; } await png(o, N * L, N, 'Textury/laky.png'); }
  { const p = await nac('listy.webp'); await png(new Uint8Array(p.buffer), p.w, p.hh, 'Textury/listy.png'); }
}
async function ikony() { // tie isté kresby ako na webe, biele na priehľadnom
  const S = 128, x = Object.assign(document.createElement('canvas'), { width: S, height: S }).getContext('2d'), kresli = async (meno, telo, box = '0 0 32 32', hr = 2.4) => { const u = URL.createObjectURL(new Blob([`<svg xmlns="http://www.w3.org/2000/svg" width="${S}" height="${S}" viewBox="${box}" fill="none" stroke="#fff" color="#fff" stroke-width="${hr}" stroke-linecap="round" stroke-linejoin="round">${telo}</svg>`], { type: 'image/svg+xml' })), im = new Image(); im.src = u; await im.decode(); x.clearRect(0, 0, S, S); x.drawImage(im, 0, 0); const d = new Uint8Array(x.getImageData(0, 0, S, S).data.buffer); for (let i = 0; i < d.length; i += 4) d[i] = d[i + 1] = d[i + 2] = 255; await png(d, S, S, `Resources/ikony/${meno}.png`); };
  await kresli('motor', '<path d="M16 4v11M9.5 8a10.5 10.5 0 1 0 13 0"/>', undefined, 3); await kresli('vratit', '<path d="M7 12a10.5 10.5 0 1 1-1 8"/><path d="M6.5 4.5V12H14"/>', undefined, 3); await kresli('zavriet', '<path d="M8 8l16 16M24 8L8 24"/>', undefined, 3);
  await kresli('uzavierka', '<rect x="3" y="8" width="5" height="16" rx="2" fill="currentColor"/><rect x="24" y="8" width="5" height="16" rx="2" fill="currentColor"/><path d="M8 16h2.5M21.5 16H24"/><circle cx="16" cy="16" r="5.5"/><path d="M13.5 13.5l5 5M18.5 13.5l-5 5"/>');
  await kresli('navijak', '<circle cx="16" cy="6" r="3"/><path d="M16 9v5c4 1 6.5 3.5 6.5 7a6.5 6.5 0 0 1-13 0l-3 2.5M9.5 21l3 2.5"/>'); await kresli('navijat', '<circle cx="11" cy="19" r="8"/><circle cx="11" cy="19" r="2.5"/><path d="M11 11h18M24 6l-5 5 5 5"/>');
  await kresli('brzda', '<path d="M16 3v10"/><rect x="5" y="13" width="22" height="14" rx="3"/><path d="M11 17.5v5M16 17.5v5M21 17.5v5"/>'); await kresli('plyn', '<rect x="10" y="3" width="12" height="22" rx="4"/><path d="M14 9h4M14 14h4M14 19h4M7 29h18"/>');
  await kresli('volant', '<circle cx="22" cy="22" r="17"/><circle cx="22" cy="22" r="4" fill="currentColor"/><path d="M5 21h13M26 21h13M22 26v13"/>', '0 0 44 44', 4); await kresli('nakladiak', '<path fill="currentColor" d="M4 21V6h10l5 8h9v7z"/><circle cx="9" cy="25" r="3.4"/><circle cx="23" cy="25" r="3.4"/>');
  await kresli('svetla', '<path d="M18 7c7 0 11 4 11 9s-4 9-11 9c-2-3-3-6-3-9s1-6 3-9z"/><path d="M11 10l-8 3M10 16l-8 3M11 22l-8 3"/>'); await kresli('zvuk', '<path fill="currentColor" d="M4 12.5h5l7-6v19l-7-6H4z"/><path d="M20.5 12c2 2 2 6 0 8M24.5 8.5c4 4 4 11 0 15"/>');
  const svetlo = l => `<path d="M17 7c8 0 12 4 12 9s-4 9-12 9c-2-3-3-6-3-9s1-6 3-9z"/>${l}`; await kresli('stretavacie', svetlo('<path d="M10 9l-7 4M9.5 14.5l-7 4M10 20l-7 4"/>')); await kresli('dialkove', svetlo('<path d="M10 9H2.5M9.5 13.7H2.5M9.5 18.4H2.5M10 23H2.5"/>'));
  await kresli('rampa', '<rect x="2.5" y="8" width="27" height="8" rx="2.5"/><path d="M9.2 8v8M16 8v8M22.8 8v8M7 21l-2 6M16 21v6M25 21l2 6"/>'); await kresli('majak', '<path d="M9 24v-7a7 7 0 0 1 14 0v7M5.5 28h21M5.5 24h21v4h-21z"/><path d="M16 2.5v3M5 6.5l2.3 2.3M27 6.5l-2.3 2.3M2 16h3M27 16h3"/>'); await kresli('vystrazne', '<path d="M16 4.5L29 26.5H3z"/><path d="M16 12.5l6 10H10z"/>');
  await kresli('stierace', '<path d="M3 13c8-7 18-7 26 0l-4.5 11h-17z"/><path d="M16 24L8.5 13.5M22 24l-5-11.5"/>'); await kresli('pohlad', '<path d="M3 24V14L8 5h16l5 9v10z"/><path d="M4 14h24"/><circle cx="11" cy="20.5" r="3.6"/><path d="M11 16.9v7.2M7.4 20.5h7.2"/>'); await kresli('mapa', '<path d="M3 8l8.5-3 9 3L29 5v19l-8.5 3-9-3L3 27z"/><path d="M11.5 5v19M20.5 8v19"/>');
  await kresli('pumpa', '<path d="M5 28V7a3 3 0 0 1 3-3h8a3 3 0 0 1 3 3v21M3 28h18"/><path d="M8.5 8.5h7v6h-7z"/><path d="M19 17h2.5a2 2 0 0 1 2 2v4a2.3 2.3 0 0 0 4.6 0V12l-4.6-4.5"/>'); await kresli('sipka', '<path stroke="none" fill="currentColor" d="M16 2l10.5 27L16 23 5.500 29z"/>');
  for (const n of [2, 3, 4]) for (const v of [0, 1]) await kresli(`pohon${n}_${v}`, `<path d="M16 5v22"/>${Array.from({ length: n }, (_, i) => { const y = 5 + 22 * i / (n - 1), h = n > 2 ? 5 : 7, f = i || v ? '#fff' : 'none'; return `<path d="M10 ${y}h12"/><rect x="5" y="${y - h / 2}" width="5" height="${h}" rx="1.5" fill="${f}"/><rect x="22" y="${y - h / 2}" width="5" height="${h}" rx="1.5" fill="${f}"/>`; }).join('')}`, undefined, 2);
  for (const [v, d] of Object.entries(IKONY)) await kresli('vec_' + v, d); await kresli('nalozit', '<path d="M3 26h26M5 26v-8h22v8"/><path d="M16 3v10M11.5 9l4.5 4.5L20.5 9"/>'); await kresli('menu', '<path d="M5 8h22M5 16h22M5 24h22"/>', undefined, 3); await kresli('vylozit', '<path d="M3 26h26M5 26v-8h22v8"/><path d="M16 13V3M11.5 7.5L16 3l4.5 4.5"/>');
  for (const id in KORBY) for (const q of [...KORBY[id], BEZ]) { const w = 15, x1 = 78, x0 = x1 - Math.max(1, q.miest) * w, bez = q.typ === 'bez'; await kresli(`korba_${id}_${q.id}`, `<path d="M2 30H78" stroke-width="3" ${bez ? 'stroke-dasharray="5 4"' : ''}/>${bez ? '' : `<path d="M${x0} 25H${x1}M${x1} 26V${26 - q.celo * 15}" stroke-width="3"/>${q.bok ? Array.from({ length: q.miest * 2 + 1 }, (_, i) => `<path d="M${x0 + i * w / 2} 25V${25 - q.bok * 18}" stroke-width="1.5"/>`).join('') + `<path d="M${x0} ${25 - q.bok * 18}H${x1}M${x0} ${25 - q.bok * 9}H${x1}"/>` : ''}${q.typ === 'klanice' ? Array.from({ length: q.miest }, (_, i) => `<path d="M${x0 + (i + .5) * w} 25V4" stroke-width="3"/>`).join('') : ''}`}`, '0 -23 80 80', 2.4); }
  const k = Math.max(...Object.values(PODVOZKY).map(d => d.size.L)); for (const [id, ob] of Object.entries(OBRYS)) { const d = PODVOZKY[id], y = d.wheel.R, L = d.size.L, ax = d.axles.map(a => (a.x - d.mid) * d.k); await kresli('obrys_' + id, `<path stroke="none" d="M${ob.map(([a, b]) => `${(a + ax[0]).toFixed(2)} ${-b}`).join('L')}Z" fill="currentColor"/><path d="M${-L / 2} ${-y * 1.75}H${L / 2}"/>${ax.map(a => `<circle cx="${a}" cy="${-y}" r="${y * .78}" stroke-width="${y * .44}"/>`).join('')}`, `${-k / 2 - .1} ${-k / 2 - 1.6} ${k + .2} ${k + .2}`, .13); }
}

const CASTI = { obrazky, teren, priroda, stavby, naklad, auta, jazda, ikony };
await Z.ready; window.prenes = async l => { for (const k of l.length ? l : Object.keys(CASTI).filter(k => k !== 'ikony')) { const t = performance.now(); await CASTI[k](); console.log(`${k}: ${((performance.now() - t) / 1000).toFixed(1)} s`); } };
