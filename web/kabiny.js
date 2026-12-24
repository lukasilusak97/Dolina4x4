// Kabíny nákladiakov. Rozmery sú v metroch: x = 0 je prvá náprava, kladné x smeruje dopredu, y je výška nad zemou, +z je pravá strana.
// Do modelu podvozka (1 jednotka = k metrov) sa prevedú až na konci. Korba tu nie je, každý nákladiak bude mať svoju.
import * as THREE from 'three';
import { mergeGeometries, toCreasedNormals } from 'three/addons/utils/BufferGeometryUtils.js';
import { skin as pbr, boxUV, decals } from './laky.js';
import { railY } from './podvozky.js';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
const { PI, sin, cos, sqrt, abs, min, max, hypot } = Math, V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z), lerp = (a, b, t) => a + (b - a) * t;

// hull: kvádre pre nárazy do stromov a skál a pri prevrátení [x od, x do, y od, y do, polovica šírky dole, hore]; hmotnosť kabíny je už v hmotnosti podvozka
export const KABINY = {
  '4x4': { farba: '#a8762a', tab: 'DO 404 LN', volant: { p: [-1.05, 1.37, -.373], a: .55, r: .19, L: .48 }, vstup: [.22, .80], uloz: [[.45, .905], [-.74, .750], [-1.62, .750]], hull: [[-.62, .48, 1.02, 1.36, .72, .68], [-1.72, -.64, .84, 1.99, .84, .70]] },
  '6x6g': { farba: '#4a5a47', tab: 'DO 663 LN', volant: { p: [-1.19, 1.54, -.413], a: .55, r: .19, L: .48 }, vstup: [.22, .80], uloz: [[.555, 1.0], [-.90, .850], [-1.66, .850], [-2.36, .850]], hull: [[-.76, .60, 1.16, 1.54, .80, .76], [-2.46, -.78, .95, 2.16, .90, .74]] },
  '6x6': { farba: '#9a3a22', tab: 'DO 660 LN', volant: { p: [.72, 2.06, -.62], a: 1.02, r: .23, L: .54 }, vstup: [.36, .86], uloz: [], hull: [[-.60, 1.34, 1.62, 2.98, 1.10, 1.0], [.95, 1.38, .85, 1.62, 1.05, 1.10]] },
  '8x8': { farba: '#3c5c70', tab: 'DO 880 LN', volant: { p: [.72, 2.06, -.62], a: 1.02, r: .23, L: .54 }, vstup: [.36, .86], uloz: [], mot: 1.1, hull: [[-1.0, 1.34, 1.62, 3.14, 1.10, 1.0], [.95, 1.38, .85, 1.62, 1.05, 1.10]] }
};

// Čo z kabíny zasahuje do podvozka, v jednotkách modelu: stlp je spodok stĺpika volantu a vstup do prevodky riadenia, uloz body uloženia kabíny na ráme,
// nastavba držiaky pre budúcu korbu, mot posun motora s prevodovkou dopredu pod kabínu (prídavná prevodovka ostáva medzi nápravami).
export function kabSpec(d) { const K = KABINY[d.id], k = d.k, F = d.axles[0].x, B = -d.axles.at(-1).x, { p, a, L } = K.volant;
  return { mot: K.mot || 0, uloz: K.uloz.map(([x, y]) => [x / k + F, y / k]), nastavba: [-B - .32, ...(k > 1.3 ? [-.45] : [])], stlp: [[(p[0] + sin(PI / 2 - a) * L) / k + F, (p[1] - cos(PI / 2 - a) * L) / k, p[2] / k], [F + K.vstup[0], K.vstup[1], .085 - d.zs]] }; }

// obrys kabíny pre ikonu vo výbere, v metroch od prvej nápravy
export const OBRYS = { '4x4': [[.6, .8], [.6, 1.3], [-.62, 1.4], [-.86, 2], [-1.74, 2], [-1.74, .8]], '6x6g': [[.7, .9], [.7, 1.48], [-.76, 1.57], [-.98, 2.2], [-2.48, 2.2], [-2.48, .9]], '6x6': [[1.38, .8], [1.33, 2], [1.14, 3], [-.62, 3], [-.62, 1.3]], '8x8': [[1.38, .8], [1.33, 2], [1.14, 3.15], [-1.02, 3.15], [-1.02, 1.3]] };

/* ---------- pomôcky ---------- */
const smooth = g => toCreasedNormals(g, .7);
const box = (x0, x1, y0, y1, z0, z1, r = .012) => { const w = abs(x1 - x0), h = abs(y1 - y0), d = abs(z1 - z0); return new RoundedBoxGeometry(w, h, d, 2, min(r, w / 2.01, h / 2.01, d / 2.01)).translate((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2); };
const plain = (x0, x1, y0, y1, z0, z1) => new THREE.BoxGeometry(abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)).translate((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
const cyl = (p, q, r, r2 = r, n = 16) => { p = V(...p); q = V(...q); const d = q.clone().sub(p); return new THREE.CylinderGeometry(r2, r, d.length(), n).applyQuaternion(new THREE.Quaternion().setFromUnitVectors(V(0, 1), d.clone().normalize())).translate((p.x + q.x) / 2, (p.y + q.y) / 2, (p.z + q.z) / 2); };
const tube = (pts, r, n = 24, m = 8) => new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts.map(p => V(...p)), false, 'catmullrom', .15), n, r, m);
const twin = f => [-1, 1].flatMap(f), at = (g, x, y, z) => g.translate(x, y, z);
// mnohouholník so zaoblenými rohmi: [u, v, polomer]
function round(P, r = 0, T = THREE.Shape) { P = P.filter((p, i) => { const q = P[(i + P.length - 1) % P.length]; return hypot(p[0] - q[0], p[1] - q[1]) > 1e-6; }); const s = new T(), n = P.length; P.forEach((p, i) => { const a = P[(i + n - 1) % n], b = P[(i + 1) % n], q = p[2] ?? r, la = hypot(a[0] - p[0], a[1] - p[1]), lb = hypot(b[0] - p[0], b[1] - p[1]), k = min(q, la / 2, lb / 2), A = [p[0] + (a[0] - p[0]) * k / la, p[1] + (a[1] - p[1]) * k / la], B = [p[0] + (b[0] - p[0]) * k / lb, p[1] + (b[1] - p[1]) * k / lb]; i ? s.lineTo(...A) : s.moveTo(...A); if (k > 0) s.quadraticCurveTo(p[0], p[1], ...B); }); s.closePath(); return s; }
const grow = (P, d) => { // rovnobežne zväčší vypuklý mnohouholník
  const n = P.length, A = P.reduce((s, p, i) => s + p[0] * P[(i + 1) % n][1] - P[(i + 1) % n][0] * p[1], 0) > 0 ? 1 : -1, L = P.map((p, i) => { const q = P[(i + 1) % n], l = hypot(q[0] - p[0], q[1] - p[1]), nx = A * (q[1] - p[1]) / l, ny = -A * (q[0] - p[0]) / l; return [nx, ny, nx * p[0] + ny * p[1] + d]; });
  return P.map((p, i) => { const a = L[(i + n - 1) % n], b = L[i], D = a[0] * b[1] - a[1] * b[0]; return [(a[2] * b[1] - a[1] * b[2]) / D, (a[0] * b[2] - a[2] * b[0]) / D, ...(p[2] === undefined ? [] : [max(0, p[2] + d)])]; }); };
// plech: obrys (u, v) s otvormi, hrúbka t, map ho položí na miesto v priestore; w = 0 je vonkajší povrch
function skin(shape, t, map, bevel = 0, seg = 5) { const g = new THREE.ExtrudeGeometry(shape, { depth: t - 2 * bevel, bevelEnabled: bevel > 0, bevelSize: bevel, bevelOffset: -bevel, bevelThickness: bevel, bevelSegments: 1, curveSegments: seg }), p = g.attributes.position, c = [V(...map(0, 0, 0)), V(...map(1, 0, 0)), V(...map(0, .01, 0)), V(...map(0, 0, .01))].map((q, i, a) => i ? q.sub(a[0]) : q), f = c[1].clone().cross(c[2]).dot(c[3]) < 0;
  for (let i = 0; i < p.count; i++) p.setXYZ(i, ...map(p.getX(i), p.getY(i), p.getZ(i) + bevel - t));
  if (f) for (let i = 0; i < p.count; i += 3) { const a = [p.getX(i), p.getY(i), p.getZ(i)]; p.setXYZ(i, p.getX(i + 1), p.getY(i + 1), p.getZ(i + 1)); p.setXYZ(i + 1, ...a); } g.computeVertexNormals(); return smooth(g); }
function loft(rows) { const m = rows[0].length, P = rows.flat(2), I = []; for (let i = 0; i < rows.length - 1; i++) for (let j = 0; j < m - 1; j++) { const a = i * m + j, b = a + m; I.push(a, b, a + 1, a + 1, b, b + 1); } const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(P, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(new Float32Array(P.length / 3 * 2), 2)); g.setIndex(I); return smooth(g); }
const arc = (cx, cy, r, a0, a1, n = 18) => Array.from({ length: n + 1 }, (_, i) => { const a = lerp(a0, a1, i / n); return [cx + cos(a) * r, cy + sin(a) * r]; });
const frameOf = (P, a, b, r) => { const s = round(grow(P, a), r + a); s.holes.push(round(grow(P, b), max(.001, r + b), THREE.Path)); return s; };

/* ---------- spoločné diely ---------- */
// Plášť kabíny: xf(y) je čelo, xb zadná stena, W(y) polovica šírky, r zaoblenie predných hrán. Medzi výškami v ys sú steny rovné.
function shell(B, o) { const { ys, xf, xb, W, r, rb = .04, t = .035 } = o, F = (u, v, w) => [xf(v) + w, v, u], S = s => (u, v, w) => [u, v, s * (W(v) + w)], K = (u, v, w) => [xb - w, v, u];
  for (let i = 0; i < ys.length - 1; i++) { const a = ys[i], b = ys[i + 1], cut = (P, H) => { const s = round(P); for (const h of H || []) s.holes.push(round(h.p, h.r ?? .05, THREE.Path)); return s; }, q = o.bands[i] || {};
    if (q.front !== false) B.paint.push(skin(cut([[-(W(a) - r), a], [W(a) - r, a], [W(b) - r, b], [-(W(b) - r), b]], q.front), t, F));
    B.paint.push(skin(cut(q.backP || [[-(W(a) - rb), a], [W(a) - rb, a], [W(b) - rb, b], [-(W(b) - rb), b]], q.back), t, K));
    for (const s of [-1, 1]) { B.paint.push(skin(cut(q.outline || [[xb + rb, a], [xf(a) - r, a], [xf(b) - r, b], [xb + rb, b]], q.side), t, S(s)));
      if (q.front !== false) B.paint.push(loft([a, b].map(y => Array.from({ length: 7 }, (_, j) => { const c = j / 6 * PI / 2; return [xf(y) - r + r * cos(c), y, s * (W(y) - r + r * sin(c))]; }))));
      const y0 = q.backLow ?? a; B.paint.push(loft([y0, b].map(y => Array.from({ length: 5 }, (_, j) => { const c = j / 4 * PI / 2; return [xb + rb - rb * cos(c), y, s * (W(y) - rb + rb * sin(c))]; })))); }
    // okná: tesnenie a sklo
    for (const [H, M] of [[q.front, [F]], [q.back, [K]], [q.side, [S(-1), S(1)]]]) for (const h of H || []) for (const m of M) { if (h.open) continue; B.trim.push(skin(frameOf(h.p, .020, -.014, h.r ?? .05), .05, (u, v, w) => m(u, v, w + .008))); B.glass.push(skin(round(h.p, h.r ?? .05), .006, (u, v, w) => m(u, v, w - .012))); } }
}
// strecha: zaoblená doska mierne vypuklá, lem okolo nej je odkvap
function roof(B, x0, x1, w, y, h, r = .1) { const g = new THREE.ExtrudeGeometry(round([[x0, -w], [x1, -w], [x1, w], [x0, w]], r), { depth: h * .35, bevelEnabled: true, bevelThickness: h * .65, bevelSize: h * .9, bevelOffset: -h * .9, bevelSegments: 4, curveSegments: 5 }).rotateX(-PI / 2).scale(1, 1, -1); g.translate(0, y, 0); const p = g.attributes.position; for (let i = 0; i < p.count; i += 3) { const a = [p.getX(i), p.getY(i), p.getZ(i)]; p.setXYZ(i, p.getX(i + 1), p.getY(i + 1), p.getZ(i + 1)); p.setXYZ(i + 1, ...a); } g.computeVertexNormals(); B.paint.push(smooth(g)); }
const door = (B, P, W, s, r = .05) => B.gap.push(skin(frameOf(P, .004, -.006, r), .004, (u, v, w) => [u, v, s * (W(v) + w + .0025)])); // škára okolo dverí
const handle = (B, x, y, z, s) => B.trim.push(box(x - .07, x + .07, y - .016, y + .016, s * z, s * (z + .038), .01), plain(x - .085, x + .085, y - .032, y + .032, s * (z - .004), s * (z + .006)));
const latheX = (P, n = 28) => new THREE.LatheGeometry(P.map(([r, x]) => new THREE.Vector2(r, x)), n).rotateZ(-PI / 2); // [polomer, x]
const hex = (p, q, r) => cyl(p, q, r, r, 6);
// svetlomet: hrniec, odrazová plocha, žiarovka s klobúčikom a ryhované sklo; smerovka má jantárové sklo
function lamp(B, x, y, z, r, o = {}) { const P = g => at(g, x, y, z), d = r * (o.flat || .85), far = o.m === 'far';
  B.trim.push(P(latheX([[0, -d - .02], [r * .45, -d - .018], [r * .95, -d * .45], [r * 1.16, -.015], [r * 1.16, .010], [r * 1.02, .014]]))); B.metal.push(P(new THREE.TorusGeometry(r * 1.05, r * .075, 8, 32).rotateY(PI / 2).translate(.012, 0, 0)));
  if (o.m === 'amber') { B.amber.push(P(latheX([[0, r * .42], [r * .55, r * .36], [r * .9, r * .18], [r, .008]]))); return; }
  B[far ? 'bowlF' : 'bowl'].push(P(latheX(Array.from({ length: 9 }, (_, i) => { const q = lerp(.17, 1, i / 8); return [r * q, -d + d * q * q]; }))), P(latheX([[0, -d * .95], [r * .18, -d * .95]], 12)));
  B[far ? 'far' : 'lamp'].push(P(new THREE.SphereGeometry(r * .13, 12, 8).scale(1.5, 1, 1).translate(-d * .5, 0, 0))); B.metal.push(P(cyl([-d, 0, 0], [-d * .62, 0, 0], r * .10, r * .10, 12)), P(new THREE.SphereGeometry(r * .15, 12, 6, 0, 2 * PI, 0, PI / 2).rotateZ(-PI / 2).translate(-d * .40, 0, 0)));
  B.lens.push(P(latheX([[0, r * .24], [r * .4, r * .21], [r * .75, r * .11], [r * .95, r * .03], [r * 1.02, 0]])));
  if (o.y0 !== undefined) { B.metal.push(cyl([x - d * .4, o.y0, z], [x - d * .4, y - r * .9, z], .012, .012, 8)); B.trim.push(cyl([x - d * .4, o.y0, z], [x - d * .4, o.y0 + .02, z], .03), tube([[x - d, y, z], [x - d - .05, y - r * .4, z + .01], [x - d - .05, o.y0, z + .02]], .005, 8, 5)); } }
// skrinka otvorená dopredu alebo dozadu s lamelami, dnu je vidno tmavý kanál
function mouth(B, x0, x1, y0, y1, z0, z1, dir = 1, n = 4, t = .007) { const d = dir > 0 ? x0 : x1, e = dir > 0 ? x1 : x0; B.trim.push(plain(x0, x1, y0, y0 + t, z0, z1), plain(x0, x1, y1 - t, y1, z0, z1), plain(x0, x1, y0, y1, z0, z0 + t), plain(x0, x1, y0, y1, z1 - t, z1), plain(d, d + dir * t, y0, y1, z0, z1)); B.gap.push(plain(d + dir * t, d + dir * (t + .004), y0 + t, y1 - t, z0 + t, z1 - t));
  for (let i = 0; i < n; i++) { const y = lerp(y0, y1, (i + .6) / n); B.trim.push(at(plain(-.012, .012, -.0025, .0025, z0 + t, z1 - t).rotateZ(-dir * .6), e - dir * .016, y, 0)); } }
// rúra s otvoreným koncom: vonkajšia stena, hrana a začiernené vnútro
function pipe(B, P, r, m = 'metal', n = 30) { const a = V(...P.at(-1)), b = V(...P.at(-2)), d = a.clone().sub(b).normalize(), L = min(.25, a.distanceTo(b)); B[m].push(tube(P, r, n, 14)); const g = new THREE.LatheGeometry([[r * .82, -L], [r * .82, 0], [r * .9, .004], [r, 0]].map(q => new THREE.Vector2(...q)), 18).applyQuaternion(new THREE.Quaternion().setFromUnitVectors(V(0, 1), d)).translate(a.x, a.y, a.z); B.soot.push(g); }
// obrázok z plátna decals: stred, šírka, výška, smer dopredu (1) alebo dozadu (-1), výrez [u0, v0, u1, v1] v bodoch
function decal(B, x, y, z, w, h, dir, [a, b, c, d], tilt = 0) { const g = new THREE.PlaneGeometry(w, h), q = g.attributes.uv; for (let i = 0; i < 4; i++) q.setXY(i, lerp(a, c, q.getX(i)) / 1024, lerp(d, b, q.getY(i)) / 512); B.decal.push(at(g.rotateX(-tilt).rotateY(dir * PI / 2), x, y, z)); }
function mirror(B, a, c, h, w, s) { B.trim.push(tube([a, [lerp(a[0], c[0], .6), c[1] + h * .5, c[2] - s * w * .4], [c[0], c[1] + h * .42, c[2]]], .012, 10, 6), tube([[a[0], a[1] - h * .8, a[2]], [lerp(a[0], c[0], .6), c[1] - h * .5, c[2] - s * w * .4], [c[0], c[1] - h * .42, c[2]]], .012, 10, 6), box(c[0] - .02, c[0] + .055, c[1] - h / 2, c[1] + h / 2, c[2] - w / 2, c[2] + w / 2, .025)); B.mir.push(plain(c[0] - .024, c[0] - .02, c[1] - h / 2 + .02, c[1] + h / 2 - .02, c[2] - w / 2 + .015, c[2] + w / 2 - .015)); }
function seat(B, x, y, z, k = 1, w = .25) { B.seat.push(box(x - .24 * k, x + .25 * k, y, y + .15 * k, z - w, z + w, .05), at(box(-.075, .075, 0, .62 * k, -w, w, .06).rotateZ(.2), x - .24 * k, y + .08 * k, z), at(box(-.055, .055, 0, .20 * k, -.13, .13, .045).rotateZ(.2), x - .37 * k, y + .71 * k, z)); B.trim.push(plain(x - .2 * k, x + .2 * k, y - .22 * k, y + .01, z - w * .75, z + w * .75)); }
const wiper = (B, p, q, n) => { const a = V(...p), b = V(...q), d = b.clone().sub(a), m = a.clone().addScaledVector(d, .55); m.x += .018; B.trim.push(cyl([p[0] - .02, p[1], p[2]], [p[0] + .02, p[1], p[2]], .014, .012, 10), box(m.x - .006, m.x + .006, m.y - .007, m.y + .007, m.z - .03, m.z + .03, .003)); B.dark.push(cyl(p, m.toArray(), .0065, .0045, 6)); const u = a.clone().addScaledVector(d, .1), w = b; B.metal.push(cyl(u.toArray(), w.toArray(), .0035, .0035, 5)); B.trim.push(cyl([u.x - .006, u.y, u.z], [w.x - .006, w.y, w.z], .0045, .0045, 4)); };
const plate = (B, x, y, s, w = .52) => { B.trim.push(box(x - .004, x + .004, y - .064, y + .064, -w / 2 - .012, w / 2 + .012, .003)); decal(B, x + .006 * s, y, 0, w, .112, s, [4, 4, 636, 144]); for (const z of [-.4, .4]) B.metal.push(hex([x, y, z * w], [x + .011 * s, y, z * w], .006)); };
const rib = (B, x0, x1, y0, y1, z0, z1, r = .008) => B.paint.push(box(x0, x1, y0, y1, z0, z1, r)); // prelis plechu
// blatník: oblúk nad kolesom; a0, a1 sú uhly od smeru dopredu
function guard(B, cx, cy, r, a0, a1, z0, z1, t = .012, m = 'trim') { const n = 22, A = arc(cx, cy, r, a0, a1, n), O = arc(cx, cy, r + t, a0, a1, n); for (const s of [-1, 1]) B[m].push(loft([...A.map((p, i) => [[...p, s * z0], [...p, s * z1], [...O[i], s * z1], [...O[i], s * z0]])])); }
function flare(B, cx, cy, r, a0, a1, w, z0, z1, m = 'trim') { const n = 24, I = arc(cx, cy, r, a0, a1, n), O = arc(cx, cy, r + w, a0, a1, n), H = arc(cx, cy, r + w * .55, a0, a1, n); for (const s of [-1, 1]) B[m].push(loft(I.map((p, i) => [[...p, s * z0], [...p, s * (z1 - .008)], [...p.map((v, k) => lerp(v, H[i][k], .3)), s * z1], [...H[i], s * (z1 - .006)], [...O[i], s * (z0 + .004)]]))); }
const flap = (B, x, y0, y1, z0, z1) => { for (const s of [-1, 1]) B.trim.push(plain(x - .012, x, y0, y1, s * z0, s * z1)); };

const budiky = (B, x, y, z) => { B.trim.push(box(x - .012, x + .02, y - .065, y + .065, z - .20, z + .20, .02)); decal(B, x - .0135, y, z, .36, .112, -1, [2, 176, 640, 364]); };

/* ---------- terénne autá s kapotou ---------- */
function nosed(B, o) {
  const { r: ar, ay, w, hw, x1, xc, y0, yf, h0, h1, belt, top, tw, xs, xb, floor, doors, arcEnd } = o, W = y => y <= belt ? w : lerp(w - .012, tw, (y - belt) / (top - belt)), xf = y => y <= belt ? xc : lerp(xc, xs, (y - belt) / (top - belt));
  /* kabína */
  const sp = .075, ws = [[-(w - .11), belt + .055], [w - .11, belt + .055], [tw - .085, top - .06], [-(tw - .085), top - .06]], bw = [[-(w - .2), belt + .07], [w - .2, belt + .07], [tw - .16, top - .09], [-(tw - .16), top - .09]];
  const win = doors.map(([a, b], i) => { const t0 = belt + .035, t1 = top - .065, f = y => min(b - .07, xf(y) - .085); return { p: [[a + .07, t0], [i ? b - .07 : f(t0), t0], [i ? b - .07 : f(t1), t1], [a + .07, t1]], r: .04 }; });
  shell(B, { ys: [floor, belt, top], xf, xb, W, r: .035, rb: .05, bands: [{}, { front: [{ p: ws, r: .05 }], back: [{ p: bw, r: .06 }], side: win }] });
  roof(B, xb - .03, xs + .055, tw + .035, top - .012, .075, .09);
  B.trim.push(plain(xb + .03, xc - .02, floor - .012, floor + .02, -w + .04, w - .04)); // podlaha
  KABINY[B.id].uloz.forEach(([x, y], i) => B.trim.push(i ? box(x - .035, x + .035, y - .002, floor - .008, -w + .10, w - .10, .006) : box(x - .03, x + .025, y - .002, y + .045, -w + .05, w - .05, .008))); // priečniky, ktorými kabína sedí na silentblokoch
  for (const s of [-1, 1]) { doors.forEach(([a, b], i) => { door(B, [[a, floor + .05], [b, floor + .05], [b, belt], [a, belt]], W, s, .045); handle(B, a + .15, belt - .10, w, s); for (const y of [belt - .12, floor + .22]) B.trim.push(cyl([b + .004, y - .045, s * (w + .012)], [b + .004, y + .045, s * (w + .012)], .013, .013, 8)); });
    B.trim.push(box(xb + .06, -arcEnd - .02, floor - .10, floor - .015, s * (w - .10), s * (w + .09), .03)); // nášľapný prah
    for (const [a] of doors.concat([[xc - .12]])) B.trim.push(plain(a - .03, a + .03, floor - .06, floor - .02, s * (w - .35), s * (w - .08)));
    B.trim.push(box(xb + .02, xc - .06, belt - .035, belt + .006, s * (w - .02), s * (w + .012), .008)); }
  /* predok: bok s výrezom na koleso, blatník, kapota, mreža */
  const a = sqrt(ar * ar - (y0 - ay) ** 2), ab = Math.acos(min(1, arcEnd / ar)), P = [[x1, y0], [x1, yf - .015], [xc + .01, yf - .015], [xc + .01, floor], [-ar * cos(Math.asin((floor - ay) / ar)), floor], ...arc(0, ay, ar, PI - Math.asin((floor - ay) / ar), Math.asin((y0 - ay) / ar), 20)];
  for (const s of [-1, 1]) { B.paint.push(skin(round(P), .02, (u, v, q) => [u, v, s * (w - .012 + q)], 0, 3)); B.paint.push(box(xc - .02, x1 + .008, yf - .045, yf + .012, s * (hw - .06), s * (w - .002), .026)); }
  guard(B, 0, ay, ar - .004, Math.asin((y0 - ay) / ar), PI - .02, .58 * o.k, w - .02); flare(B, 0, ay, ar - .006, Math.asin((y0 - ay) / ar) + .02, PI - .06, .075, w - .02, o.fw);
  B.trim.push(plain(xc - .03, xc + .0, floor - .012, yf, -w + .03, w - .03)); // protipožiarna stena
  const row = (x, y, c, d = 0) => { const q = []; for (const s of [-1, 1]) { const l = [[hw, yf - .02], [hw, y - .07], [hw - .02, y - .025], [hw - .065, y - .004], [hw * .62, y + .004], [hw * .56, y + c], [hw * .3, y + c + .006]].map(([z, v]) => [x, v - d, s * z]); q.push(...(s < 0 ? l : l.reverse())); } return q; };
  const n = 7, R = []; for (let i = 0; i <= n; i++) { const t = i / n; R.push(row(lerp(x1 - .012, xc - .03, t), lerp(h0, h1, t) + .018 * sin(t * PI), .022 * min(1, t * 6))); } B.paint.push(loft([row(x1 + .012, h0 - .035, 0), ...R]));
  const hy = h1 + .024; for (const s of [-1, 1]) { const za = s * hw * .13, zb = s * hw * .44; B.gap.push(plain(xc + .105, xc + .335, hy - .02, hy + .003, za, zb)); // žalúzie v kapote: rám, tmavý otvor a šikmé lamely
    for (const [a, b, c, d] of [[xc + .09, xc + .105, za, zb], [xc + .335, xc + .35, za, zb], [xc + .09, xc + .35, za - s * .012, za], [xc + .09, xc + .35, zb, zb + s * .012]]) rib(B, a, b, hy - .02, hy + .014, c, d, .005); for (let i = 0; i < 6; i++) B.paint.push(at(plain(-.022, .022, -.002, .002, za, zb).rotateZ(.42), xc + .125 + i * .038, hy + .009, 0));
    B.gap.push(plain(xc + .02, x1 - .03, yf - .004, yf + .0135, s * (hw - .003), s * (hw + .004))); // škára medzi kapotou a blatníkom
    B.trim.push(box(x1 - .19, x1 - .13, yf + .012, yf + .035, s * (hw - .012), s * (hw + .03), .006)); B.metal.push(tube([[x1 - .16, yf + .03, s * (hw + .018)], [x1 - .15, yf + .065, s * (hw + .012)], [x1 - .15, h0 - .03, s * (hw - .012)]], .005, 8, 6), box(x1 - .175, x1 - .125, h0 - .055, h0 - .025, s * (hw - .03), s * (hw + .006), .005)); // príchytka kapoty
    B.trim.push(cyl([xc + .06, hy - .02, s * hw * .28], [xc + .06, hy + .016, s * hw * .28], .012, .008, 8)); // tryska ostrekovača
    for (const x of [xc + .16, (xc + x1) / 2, x1 - .1]) B.metal.push(hex([x, yf + .008, s * (w - .035)], [x, yf + .017, s * (w - .035)], .008));
    for (let i = 0; i < 9; i++) { const a = lerp(.35, PI - .3, i / 8), q = ar + .035; B.metal.push(hex([cos(a) * q, ay + sin(a) * q, s * (o.fw - .012)], [cos(a) * q, ay + sin(a) * q, s * (o.fw + .003)], .0075)); }
    rib(B, xb + .06, -arcEnd - .10, lerp(floor, belt, .34), lerp(floor, belt, .34) + .05, s * (w - .01), s * (w + .007), .007); rib(B, xb + .16, xb + .34, belt - .34, belt - .16, s * (w - .01), s * (w + (s > 0 && doors.length < 2 ? .006 : -.004)), .006); }
  for (const z of [-.5, 0, .5]) { rib(B, xb + .10, xs - .06, top + .055, top + .070, z * tw - .035, z * tw + .035, .007); rib(B, xb - .009, xb + .02, floor + .12, belt - .06, z * w * 1.1 - .13, z * w * 1.1 + .13, .009); }
  // čelo
  const lz = o.lz, ly = o.ly, gz = lz - o.lr - .045, gy0 = y0 + .03, gy1 = h0 - .075, face = round([[-w + .03, y0], [w - .03, y0], [w - .03, yf - .03], [hw - .01, yf - .02], [hw - .02, h0 - .03], [-hw + .02, h0 - .03], [-hw + .01, yf - .02], [-w + .03, yf - .03]], .02); face.holes.push(round([[-gz, gy0], [gz, gy0], [gz, gy1], [-gz, gy1]], .03, THREE.Path)); for (const s of [-1, 1]) face.holes.push(new THREE.Path().absarc(s * lz, ly, o.lr * 1.03, 0, 2 * PI));
  B.paint.push(skin(face, .03, (u, v, q) => [x1 + q + .006, v, u], .006, 3)); B.rad.push(plain(x1 - .11, x1 - .07, gy0 + .015, gy1 + .02, -gz - .01, gz + .01)); B.trim.push(box(x1 - .12, x1 - .06, gy0 - .015, gy0 + .02, -gz - .03, gz + .03), box(x1 - .12, x1 - .06, gy1 + .01, gy1 + .04, -gz - .03, gz + .03), plain(x1 - .12, x1 - .02, gy0 - .04, gy1 + .03, -gz - .03, -gz - .005), plain(x1 - .12, x1 - .02, gy0 - .04, gy1 + .03, gz + .005, gz + .03));
  if (o.bars === 'v') for (let i = 0; i < 9; i++) { const z = lerp(-gz, gz, (i + .5) / 9); B.trim.push(box(x1 - .05, x1 + .006, gy0, gy1, z - .018, z + .018, .008)); } else for (let i = 0; i < 4; i++) { const y = lerp(gy0, gy1, (i + .5) / 4); B.trim.push(box(x1 - .05, x1 + .008, y - .014, y + .014, -gz, gz, .008)); }
  { const y = lerp(gy0, gy1, .5); B.metal.push(box(x1 - .02, x1 + .014, y - .038, y + .038, -.098, .098, .008)); decal(B, x1 + .0155, y, 0, .18, .066, 1, [660, 10, 1010, 140]); }
  for (const s of [-1, 1]) { lamp(B, x1 + .008, ly, s * lz, o.lr); o.topInd ? B.amber.push(box(x1 - .19, x1 - .05, yf + .01, yf + .055, s * (w - .13), s * (w - .05), .018)) : lamp(B, x1 + .006, ly + .005, s * (w - .055), .034, { m: 'amber' }); }
  // sklo: stierače, zrkadlá, snorchel
  const g0 = belt + .05, gx = y => xf(y) + .022; for (const z of [-.08, w * .55]) wiper(B, [gx(g0 - .03), g0 - .03, z], [gx(g0 + .05), g0 + .05, z - w * .56], [0, 0, 0]);
  for (const s of [-1, 1]) mirror(B, [xc - .14, belt + .17, s * (W(belt + .17) + .005)], [xc - .06, belt + .17, s * (w + .19)], .24 * o.k, .17, s);
  if (o.snorkel) { const z = w + .03, xp = y => xf(y) - .015; B.trim.push(tube([[xc + .32, yf - .10, w - .01], [xc + .20, yf - .10, z + .02], [xc + .07, yf - .02, z + .02], [xp(belt + .1), belt + .1, W(belt) + .045], [xp(top - .03), top - .03, W(top) + .06], [xp(top) + .01, top + .06, W(top) + .06]], .036, 34, 12), cyl([xp(top) + .01, top + .045, W(top) + .06], [xp(top) + .01, top + .085, W(top) + .06], .044, .044, 20)); mouth(B, xp(top) - .06, xp(top) + .12, top + .08, top + .235, W(top) - .005, W(top) + .125, 1, 6); // hlava snorchela saje vzduch dopredu cez lamely
    B.metal.push(cyl([xp(top) + .01, top + .058, W(top) + .06], [xp(top) + .01, top + .070, W(top) + .06], .046, .046, 20)); for (const q of [.25, .8]) { const y = lerp(belt, top, q); B.dark.push(box(xp(y) - .045, xp(y) + .045, y - .013, y + .013, W(y) - .005, W(y) + .02, .004)); B.metal.push(cyl([xp(y), y - .011, W(y) + .05], [xp(y), y + .011, W(y) + .05], .0385, .0385, 18)); }
    B.trim.push(box(xc + .24, xc + .42, yf - .17, yf - .04, w - .016, w + .008, .02)); for (const [a, b] of [[.26, -.15], [.40, -.15], [.26, -.06], [.40, -.06]]) B.metal.push(hex([xc + a, yf + b, w], [xc + a, yf + b, w + .012], .006)); }
  if (o.bar) { const y = top + .14, x = xs - .1; B.trim.push(tube([[x, top + .04, -tw + .08], [x, y - .02, -tw + .1], [x, y, -tw + .2], [x, y, tw - .2], [x, y - .02, tw - .1], [x, top + .04, tw - .08]], .017, 30, 8)); for (const z of [-.45, -.15, .15, .45]) lamp(B, x + .07, y + .065, z * tw / .72, .062, { m: 'far', y0: y + .005 }); }
  // interiér
  B.beam = [x1 + .30 * o.k, ly, lz]; B.seatIn = [doors[0][0] + .34 * 1, floor + .22]; for (const z of [-.40, .40]) { seat(B, B.seatIn[0], B.seatIn[1], z * w / .9); if (doors[1]) seat(B, doors[1][0] + .30, floor + .2, z * w / .9); }
  B.dash.push(box(xc - .34, xc - .02, belt - .22, belt + .03, -w + .06, w - .06, .05));
  budiky(B, xc - .345, belt - .075, -.40 * w / .9); { // radiaca páka stojí priamo na prevodovke, vedľa nej je krátka páka prídavnej prevodovky; tunel zakrýva prevodovku pod podlahou
    const F = B.D.F, K = o.k, gx = (.30 - F) * K, tx = (.06 - F) * K, ft = floor + .085, kx = max(gx, B.seatIn[0] + .16) + .02, lever = (a, b, c, z, zk, r) => { const p = V(a, .77 * K, z), q = V(c, b, zk), m = p.clone().lerp(q, .5); m.x = lerp(a, c, .3);
      B.R.metal.push(tube([p.toArray(), m.toArray(), q.toArray()], r, 14, 8)); B.R.trim.push(new THREE.SphereGeometry(.026, 14, 10).scale(1, 1.15, 1).translate(c, b + .012, zk)); const u = (ft - p.y) / (b - p.y), bx = lerp(a, c, u * .6), bz = lerp(z, zk, u); for (let i = 0; i < 4; i++) B.R.trim.push(cyl([bx, ft + i * .016 - .004, bz], [bx, ft + i * .016 + .014, bz], .052 - i * .010, .044 - i * .010, 14)); };
    B.dash.push(box(tx - .12, xc - .01, floor - .005, ft, -.135, .135, .03), box(xc - .17, xc - .01, floor - .005, floor + .055, -.24, .24, .03)); lever(gx, floor + .44, kx, 0, -.02, .0085); lever(tx + .02, floor + .27, tx + .07, .06, .05, .0075); }
  flap(B, -ar - .02 * o.k, floor - .36 * o.k, floor + .02, w - .27, o.fw - .02); plate(B, .692 * o.k, .81 * o.k, 1);
}

/* ---------- nákladiaky s kabínou nad motorom ---------- */
function cabover(B, o) {
  const { xb, top, k = 1.5 } = o, x1 = 1.33, belt = 2.02, y0 = 1.14, w = 1.12, tw = 1.045, xs = 1.14, ar = .87, ay = .75, r = .13;
  const W = y => y <= belt ? w : lerp(w, tw, (y - belt) / (top - belt)), xf = y => y <= belt ? lerp(x1 - .03, x1, (y - y0) / (belt - y0)) : lerp(x1, xs, (y - belt) / (top - belt)), wt = min(top - .1, 2.84), dA = -.42, dB = 1.10;
  const la = Math.asin((y0 - ay) / ar), lx = max(-ar * cos(la), xb + .04), a1 = Math.acos(lx / ar), low = ay + ar * sin(a1);
  const outline = [[xb + .04, low], ...arc(0, ay, ar, a1, la, 18).slice(1), [xf(y0) - r, y0], [xf(belt) - r, belt], [xb + .04, belt]];
  const side = [{ p: [[dA + .08, belt + .03], [xf(belt) - r - .10, belt + .03], [xf(wt) - r - .10, wt], [dA + .08, wt]], r: .05 }]; if (o.crew) side.push({ p: [[xb + .14, belt + .16], [dA - .10, belt + .16], [dA - .10, wt], [xb + .14, wt]], r: .06 });
  shell(B, { ys: [y0, belt, top], xf, xb, W, r, rb: .06, bands: [{ outline, backLow: low, backP: [[-(w - .06), low], [-.64, low], [-.64, 1.57], [.64, 1.57], [.64, low], [w - .06, low], [w - .06, belt], [-(w - .06), belt]], front: [{ p: [[-.80, 1.30], [.80, 1.30], [.84, 1.80], [-.84, 1.80]], r: .06, open: 1 }] }, { front: [{ p: [[-(w - .17), belt + .045], [w - .17, belt + .045], [W(wt) - .165, wt], [-(W(wt) - .165), wt]], r: .07 }], side }] });
  roof(B, xb - .02, xs + .03, tw + .02, top - .015, .10, .14);
  for (const s of [-1, 1]) B.trim.push(plain(xb + .04, .90, 1.60, 1.63, s * .33, s * (w - .05)), plain(.90, x1 - .1, 1.60, 1.63, s * .545, s * (w - .05)), box(.86, 1.0, 1.05, 1.19, s * .445, s * .515, .008), /* konzola nárazníka */ box(xb + .05, .95, 1.535, 1.60, s * .435, s * .505, .01)); // podlaha a pozdĺžniky kabíny nad rámom
  B.dash.push(box(.86, x1 - .09, 1.60, 1.765, -.56, .56, .03), box(xb + .03, .87, 1.60, 1.80, -.35, .35, .05)); // tunel nad motorom
  { const D = B.D, rt = x => (railY(D, D.F + x / k) + .05) * k, xh = .88, xq = xb + .16, ya = rt(xh), yb = rt(xq); // vpredu sklopný čap, vzadu vzduchové pruženie kabíny a tlmič
    for (const s of [-1, 1]) { for (const z of [.44, .492]) B.R.dark.push(skin(round([[xh - .09, ya - .05], [xh + .07, ya - .05], [xh + .045, 1.52], [xh - .045, 1.52]], .02), .010, (u, v, q) => [u, v, s * (z + q)], 0, 3)); B.R.trim.push(cyl([xh, 1.49, s * .43], [xh, 1.49, s * .488], .042, .042, 20)); B.R.metal.push(hex([xh, 1.49, s * .490], [xh, 1.49, s * .506], .022), cyl([xh, 1.49, s * .42], [xh, 1.49, s * .43], .024));
      const g1 = 1.528 - yb - .012; B.R.dark.push(box(xq - .075, xq + .075, yb - .004, yb + .014, s * .42, s * .54, .004), plain(xq - .06, xq + .06, 1.520, 1.537, s * .43, s * .53)); for (let i = 0; i < 3; i++) B.R.trim.push(at(new THREE.SphereGeometry(1, 18, 10).scale(.058, g1 / 5, .058), xq, yb + .012 + g1 * (i + .5) / 3, s * .48)); } }
  // mreža
  B.rad.push(plain(x1 - .19, x1 - .15, 1.24, 1.86, -.70, .70)); B.trim.push(plain(x1 - .20, x1 - .05, 1.24, 1.86, -.90, -.70), plain(x1 - .20, x1 - .05, 1.24, 1.86, .70, .90), plain(x1 - .20, x1 - .04, 1.24, 1.285, -.9, .9), plain(x1 - .20, x1 - .04, 1.815, 1.86, -.9, .9)); for (let i = 0; i < 4; i++) { const y = 1.365 + i * .124; B.trim.push(box(x1 - .10, x1 + .004, y - .036, y + .036, -.80, .80, .012)); } B.metal.push(box(x1 - .02, x1 + .010, 1.69, 1.785, -.135, .135, .01)); decal(B, x1 + .0115, 1.7375, 0, .25, .085, 1, [660, 10, 1010, 140]); B.paint.push(box(x1 - .02, x1 + .014, 1.848, 1.905, -.86, .86, .012));
  for (const s of [-1, 1]) B.trim.push(box(x1 - .03, x1 + .035, 1.935, 1.962, s * .22, s * .55, .012)); // držadlá na čistenie skla
  // nárazník s reflektormi
  B.trim.push(box(.98, x1 + .085, .72, 1.15, -.62, .62, .035)); for (const s of [-1, 1]) { B.trim.push(skin(round([[.90, .78], [1.12, .70], [x1 + .085, .74], [x1 + .085, 1.155], [.90, 1.155]], .03), .62, (u, v, q) => [u, v, s * (w + .055 + q)], .02));
    B.gap.push(box(x1 + .06, x1 + .09, .84, 1.06, s * .70, s * 1.10, .03)); lamp(B, x1 + .128, .95, s * .81, .078, { flat: .42 }); lamp(B, x1 + .120, .95, s * 1.0, .062, { m: 'far', flat: .42 }); B.amber.push(box(x1 - .05, x1 + .075, .86, 1.04, s * (w + .04), s * (w + .068), .012)); B.lock.push(at(new THREE.TorusGeometry(.05, .016, 8, 18), x1 + .11, .80, s * .42)); }
  B.tread.push(plain(1.0, x1 + .078, 1.149, 1.154, -.60, .60)); plate(B, x1 + .086, .90, 1);
  B.beam = [x1 + .2, .95, .81];
  // stupne, dvere, blatníky
  for (const s of [-1, 1]) { for (const y of [.80, 1.0]) { B.gap.push(plain(.93, 1.24, y - .055, y + .045, s * (w + .052), s * (w + .058))); B.tread.push(plain(.94, 1.23, y - .055, y - .035, s * (w - .02), s * (w + .062))); }
    door(B, [[dA, 1.66], [dB, 1.66], [xf(belt) - r - .02, belt], [xf(wt + .06) - r - .03, wt + .06], [dA, wt + .06]], y => W(y), s, .06); handle(B, dA + .17, belt - .14, w, s); B.paint.push(box(dA + .06, dB - .10, 1.80, 1.822, s * (w - .01), s * (w + .012), .008));
    B.metal.push(tube([[dA - .055, 1.75, s * (w + .012)], [dA - .055, 1.80, s * (w + .055)], [dA - .055, 2.55, s * (W(2.55) + .055)], [dA - .055, 2.60, s * (W(2.6) + .012)]], .014, 14, 8));
    mirror(B, [xf(2.55) - r - .03, 2.62, s * (W(2.62) + .0)], [xf(2.5) + .02, 2.46, s * (w + .24)], .44, .21, s); B.trim.push(box(xf(2.1) - .03, xf(2.1) + .03, 2.07, 2.23, s * (w + .15), s * (w + .33), .025)); }
  guard(B, 0, ay, ar - .005, la + .02, PI - .02, .62, w - .02); flare(B, 0, ay, ar - .008, la, PI - .02, .085, w - .03, 1.225); flap(B, -ar - .0, .42, .80, .86, 1.22);
  for (const z of [-.12, .62, -.80]) { const y = belt + .05; wiper(B, [xf(y - .03) + .03, y - .03, z], [xf(y + .06) + .03, y + .06, z + (z < -.5 ? .52 : -.56)], [0, 0, 0]); }
  // slnečná clona, majáky
  const vy = wt + .02; B.dark.push(loft(Array.from({ length: 13 }, (_, i) => { const z = lerp(-1, 1, i / 12), q = .06 * (1 - z ** 6); return [[xf(vy) + .02, vy + .06, z * (W(vy) - .06)], [xf(vy) + .13 + q, vy - .045, z * (W(vy) - .04)], [xf(vy) + .125 + q, vy - .055, z * (W(vy) - .04)], [xf(vy) + .02, vy + .045, z * (W(vy) - .06)]]; })));
  for (const s of [-1, 1]) { B.trim.push(cyl([xs - .3, top + .08, s * .72], [xs - .3, top + .13, s * .72], .075)); B.amber.push(cyl([xs - .3, top + .13, s * .72], [xs - .3, top + .25, s * .72], .062, .05, 20)); }
  if (o.lights) { const y = top + .15; B.trim.push(box(xs - .02, xs + .03, top + .06, top + .10, -.55, .55, .01)); for (const z of [-.42, -.14, .14, .42]) lamp(B, xs + .03, y + .03, z, .078, { m: 'far', y0: top + .10 }); }
  // za kabínou: nasávanie, výfuk, plášť motora
  const xr = xb - .16, ry = railY(B.D, B.D.F + xr / k) * k + .04; B.xr = xr; const u = o.crew ? .10 : 0; /* nad druhou riadenou nápravou musí ostať miesto na zdvih kolesa */
  B.trim.push(box(xr - .10, xr + .10, 1.42 + u, 2.30, .62, .98, .03), cyl([xr, 2.28, .80], [xr, top - .10, .80], .085, .085, 24)); B.metal.push(cyl([xr, 2.34, .80], [xr, 2.36, .80], .088, .088, 24), cyl([xr, top - .16, .80], [xr, top - .14, .80], .088, .088, 24));
  B.gap.push(plain(xr - .106, xr - .10, 1.52, 2.20, .66, .94), cyl([xr, top - .10, .80], [xr, top + .06, .80], .10, .10, 24)); for (let i = 0; i < 12; i++) B.trim.push(at(plain(-.02, .02, -.0025, .0025, .66, .94).rotateZ(.7), xr - .112, 1.55 + i * .056, 0)); for (const z of [.655, .945]) B.trim.push(plain(xr - .13, xr - .09, 1.51, 2.21, z - .008, z + .008)); // žalúzie filtra
  for (let i = 0; i < 22; i++) { const a = i / 22 * 2 * PI; B.trim.push(plain(-.018, .018, top - .10, top + .06, -.003, .003).rotateY(a).translate(xr + cos(a) * .125, 0, .80 - sin(a) * .125)); } B.trim.push(latheX([[0, .075], [.09, .062], [.14, .03], [.15, 0], [.10, -.004]], 26).rotateZ(PI / 2).translate(xr, top + .055, .80), cyl([xr, top - .115, .80], [xr, top - .095, .80], .148, .148, 26)); // nasávacia hlava s rebrami po obvode
  // tlmič výfuku, perforovaný kryt a otvorená koncovka
  B.metal.push(cyl([xr, 1.62, -.80], [xr, 2.52, -.80], .10, .10, 24)); for (const y of [1.60, 2.50]) B.metal.push(cyl([xr, y - .02, -.80], [xr, y + .04, -.80], y < 2 ? .06 : .103, y < 2 ? .103 : .058, 24)); pipe(B, [[xr, 2.5, -.80], [xr, top - .05, -.80], [xr - .02, top + .09, -.80], [xr - .10, top + .17, -.80], [xr - .19, top + .20, -.80]], .055);
  { const rs = .128, a0 = -PI * .62, sh = round([[-rs * 1.95, 1.66], [rs * 1.95, 1.66], [rs * 1.95, 2.46], [-rs * 1.95, 2.46]], .03); for (let i = -5; i <= 5; i++) for (let j = 0; j < 7; j++) sh.holes.push(round([[i * .043 - .008, 1.705 + j * .105], [i * .043 + .008, 1.705 + j * .105], [i * .043 + .008, 1.762 + j * .105], [i * .043 - .008, 1.762 + j * .105]], .007, THREE.Path));
    B.metal.push(skin(sh, .004, (u, v, q) => [xr - cos(u / rs + .35) * (rs + q), v, -.80 - sin(u / rs + .35) * (rs + q)], 0, 2)); } for (const y of [1.72, 2.4]) B.dark.push(cyl([xr, y, -.80], [xr, y + .025, -.80], .106, .106, 24), plain(xr, xb + .01, y, y + .025, -.815, -.785));
  for (const s of [-1, 1]) { B.dark.push(box(xr - .14, xr + .14, 1.36 + u, 1.42 + u, s * .42, s * .98, .01), box(xr - .06, xr + .06, ry, 1.38 + u, s * .42, s * .56, .01)); for (const z of [.46, .52]) B.metal.push(hex([xr - .03, 1.42 + u, s * z], [xr - .03, 1.432 + u, s * z], .012)); }
  for (const z of [-.33, 0, .33]) rib(B, xb - .010, xb + .02, 1.70, 2.70, z - .11, z + .11, .009); for (const z of [-.55, 0, .55]) rib(B, xb + .12, xs - .12, top + .075, top + .095, z - .05, z + .05, .009);
  // nádrž a skriňa na ráme
  const [ta, tb] = o.tank, m = (ta + tb) / 2; B.metal.push(smooth(new THREE.ExtrudeGeometry(round([[.68, .72], [1.16, .72], [1.16, 1.22], [.68, 1.22]], .12), { depth: tb - ta - .04, bevelEnabled: true, bevelSize: .015, bevelThickness: .02, bevelSegments: 2, curveSegments: 6 }).rotateY(PI / 2).translate(ta + .02, 0, 0)));
  for (const x of [ta + .22, tb - .22]) for (const z of [-1, 1]) B.dark.push(plain(x - .03, x + .03, .69, 1.25, z * .56, z * .68), plain(x - .03, x + .03, .68, .71, z * .56, z * 1.18), plain(x - .03, x + .03, .70, 1.24, z * 1.175, z * 1.185)); B.metal.push(cyl([m + .2, 1.21, -.98], [m + .2, 1.245, -.98], .062, .062, 24)); B.trim.push(cyl([m + .2, 1.245, -.98], [m + .2, 1.285, -.98], .055, .05, 10)); B.tread.push(plain(ta + .30, m, 1.236, 1.244, -1.12, -.72)); for (const x of [ta + .22, tb - .22]) B.metal.push(hex([x, 1.0, -1.18], [x, 1.0, -1.205], .012));
  B.trim.push(box(ta, tb, .74, 1.235, .68, 1.17, .02)); B.tread.push(plain(ta + .02, tb - .02, 1.234, 1.242, .70, 1.15)); for (const x of [lerp(ta, tb, .27), lerp(ta, tb, .73)]) { const d = (tb - ta) * .21; B.gap.push(skin(frameOf([[x - d, .79], [x + d, .79], [x + d, 1.19], [x - d, 1.19]], .004, -.006, .02), .003, (u, v, q) => [u, v, 1.1725 + q])); B.metal.push(box(x - .05, x + .05, 1.10, 1.13, 1.17, 1.19, .006)); }
  budiky(B, .795, 1.955, -.62);
  // interiér
  for (const z of [-.62, .62]) { seat(B, .28, 1.88, z, 1.05, .26); } if (o.crew) { B.seat.push(box(xb + .08, xb + .42, 1.88, 2.02, -.95, .95, .05), box(xb + .07, xb + .17, 2.0, 2.62, -.95, .95, .05)); B.trim.push(plain(xb + .1, xb + .4, 1.63, 1.89, -.9, .9)); }
  B.dash.push(box(.80, 1.24, 1.72, 2.05, -w + .07, w - .07, .06), box(.36, .86, 1.70, 1.86, -.27, .27, .05));
  { const x = .50, y = 1.86, z = -.17, g = (.30 + (KABINY[B.id].mot || 0) - B.D.F) * k; B.R.metal.push(tube([[x, y - .02, z], [x - .03, y + .13, z - .01], [x - .02, y + .25, z - .03]], .010, 12, 8)); B.R.trim.push(new THREE.SphereGeometry(.032, 14, 10).scale(1, 1.2, 1).translate(x - .02, y + .265, z - .03)); for (let i = 0; i < 4; i++) B.R.trim.push(cyl([x, y - .006 + i * .02, z], [x, y + .016 + i * .02, z], .062 - i * .012, .052 - i * .012, 14)); // radiaca páka pri vodičovi
    for (const d of [0, .03]) B.R.dark.push(tube([[x, 1.72, z], [.40, 1.60, -.36 - d], [0, 1.57, -.38 - d], [-.45, 1.56, -.36 - d], [g + .42, 1.36, -.17 - d], [g + .10, 1.215, -.05 - d], [g + .02, 1.18, -.01 - d]], .009, 60, 6)); B.R.metal.push(box(g - .05, g + .06, 1.165, 1.205, -.06, .045, .01)); } // lanká radenia od páky k prevodovke za kabínou
}

// zadné svetlá na nárazníku rámu: obrysové a brzdové, smerovka, spiatočka
function rear(B, D) { const k = D.k, x = -(D.F + D.B + .64 + .05) * k, y = .81 * k, w = (D.track - .18) * k, h = .036 * k; B.trim.push(box(x - .03, x + .02, y + .02 * k, y + .13 * k, -.30, .30, .008)); plate(B, x - .034, y + .078 * k, -1);
  for (const s of [-1, 1]) { B.trim.push(box(x - .025, x + .01, y - h * 1.35, y + h * 1.35, s * (w - .27 * k), s * w, .008)); for (const [m, a, b] of [['tail', .005, .125], ['amber', .13, .19], ['rev', .195, .262]]) B[m].push(box(x - .04, x - .01, y - h, y + h, s * (w - a * k), s * (w - b * k), .008)); }
  B.tail0 = [x - .06, y, w - .065 * k]; }

/* ---------- motor ---------- */
// Radový šesťvalec v jednotkách modelu, vzadu prírubou na prevodovke. Predná časť vane je plytká, aby pod ňou mohla pracovať náprava.
function motor(E, D, o) { const x0 = .805, x1 = o.x1, cy = .74, L = x1 - x0 - .06, cx = i => x0 + .05 + L * (i + .5) / 6, big = D.k > 1.3, fs = big ? .70 : 1;
  E.cast.push(latheX([[.185, 0], [.19, .012], [.19, .03], [.15, .05], [.13, .10]], 30).scale(1, fs, fs).translate(x0 - .01, .64, 0), box(x0 + .03, x0 + .27, .445, .69, -.03, .165, .02)); for (let i = 0; i < 12; i++) { const a = i * PI / 6; E.metal.push(hex([x0 + .015, .64 + cos(a) * .176 * fs, sin(a) * .176 * fs], [x0 + .03, .64 + cos(a) * .176 * fs, sin(a) * .176 * fs], .008)); }
  E.eng.push(box(x0 + .02, x1, .70, .915, -.125, .125, .012), box(x0 + .05, x1 - .02, .665, .705, -.105, .105, .012)); E.cast.push(box(x0 + .03, x1 - .01, .915, .985, -.115, .115, .008)); E.gap.push(plain(x0 + .028, x1 - .008, .911, .917, -.127, .127));
  for (let i = 0; i < 6; i++) { const x = cx(i); E.eng.push(cyl([x, .72, .118], [x, .905, .118], .032, .032, 12), cyl([x, .72, -.118], [x, .905, -.118], .032, .032, 12), box(x - L * .072, x + L * .072, .985, 1.045, -.085, .085, .018)); for (const z of [-.07, .07]) E.metal.push(hex([x, 1.045, z], [x, 1.056, z], .007)); E.metal.push(tube([[x, .985, .10], [x, 1.03, .115], [x + .02, 1.0, .16], [cx(2) + (i - 2.5) * .012, .90, .165]], .0035, 10, 5), cyl([x, .86, .15], [x, .86, .153], .014, .014, 10)); // vstrekovacie rúrky
    E.cast.push(tube([[x, .945, .11], [x, .955, .16], [x, .965, .185]], .017, 6, 8)); E.rust.push(tube([[x, .945, -.11], [x, .94, -.15], [x + .015, .925, -.175]], .017, 6, 8)); }
  E.cast.push(cyl([cx(0) - .04, .97, .195], [cx(5) + .04, .97, .195], .032, .032, 16)); E.rust.push(cyl([cx(0) - .03, .92, -.18], [cx(5) + .03, .92, -.18], .025, .025, 14)); // sacie a výfukové potrubie
  E.eng.push(box(cx(2) - .06, cx(3) + .06, .82, .90, .125, .185, .012)); E.trim.push(cyl([cx(4), .70, .165], [cx(4), .84, .165], .035, .035, 20)); E.metal.push(cyl([cx(4), .84, .165], [cx(4), .855, .165], .03, .03, 12)); E.trim.push(cyl([cx(1), 1.045, .03], [cx(1), 1.068, .03], .026, .024, 12)); E.metal.push(tube([[cx(5), .75, -.13], [cx(5) + .01, .9, -.17], [cx(5) + .01, 1.03, -.15]], .004, 10, 5), new THREE.TorusGeometry(.012, .003, 6, 12).translate(cx(5) + .01, 1.042, -.15));
  // turbo
  const tx = o.tx ?? cx(2), tz = o.tz ?? -.235; E.rust.push(at(new THREE.TorusGeometry(.042, .026, 10, 22).rotateY(PI / 2), tx - .035, .93, tz)); E.cast.push(at(new THREE.TorusGeometry(.044, .024, 10, 22).rotateY(PI / 2), tx + .045, .93, tz), latheX([[.022, 0], [.03, .03], [.036, .05]], 18).translate(tx + .05, .93, tz), cyl([tx - .03, .93, tz], [tx + .05, .93, tz], .028)); E.gap.push(cyl([tx + .085, .93, tz], [tx + .092, .93, tz], .024));
  E.cast.push(tube([[tx + .045, .975, tz], [tx + .06, 1.05, tz + .02], [tx + .10, 1.105, -.10], [tx + .12, 1.10, .08], [cx(4), 1.05, .18], [cx(4), .985, .195]], .022, 30, 10)); E.metal.push(cyl([cx(4), 1.0, .194], [cx(4), 1.012, .194], .026));
  // nasávanie od snorchela alebo filtra a výfuk k tlmiču
  E.trim.push(tube([[tx + .09, .93, tz], [tx + .13, .94, tz + .01], ...o.air], .030, 34, 10)); if (o.can) { const [a, y, z] = o.can; E.trim.push(cyl([a - .13, y, z], [a + .11, y, z], .07, .07, 24), cyl([a + .11, y, z], [a + .13, y, z], .073, .073, 24)); for (const q of [-.09, .07]) E.metal.push(cyl([a + q, y, z], [a + q + .012, y, z], .072, .072, 24)); }
  E.rust.push(tube([[tx - .05, .93, tz], [tx - .10, .91, tz], ...o.ex], .026, 40, 10));
  if (o.muf) { const [a, b, y, z] = o.muf, R = q => latheX(q, 24); E.metal.push(R([[.026, a - .02], [.066, a + .02], [.066, b - .02], [.026, b + .02]]).scale(1, .85, 1).translate(0, y, z)); for (const x of [a + .08, b - .08]) E.dark.push(plain(x - .012, x + .012, y + .04, y + .12, z - .012, z + .012), at(new THREE.TorusGeometry(.066, .005, 6, 24).rotateY(PI / 2).scale(1, .85, 1), x, y, z)); pipe(E, o.tail, .024, 'rust'); }
  // rozvody: remenice, remeň, alternátor, vrtuľa
  const W = [[cy, 0, .062], [.90, 0, .045], [.915, .155, .030], [.80, -.13, .034]], bx = x1 + .025; for (const [y, z, r] of W) { E.metal.push(latheX([[0, -.012], [r, -.012], [r - .008, 0], [r, .012], [r * .55, .012], [r * .5, .004], [0, .004]], 26).translate(bx, y, z), hex([bx, y, z], [bx + .014, y, z], .011)); }
  const wrap = (P, q) => { const pts = []; for (const [y, z, r] of P) for (let i = 0; i < 20; i++) { const a = i / 20 * 2 * PI; pts.push([z + cos(a) * (r + q), y + sin(a) * (r + q)]); } pts.sort((a, b) => a[0] - b[0] || a[1] - b[1]); const c = (a, b, d) => (b[0] - a[0]) * (d[1] - a[1]) - (b[1] - a[1]) * (d[0] - a[0]), half = l => { const h = []; for (const p of l) { while (h.length > 1 && c(h.at(-2), h.at(-1), p) <= 0) h.pop(); h.push(p); } h.pop(); return h; }; return [...half(pts), ...half(pts.slice().reverse())]; }; // remeň je obal okolo remeníc
  { const sh = new THREE.Shape(wrap(W, .003).map(p => new THREE.Vector2(...p))); sh.holes.push(new THREE.Path(wrap(W, -.003).map(p => new THREE.Vector2(...p)))); E.trim.push(skin(sh, .016, (u, v, q) => [bx + .008 + q, v, u], 0, 1)); }
  E.cast.push(cyl([x1 - .10, .915, .155], [x1 + .008, .915, .155], .045, .045, 20), cyl([x1 - .06, .80, -.13], [x1 + .008, .80, -.13], .038, .038, 16), box(x1 - .02, x1 + .01, .70, .95, -.09, .09, .01)); for (let i = 0; i < 10; i++) { const a = i * PI / 5; E.gap.push(plain(x1 - .08, x1 - .015, .915 + cos(a) * .0445 - .004, .915 + cos(a) * .0445 + .004, .155 + sin(a) * .0445 - .004, .155 + sin(a) * .0445 + .004)); }
  const fan = (x, y, r) => { E.metal.push(cyl([x - .035, y, 0], [x + .015, y, 0], .032, .030, 18)); for (let i = 0; i < 9; i++) E.trim.push(plain(-.003, .003, .028, r, -.030, .030).rotateY(.6).rotateX(i / 9 * 2 * PI).translate(x, y, 0)); };
  fan(o.fx ?? x1 + .075, .90, .16); const [rx, ry0, ry1, rz] = o.rad; if (rx) { E.rad.push(plain(rx - .02, rx + .02, ry0, ry1, -rz, rz)); for (const y of [ry0 - .02, ry1]) E.trim.push(box(rx - .03, rx + .03, y, y + .035, -rz - .01, rz + .01, .01)); for (const s of [-1, 1]) E.dark.push(plain(rx - .024, rx + .024, ry0, ry1, s * rz, s * (rz + .012)));
    E.trim.push(tube([[x1 - .02, .955, .05], [x1 + .04, 1.0, .10], [lerp(x1, rx, .6), 1.0, rz * .6], [rx - .03, ry1 + .01, rz * .6]], .020, 26, 10), tube([[x1 - .02, .76, -.09], [x1 + .05, .74, -.13], [lerp(x1, rx, .6), max(ry0, .74), -rz * .6], [rx - .03, max(ry0, .74), -rz * .6]], .020, 26, 10)); for (const [a, y, z] of [[rx - .05, ry1 + .006, rz * .6], [rx - .05, max(ry0, .74), -rz * .6]]) E.metal.push(cyl([a - .005, y, z], [a + .006, y, z], .0225, .0225, 16)); }
  for (const s of [-1, 1]) E.dark.push(box(x0 + .20, x0 + .28, .74, .79, s * .12, s * (D.zs - .02), .008)); // uloženie motora na ráme
}

// Motor je vpredu mierne nadvihnutý, aby pod ním mohli pracovať náprava, Panhardova tyč a tiahlo riadenia. Chladič ostáva zvislý na ráme.
function tilt(q, o) { const p = q.attributes.position, a = .805, b = o.x1 + .12, c = o.rad[0] - .05; for (let i = 0; i < p.count; i++) { const x = p.getX(i); p.setY(i, p.getY(i) + .105 * (x < a ? 0 : x < b ? x - a : x < c ? (b - a) * (c - x) / (c - b) : 0)); } return q; }

const TVAR = {
  '4x4': B => nosed(B, { k: 1, r: .605, ay: .50, w: .84, hw: .66, fw: .945, x1: .49, xc: -.62, y0: .90, yf: 1.23, h0: 1.33, h1: 1.39, belt: 1.40, top: 1.97, tw: .74, xs: -.86, xb: -1.74, floor: .80, arcEnd: .50, doors: [[-1.58, -.68]], lz: .50, ly: 1.10, lr: .088, bars: 'h', snorkel: 1 }),
  '6x6g': B => nosed(B, { k: 1.119, r: .68, ay: .56, w: .93, hw: .76, fw: 1.06, x1: .60, xc: -.76, y0: 1.0, yf: 1.42, h0: 1.51, h1: 1.57, belt: 1.57, top: 2.17, tw: .81, xs: -.98, xb: -2.48, floor: .90, arcEnd: .57, doors: [[-1.60, -.84], [-2.36, -1.64]], lz: .60, ly: 1.25, lr: .098, bars: 'v', topInd: 1, bar: 1, snorkel: 1 }),
  '6x6': B => cabover(B, { xb: -.62, top: 2.98, tank: [-2.45, -1.15] }),
  '8x8': B => cabover(B, { xb: -1.02, top: 3.12, crew: 1, lights: 1, tank: [-4.19, -2.70] })
};

// Postaví kabínu do skupiny rámu. ghost(true) ju spraví priehľadnou, aby bolo vidno podvozok.
// poloha motora, chladiča a potrubí v jednotkách modelu: x ako v podvozky.js, y výška, z doprava
const MOTOR = {
  '4x4': { x1: 1.52, rad: [1.655, .90, 1.24, .30], air: [[1.30, 1.02, -.27], [1.12, 1.08, -.30]], can: [1.0, 1.10, -.30], ex: [[.93, .80, -.27], [.74, .60, -.25], [.45, .545, -.27], [.36, .54, -.46], [.22, .545, -.56], [.1, .55, -.58]], muf: [-.42, .10, .55, -.58], tail: [[-.42, .55, -.58], [-.54, .55, -.59], [-.62, .56, -.68], [-.65, .555, -.80], [-.66, .55, -.89]] },
  '6x6g': { x1: 1.66, rad: [1.80, .92, 1.27, .34], air: [[1.34, 1.04, -.27], [1.16, 1.12, -.30]], can: [1.04, 1.14, -.30], ex: [[.93, .80, -.27], [.74, .60, -.25], [.45, .545, -.27], [.36, .54, -.46], [.22, .545, -.56], [.1, .55, -.58]], muf: [-.50, .10, .55, -.58], tail: [[-.50, .55, -.58], [-.64, .55, -.59], [-.74, .56, -.68], [-.78, .555, -.80], [-.79, .55, -.90]] },
  '6x6': { x1: 1.66, rad: [1.975, .875, 1.135, .35], tx: 1.12, tz: -.205, air: [[1.27, .99, -.20], [1.18, 1.12, -.05], [.98, 1.12, .20], [.82, 1.0, .40], [.78, .97, .53]], ex: [[.95, .87, -.25], [.85, .885, -.32], [.79, .90, -.44], [.78, .94, -.525], [.78, 1.08, -.533]] },
  '8x8': { x1: 1.66, rad: [1.975, .875, 1.135, .35], tx: 1.12, tz: -.205, air: [[1.27, .99, -.20], [1.18, 1.12, -.05], [.98, 1.12, .20], [.74, 1.0, .40], [.513, .97, .53]], ex: [[.97, .955, -.235], [.86, .965, -.32], [.70, .95, -.44], [.53, .95, -.52], [.513, 1.0, -.533], [.513, 1.08, -.533]] }
};
export function buildCab({ id, D, body }) {
  const c = new THREE.Color(KABINY[id].farba), M = (color, roughness, metalness = 0, o = {}) => new THREE.MeshStandardMaterial({ color, roughness, metalness, ...o }), two = { side: THREE.DoubleSide };
  const G = (color, druh, o) => pbr(M(color, 1, 1), druh, o), glow1 = '#ffedca', lens = (color, em) => { const m = G(color, 'sklo', { metal: 0 }); m.emissive.set(em); m.emissiveMap = m.map; return m; };
  const paint = pbr(new THREE.MeshPhysicalMaterial({ color: c, clearcoat: .55, clearcoatRoughness: .22, ...two }), 'lak'), mats = { paint, trim: G('#343637', 'plast'), dark: G('#ffffff', 'plat'), gap: G('#0b0c0c', 'plast', { metal: 0 }), metal: G('#aeb2b3', 'kov'), glass: pbr(M('#26302f', 1, 0, { transparent: true, opacity: .42 }), 'lak', { rough: .22, metal: 0, relief: .15 }),
    bowl: G('#f3f4f2', 'sklo', { rough: .8, relief: .35, map: false }), bowlF: G('#f3f4f2', 'sklo', { rough: .8, relief: .35, map: false }), lamp: M('#fff6e4', .15, 0, { emissive: glow1 }), far: M('#fff6e4', .15, 0, { emissive: '#fff4e0' }), lens: pbr(M('#dfe8ea', 1, 0, { transparent: true, opacity: .24, depthWrite: false }), 'sklo', { metal: 0, rough: .7 }), amber: lens('#e07a18', '#ff6a00'), tail: lens('#b01a12', '#ff0a04'), rev: lens('#d9dcd8', '#fff6e6'),
    decal: decals(KABINY[id].tab), mir: pbr(M('#c9d2d4', 1, 1), 'lak', { rough: .12, metal: 1, relief: .1, map: false }), seat: G('#5a544b', 'latka', { metal: 0 }), dash: G('#3a3c3d', 'plast'), lock: G('#c8431c', 'lak'), cast: G('#8f9493', 'odliatok'), eng: G('#42574f', 'lak', { rough: 1.25 }), rust: G('#c9beb4', 'odliatok', { rough: 1.3, metal: .5 }), rad: G('#8f9596', 'chladic'), tread: G('#a9adae', 'ryhy'), soot: M('#0d0c0b', 1, 0, two) };
  mats.lens.side = mats.amber.side = mats.bowl.side = mats.bowlF.side = THREE.DoubleSide; for (const k of ['bowl', 'bowlF']) { mats[k].metalnessMap = null; mats[k].emissive.set(glow1); } mats.rust.color.set('#8a6a55'); mats.trim.side = mats.metal.side = mats.cast.side = mats.dark.side = THREE.DoubleSide;
  const mk = () => Object.fromEntries(Object.keys(mats).map(k => [k, []])), B = mk(), E = mk(), R = mk(), g = new THREE.Group(), k = D.k, wheel = new THREE.Group(), meshes = [], inner = new Set(); B.D = D; B.id = id; B.R = R; /* R: volant, páky, lanká a uloženie kabíny, vidno ich aj pri priehľadnej kabíne */
  TVAR[id](B); rear(B, D); motor(E, D, MOTOR[id]); g.scale.setScalar(1 / k); g.position.x = D.F; body.add(g);
  const clean = q => { q = q.index ? q.toNonIndexed() : q; for (const a in q.attributes) if (!['position', 'normal', 'uv'].includes(a)) q.deleteAttribute(a); q.clearGroups?.(); return q; };
  const add = (to, l, key, f) => { let q = mergeGeometries(l.map(clean)); if (f) q = f(q); const m = new THREE.Mesh(boxUV(q, mats[key].userData.druh), mats[key]); m.userData.key = 'cab'; m.userData.clean = ['glass', 'lamp', 'far', 'tail', 'rev', 'mir', 'lens', 'bowl', 'bowlF'].includes(key); /* na sklá sa blato nelepí, aby bolo vidno a svetlá svietili */ m.castShadow = ['paint', 'trim', 'metal'].includes(key); m.receiveShadow = true; m.frustumCulled = false; to.add(m); meshes.push(m); return m; };
  for (const key in mats) { if (B[key].length) add(g, B[key], key); if (R[key].length) inner.add(add(g, R[key], key)); if (E[key].length) inner.add(add(g, E[key], key, q => tilt(q, MOTOR[id]).scale(k, k, k).translate(((KABINY[id].mot || 0) - D.F) * k, 0, 0))); }
  const w = KABINY[id].volant; wheel.position.set(...w.p); wheel.rotation.set(0, 0, PI / 2 - w.a); const spin = new THREE.Group(); wheel.add(spin); g.add(wheel); // os stĺpika je lokálne -x
  inner.add(add(spin, [new THREE.TorusGeometry(w.r, .016, 8, 28).rotateX(PI / 2), cyl([0, -.03, 0], [0, .02, 0], .05), plain(-w.r, w.r, -.012, .006, -.018, .018), plain(-.018, .018, -.012, .006, 0, w.r)], 'trim')); inner.add(add(wheel, [cyl([0, -w.L, 0], [0, 0, 0], .028, .025, 12), cyl([0, -w.L - .005, 0], [0, -w.L + .05, 0], .05, .035, 14)], 'dash'));
  // Priehľadná kabína: najprv sa zapíše len hĺbka, potom jedna vrstva farby, takže sa steny neprekrývajú viackrát. Hrany sú výraznejšie ako plochy.
  const depth = new THREE.MeshBasicMaterial({ colorWrite: false, side: THREE.DoubleSide }), film = M(c.clone().lerp(new THREE.Color('#ffffff'), .35), .4, 0, { transparent: true, depthWrite: false, side: THREE.DoubleSide, opacity: 1 });
  film.onBeforeCompile = s => { s.fragmentShader = s.fragmentShader.replace('#include <opaque_fragment>', 'float rim = 1. - abs(dot(normalize(normal), normalize(vViewPosition))); diffuseColor.a = .2 + .55 * rim * rim * rim;\n#include <opaque_fragment>'); }; film.customProgramCacheKey = () => 'kabina-film';
  const wire = new THREE.LineBasicMaterial({ color: c.clone().lerp(new THREE.Color('#ffffff'), .72), transparent: true, opacity: .7, depthWrite: false });
  let twins = null, lines = null, on = false; const solid = new Map(meshes.map(m => [m, m.material])), shell = meshes.filter(m => !inner.has(m) && !['lamp', 'far', 'tail', 'rev', 'amber', 'lens', 'bowl', 'bowlF'].some(k => mats[k] === m.material)); // svetlá ostanú vidno aj pri priehľadnej kabíne
  function ghost(v) { if (v === on) return; on = v; twins ??= shell.map(m => { const d = new THREE.Mesh(m.geometry, depth); d.renderOrder = 8; d.frustumCulled = false; m.parent.add(d); return d; }); if (!lines) { const m = meshes.find(q => solid.get(q) === mats.paint); lines = new THREE.LineSegments(new THREE.EdgesGeometry(m.geometry, 38), wire); lines.renderOrder = 10; lines.frustumCulled = false; g.add(lines); } lines.visible = v;
    twins.forEach(d => { d.visible = v; }); for (const m of shell) { m.material = v ? film : solid.get(m); m.renderOrder = v ? 9 : 0; m.castShadow = !v && [mats.paint, mats.trim, mats.metal].includes(solid.get(m)); m.receiveShadow = !v; } }
  /* svetlá: rozsvietené sklá a žiara okolo nich; kužeľ svetla na cestu patrí do makeLights */
  const halo = (m, [x, y, z], r) => [-1, 1].map(s => { const q = new THREE.Sprite(m); q.position.set(x, y, s * z); q.scale.setScalar(r); q.renderOrder = 7; g.add(q); return q; }), hm = color => new THREE.SpriteMaterial({ map: glow(), color, blending: THREE.AdditiveBlending, depthWrite: false, transparent: true, fog: false });
  const hF = hm('#ffe2b0'), hR = hm('#ff2408'), front = halo(hF, B.beam.map((v, i) => i ? v : v - .12), 1.1), back = halo(hR, B.tail0, .8), was = {};
  function light(o) { // o: { on: 0 zhasnuté, 1 stretávacie, 2 diaľkové, brake, rev, dark: 0 deň .. 1 noc }
    if (o.on === was.on && o.brake === was.brake && o.rev === was.rev && o.dark === was.dark) return; Object.assign(was, o); const d = o.dark;
    mats.lamp.emissiveIntensity = o.on ? 9 : 0; mats.far.emissiveIntensity = o.on > 1 ? 9 : 0; mats.bowl.emissiveIntensity = o.on ? .75 : 0; mats.bowlF.emissiveIntensity = o.on > 1 ? .85 : 0; mats.amber.emissiveIntensity = o.on ? .5 : 0; mats.tail.emissiveIntensity = o.brake ? 1.7 : o.on ? .6 : 0; mats.rev.emissiveIntensity = o.rev ? 2 : 0;
    hF.opacity = (o.on > 1 ? .8 : .55) * (.45 + .55 * d); hR.opacity = o.brake ? .55 + .35 * d : .22 + .2 * d; front.forEach(q => { q.visible = !!o.on; }); back.forEach(q => { q.visible = !!(o.on || o.brake); }); }
  light({ on: 0, brake: false, rev: false, dark: 0 });
  return { g, meshes, inner, mats, ghost, light, beam: B.beam, tail: B.tail0, steer(a) { spin.rotation.y = a; } };
}

let glowT; const glow = () => { if (glowT) return glowT; const c = document.createElement('canvas'); c.width = c.height = 64; const x = c.getContext('2d'), g = x.createRadialGradient(32, 32, 0, 32, 32, 32); g.addColorStop(0, 'rgba(255,255,255,.9)'); g.addColorStop(.18, 'rgba(255,255,255,.38)'); g.addColorStop(.5, 'rgba(255,255,255,.08)'); g.addColorStop(1, 'rgba(255,255,255,0)'); x.fillStyle = g; x.fillRect(0, 0, 64, 64); return glowT = new THREE.CanvasTexture(c); };

// Skutočné svetlo na scéne: kužeľ dopredu a svetlo za autom (červené, pri cúvaní biele). Sú spoločné pre všetky autá.
// Kým sú zhasnuté, v shaderoch nie sú a nič nestoja. Shadery so svetlami sa pripravia na pozadí pri prvom zapnutí.
export function makeLights(ren, scene, cam) {
  const S = new THREE.SpotLight('#ffe6bd', 0, 0, .62, .85, 1.05), R = new THREE.PointLight('#ff2a10', 0, 9, 1.6), p = V(), q = V(); S.visible = R.visible = false; scene.add(S, S.target, R); let ready = false, busy = null;
  const prepare = () => busy ??= (async () => { S.visible = R.visible = true; svetla.pred?.(true); const w = ren.compileAsync(scene, cam); S.visible = R.visible = false; svetla.pred?.(false); try { await w; } catch { } ready = true; })();
  const svetla = { S, R, prepare, step(A, o) { A.cab.light(o); if (o.on && !ready) prepare(); const v = !!o.on && ready; if (S.visible !== v) S.visible = R.visible = v; if (!v) return;
    const far = o.on > 1, b = A.cab.beam, m = A.cab.g.matrixWorld; S.intensity = far ? 340 : 140; S.distance = far ? 150 : 75; S.angle = far ? .50 : .62; S.position.copy(p.set(b[0], b[1], 0).applyMatrix4(m)); S.target.position.copy(q.set(b[0] + 10, b[1] - (far ? .55 : 1.25), 0).applyMatrix4(m)); S.target.updateMatrixWorld();
    const t = A.cab.tail; R.position.copy(p.set(t[0] - .5, t[1], 0).applyMatrix4(m)); R.color.set(o.rev ? '#fff0d8' : '#ff2a10'); R.intensity = o.rev ? 5 : o.brake ? 3.2 : .7; } }; return svetla;
}
