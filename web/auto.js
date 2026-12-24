// Spája model podvozka (model.js) s fyzikou mapy: polohy telies prevedie zo sveta do skupiny, ktorá ide s autom.
import * as THREE from 'three';
import { createCar, NX, VERZIA } from './fyzika.js';
import { makeMaterials, buildChassis } from './model.js';
import { dressChassis, unwrap } from './laky.js';
import { KABINY, buildCab, kabSpec } from './kabiny.js';
import { buildKorba } from './korby.js';
import { telesa } from './naklad.js';
import { lacneAuto } from './lacne.js';
export const verzia = VERZIA; // stránka porovná verziu fyziky so svojou, aby bolo vidno staré súbory z pamäte prehliadača
const HIDE = new Set(['planet', 'chain', 'spider', 'side', 'ring', 'carrier', 'collar', 'locker', 'pinion']), CAST = new Set(['frame', 'wheel', 'axle', 'gearbox', 'tcase', 'spring', 'lower']);
const DROBNE = new Set(['disc', 'ujoint', 'sway', 'damper', 'bump']); // diely, ktoré pri nižšej kvalite z diaľky nekreslíme
const PIT = { '4x4': .6565, '6x6g': .6622, '6x6': .6637, '8x8': .6590 }; // výška páky riadenia doladená na mape pri 45 km/h na rovine tak, aby auto išlo rovno so zadným pohonom aj s pohonom všetkých kolies; je to geometria, nie korekcia
// tvor: namiesto fyziky dodá polohy telies niekto iný (duch.js, auto iného hráča)
export function makeCar(b3, group, world, S, spec, tex, tvor) {
  const input = { get st() { return S.steer * 100; }, get tc() { return S.tc; }, get lf() { return S.lf; }, get lr() { return S.lr; } }; // kolesá natáča len volant cez tyče modelu
  const mat = makeMaterials(); dressChassis(mat); const ch = buildChassis({ spec: { ...spec, hrube: S.hrube, pitY: PIT[spec.id] ?? spec.pitY, hull: KABINY[spec.id].hull, kab: kabSpec(spec) }, parent: group, mat, S: input, createCar: (b, h) => tvor ? tvor(h.def, world) : createCar(b, h, world), b3 }), { car, D, pick } = ch;
  const cab = buildCab({ id: spec.id, D, body: ch.body }), kor = buildKorba({ id: spec.id, D, body: ch.body, tex });
  const solid = mat.axle.clone();
  pick.forEach(p => { const k = p.userData.key; if (HIDE.has(k)) p.visible = false; if (p.material === mat.glass) p.material = solid; p.castShadow = CAST.has(k); p.frustumCulled = false; }); unwrap(pick, D.k); ch.wheels.forEach(w => { for (const k in w.treads) w.treads[k].visible = k === 'mt'; let c = 0; w.traverse(o => { if (o.isMesh && o.userData.key === 'wheel') o.castShadow = !Object.values(w.treads).includes(o.parent) && c++ < 2; }); }); // tieň kolesa robí plášť a disk; bloky dezénu, pätka a skrutky by ho kreslili trikrát drahšie a nebolo by to vidno
  const drobne = [...pick.filter(p => p.visible && DROBNE.has(p.userData.key)), ...cab.inner]; let malo = 0, lac = null; ch.wheels.forEach(w => { let c = 0; w.traverse(o => { if (!o.isMesh || o.userData.key !== 'wheel') return; if (Object.values(w.treads).includes(o.parent)) return; o.userData.drobne = ++c > 2; }); }); cab.inner.forEach(o => { o.userData.vnutri = true; });
  const none = Array(D.nw).fill(0), one = Array(D.nw).fill(1), ctrl = () => ({ steer: ch.st.tgt, speed: S.speed, coast: S.coast, f: S.f, neutral: S.neutral, brake: S.nbrk, tc: S.tc, lock: [S.lf, S.lr], rigH: none, rel: one });
  const M = () => new THREE.Matrix4(), unit = new THREE.Vector3(1, 1, 1), big = new THREE.Vector3(D.k, D.k, D.k), p = new THREE.Vector3(), q = new THREE.Vector3(), a = new THREE.Quaternion(), b = new THREE.Quaternion();
  const mats = [], wheels = Array.from({ length: D.nw }, M), cart = { m: M(), inv: M(), yaw: 0, pos: new THREE.Vector3() }, at = [0, 0, 0], rot = [0, 0, 0, 1], C = ctrl();
  const ground = (i, _, out) => { p.setFromMatrixPosition(wheels[i]); at[0] = p.x - car.org[0]; at[1] = p.y; at[2] = p.z - car.org[1]; car.print(i, at, a.setFromRotationMatrix(wheels[i]).toArray(rot), C, out); for (let j = 0; j < 3 * NX; j++) out[j] = (out[j] - cart.pos.y) / D.k; };
  function pose(dt) { const k = car.k;
    car.bodies.forEach((o, i) => { p.fromArray(o.p0).lerp(q.fromArray(o.p), k); p.x += car.org[0]; p.z += car.org[1]; a.fromArray(o.q0).slerp(b.fromArray(o.q), k); (mats[i] ??= M()).compose(p, a, unit); });
    cart.pos.setFromMatrixPosition(mats[0]); q.set(1, 0, 0).transformDirection(mats[0]); cart.yaw = Math.atan2(q.z, q.x); cart.m.makeRotationY(-cart.yaw).setPosition(cart.pos); cart.inv.copy(cart.m).invert();
    group.matrixAutoUpdate = false; group.matrix.copy(cart.m).scale(big); if (malo === 2) group.matrixWorld.copy(group.matrix); else group.updateMatrixWorld(true);
    wheels.forEach((w, i) => w.copy(mats[D.iW(i)])); for (const m of mats) { m.premultiply(cart.inv); for (const i of [12, 13, 14]) m.elements[i] /= D.k; }
    ch.pose(dt, { mats, ground }); cab.steer(-ch.st.pit * 15); /* volant a hriadeľ riadenia sa točia rovnako */ if (malo === 2) { group.updateMatrixWorld(true); lac.krok(cart.pos); } }
  return { car, cart, cab, kor, /* 0 všetko, 1 bez drobných dielov, 2 lacné auto (lacne.js) */ usetri(v, dirt) { const L = v === 2 && dirt; if (L && !lac) lac = lacneAuto({ group, wheels: ch.wheels, k: D.k, dirtU: dirt.U }); if (v !== malo) { if (lac) lac.zapni(false); for (const p of drobne) p.visible = !v; if (L) { lac.zapni(true); lac.krok(cart.pos); } malo = v; } }, tien(v) { lac?.tien(v); }, naloz(k, veci) { if (lac) { lac.zrus(); lac = null; } if (malo) { for (const p of drobne) p.visible = true; malo = 0; } /* lacné auto sa pri ďalšej snímke zloží s novou korbou */ kor.uloz(k, veci); car.nalozit(telesa(spec.id, k, veci)); }, S, D, onFrame: p => p.divideScalar(D.k).applyMatrix4(mats[0]).applyMatrix4(group.matrix), /* bod rámu v metroch -> svet */ st: ch.st, pick, wheels, pose, step(dt) { car.step(dt, ctrl()); }, spawn(x, z, yaw) { ch.reset(); S.speed = 0; car.reset(x, z, yaw); const c = ctrl(); for (let i = 0; i < 30; i++) car.step(1 / 60, c); pose(.016); } };
}
