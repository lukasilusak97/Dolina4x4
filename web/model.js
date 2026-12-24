// 3D model podvozka pre ľubovoľný počet náprav: rebrinový rám, tuhé nápravy, vinuté pružiny, 4 ramená + Panhardova tyč na každej náprave.
// Pohyb počíta Box3D v physics.js, tento súbor kreslí diely a dopočíta ozubené kolesá, kardany a tyče.
// Osi: x dopredu, y hore, z doprava. Kreslí sa v modelových jednotkách, 1 jednotka = spec.k metrov.
import * as THREE from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { NX, DX, DZ, R } from './fyzika.js';
import { derive, hardpoints, points, kingpin, railPath, railY, ARM_LO, ARM_UP, PAN_Y, DRAG_Y } from './podvozky.js';

export const V = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z);
const { PI, sin, cos, abs, min, max, sqrt, hypot, tan, atan } = Math;
const clamp = (v, a, b) => min(b, max(a, v));
const smooth = (a, b, v) => { v = clamp((v - a) / (b - a), 0, 1); return v * v * (3 - 2 * v); };
const N_PIN = 9, N_RING = 37, FINAL = N_RING / N_PIN;    // stály prevod 4,11
const SUN = 24, RINGP = 42, PLAN = 9, LOW = 1 + RINGP / SUN; // redukcia 2,75
const TC = { y: 0.64, fy: 0.56, fz: -0.2, front: 0.24, rear: -0.26 }, THRU_Y = .12; // prídavná prevodovka a výška priebežného hriadeľa nad pastorkom

/* ---------- materiály ---------- */
export function makeMaterials() {
const noise = (() => { // jemná zrnitosť odliatkov a prachu
  const n = 128, c = document.createElement('canvas'); c.width = c.height = n;
  const x = c.getContext('2d'), d = x.createImageData(n, n);
  for (let i = 0; i < n * n; i++) { const v = 150 + Math.random() * 105; d.data.set([v, v, v, 255], i * 4); }
  x.putImageData(d, 0, 0); const t = new THREE.CanvasTexture(c); t.wrapS = t.wrapT = THREE.RepeatWrapping; t.repeat.set(3, 3); return t;
})();
const M = (color, metalness, roughness, o = {}) => new THREE.MeshStandardMaterial({ color, metalness, roughness, ...o });
const cast = o => ({ bumpMap: noise, bumpScale: 0.6, roughnessMap: noise, ...o });
  return {
  frame: M('#24282a', 0.35, 0.55, cast()), axle: M('#2f3436', 0.45, 0.6, cast()), arm: M('#3d4447', 0.6, 0.45),
  steel: M('#b9bdbf', 1, 0.3), dark: M('#5f6568', 0.95, 0.42), chrome: M('#f2f4f5', 1, 0.08),
  gear: M('#a9a49a', 1, 0.28), brass: M('#c79a45', 1, 0.32), blue: M('#3f7fb0', 0.9, 0.34),
  spring: M('#e23a15', 0.15, 0.32), shock: M('#d9dcdd', 0.85, 0.28), shock2: M('#1f4f8c', 0.3, 0.35),
  rubber: M('#1b1c1c', 0, 0.85), tyre: M('#1d1e1e', 0, 0.93, cast()), rim: M('#8d9396', 0.95, 0.36), bush: M('#e8b21f', 0, 0.6),
  alu: M('#a4a9aa', 0.8, 0.5, cast()), lock: M('#ff5a2b', 0.4, 0.35), disc: M('#9ea2a4', 1, 0.36), cal: M('#4b5053', 0.6, 0.5, cast()),
  hazard: M('#e8b21f', 0.1, 0.5), rig: M('#4c5457', 0.5, 0.5),
  glass: new THREE.MeshPhysicalMaterial({ color: '#8fa3a8', metalness: 0.1, roughness: 0.12, transparent: true, opacity: 0.2, depthWrite: false, side: THREE.DoubleSide }),
    solid: M('#43494b', 0.5, 0.58, cast())
  };
}

/* ---------- pomôcky na geometriu ---------- */
const X = V(1), Y = V(0, 1), Z = V(0, 0, 1);
const mv = (g, x = 0, y = 0, z = 0) => g.translate(x, y, z);
const q0 = new THREE.Quaternion();
export const cyl = (p, q, r, r2 = r, n = 18, open = false) => { // valec z p do q
  const d = q.clone().sub(p); let g = new THREE.CylinderGeometry(r2, r, d.length(), n, 1, open); if (n === 6) { g = g.toNonIndexed(); g.computeVertexNormals(); } // šesťhran má ostré hrany
  return mv(g.applyQuaternion(q0.setFromUnitVectors(Y, d.clone().normalize())), (p.x + q.x) / 2, (p.y + q.y) / 2, (p.z + q.z) / 2);
};
export const box = (w, h, d, x, y, z) => mv(new THREE.BoxGeometry(w, h, d), x, y, z);
const lathe = (pts, axis, n = 40) => { // rotačné teleso [polomer, poloha] okolo osi x alebo z
  const g = new THREE.LatheGeometry(pts.map(p => new THREE.Vector2(p[0], p[1])), n);
  return axis === 'z' ? g.rotateX(PI / 2) : axis === 'x' ? g.rotateZ(-PI / 2) : g;
};
const bolt = (p, dir, r = 0.009, h = 0.009) => cyl(p, p.clone().addScaledVector(dir, h), r, r, 6);
const bolts = (n, rad, c, axis, r, h, ph = 0) => Array.from({ length: n }, (_, i) => {
  const a = ph + i / n * 2 * PI, u = axis === 'z' ? V(cos(a) * rad, sin(a) * rad, 0) : V(0, cos(a) * rad, sin(a) * rad);
  return bolt(c.clone().add(u), axis === 'z' ? Z : X, r, h);
});
const extr = (shape, depth, bevel = 0) => new THREE.ExtrudeGeometry(shape, { depth, bevelEnabled: bevel > 0, bevelSize: bevel, bevelThickness: bevel, bevelSegments: 2, curveSegments: 24 });
const poly = pts => new THREE.Shape(pts.map(p => new THREE.Vector2(...p)));

const clean = g => { g = g.index ? g.toNonIndexed() : g; for (const k in g.attributes) if (!['position', 'normal', 'uv'].includes(k)) g.deleteAttribute(k); g.clearGroups?.(); return g; };
const memo = new Map(), shared = (key, f) => { if (!memo.has(key)) { const l = [f()].flat(3).map(clean), g = l.length > 1 ? mergeGeometries(l) : l[0]; g.userData.shared = true; memo.set(key, g); } return memo.get(key); }; // geometria spoločná pre všetky kolesá
const manual = g => { g.matrixAutoUpdate = false; return g; };

/* kužeľové koleso: vrchol kužeľa v počiatku, os +z, zub na +x */
function bevel(N, Rp, Rm, o = {}) {
  const { face = 0.3, twist = 0, bore = Rp * 0.4, back = Rp * 0.35, phase = 0, steps = twist ? 7 : 1 } = o;
  const d = atan(Rp / Rm), mod = 2 * Rp / N, prof = [];
  for (let i = 0; i < N; i++) for (const [u, a] of [[-0.31, -1.1], [-0.12, 0.9], [0.12, 0.9], [0.31, -1.1]]) prof.push([(i + u) / N * 2 * PI, a * mod]);
  const P = (k, j) => { const s = 1 - face * j / steps, [f, a] = prof[k % prof.length], r = s * (Rp + a * cos(d)), t = f + phase + twist * (1 - s); return [r * cos(t), r * sin(t), s * (Rm - a * sin(d))]; };
  const C = (k, r, z) => { const t = prof[k % prof.length][0] + phase; return [r * cos(t), r * sin(t), z]; };
  const v = [], q = (a, b, c, e) => v.push(...a, ...c, ...b, ...a, ...e, ...c), n = prof.length, zb = Rm + back;
  for (let k = 0; k < n; k++) {
    for (let j = 0; j < steps; j++) q(P(k, j), P(k + 1, j), P(k + 1, j + 1), P(k, j + 1));
    const ro = Rp - 0.6 * mod;
    q(P(k + 1, 0), P(k, 0), C(k, ro, zb), C(k + 1, ro, zb));
    q(C(k + 1, ro, zb), C(k, ro, zb), C(k, bore, zb), C(k + 1, bore, zb));
    const f = 1 - face, ri = f * (Rp - 1.15 * mod * cos(d)), zi = f * (Rm + 1.15 * mod * sin(d)), I = k => { const t = prof[k % n][0] + phase + twist * face; return [ri * cos(t), ri * sin(t), zi]; };
    q(P(k, steps), P(k + 1, steps), I(k + 1), I(k)); q(I(k), I(k + 1), C(k + 1, bore, zi), C(k, bore, zi));
  }
  const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.Float32BufferAttribute(v, 3));
  g.setAttribute('uv', new THREE.Float32BufferAttribute(new Float32Array(v.length / 3 * 2), 2)); g.computeVertexNormals(); return g;
}
const gearPts = (N, Rp, inner, phase = 0) => { const m = 2 * Rp / N, s = inner ? -1 : 1, p = [];
  for (let i = 0; i < N; i++) for (const [u, a] of [[-0.31, -1.1], [-0.12, 0.9], [0.12, 0.9], [0.31, -1.1]]) { const t = (i + u) / N * 2 * PI + phase, r = Rp + s * a * m; p.push([r * cos(t), r * sin(t)]); } return p; };
function spur(N, Rp, w, bore, phase = 0) { const s = poly(gearPts(N, Rp, false, phase)); s.holes.push(new THREE.Path().absarc(0, 0, bore, 0, 2 * PI, true)); return extr(s, w).translate(0, 0, -w / 2); }
function ringSpur(N, Rp, w, Ro) { const s = new THREE.Shape().absarc(0, 0, Ro, 0, 2 * PI); s.holes.push(new THREE.Path(gearPts(N, Rp, true).reverse().map(p => new THREE.Vector2(...p)))); return extr(s, w).translate(0, 0, -w / 2); }
const toX = g => g.applyMatrix4(new THREE.Matrix4().makeBasis(Y, Z, X)); // os z -> x, lokálne x -> y
/* vidlica kardanového kĺbu: čap v počiatku, ramená na ±y, náboj smerom -dir */
function yoke(dir, r = .034) {
  const s = poly([[-.052, -.014], [-.03, -.017], [0, -.015], [.012, -.008], [.012, .008], [0, .015], [-.03, .017], [-.052, .014]].map(p => [p[0] * dir, p[1]]).sort(() => 0));
  return [...[-1, 1].map(k => extr(s, .009, .001).rotateX(PI / 2).translate(0, k * r + .0045, 0)), cyl(V(-.062 * dir), V(-.048 * dir), .03, r + .006), ...[-1, 1].map(k => cyl(V(0, k * (r - .008)), V(0, k * (r + .009)), .0125))];
}

function soft(m, w) { // pneumatika sa vo vertexovom shaderi oprie o zem a vydúva sa do strán
  m.customProgramCacheKey = () => 'tyre';
  m.onBeforeCompile = m.userData.makka = sh => { Object.assign(sh.uniforms, w);
    sh.vertexShader = 'uniform float uG[' + 3 * NX + ']; uniform vec3 uC, uX, uY, uZ; uniform mat4 uP;\n' + sh.vertexShader.replace('#include <begin_vertex>', `#include <begin_vertex>
    { mat4 mm = uP * modelMatrix; vec3 d = (mm * vec4(transformed, 1.)).xyz - uC; vec3 l = vec3(dot(d, uX), dot(d, uY), dot(d, uZ)); float r = length(l.xy);
      if (l.y < 0. && r > .23) { vec2 t = l.xy / r * ${R + .001}; float fx = clamp(t.x / ${DX} + ${(NX - 1) / 2}., 0., ${NX - 1}.001), fz = clamp(l.z / ${DZ.toFixed(2)} + 1., 0., 1.999);
        int i = int(min(fx, ${NX - 2}.)), j = int(fz); float a = fx - float(i), b = fz - float(j); int k = j * ${NX} + i;
        float g = mix(mix(uG[k], uG[k + 1], a), mix(uG[k + ${NX}], uG[k + ${NX + 1}], a), b);
        float pen = clamp(g - (uC + uX * t.x + uY * t.y + uZ * l.z).y, 0., .15), h = smoothstep(.23, .395, r), q = clamp((r - .24) / .16, 0., 1.);
        transformed += transpose(mat3(mm)) * (uY * pen * h + uZ * sign(l.z) * smoothstep(.08, .13, abs(l.z)) * pen * 1.5 * q * (1. - q) * 2.); } }`); };
  return m;
}

const INNER = new Set(['ring', 'pinion', 'carrier', 'spider', 'side', 'locker', 'planet', 'chain', 'collar', 'thru']);

/* ---------- PODVOZOK ---------- */
// spec: položka z PODVOZKY, parent: skupina, do ktorej sa kreslí, mat: makeMaterials(), S: stav ovládania { st, tc, lf, lr }, createCar: fyzika
export function buildChassis({ spec, parent, mat, S, createCar, b3 }) {
  const D = derive(spec), { n } = D, ZS = D.zs, KING = D.king, TRACK = D.track, PIT_Y = D.pitY, big = D.k > 1.3;
  const pick = [], root = new THREE.Group(); parent.add(root); // pick: všetko, na čo sa dá ťuknúť
  function part(to, ...defs) { // spojí geometrie s rovnakým materiálom do jedného objektu
    const grp = new THREE.Group(), by = new Map();
    for (const [geo, m, key] of defs) { const k = m.uuid + key; if (!by.has(k)) by.set(k, { m, key, l: [] }); by.get(k).l.push(...[geo].flat(3).map(clean)); }
    for (const { m, key, l } of by.values()) {
      const me = new THREE.Mesh(l.length > 1 ? mergeGeometries(l) : l[0], m); me.userData.key = key; me.castShadow = m !== mat.glass; me.receiveShadow = true; grp.add(me); pick.push(me);
    }
    to.add(grp); return grp;
  }
  const stat = new Map(); // diely, ktoré sa voči svojej skupine nehýbu, sa na konci spoja podľa materiálu, aby bolo menej vykresľovacích volaní
  const fixed = (to, ...defs) => { if (!stat.has(to)) stat.set(to, []); stat.get(to).push(...defs); };

  /* ---------- RÁM ---------- */
  const body = manual(new THREE.Group()); root.add(body);
  {
    const rp = railPath(D), path = new THREE.CatmullRomCurve3(rp.map(p => V(p[0], p[1])), false, 'centripetal'), ry = x => railY(D, x), N = 80 + 24 * (n - 2);
    const top = [], bot = []; const P = path.getSpacedPoints(N);
    P.forEach((p, i) => { const t = path.getTangentAt(i / N), h = 0.052 - 0.012 * (smooth(D.F + .05, D.F + .5, p.x) + smooth(D.B + .05, D.B + .5, -p.x)); top.push([p.x + t.y * h, p.y - t.x * h]); bot.push([p.x - t.y * h, p.y + t.x * h]); });
    const rail = extr(poly([...top, ...bot.reverse()]), 0.052, 0.004), F = mat.frame, fr = [], st = [], bumps = [];
    const K = spec.kab, mx = K ? K.nastavba : [.55, -.45, D.F + .2, -D.B - .32], my = x => (abs(x) > .6 ? .845 : .665);
    for (const s of [-1, 1]) {
      fr.push(rail.clone().translate(0, 0, s * ZS - 0.026));
      if (K) for (const [x, y] of K.uloz) { const r = ry(x); // uloženie kabíny na ráme: konzola a gumový silentblok
        fr.push(box(.08, .012, .15, x, y - .044, s * (ZS + .085)), extr(poly([[0, r - .035], [.11, y - .05], [0, y - .05]]), .010).rotateY(-s * PI / 2).translate(x + s * .005, 0, s * (ZS + .026)), box(.07, max(.02, y - .04 - r + .04), .012, x, (y - .04 + r - .04) / 2, s * (ZS + .032)));
      }
      for (const x of mx) { const y = my(x); // držiaky karosérie
        fr.push(box(.09, .012, .12, x, y + .02, s * (ZS + .08)), box(.012, .05, .1, x, y - .005, s * (ZS + .07)));
      }
      for (const { x: a, sx } of D.axles) {
        const bx = a - sx * .68, ux = a - sx * .58, zu = s * (ZS - .09), yb = ry(bx) - .025, yu = max(.71, ry(ux) - .02);
        fr.push(cyl(V(a, .775, s * ZS), V(a, .812, s * ZS), .078, .078, 28), cyl(V(a, .74, s * ZS), V(a, .78, s * ZS), .036, .036)); // horná miska pružiny
        for (const dz of [-.034, .034]) fr.push(extr(poly([[-.07, yb], [-.034, ARM_LO + .01], [-.025, ARM_LO - .022], [0, ARM_LO - .032], [.025, ARM_LO - .022], [.034, ARM_LO + .01], [.07, yb]]), .008).translate(bx, 0, s * ZS + dz - .004)); // držiak spodného ramena
        fr.push(box(.05, yb - .515 + .005, .062, bx, (yb + .505) / 2, s * ZS)); // výstuha držiaka
        const dx = -sx * .28, tight = D.axles.some(o => o.x !== a && abs(o.x - bx) < .6) ? .4 : 1; fr.push(cyl(V(bx - sx * .02, ARM_LO + .085, s * ZS), V(bx + dx * tight, ry(bx + dx * tight) - .03, s * ZS), .015)); // vzpera
        for (const dz of [-.03, .03]) fr.push(box(.06, yu - .555, .007, ux, (yu + .555) / 2, zu + dz)); fr.push(box(.06, .012, .1, ux, yu, zu + s * .03), box(.05, yu - .66, .054, ux, (yu + .66) / 2, zu));
        fr.push(box(.05, .2, .03, a - sx * .16, .92, s * (ZS + .03)), box(.05, .03, .07, a - sx * .16, 1.0, s * (ZS + .055))); // veža tlmiča
        st.push(cyl(V(bx, ARM_LO, s * ZS - .045), V(bx, ARM_LO, s * ZS + .045), .011, .011, 6), cyl(V(ux, ARM_UP, zu - .04), V(ux, ARM_UP, zu + .04), .01, .01, 6));
        bumps.push(lathe([[0, .64], [.018, .645], [.026, .665], [.021, .685], [.03, .705], [.024, .725], [.032, .745], [0, .745]], 'y', 20).translate(a, 0, s * ZS));
      }
    }
    const cross = [K && big ? [D.F + .53, .80, .034] : [D.F + .48, .81, .034], ...(K && !K.mot ? [] : [[D.hf - .25, .85, .024]]), [.48 - D.hr, .74, .03], [-D.B - .25, .845, .026]];
    if (D.F > D.hf) cross.push([(D.F + D.hf) / 2 + .02, .86, .026]); if (D.B > D.hr) cross.push([-(D.B + D.hr) / 2 - .02, .86, .026]);
    for (const [x, y, r] of cross) fr.push(cyl(V(x, y, -ZS), V(x, y, ZS), r, r, 22));
    const gz = ZS - .02; fr.push(box(.07, .045, 2 * gz, -.18, .555, 0), box(.07, .1, .02, -.18, .6, gz), box(.07, .1, .02, -.18, .6, -gz), box(.06, .03, .09, -.18, .59, 0)); // priečka prevodovky
    const ends = [...(K && big ? [] : [[1, D.F + .64]]), [-1, -D.B - .64]], bw = 2 * (TRACK - .18);
    for (const [sx, x] of ends) fr.push(extr(poly([[-.04, -.065], [.035, -.065], [.05, -.03], [.05, .04], [.03, .06], [-.04, .06]].map(p => [p[0] * sx, p[1]])), bw, .004).translate(x, .81, -bw / 2)); // nárazníky
    for (const { x, sx } of D.axles) { const pz = -sx * (ZS - .02); fr.push(box(.012, .19, .09, x + sx * .08, .73, pz), box(.012, .19, .09, x + sx * .125, .73, pz), box(.06, .012, .09, x + sx * .1, .815, pz)); } // držiak Panhardovej tyče
    const hooks = ends.flatMap(([sx, x]) => [-1, 1].map(s => mv(new THREE.TorusGeometry(.034, .011, 10, 24), x + sx * .09, .80, s * (ZS - .02))));
    const mounts = [-1, 1].flatMap(s => mx.map(x => cyl(V(x, my(x) + .026, s * (ZS + .09)), V(x, my(x) + .062, s * (ZS + .09)), .032, .028)).concat((K ? K.uloz : []).flatMap(([x, y]) => [cyl(V(x, y - .038, s * (ZS + .10)), V(x, y - .002, s * (ZS + .10)), .034, .030), cyl(V(x, y - .062, s * (ZS + .10)), V(x, y - .050, s * (ZS + .10)), .026)])));
    const gb = D.steered.flatMap((a, q) => { const x = D.axles[a].x + .36, z = .06 - ZS; return [box(.13, .11, .085, x, .76, z + .025), cyl(V(x, .70, z), V(x, PIT_Y + .007, z), .03), ...(q ? [] : [K ? cyl(V(...K.stlp[1]).lerp(V(x, .76, z + .025), .6), V(...K.stlp[1]), .026, .022) : cyl(V(x - .07, .79, z + .025), V(x - .14, .80, z + .025), .024)])]; }); // prevodka riadenia, na druhej náprave ložisko prevodovej páky
    fixed(body, [fr, F, 'frame'], [hooks, mat.lock, 'frame'], [mounts, mat.rubber, 'frame'], [bumps, mat.bush, 'bump'], [st, mat.steel, 'frame'], [gb, mat.alu, 'box']);
  }

  /* ---------- PREVODOVKA A PRÍDAVNÁ PREVODOVKA ---------- */
  {
    const bs = spec.kab && big ? .70 : 1, gs = spec.kab?.mot || 0, /* bs: zvon spojky nákladiaka má skutočný priemer, vedľa neho ide tyč na druhú riadenú nápravu */ sh = l => (l.flat ? l.flat(9) : [l]).map(q => q.translate(gs, 0, 0)), g = [], c = (a, b, r, r2) => g.push(cyl(V(a, TC.y), V(b, TC.y), r, r2, 36));
    c(gs ? .25 : .13, .42, .085, .095); c(.42, .60, .095, .105 * (bs < 1 ? .72 : 1)); g.push(lathe([[.105, .60], [.12, .62], [.175, .74], [.185, .78], [.185, .80], [.172, .80], [.165, .75], [.1, .63]], 'x', 44).scale(1, bs, bs).translate(0, TC.y, 0));
    for (let i = 0; i < 9; i++) { const a = i / 9 * 2 * PI; g.push(box(gs ? .32 : .44, .012, .008, gs ? .42 : .36, .092, 0).rotateX(a).translate(0, TC.y, 0)); }
    g.push(box(.2, .03, .12, .36, TC.y + .1, 0), cyl(V(.3, TC.y + .1), V(.3, TC.y + .15), .03, .024));
    fixed(body, [sh(g), mat.alu, 'gearbox'], [sh([...bolts(12, .178 * bs, V(.80, TC.y, 0), 'x', .008, .006), ...bolts(10, .095, V(.418, TC.y, 0), 'x', .006, .008)]), mat.steel, 'gearbox'],
      ...spec.kab ? [] : [[[cyl(V(.3, TC.y + .14), V(.26, TC.y + .34), .008), mv(new THREE.SphereGeometry(.024, 20, 14), .26, TC.y + .35, 0)], mat.dark, 'gearbox']]);
    // skriňa: obrys okolo dvoch reťazových kolies
    const oval = grow => { const a = V(0, TC.y), b = V(-TC.fz, TC.fy), an = Math.atan2(b.y - a.y, b.x - a.x), s = new THREE.Shape(); s.absarc(0, TC.y, .095 + grow, an + PI / 2, an + 1.5 * PI); s.absarc(b.x, b.y, .08 + grow, an - PI / 2, an + PI / 2); s.closePath(); return s; };
    const oriented = (g, x) => g.applyMatrix4(new THREE.Matrix4().makeBasis(V(0, 0, -1), Y, X)).translate(x, 0, 0); // shape x -> -z
    const shell = oval(0); shell.holes.push(new THREE.Path(oval(-.008).getPoints(24).reverse()));
    fixed(body, [[oriented(extr(shell, .115), .0), oriented(extr(oval(0), .006), .115), oriented(extr(oval(0), .006), -.006), cyl(V(-.006, TC.y), V(-.2, TC.y), .055, .04, 28, true), cyl(V(.12, TC.fy, TC.fz), V(.18, TC.fy, TC.fz), .042, .036, 28, true)], mat.glass, 'tcase'],
      [[oriented(extr((() => { const s = oval(.012); s.holes.push(new THREE.Path(oval(0).getPoints(24).reverse())); return s; })(), .012), .05), ...bolts(6, .101, V(.045, TC.y, 0), 'x', .006, .022, 2.2)], mat.alu, 'tcase'],
      [toX(ringSpur(RINGP, .063, .03, .076)).translate(.092, TC.y, 0), mat.dark, 'planet']);
  }
  const spinX = (y, z, ...defs) => { const g = part(body, ...defs); g.position.set(0, y, z); return g; };
  const fly = spinX(TC.y, 0, [cyl(V(.755), V(.785), .135, .135, 48), mat.dark, 'gearbox'], [toX(spur(96, .146, .014, .13)).translate(.77, 0, 0), mat.steel, 'gearbox'], [bolts(6, .04, V(.785), 'x', .01, .01), mat.steel, 'gearbox'], [cyl(V(.785), V(.80), .02), mat.brass, 'gearbox']);
  fly.position.x = spec.kab?.mot || 0; if (spec.kab && big) fly.scale.set(1, .70, .70);
  // motor s prevodovkou je pod kabínou, do prídavnej prevodovky ide krátky hriadeľ s dvoma kĺbmi
  const jack = spec.kab?.mot ? spinX(TC.y, 0, [[cyl(V(.23), V(spec.kab.mot + .15), .021, .021, 24), cyl(V(.115), V(.15), .036, .036, 24), cyl(V(spec.kab.mot + .225), V(spec.kab.mot + .26), .036, .036, 24)], mat.dark, 'gearbox'], [[...yoke(1).map(q => q.translate(.15, 0, 0)), ...yoke(-1).map(q => q.translate(.23, 0, 0)), ...yoke(1).map(q => q.translate(spec.kab.mot + .15, 0, 0)), ...yoke(-1).map(q => q.translate(spec.kab.mot + .225, 0, 0))], mat.steel, 'gearbox']) : null;
  const sunG = spinX(TC.y, 0, [toX(spur(SUN, .036, .028, .016)).translate(.092, 0, 0), mat.gear, 'planet'], [cyl(V(.07), V(.2), .016), mat.steel, 'planet']);
  const planC = spinX(TC.y, 0, [[cyl(V(.071), V(.076), .06, .06, 32)], mat.dark, 'planet'], [[0, 1, 2].map(i => cyl(V(.07, cos(i * 2 * PI / 3) * .0495, sin(i * 2 * PI / 3) * .0495), V(.112, cos(i * 2 * PI / 3) * .0495, sin(i * 2 * PI / 3) * .0495), .006)), mat.steel, 'planet']);
  const plans = [0, 1, 2].map(i => { const g = part(planC, [toX(spur(PLAN, .0135, .026, .006)).translate(.092, 0, 0), mat.brass, 'planet']), a = i * 2 * PI / 3; g.position.set(0, cos(a) * .0495, sin(a) * .0495); return g; });
  const outR = manual(part(body, [[cyl(V(-.23), V(.068), .017), cyl(V(-.24), V(-.2), .03)], mat.steel, 'tcase'], [yoke(-1).map(g => g.translate(TC.rear, 0, 0)), mat.dark, 'ujoint']));
  const sprA = spinX(TC.y, 0, [toX(spur(26, .055, .022, .02)).translate(.03, 0, 0), mat.gear, 'chain']);
  const outF = manual(part(body, [[toX(spur(26, .055, .022, .018)).translate(.03, 0, 0)], mat.gear, 'chain'], [[cyl(V(.0), V(.21), .018), cyl(V(.18), V(.22), .03)], mat.steel, 'tcase'], [yoke(1).map(g => g.translate(TC.front, 0, 0)), mat.dark, 'ujoint']));
  const col4 = spinX(TC.y, 0, [toX(spur(20, .029, .014, .018)), mat.lock, 'collar']);
  const colL = spinX(TC.y, 0, [toX(spur(20, .026, .012, .017)), mat.blue, 'collar']);
  const CH = 44, chain = new THREE.InstancedMesh(new THREE.BoxGeometry(.017, .008, .02), mat.dark, CH); chain.userData.key = 'chain'; body.add(chain); pick.push(chain);
  const chainLen = (() => { const d = hypot(TC.fz, TC.fy - TC.y); return { d, r: .058, L: 2 * d + 2 * PI * .058, a: Math.atan2(TC.fy - TC.y, TC.fz) }; })();

  const crossG = (parent, r = .034) => manual(part(parent, [[cyl(V(0, -r), V(0, r), .0085), cyl(V(0, 0, -r), V(0, 0, r), .0085), mv(new THREE.SphereGeometry(.014, 14, 10))], mat.steel, 'ujoint']));

  /* ---------- KOLESO ---------- */
  const wheelParts = [], uP = { value: new THREE.Matrix4() };
  function wheel(parent, side) {
    const g = new THREE.Group(); parent.add(g); wheelParts.push(g); const u = g.uni = { uP, uG: { value: new Float32Array(3 * NX).fill(-9) }, uC: { value: V() }, uX: { value: V(1) }, uY: { value: V(0, 1) }, uZ: { value: V(0, 0, 1) } }; const w = .14, o = .02;
    const prof = [[.222, -.118], [.232, -.128], [.27, -.142], [.33, -.146], [.375, -.138], [.398, -.122], [.404, -.09], [.406, 0], [.404, .09], [.398, .122], [.375, .138], [.33, .146], [.27, .142], [.232, .128], [.222, .118]];
    const treadG = k => shared(k, () => {
      const treads = { mt: [], at: [], ht: [] };
      const lug = (to, l, h, d, z, ang, tw, r = .408) => to.push(box(h, l, d, 0, 0, 0).rotateX(tw).translate(r, 0, z).rotateZ(ang));
      for (let i = 0; i < 26; i++) { const a = i / 26 * 2 * PI, b = a + PI / 26, t = treads.mt; // MT: veľké bloky, široké medzery
        lug(t, .052, .026, .046, .118, a, 0, .4); lug(t, .052, .026, .046, -.118, b, 0, .4);
        lug(t, .05, .03, .038, .062, b, .35); lug(t, .05, .03, .038, -.062, a, .35); lug(t, .046, .03, .036, 0.012, a, -.4); lug(t, .046, .03, .036, -0.012, b, -.4);
        for (const s of [-1, 1]) t.push(box(.05, .03, .014, .375, 0, s * .139).rotateZ(s > 0 ? a : b)); }
      for (let i = 0; i < 40; i++) { const a = i / 40 * 2 * PI, b = a + PI / 40, t = treads.at; // AT: menšie bloky hustejšie pri sebe
        lug(t, .046, .022, .044, .114, a, 0, .403); lug(t, .046, .022, .044, -.114, b, 0, .403); lug(t, .048, .024, .036, .068, b, .25, .411); lug(t, .048, .024, .036, -.068, a, -.25, .411); lug(t, .044, .024, .044, .02, a, -.3, .411); lug(t, .044, .024, .044, -.024, b, .3, .411); }
      for (const [z, d, r] of [[-.112, .040, .416], [-.056, .044, .4225], [0, .044, .423], [.056, .044, .4225], [.112, .040, .416]]) treads.ht.push(lathe([[.4, z - d / 2], [r, z - d / 2 + .002], [r, z + d / 2 - .002], [.4, z + d / 2]], 'z', 96)); // HT: súvislé rebrá
      return treads[k]; });
    const rimG = k => shared(k + side + big, () => {
      const rim = [lathe([[.232, -.122], [.226, -.112], [.205, -.104], [.2, -.05], [.186, -.02], [.186, .03], [.2, .06], [.206, .104], [.226, .112], [.236, .122], [.228, .124], [.2, .11], [.194, .062], [.18, .032], [.18, -.02], [.194, -.05], [.2, -.106], [.222, -.12]], 'z', 60)];
      const holes = new THREE.Shape().absarc(0, 0, .184, 0, 2 * PI); // disk s ôsmimi okrúhlymi otvormi
      for (let i = 0; i < 8; i++) holes.holes.push(new THREE.Path().absarc(cos(i * PI / 4) * .136, sin(i * PI / 4) * .136, .034, 0, 2 * PI, true));
      holes.holes.push(new THREE.Path().absarc(0, 0, .042, 0, 2 * PI, true));
      rim.push(extr(holes, .008, .002).translate(0, 0, side * o - .004));
      const bead = lathe([[.2, .118], [.238, .118], [.24, .128], [.2, .128]], 'z', 60); if (side < 0) bead.scale(1, 1, 1).rotateY(PI);
      const zz = side * (o + .006), dir = V(0, 0, side);
      const nuts = Array.from({ length: big ? 10 : 5 }, (_, i, t = i * PI * (big ? .2 : .4), p = big ? .086 : .062) => bolt(V(cos(t) * p, sin(t) * p, zz), dir, big ? .0095 : .012, big ? .016 : .022));
      const bb = Array.from({ length: 20 }, (_, i) => bolt(V(cos(i * PI / 10) * .222, sin(i * PI / 10) * .222, side * .128), dir, .006, .006));
      return { rim, bead, nuts: [...nuts, ...bb] }[k]; });
    const rubber = soft(mat.tyre.clone(), u); rubber.name = 'pneu'; g.treads = Object.fromEntries(['mt', 'at', 'ht'].map(k => [k, part(g, [treadG(k), rubber, 'wheel'])]));
    fixed(g, [shared('carcass', () => lathe(prof, 'z', 72)), rubber, 'wheel'], [rimG('rim'), mat.rim, 'wheel'], [rimG('bead'), mat.dark, 'wheel'], [rimG('nuts'), mat.steel, 'wheel']);
    // nápis na boku pneumatiky
    const c = document.createElement('canvas'); c.width = 2048; c.height = 64; const x = c.getContext('2d'); x.fillStyle = '#d8d8d2'; x.font = '600 50px Saira,Arial'; x.textBaseline = 'middle';
    ['TERÉN ' + D.name.replace('×', 'x'), D.tyre].forEach((t, i) => { x.fillText(t, 120 + i * 1024, 34); });
    const tx = new THREE.CanvasTexture(c); tx.colorSpace = THREE.SRGBColorSpace; tx.anisotropy = 4;
    const rg = new THREE.RingGeometry(.285, .325, 96, 1), uv = rg.attributes.uv, p = rg.attributes.position;
    for (let i = 0; i < p.count; i++) uv.setXY(i, 1 - (i % 97) / 96, hypot(p.getX(i), p.getY(i)) > .3 ? 1 : 0);
    const let_ = new THREE.Mesh(rg, soft(new THREE.MeshStandardMaterial({ map: tx, transparent: true, roughness: .8, polygonOffset: true, polygonOffsetFactor: -2 }), u));
    if (side < 0) let_.rotation.y = PI; let_.position.z = side * .1475; g.add(let_);
    return g;
  }

  /* ---------- NÁPRAVY ---------- */
  function makeAxle(ai) { // front: riadená náprava, thru: priebežná náprava s horným hriadeľom, ktorý vedie pohon ďalej
    const { x: xa, sx, steer, thru } = D.axles[ai], front = !!steer, zd = sx > 0 ? D.dz : 0, rs = (sx > 0 ? -1 : 1) * (thru ? -1 : 1), A = { i: ai, front, sx, zd, rs, thru, x: xa, th: [0, 0], thp: 0, lock: 0 };
    const g = A.g = manual(new THREE.Group()); root.add(g);
    const vv = q => q.map(p => V(...p)), P0 = points(D, ai), pts = { low: s => vv(P0.low(s)), up: s => vv(P0.up(s)), pan: vv(P0.pan), shock: s => vv(P0.shock(s)) }, zu = ZS - .09, zp = ZS - .06, end = front ? KING - .08 : TRACK - .135, tubes = [], br = [], st = [];
    tubes.push(cyl(V(0, 0, -end), V(0, 0, zd - .135), .041, .041, 28, true), cyl(V(0, 0, zd + .135), V(0, 0, end), .041, .041, 28, true));
    for (const s of [-1, 1]) {
      br.push(cyl(V(0, .04, s * ZS), V(0, .055, s * ZS), .08, .08, 28), cyl(V(0, .055, s * ZS), V(0, .085, s * ZS), .034, .03), box(.07, .05, .07, 0, .02, s * ZS));
      for (const dz of [-.034, .034]) br.push(box(.115, .062, .008, -sx * .062, ARM_LO - R, s * ZS + dz));
      for (const dz of [-.03, .03]) br.push(box(.06, .17, .007, -sx * .02, .105, s * zu + dz));
      br.push(box(.1, .045, .012, -sx * .075, -.03, s * (ZS + .06)));
      st.push(cyl(V(-sx * .085, ARM_LO - R, s * ZS - .046), V(-sx * .085, ARM_LO - R, s * ZS + .046), .011, .011, 6), cyl(V(-sx * .02, ARM_UP - R, s * zu - .042), V(-sx * .02, ARM_UP - R, s * zu + .042), .01, .01, 6));
      st.push(cyl(V(-sx * .115, -.035, s * (ZS + .05)), V(-sx * .115, -.035, s * (ZS + .125)), .009));
    }
    br.push(box(.012, .24, .06, sx * .075, .115, sx * zp), box(.012, .24, .06, sx * .125, .115, sx * zp), box(.13, .03, .06, sx * .065, .015, sx * zp));
    st.push(cyl(V(sx * .06, PAN_Y, sx * zp), V(sx * .14, PAN_Y, sx * zp), .01, .01, 6));
    // skriňa diferenciálu
    const hs = [lathe([[.043, -.15], [.05, -.13], [.085, -.105], [.122, -.075], [.134, -.05], [.134, .05], [.122, .075], [.085, .105], [.05, .13], [.043, .15]], 'z', 48).translate(0, 0, zd),
      lathe([[.082, .1], [.06, .15], [.05, .2], [.046, .245]], 'x', 32).scale(-sx, 1, 1).translate(0, 0, zd)];
    if (sx > 0) hs[1].index.array.reverse();
    const rimr = [lathe([[.036, .245], [.052, .245], [.052, .258], [.036, .258]], 'x', 32).applyMatrix4(new THREE.Matrix4().makeRotationY(sx > 0 ? PI : 0)).translate(0, 0, zd)];
    const cover = new THREE.TorusGeometry(.118, .008, 10, 48).rotateY(PI / 2).translate(sx * .07, 0, zd);
    fixed(g, [[tubes, br], mat.axle, 'axle'], [st, mat.steel, 'axle'], [hs, mat.glass, 'house'], [[rimr, cover], mat.axle, 'house'],
      [Array.from({ length: 10 }, (_, i) => { const a = i * PI / 5 + .3; return bolt(V(sx * .074, sin(a) * .118, zd + cos(a) * .118), V(sx), .009, .012); }), mat.steel, 'house']);
    // vnútro diferenciálu
    const Dg = A.D = new THREE.Group(); Dg.position.z = zd; g.add(Dg);
    const flip = m => rs < 0 ? m.applyMatrix4(new THREE.Matrix4().makeRotationX(PI)) : m, Rg = .1, Rp = Rg / FINAL, tw = .24;
    A.car = part(Dg, [flip(bevel(N_RING, Rg, Rp, { face: .3, twist: tw, bore: .064, back: .02 })), mat.gear, 'ring'],
      [[cyl(V(0, 0, rs * .046), V(0, 0, rs * .054), .088, .088, 40), cyl(V(0, 0, -rs * .046), V(0, 0, -rs * .054), .054, .054, 32), cyl(V(0, 0, .054), V(0, 0, .085), .032), cyl(V(0, 0, -.054), V(0, 0, -.085), .032), ...[PI / 4, 3 * PI / 4, 5 * PI / 4, 7 * PI / 4].map(a => cyl(V(cos(a) * .049, sin(a) * .049, -.048), V(cos(a) * .049, sin(a) * .049, .048), .0062))], mat.blue, 'carrier'],
      [[...bolts(10, .076, V(0, 0, rs > 0 ? .054 : -.06), 'z', .006, .006), cyl(V(-.06), V(.06), .0065)], mat.steel, 'carrier']);
    const SG = 16, SP = 10, r1 = .034, r2 = r1 * SP / SG; A.kSp = SG / SP;
    A.sp = [1, -1].map(k => { const o = new THREE.Group(); A.car.add(o); part(o, [bevel(SP, r2, r1, { face: .42, bore: .0066, back: .009, phase: PI / SP }).applyMatrix4(new THREE.Matrix4().makeBasis(V(0, 0, 1), V(0, -k, 0), V(k))), mat.brass, 'spider']); return o; });
    const inEnd = front ? KING : TRACK - .06;
    A.side = [-1, 1].map(s => { const b = bevel(SG, r1, r2, { face: .42, bore: .015, back: .012 }); if (s < 0) b.rotateX(PI);
      return part(Dg, [b, mat.gear, 'side'], [[cyl(V(0, 0, s * .02), V(0, 0, s * inEnd - zd - (front ? s * .05 : 0)), .0165)], mat.steel, 'shaft']); });
    A.dog = part(Dg, [spur(18, .024, .018, .0165), mat.lock, 'locker'], [cyl(V(0, 0, -.004), V(0, 0, .004), .03, .03, 28), mat.lock, 'locker']);
    const pinTooth = sx > 0 ? 0 : PI / N_PIN;
    A.pin = part(Dg, [bevel(N_PIN, Rp, Rg, { face: .3, twist: -tw * FINAL, bore: .01, back: .006, phase: pinTooth }).applyMatrix4(new THREE.Matrix4().makeBasis(V(0, 0, rs), V(-sx).cross(V(0, 0, rs)), V(-sx))), mat.brass, 'pinion'],
      [[cyl(V(-sx * .105), V(-sx * .27), .016), cyl(V(-sx * .235), V(-sx * .255), .034)], mat.steel, 'pinion'], [[cyl(V(-sx * .125), V(-sx * .145), .034, .03, 28), cyl(V(-sx * .2), V(-sx * .215), .032, .034, 28)], mat.dark, 'pinion'],
      ...(thru ? [[toX(spur(26, THRU_Y / 2, .026, .014)).translate(-sx * .225, 0, 0), mat.gear, 'thru']] : [[yoke(-sx).map(m => m.translate(-sx * .30, 0, 0)), mat.dark, 'ujoint']]));
    // vidlica je na opačnej strane čapu, než je pastorok
    A.pivot = V(-sx * .30, thru ? THRU_Y : 0, zd);
    if (thru) { // horný hriadeľ: poháňa pastorok cez dvojicu ozubených kolies a pokračuje k ďalšej náprave
      A.thr = part(Dg, [[cyl(V(-sx * .25), V(sx * .13), .0135), cyl(V(-sx * .235), V(-sx * .255), .03)], mat.steel, 'thru'], [toX(spur(26, THRU_Y / 2, .026, .013, PI / 26)).translate(-sx * .225, 0, 0), mat.brass, 'thru'], [yoke(-sx).map(m => m.translate(-sx * .30, 0, 0)), mat.dark, 'ujoint']); A.thr.position.y = THRU_Y;
      A.out = V(sx * .17, THRU_Y, zd); A.outY = manual(part(g, [yoke(sx).map(m => m.translate(sx * .17, 0, 0)), mat.dark, 'ujoint']));
      const ov = q => { const s = new THREE.Shape(); s.absarc(0, THRU_Y, .068 + q, 0, PI); s.absarc(0, 0, .068 + q, PI, 2 * PI); s.closePath(); return s; }, sh = ov(0); sh.holes.push(new THREE.Path(ov(-.006).getPoints(20).reverse()));
      const c = (o, w, x) => extr(o, w).applyMatrix4(new THREE.Matrix4().makeBasis(V(0, 0, -1), Y, X)).translate(x, 0, zd), x0 = -sx * .225 - .024;
      fixed(g, [[c(sh, .048, x0), c(ov(0), .005, x0 - .005), c(ov(0), .005, x0 + .048), cyl(V(-sx * .195, THRU_Y, zd), V(sx * .105, THRU_Y, zd), .027, .027, 28, true)], mat.glass, 'house']);
    }
    // konce nápravy
    A.kn = []; A.hub = []; A.wh = [];
    [-1, 1].forEach((s, i) => {
      let K;
      if (front) {
        const ax = V(...kingpin(s)); A.kax ??= []; A.kax[i] = ax; const u = ax.clone().multiplyScalar(.088), d = ax.clone().multiplyScalar(-.088), c = V(0, 0, s * KING);
        const cy = new THREE.TorusGeometry(.088, .02, 12, 28, PI).rotateZ(PI / 2).rotateY(s > 0 ? -PI / 2 : PI / 2).rotateY(PI); // vidlica nápravy
        fixed(g, [[cy.translate(0, 0, s * KING), cyl(V(0, 0, s * (KING - .105)), V(0, 0, s * (KING - .07)), .05, .046)], mat.axle, 'axle'],
          [[mv(new THREE.SphereGeometry(.023, 18, 12), u.x, u.y, c.z + u.z), mv(new THREE.SphereGeometry(.025, 18, 12), d.x, d.y, c.z + d.z)], mat.steel, 'knuckle']);
        K = manual(new THREE.Group()); g.add(K);
        const kn = [cyl(V(u.x, u.y + .018, u.z + s * .004), V(.0, .045, s * .055), .022, .026), cyl(V(d.x, d.y - .018, d.z + s * .002), V(0, -.045, s * .055), .024, .026), lathe([[.032, .04], [.06, .04], [.06, .062], [.032, .062]], 'z', 30).scale(1, 1, 1)];
        if (s < 0) kn[2].rotateY(PI);
        kn.push(cyl(V(.02, .05, s * .05), V(.19, .055, s * .012), .018, .014)); if (s > 0) kn.push(cyl(V(.02, .085, s * .0), V(.12, .12, -.06), .017, .016), cyl(V(.12, .12, -.06), V(.19, DRAG_Y, -.06), .016, .013));
        fixed(K, [kn, mat.cal, 'knuckle'], [[mv(new THREE.SphereGeometry(.017, 14, 10), .19, .055, s * .012), ...(s > 0 ? [mv(new THREE.SphereGeometry(.017, 14, 10), .19, DRAG_Y, -.06)] : [])], mat.steel, 'tie']);
      } else {
        K = new THREE.Group(); K.position.z = s * KING; g.add(K);
        fixed(K, [cyl(V(0, 0, -s * .02), V(0, 0, s * .05), .05, .062), mat.axle, 'axle']);
      }
      // strmeň: vpredu za osou, vzadu tiež na vnútornej strane
      const cz = s * .071, ca = front ? PI * .92 : PI * .1, cc = new THREE.Shape(); cc.absarc(0, 0, .160, -.34, .34); cc.absarc(0, 0, .09, .3, -.3, true); cc.closePath();
      fixed(K, [[extr(cc, .062, .004).translate(0, 0, cz - .031).rotateZ(ca), cyl(V(.122, .02, cz - s * .035), V(.122, .02, cz - s * .056), .024).rotateZ(ca), cyl(V(.122, -.03, cz - s * .035), V(.122, -.03, cz - s * .05), .02).rotateZ(ca), box(.1, .05, .012, .085, 0, cz - s * .028).rotateZ(ca)], mat.cal, 'disc']);
      const H = manual(new THREE.Group()); K.add(H);
      const circ = (x, y, r, q) => Array.from({ length: q }, (_, t) => new THREE.Vector2(x + cos(t / q * 2 * PI) * r, y + sin(t / q * 2 * PI) * r)), discG = () => { const rot = new THREE.Shape(circ(0, 0, .140, 56)); rot.holes.push(new THREE.Path(circ(0, 0, .06, 32).reverse()));
        for (let j = 0; j < 24; j++) { const a = j * PI / 12, r = .092 + (j % 3) * .016; rot.holes.push(new THREE.Path(circ(cos(a) * r, sin(a) * r, .0042, 7).reverse())); }
        return [extr(rot, .007).translate(0, 0, cz + .003), extr(rot, .007).translate(0, 0, cz - .01), cyl(V(0, 0, cz - .004), V(0, 0, cz + .004), .137, .137, 48, true)]; };
      fixed(H, [shared('disc' + s, discG), mat.disc, 'disc'],
        [[cyl(V(0, 0, s * .055), V(0, 0, s * .132), .062, .058, 30), cyl(V(0, 0, s * .13), V(0, 0, s * .185), .038, .034, 24)], mat.dark, 'disc'], [cyl(V(0, 0, s * .015), V(0, 0, s * .06), .0165), mat.steel, 'shaft']);
      const W = wheel(H, s); W.position.z = s * (TRACK - KING);
      A.kn[i] = K; A.hub[i] = H; A.wh[i] = W;
      if (front) { A.cj ??= []; A.cj[i] = crossG(g, .024); // kĺb v ose riadiaceho čapu
        const yk = k => [...[-1, 1].map(e => box(.018, .008, .04, 0, e * .024, k * .017)), cyl(V(0, 0, k * .034), V(0, 0, k * .048), .026, .018)];
        const inner = part(A.side[i], [yk(-s).map(m => m.translate(0, 0, s * KING - zd)), mat.dark, 'ujoint']); inner.name = 'y';
        fixed(H, [yk(s).map(m => m.rotateZ(PI / 2)), mat.dark, 'ujoint']); }
    });
    // ramená, tlmiče, pružiny
    const arm = (L, r, key) => part(root, [cyl(V(.02), V(L - .02), r, r, 20), mat.arm, key], [[0, L].map(x => cyl(V(x, 0, -.026), V(x, 0, .026), r + .011, r + .011, 24)), mat.arm, key], [[0, L].map(x => cyl(V(x, 0, -.029), V(x, 0, .029), r + .004, r + .004, 20)), mat.bush, key]);
    const world = p => p.clone().add(V(A.x, R, 0)), len = ([b, a]) => b.distanceTo(world(a));
    A.links = []; const add = (pr, r, key) => { const L = len(pr); A.links.push({ b: pr[0], a: pr[1], L, o: manual(arm(L, r, key)) }); };
    for (const s of [-1, 1]) add(pts.low(s), .021, 'lower'); for (const s of [-1, 1]) add(pts.up(s), .016, 'upper');
    { const pr = pts.pan, L = len(pr); A.links.push({ b: pr[0], a: pr[1], L, o: manual(part(root, [[cyl(V(.02), V(L - .02), .0155), ...[0, L].map(x => cyl(V(x, 0, -.02), V(x, 0, .02), .026, .026, 24))], mat.arm, 'panhard'], [[0, L].map(x => cyl(V(x, 0, -.023), V(x, 0, .023), .018, .018, 20)), mat.bush, 'panhard'])), pan: true }); }
    A.shocks = [-1, 1].map(s => { const [b, a] = pts.shock(s), eye = (x, m) => [cyl(V(x, 0, -.018), V(x, 0, .018), .021, .021, 22), m, 'shock'];
      return { b, a, s, lo: manual(part(root, [[cyl(V(.02), V(.345), .0275, .0275, 26), cyl(V(.335), V(.355), .031, .031, 26)], mat.shock, 'shock'], [[cyl(V(.05), V(.12), .0285, .0285, 26), cyl(V(.29), V(.31), .0285, .0285, 26)], mat.shock2, 'shock'], eye(0, mat.dark), [cyl(V(0, 0, -.021), V(0, 0, .021), .012), mat.bush, 'shock'])),
        hi: manual(part(root, [cyl(V(.02), V(.40), .0095), mat.chrome, 'shock'], [cyl(V(.018), V(.034), .022, .02), mat.dark, 'shock'], eye(0, mat.dark), [cyl(V(0, 0, -.021), V(0, 0, .021), .012), mat.bush, 'shock'])) }; });
    A.springs = [-1, 1].map(s => coil(...vv(P0.spring(s))));
    // kardan
    const nb = D.axles.findIndex((o, j) => j !== ai && o.thru && o.sx === sx && abs(o.x) < abs(xa)); A.from = nb; // cez ktorú nápravu ide pohon
    const pA = nb >= 0 ? V(sx * .17, THRU_Y, sx > 0 ? D.dz : 0) : sx > 0 ? V(TC.front, TC.fy, TC.fz) : V(TC.rear, TC.y, 0), L0 = (nb >= 0 ? pA.clone().add(V(D.axles[nb].x, R)) : pA).distanceTo(world(A.pivot));
    A.prop = { pA, c1: crossG(root), c2: crossG(root),
      s1: manual(part(root, [yoke(-1).map(m => m), mat.dark, 'ujoint'], [[cyl(V(.055), V(L0 - .19), .0265, .0265, 28)], mat.shock, 'prop'], [[cyl(V(L0 - .2), V(L0 - .18), .0265, .017), cyl(V(L0 - .19), V(L0 - .1), .0155)], mat.chrome, 'prop'])),
      s2: manual(part(root, [yoke(1), mat.dark, 'ujoint'], [[cyl(V(-.055), V(-.15), .022, .022, 24), cyl(V(-.14), V(-.155), .026, .026, 24)], mat.dark, 'prop'])) };
    return A;
  }

  /* pružina s premenlivou dĺžkou, konce sú dobrúsené naplocho */
  function coil(top, bot) {
    const T = 7.4, SEG = spec.hrube ? 60 : n > 2 ? 130 : 190, RS = spec.hrube ? 5 : 8, r = .0082, CR = .058, nv = (SEG + 1) * RS, pos = new Float32Array(nv * 3), nor = new Float32Array(nv * 3), idx = [];
    for (let i = 0; i < SEG; i++) for (let j = 0; j < RS; j++) { const a = i * RS + j, b = i * RS + (j + 1) % RS, c = a + RS, d = b + RS; idx.push(a, b, c, b, d, c); }
    const g = new THREE.BufferGeometry(); g.setAttribute('position', new THREE.BufferAttribute(pos, 3).setUsage(THREE.DynamicDrawUsage)); g.setAttribute('normal', new THREE.BufferAttribute(nor, 3).setUsage(THREE.DynamicDrawUsage)); g.setIndex(idx);
    const m = new THREE.Mesh(g, mat.spring); m.castShadow = m.receiveShadow = true; m.frustumCulled = false; m.userData.key = 'spring'; root.add(m); pick.push(m);
    const f = u => { const e = .13; const w = u < e ? 0 : u > 1 - e ? 1 : (u - e) / (1 - 2 * e); return w; }; // mŕtve závity na koncoch
    const C = V(), Tn = V(), U = V(), W = V(), P = V(), P2 = V(), N = V(), B = V(), dl = V();
    return m.userData.coil = { top, bot, m, T, r, CR, SEG, RS, gpu: null, posl: null, up(pt, nt, pb, nb) { this.posl = [pt.clone(), nt.clone(), pb.clone(), nb.clone()]; if (this.gpu) return this.gpu(pt, nt, pb, nb); // lacné auto stáča pružiny v grafike
      const L = pt.distanceTo(pb), pt2 = (u, o) => {
        const e = .13, wire = 2 * r * T, s = f(u), y = clamp((r + min(u, e) * wire + s * (L - 2 * r - 2 * e * wire) + max(0, u - 1 + e) * wire) / L, 0, 1), h = y * y * (3 - 2 * y);
        const h1 = y * (1 - y) * (1 - y), h2 = -y * y * (1 - y); // Hermitova os: pružina sa pri krížení prehne
        C.copy(pb).multiplyScalar(1 - h).addScaledVector(pt, h).addScaledVector(nb, h1 * L).addScaledVector(nt, h2 * L);
        Tn.copy(nb).lerp(nt, y).normalize(); U.set(1, 0, 0).addScaledVector(Tn, -Tn.x).normalize(); W.crossVectors(Tn, U);
        const a = u * T * 2 * PI; return o.copy(C).addScaledVector(U, cos(a) * CR).addScaledVector(W, sin(a) * CR); };
      for (let i = 0; i <= SEG; i++) { const u = i / SEG; pt2(u, P); const q = C.clone(); pt2(min(1, u + .001), P2); if (u > .999) { pt2(1 - .001, P2); dl.subVectors(P, P2); } else dl.subVectors(P2, P); dl.normalize();
        N.subVectors(P, q).addScaledVector(dl, -N.dot(dl)).normalize(); B.crossVectors(dl, N);
        for (let j = 0; j < RS; j++) { const a = j / RS * 2 * PI, k = (i * RS + j) * 3, c = cos(a), s = sin(a), x = N.x * c + B.x * s, y = N.y * c + B.y * s, z = N.z * c + B.z * s; nor[k] = x; nor[k + 1] = y; nor[k + 2] = z; pos[k] = P.x + x * r; pos[k + 1] = P.y + y * r; pos[k + 2] = P.z + z * r; } }
      g.attributes.position.needsUpdate = g.attributes.normal.needsUpdate = true; } };
  }

  const AX = D.axles.map((_, i) => makeAxle(i)), axF = AX.filter(A => A.sx > 0).pop(), axR = AX.find(A => A.sx < 0); // nápravy najbližšie k prídavnej prevodovke

  /* ---------- RIADENIE A STABILIZÁTOR ---------- */
  // tiahlo riadenia ide po rovnakom oblúku ako Panhardova tyč, takže pri pružení a náklone nenatáča kolesá
  const PITL = .15, DRAG_K = V(.19, DRAG_Y, -.06), TIE_K = s => V(.19, .055, s * .012), LEV = .12, LEV_Y = .042;
  const rod = (L, r, key) => manual(part(root, [cyl(V(.03), V(L - .03), r), mat.arm, key], [[cyl(V(0), V(.05), .012), cyl(V(L - .05), V(L), .012)], mat.steel, key]));
  const kPt = (A, i, d, loc, o) => { const s = i ? 1 : -1; return o.copy(loc).applyAxisAngle(A.kax[i], -d).add(V(0, 0, s * KING)); };
  const SR = D.steered.map((ai, q) => { // každá riadená náprava má svoje rameno, ťahadlo a spojovaciu tyč
    const A = AX[ai], pit = V(A.x + .36, PIT_Y, .06 - ZS), lev = D.steered.length > 1 ? LEV * (q ? 1 : D.axles[D.steered[1]].steer) : 0;
    const pitman = part(body, [[cyl(V(0, -.012), V(0, .012), .028), cyl(V(-.02), V(-PITL, -.0), .016, .013), ...(lev ? [cyl(V(0, LEV_Y, .02), V(0, LEV_Y, lev), .013, .012), cyl(V(0, .0), V(0, LEV_Y + .01), .0315)] : [])], mat.dark, 'box'], [mv(new THREE.SphereGeometry(.017, 14, 10), -PITL, 0, 0), mat.steel, 'drag']); pitman.position.copy(pit);
    const dragL = kPt(A, 1, 0, DRAG_K, V()).add(V(A.x, R, 0)).distanceTo(V(pit.x - PITL, pit.y, pit.z)), tieL = 2 * (KING + .012);
    // tlmič riadenia medzi nápravou a spojovacou tyčou
    const damp = { a: V(.19, .097, -.03), lo: manual(part(root, [cyl(V(.015), V(.26), .019, .019, 22), mat.shock, 'damper'], [cyl(V(.10), V(.13), .0197, .0197, 22), mat.shock2, 'damper'], [cyl(V(0, 0, -.014), V(0, 0, .014), .016), mat.dark, 'damper'])), hi: manual(part(root, [cyl(V(.01), V(.25), .007), mat.chrome, 'damper'], [cyl(V(0, 0, -.014), V(0, 0, .014), .015), mat.dark, 'damper'])) };
    fixed(A.g, [[box(.18, .012, .03, .10, .078, -.03), box(.02, .07, .03, .035, .05, -.03)], mat.axle, 'axle']);
    return { A, q, pit, lev, pitman, dragL, tieL, damp, an: 0, drag: rod(dragL, .0145, 'drag'), tie: rod(tieL, .0165, 'tie') };
  });
  const levPt = (s, a, o) => o.set(0, LEV_Y, s.lev).applyAxisAngle(Y, a).add(s.pit);
  const relayL = SR[1] ? levPt(SR[0], 0, V()).distanceTo(levPt(SR[1], 0, V())) : 0, relay = SR[1] && rod(relayL, .0145, 'relay'); // tyč, ktorá natáča druhú nápravu
  // hriadeľ riadenia: s kabínou vedie od konca stĺpika volantu cez dva kĺby priamo do prevodky riadenia
  const column = (() => { const K = spec.kab, a = K ? V(...K.stlp[0]) : V(D.F + .2, .80, .085 - ZS), d = K ? V(...K.stlp[1]).sub(a) : V(-1.14, .33, -.025), L = K ? d.length() : .90;
    const g = part(body, [K ? [cyl(V(.04), V(L * .62), .0095), cyl(V(L * .45), V(L - .04), .0145)] : cyl(V(.04), V(.86), .011), mat.dark, 'box'], [[...yoke(-1, .02), ...yoke(1, .02).map(m => m.translate(L, 0, 0))], mat.steel, 'box']);
    g.position.copy(a); g.quaternion.setFromUnitVectors(X, d.normalize()); g.userData.s = K ? 1 : -1; return g; })();
  const SB = { arm: .34, z: ZS + .085 };
  const sways = AX.map(A => {
    const sx = A.sx, low = spec.kab && sx > 0, AL = low ? .40 : SB.arm, x = A.x + sx * (low ? .46 : .40), y = railY(D, x) + (low ? -.064 : .088), /* vpredu je nad rámom motor a chladič, tyč preto ide popod rám */ SL = y - (R + .03), bar = part(body, [[cyl(V(0, 0, -SB.z), V(0, 0, SB.z), .013), ...[-1, 1].map(s => mv(new THREE.SphereGeometry(.0135, 12, 8), 0, 0, s * SB.z))], mat.blue, 'sway'], [[-1, 1].map(s => box(.05, .05, .035, 0, low ? .012 : -.012, s * ZS)), mat.rubber, 'sway']); bar.position.set(x, y, 0);
    fixed(A.g, [[-1, 1].map(s => box(.05, .03, .1, sx * .05, .03, s * (ZS + .055))), mat.axle, 'axle']);
    return { A, sx, x, y, SL, AL, bar, arm: [-1, 1].map(s => { const o = part(body, [[cyl(V(0), V(-sx * AL), .013, .011)], mat.blue, 'sway'], [mv(new THREE.SphereGeometry(.014, 12, 8), -sx * AL, 0, 0), mat.steel, 'sway']); o.position.set(x, y, s * SB.z); return o; }),
      link: [0, 1].map(() => manual(part(root, [cyl(V(0), V(SL), .0075), mat.steel, 'sway'], [[0, SL].map(x => cyl(V(x, 0, -.014), V(x, 0, .014), .015)), mat.rubber, 'sway']))) };
  });

  for (const [to, defs] of stat) part(to, ...defs);
  const car = createCar(b3, hardpoints(D));

  /* ---------- KINEMATIKA ---------- */
  const B4 = body.matrix, qa = new THREE.Quaternion(), M1 = new THREE.Matrix4(), t1 = V(), t2 = V(), t3 = V(), t4 = V(), t5 = V(), t6 = V(), t7 = V(), fp = V(), ap = V();
  const inv = new THREE.Matrix4(), wx = V(), wy = V(), wz = V();
  function aim(o, p, dir, ref) { const x = t5.copy(dir).normalize(), z = t6.crossVectors(x, ref).normalize(), y = t7.crossVectors(z, x); o.matrix.makeBasis(x, y, z).setPosition(p); }
  function root0(f, x) { for (let i = 0; i < 6; i++) { const y = f(x), d = (f(x + 1e-4) - y) / 1e-4; x -= clamp(y / (d || 1e-6), -.2, .2); } return x; }
  const wrapA = a => a - 2 * PI * Math.round(a / (2 * PI));
  const st = { dl: Array(D.nk).fill(0), tgt: Array(D.nk).fill(0), pit: 0 }; // skutočné a tyčami vnútené uhly kolies
  const th = { sun: 0 }; let c4 = 0, cL = 0;
  function readBodies(m) {
    const k = car.k; B4.copy(m[0]); AX.forEach((A, a) => { A.g.matrix.copy(m[D.iA(a)]); for (const i of [0, 1]) { const j = a * 2 + i; A.th[i] = car.th0[j] + (car.th[j] - car.th0[j]) * k; }
      if (A.front) [0, 1].forEach(i => { const K = A.kn[i].matrix.copy(inv.copy(A.g.matrix).invert()).multiply(m[D.iK(a, i)]); qa.setFromRotationMatrix(K); const e = A.kax[i]; st.dl[SR.find(s => s.A === A).q * 2 + i] = -2 * Math.atan2(qa.x * e.x + qa.y * e.y + qa.z * e.z, qa.w); }); });
    th.sun = car.sun0 + (car.sun - car.sun0) * k;
  }
  function pose(dt, { mats, ground }) { // mats: polohy telies v jednotkách a súradniciach skupiny, ground(koleso, matica, pole): výšky zeme pod kolesom v tých istých súradniciach
    readBodies(mats); st.pit += (S.st / 100 * .62 - st.pit) * min(1, dt * 6); // kolesá ovláda iba posúvač cez skutočné tyče, smer auta nič nedorovnáva
    // riadenie: rameno -> ťahadlo -> pravý čap -> spojovacia tyč -> ľavý čap
    column.children.forEach(c => { c.rotation.x = column.userData.s * st.pit * 15; });
    for (const s of SR) { const { A, q } = s, F4 = A.g.matrix, iL = 2 * q, iR = iL + 1;
      if (q) { const p = levPt(SR[0], SR[0].an, V()); s.an = root0(a => levPt(s, a, t1).distanceTo(p) - relayL, s.an); aim(relay, p.applyMatrix4(B4), t2.copy(levPt(s, s.an, V()).applyMatrix4(B4)).sub(p), Y); } else s.an = st.pit;
      s.pitman.rotation.y = s.an;
      const pe = V(-PITL, 0, 0).applyAxisAngle(Y, s.an).add(s.pit).applyMatrix4(B4);
      st.tgt[iR] = root0(d => kPt(A, 1, d, DRAG_K, t1).applyMatrix4(F4).distanceTo(pe) - s.dragL, st.tgt[iR]); // uhol, ktorý tyče vnucujú čapom
      const tr = kPt(A, 1, st.tgt[iR], TIE_K(1), V()); st.tgt[iL] = root0(d => kPt(A, 0, d, TIE_K(-1), t1).distanceTo(tr) - s.tieL, st.tgt[iL]); kPt(A, 1, st.dl[iR], TIE_K(1), tr);
      const kr = kPt(A, 1, st.dl[iR], DRAG_K, V()).applyMatrix4(F4); aim(s.drag, pe, t2.subVectors(kr, pe), Y);
      const tl = kPt(A, 0, st.dl[iL], TIE_K(-1), V()).applyMatrix4(F4); tr.applyMatrix4(F4); aim(s.tie, tl, t2.subVectors(tr, tl), Y);
      const q0 = s.damp.a.clone().applyMatrix4(F4), p = V().subVectors(tr, tl).multiplyScalar(.80).add(tl).addScaledVector(V(0, 1).transformDirection(F4), .038); aim(s.damp.lo, q0, t2.subVectors(p, q0), Y); aim(s.damp.hi, p, t2.subVectors(q0, p), Y);
    }
    uP.value.copy(parent.matrixWorld).invert();
    AX.forEach((A, ai) => {
      const G = A.g.matrix, bodyZ = V(0, 0, 1).transformDirection(B4), bodyX = V(1).transformDirection(B4), up = V(0, 1).transformDirection(B4);
      for (const l of A.links) { fp.copy(l.b).applyMatrix4(B4); ap.copy(l.a).applyMatrix4(G); aim(l.o, fp.clone(), t2.subVectors(ap, fp), up); }
      for (const s of A.shocks) { const p = V().copy(s.b).applyMatrix4(B4), q = V().copy(s.a).applyMatrix4(G); aim(s.hi, p, t2.subVectors(q, p), bodyX); aim(s.lo, q, t2.subVectors(p, q), bodyX); }
      const nA = V(0, 1).transformDirection(G);
      for (const s of A.springs) s.up(V().copy(s.top).applyMatrix4(B4), up, V().copy(s.bot).applyMatrix4(G), nA);
      // kolesá: poloha aj natočenie idú priamo z telies Box3D
      const inn = A.th.slice();
      [0, 1].forEach(i => { const s = i ? 1 : -1, H = A.hub[i], W4 = mats[D.iW(ai * 2 + i)], K4 = A.front ? mats[D.iK(ai, i)] : G;
        H.matrix.copy(inv.copy(K4).invert()).multiply(W4).setPosition(0, 0, 0);
        if (A.front) { const K = A.kn[i].matrix, pb = t3.set(1, 0, 0).transformDirection(H.matrix).transformDirection(K), pa = t2.crossVectors(t1.set(0, 0, 1), pb).normalize(); // kríž je kolmý na oba hriadele
          A.cj[i].matrix.makeBasis(t4.crossVectors(pa, pb), pa, pb).setPosition(0, 0, s * KING); inn[i] += wrapA(Math.atan2(pa.x, pa.y) - inn[i]); }
        const w = A.wh[i].uni; ground(ai * 2 + i, W4, w.uG.value); w.uC.value.setFromMatrixPosition(W4); w.uZ.value.set(0, 0, 1).transformDirection(W4);
        w.uY.value.set(0, 1, 0).addScaledVector(w.uZ.value, -w.uZ.value.y).normalize(); w.uX.value.crossVectors(w.uY.value, w.uZ.value);
      });
      // diferenciál
      const [L, Rr] = inn, c = (L + Rr) / 2, al = -(Rr - c); A.car.rotation.z = -c; A.side[0].rotation.z = -L; A.side[1].rotation.z = -Rr;
      A.sp[0].rotation.x = -al * A.kSp; A.sp[1].rotation.x = al * A.kSp;
      A.lock += ((A.sx > 0 ? S.lf : S.lr) - A.lock) * min(1, dt * 7); const ls = -A.rs; A.dog.position.z = ls * (.128 - .036 * A.lock); A.dog.rotation.z = -(ls > 0 ? Rr : L);
      A.thp = c * FINAL; A.pin.rotation.x = A.thru ? -A.thp : A.thp; if (A.thru) A.thr.rotation.x = A.thp;
      // kardan: uhly vychádzajú z čapov krížov, takže nerovnomernosť kĺbu je skutočná
      const P = A.prop, Q = A.from >= 0 ? AX[A.from] : null, F4 = Q ? Q.g.matrix : B4, sX = V(1).transformDirection(F4), pa = V().copy(P.pA).applyMatrix4(F4), pb = A.pivot.clone().applyMatrix4(G), d = pb.clone().sub(pa).normalize();
      const y2 = V(0, cos(A.thp), sin(A.thp)).transformDirection(G), y1 = V().crossVectors(d, y2).normalize(), y0 = V().crossVectors(y1, sX).normalize(); if (P.o && P.o.dot(y0) < 0) y0.negate(); P.o = y0.clone();
      P.c2.matrix.makeBasis(t4.crossVectors(y1, y2), y1, y2).setPosition(pb); P.c1.matrix.makeBasis(t4.crossVectors(y0, y1), y0, y1).setPosition(pa);
      aim(P.s1, pa, d, y1); aim(P.s2, pb, d, y1);
      const loc = y0.clone().transformDirection(inv.copy(F4).invert()), fw = A.sx > 0, O = Q ? Q.outY : fw ? outF : outR; O.matrix.makeBasis(X, loc, t4.crossVectors(X, loc)).setPosition(0, Q ? THRU_Y : fw ? TC.fy : TC.y, Q ? Q.zd : fw ? TC.fz : 0);
    });
    // stabilizátor
    for (const w of sways) { let sum = 0;
      [0, 1].forEach(i => { const s = i ? 1 : -1, q = V(w.sx * .06, .03, s * (SB.z + .015)).applyMatrix4(w.A.g.matrix), en = a => t1.set(w.x - w.sx * w.AL * cos(a), w.y - w.sx * w.AL * sin(a), s * SB.z).applyMatrix4(B4);
        const a = w.arm[i].rotation.z = root0(a => en(a).distanceTo(q) - w.SL, w.arm[i].rotation.z); sum += a / 2; const p = en(a).clone(); aim(w.link[i], p, t2.subVectors(q, p), V(1)); });
      w.bar.rotation.z = sum; }
    // prídavná prevodovka
    const low = S.tc[1] === 'L'; c4 += ((S.tc[0] === '4') - c4) * min(1, dt * 7); cL += (low - cL) * min(1, dt * 7);
    sunG.rotation.x = fly.rotation.x = th.sun; if (jack) jack.rotation.x = th.sun; planC.rotation.x = th.sun / LOW; plans.forEach(p => { p.rotation.x = -(th.sun - th.sun / LOW) * SUN / PLAN + PI / PLAN; });
    sprA.rotation.x = axF.thp; col4.rotation.x = colL.rotation.x = axR.thp; col4.position.x = -.005 + .017 * c4; colL.position.x = .058 + .008 * cL;
    const Cn = chainLen, off = ((axF.thp * Cn.r) % (Cn.L / CH) + Cn.L / CH) % (Cn.L / CH);
    for (let i = 0; i < CH; i++) { let s = i * Cn.L / CH + off, y, z, a; const ar = PI * Cn.r; // dráha v osiach (z,y), smer otáčania okolo +x
      if (s < Cn.d) { z = s; y = -Cn.r; a = 0; } else if (s < Cn.d + ar) { a = (s - Cn.d) / Cn.r; z = Cn.d + sin(a) * Cn.r; y = -cos(a) * Cn.r; } else if (s < 2 * Cn.d + ar) { z = Cn.d - (s - Cn.d - ar); y = Cn.r; a = PI; } else { a = PI + (s - 2 * Cn.d - ar) / Cn.r; z = sin(a) * Cn.r; y = -cos(a) * Cn.r; }
      // zrkadlenie: +x otáčanie ide z y do z, teda spodok beží do -z
      const u = [cos(Cn.a), sin(Cn.a)], n = [-sin(Cn.a), cos(Cn.a)], zz = u[0] * z + n[0] * y, yy = u[1] * z + n[1] * y, an = Cn.a + a;
      M1.makeBasis(V(0, -cos(an), sin(an)).normalize(), V(0, sin(an), cos(an)), X).scale(t2.set(1, 1, i % 2 ? .62 : 1)); M1.setPosition(.03, TC.y + yy, zz); chain.setMatrixAt(i, M1); }
    chain.instanceMatrix.needsUpdate = true;
  }

  // (geometrie spoločné pre kolesá zostávajú zdieľané)
  if (n > 2) for (const p of pick) if (INNER.has(p.userData.key)) p.castShadow = false; // diely ukryté v skriniach nevrhajú tieň, šetrí to telefón
  const reset = () => { st.dl.fill(0); st.tgt.fill(0); st.pit = 0; };
  function dispose() { car.free(); parent.remove(root); const T = new Set(); root.traverse(o => { if (o.geometry && !o.geometry.userData.shared) o.geometry.dispose(); if (o.isInstancedMesh) o.dispose(); }); wheelParts.forEach(w => w.traverse(o => { if (o.isMesh) T.add(o.userData.m || o.material); })); T.forEach(m => { if (!Object.values(mat).includes(m)) { if (m.transparent) m.map?.dispose(); m.dispose(); } }); }
  return { D, car, AX, st, root, body, chain, wheels: wheelParts, part, pick, pose, reset, dispose };
}
