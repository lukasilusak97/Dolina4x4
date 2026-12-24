// Skalné steny popri cestách a drobnosti na zemi v lese: spadnuté konáre a lístie.
import * as THREE from 'three';
import { Miesta } from './detaily.js';
import { mergeGeometries, mergeVertices } from 'three/addons/utils/BufferGeometryUtils.js';
const { PI, sin, cos, min, max, floor, hypot, abs } = Math, V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z);
let sd = 77; const rnd = () => (sd = (sd * 16807) % 2147483647) / 2147483647, rr = (a, b) => a + (b - a) * rnd();

function block() { // hranatý vrstvený blok, základňa v y = 0, rozmery 1 x 1 x 1
  let g = new THREE.BoxGeometry(1, 1, 1, 5, 6, 4); g.deleteAttribute('uv'); g.deleteAttribute('normal'); g = mergeVertices(g); const p = g.attributes.position, v = V(), layer = Array.from({ length: 7 }, () => [rr(-.07, .07), rr(-.09, .09)]);
  const cuts = Array.from({ length: 9 }, () => { const d = V(rr(-1, 1), rr(-.1, .9), rr(-1, 1)).normalize(); return [d, rr(.44, .60)]; });
  for (let i = 0; i < p.count; i++) { v.fromBufferAttribute(p, i); const l = layer[Math.round((v.y + .5) * 6)], k = 1 - .16 * (v.y + .5); v.x = v.x * k + l[0] + rr(-.035, .035); v.z = v.z * k + l[1] + rr(-.045, .045); v.y += rr(-.035, .035) * (abs(v.y) < .49 ? 1 : 1.6); for (const [d, k] of cuts) { const q = v.dot(d); if (q > k) v.addScaledVector(d, k - q); } p.setXYZ(i, v.x, v.y + .5, v.z); }
  g = g.toNonIndexed(); g.computeVertexNormals(); return g; }

export async function makeCliffs(scene, base, mat, T) {
  const list = await (await fetch(new URL('skaly.json', base))).json(), models = [block(), block(), block()], cells = new Map(), M = new THREE.Matrix4(), Q = new THREE.Quaternion(), E = new THREE.Euler(), grp = new THREE.Group(), solids = [];
  list.forEach((b, i) => { const k = floor((b[0] + 1024) / 192) * 100 + floor((b[2] + 1024) / 192) + (i % 3) * 1e4; (cells.get(k) || cells.set(k, []).get(k)).push(b); });
  for (const [k, l] of cells) { const g = models[floor(k / 1e4)].clone(); g.userData.vzor = floor(k / 1e4); const o = new THREE.InstancedMesh(g, mat, l.length), a = new Float32Array(l.length * 2);
    l.forEach((b, i) => { const [x, y, z, w, h, d, ry, li] = b; M.compose(V(x, y, z), Q.setFromEuler(E.set(0, ry, 0)), V(w * 1.12, h, d * 1.1)); o.setMatrixAt(i, M); a[i * 2] = li; a[i * 2 + 1] = .5; solids.push({ p: [x, y + h * .46, z], h: [w * .45, h * .46, d * .45], ry, zvuk: 3 }); });
    g.setAttribute('aL', new THREE.InstancedBufferAttribute(a, 2)); o.computeBoundingSphere(); o.receiveShadow = true; grp.add(o); }
  scene.add(grp);
  // stromy, ktoré by rástli zo skaly, sa vynechajú
  const H = new Map(); for (const b of list) { const k = floor(b[0] / 8) + ',' + floor(b[2] / 8); (H.get(k) || H.set(k, []).get(k)).push(b); }
  for (let i = 0; i < T.x.length; i++) { const cx = floor(T.x[i] / 8), cz = floor(T.z[i] / 8); out: for (let a = -1; a <= 1; a++) for (let c = -1; c <= 1; c++) for (const b of H.get((cx + a) + ',' + (cz + c)) || []) { const dx = T.x[i] - b[0], dz = T.z[i] - b[2], C = cos(b[6]), S = sin(b[6]); if (abs(dx * C - dz * S) < b[3] * .6 + .2 && abs(dx * S + dz * C) < b[5] * .6 + .2) { T.x[i] = 1e5; break out; } } }
  return { group: grp, solids };
}

/* ---------- konáre a lístie: bunky 6 m okolo kamery ---------- */
const GC = 6, GN = 13, STICK = 3, LEAF = 7; export const LITTER = GC * GN * .5 - 3;
function stick() { const tube = (r, h, u) => { const g = new THREE.CylinderGeometry(r * .35, r, h, 5, 3, true); g.translate(0, h / 2, 0); const p = g.attributes.position, uv = g.attributes.uv, c = []; for (let i = 0; i < p.count; i++) { const y = p.getY(i) / h; p.setX(i, p.getX(i) + sin(y * 4 + u * 9) * .03 * h); uv.setXY(i, uv.getX(i) * .25, uv.getY(i) * 2); c.push(.75, .7, .62); } g.setAttribute('color', new THREE.Float32BufferAttribute(c, 3)); return g; };
  const l = [tube(.026, 1, .3)]; for (let i = 0; i < 4; i++) { const g = tube(.011, rr(.2, .42), rnd()); g.rotateZ((i & 1 ? 1 : -1) * rr(.5, .95)); g.rotateY(rr(-.35, .35)); g.translate(0, .3 + i * .15, 0); l.push(g); } const g = mergeGeometries(l); g.rotateX(PI / 2); g.translate(0, .02, -.5); g.computeVertexNormals(); return g; }
function leafTex() { const n = 512, c = document.createElement('canvas'); c.width = c.height = n; const x = c.getContext('2d');
  for (let i = 0; i < 46; i++) { const r = 215 * Math.sqrt(rnd()), a = rr(0, 6.28), s = rr(12, 21), g = rnd(); x.save(); x.translate(n / 2 + cos(a) * r, n / 2 + sin(a) * r); x.rotate(rr(0, 6.28)); x.scale(1, rr(.55, 1)); x.fillStyle = `rgb(${[150 + g * 70, 108 + g * 62, 62 + g * 26].map(v => v | 0)})`; x.beginPath(); x.moveTo(-s * 1.2, 0); x.quadraticCurveTo(-s * .5, -s, s * .3, -s * .7); x.quadraticCurveTo(s, -s * .3, s * 1.3, 0); x.quadraticCurveTo(s, s * .3, s * .3, s * .7); x.quadraticCurveTo(-s * .5, s, -s * 1.2, 0); x.fill(); x.strokeStyle = 'rgba(70,42,18,.7)'; x.lineWidth = 2; x.beginPath(); x.moveTo(-s * 1.9, 0); x.lineTo(s, 0); x.stroke(); x.restore(); }
  const d = x.getImageData(0, 0, n, n); for (let i = 0; i < d.data.length; i += 4) if (d.data[i + 3] < 8) { d.data[i] = 165; d.data[i + 1] = 118; d.data[i + 2] = 66; d.data[i + 3] = 1; } x.putImageData(d, 0, 0); const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; return t; }

export function makeLitter(scene, world, near, wood) {
  const mS = near(new THREE.MeshLambertMaterial({ map: wood, vertexColors: true, color: '#c9bda8' }), 0, LITTER), mL = near(new THREE.MeshLambertMaterial({ map: leafTex(), alphaTest: .42, alphaToCoverage: true, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }), 0, LITTER);
  const make = (g, m, per) => { const n = GN * GN * per, o = new THREE.InstancedMesh(g, m, n); o.instanceMatrix.setUsage(THREE.DynamicDrawUsage); o.instanceMatrix.array.fill(0); o.a = new THREE.InstancedBufferAttribute(new Float32Array(n * 2), 2).setUsage(THREE.DynamicDrawUsage); g.setAttribute('aL', o.a); o.frustumCulled = false; o.receiveShadow = true; o.per = per; o.mi = new Miesta(n); o.count = 0; for (const q of [o.instanceMatrix, o.a]) q.onUpload(() => { q.clearUpdateRanges(); o.mi.poslane(); }); scene.add(o); return o; };
  const S = make(stick(), mS, STICK), L = make(new THREE.PlaneGeometry(1, 1).rotateX(-PI / 2), mL, LEAF), own = new Array(GN * GN).fill(null), M = new THREE.Matrix4(), Q = new THREE.Quaternion(), Y = new THREE.Quaternion(), UP = V(0, 1), N = V(), P = V(), K = V(), o6 = [0, 0, 0, 0, 0, 0];
  function fill(s, cx, cz) { let a = (cx * 83492791 ^ cz * 29986577) >>> 0 || 1; const r = () => ((a = (a * 48271 % 2147483647) || 7) / 2147483647); r();
    for (const o of [S, L]) o.mi.uvolni(s, k => o.instanceMatrix.array.fill(0, k * 16, k * 16 + 16)); for (const o of [S, L]) for (let i = 0; i < o.per; i++) { const x = (cx + r()) * GC, z = (cz + r()) * GC, u = r(), v = r(), w = r(), ry = r() * 6.28; world.surf(x, z, o6); const road = o6[1], wood = o6[5], h = world.height(x, z);
      const p = o === S ? wood * .75 * (road > .12 ? 0 : 1) : min(1, wood * 1.5 + .06) * (1 - .45 * road) * (1 - o6[0]) * (1 - o6[2]), ok = u < p && h > world.waterAt(x, z) + .1; if (!ok) continue; const k = o.mi.vezmi(s); K.setScalar(ok ? o === S ? .7 + 1.9 * v * v : .8 + .8 * v : 0); if (o === S && ok) K.x = K.y = K.z * (.7 + .5 * w);
      const e = o === S ? .5 : .4; P.set(x, 0, z); if (ok) { const g0 = world.ground(x, z), gx = world.ground(x + e, z) - world.ground(x - e, z), gz = world.ground(x, z + e) - world.ground(x, z - e); N.set(-gx, 2 * e, -gz).normalize(); Q.setFromUnitVectors(UP, N).multiply(Y.setFromAxisAngle(UP, ry)); P.y = g0 + (o === S ? .01 : .025); }
      M.compose(P, Q, K).toArray(o.instanceMatrix.array, k * 16); o.a.array[k * 2] = o6[4]; o.a.array[k * 2 + 1] = o === S ? .45 : .35 + .65 * w; } }
  return { S, L, update(cx, cz, budget) { const a = floor(cx / GC) - (GN >> 1), b = floor(cz / GC) - (GN >> 1); let n = 0; for (let j = 0; j < GN; j++) for (let i = 0; i < GN; i++) { const x = a + i, z = b + j, s = ((z % GN + GN) % GN) * GN + (x % GN + GN) % GN, key = x + ',' + z; if (own[s] === key || n >= budget || !world.fine((x + .5) * GC, (z + .5) * GC)) continue; own[s] = key; fill(s, x, z); n++; }
    if (n) for (const o of [S, L]) o.count = o.mi.posli(o.instanceMatrix, o.a); } };
}
