// Vygenerované skriptom nastroje/prenes_fyziku.py z ../podvozok/physics.js a nastroje/fyzika_mapa.js, neupravuj ručne.
// Fyzika podvozka na Box3D pre ľubovoľný počet náprav (opis podvozka je v podvozky.js).
// Rám, nápravy, riadiace čapy a kolesá sú tuhé telesá,
// ramená a Panhardove tyče sú kĺby s pevnou dĺžkou. Pružiny, tlmiče, pohon a mäkké pneumatiky pôsobia silami.
// Koleso nemá predpísané otáčky: točí ho moment z hriadeľa a brzdí trenie na zemi.
// Osi: x dopredu, y hore, z doprava. Jednotky SI.
import { derive, railPath } from './podvozky.js';
const { sin, cos, abs, min, max, sqrt, hypot, PI, floor } = Math;
const clamp = (v, a, b) => min(b, max(a, v));
const sub = (a, b) => [a[0] - b[0], a[1] - b[1], a[2] - b[2]], add = (a, b, k = 1) => [a[0] + b[0] * k, a[1] + b[1] * k, a[2] + b[2] * k];
const dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const len = a => hypot(a[0], a[1], a[2]), mul = (a, k) => [a[0] * k, a[1] * k, a[2] * k], norm = a => mul(a, 1 / (len(a) || 1));
const qrot = (q, v) => { const u = [q[0], q[1], q[2]], t = mul(cross(u, v), 2); return add(add(v, t, q[3]), cross(u, t)); };
const ID = [0, 0, 0, 1], wrap = a => a - 2 * PI * Math.round(a / (2 * PI));

export const STEP = 1 / 240, VERZIA = 32;
export const NX = 25, DX = 0.03, DZ = 0.10, R = 0.42; // v modelových jednotkách
const TYRE = { sink: 0.038, damp: 1100, ct: 2500 };

const GR = 9.81, NREF = 4316.4; // zaťaženie kolesa 4x4, od neho sa odvíja mierka síl
/* ---------- trenie: povrch, tlak, dezén ----------
   Merané podklady:
   - vrchol/šmyk a valivý odpor podľa povrchu: hpwizard.com/tire-friction-coefficient.html
   - stopa 285/75R16: 19 cm pri 40 psi, 33 cm pri 15 psi, šírka stále 23,5 cm; ťah 1030/1130/1360 kg pri 40/30/20 psi: unsealed4x4.com.au
     (ťah sedí na mocninu tlaku -0,4)
   - suchý piesok φ = 31,1°, K = 38 mm, hlina K = 15 mm: Senatore 2010, Virginia Tech
   - lamelový a blokový dezén ťahá v piesku viac až nad 17,8 % preklzu: EAEF 3(2), 2010
   Odhad, nie meranie: násobky dezénu v blate, na hline a na skale. */
export const SURFACE = {
  dirt: { peak: .68, slide: .65, roll: .05, K: .015, press: .4, tread: { ht: .92, at: 1, mt: 1.05 } },
  sand: { peak: Math.tan(31.1 * Math.PI / 180), slide: Math.tan(31.1 * Math.PI / 180), roll: .30, K: .038, press: 0, tread: { ht: 1, at: 1, mt: 1 }, lug: { ht: 1, at: 1.08, mt: 1.12 } },
  mud: { peak: .55, slide: .42, roll: .08, K: .015, press: .25, tread: { ht: .6, at: .85, mt: 1.1 } },
  rock: { peak: .85, slide: .75, roll: .015, K: .010, press: .2, tread: { ht: 1, at: 1, mt: .96 } }
};
const ground = psi => .403 + .02128 * psi; // tlak na zem v kg/cm², priamka cez dve merania
// Väčšie podvozky: tlak sa prepočíta tak, aby sa pneumatika stlačila v rovnakom pomere ako na 4x4 (podobnosť, nie meranie).
export function tyreModel({ psi, tread, surface }) {
  // pod 15 psi nemám merania, trenie tam už ďalej nerastie
  const s = SURFACE[surface], len = NREF / 9.81 / (23.5 * ground(psi)) / 100, sink = (len / .75) ** 2 / (8 * R); // skutočná stopa je kratšia než tetiva kruhu
  const f = (max(psi, 15) / 35) ** -s.press * s.tread[tread], roll = surface === 'sand' ? s.roll * (ground(psi) / ground(40)) ** 2.3 : s.roll * (psi / 35) ** (surface === 'rock' ? -.4 : .3); // v piesku rozhoduje zaborenie, Rc ~ p^((n+1)/n), n = 0,77
  return { psi, tread, surface, len, sink, peak: s.peak * f, slide: s.slide * f, roll, K: s.K, soft: surface === 'sand' || surface === 'mud', lug: s.lug ? s.lug[tread] : 1 };
}
const SPRING = { k: 25000, bump: 160000, up: 0.075, down: 0.135 }, SHOCK = 2500, SWAY = [1500, 900];


/* ---------- terén: výšky berie z mapy cez malú pamäť s krokom 12,5 cm okolo auta ---------- */
const CN = 128, CC = .125;
function mapTerrain(world, k) {
  const h = new Float32Array(CN * CN), kx = new Int32Array(CN * CN).fill(1 << 30), kz = new Int32Array(CN * CN), org = [0, 0], dr = .7 * k;
  const cell = (i, j) => { const k = (j & 127) * CN + (i & 127); if (kx[k] !== i || kz[k] !== j) { kx[k] = i; kz[k] = j; const x = i * CC, z = j * CC; let y = world.ground(x, z); for (const d of world.decks) { const u = (x - d.x) * d.dx + (z - d.z) * d.dz, v = -(x - d.x) * d.dz + (z - d.z) * d.dx; if (abs(u) < d.hl && abs(v) < d.hw) y = max(y, d.y); } h[k] = y; } return h[k]; };
  return { kind: 'map', org, dirty(x, z) { for (let j = floor((z - dr) / CC); j <= (z + dr) / CC; j++) for (let i = floor((x - dr) / CC); i <= (x + dr) / CC; i++) kx[(j & 127) * CN + (i & 127)] = 1 << 30; }, clear() { kx.fill(1 << 30); },
    sample(x, z, out) { const u = (x + org[0]) / CC, v = (z + org[1]) / CC, i = floor(u), j = floor(v), a = u - i, b = v - j, p = cell(i, j), q = cell(i + 1, j), r = cell(i, j + 1), s = cell(i + 1, j + 1);
      out[0] = (p * (1 - a) + q * a) * (1 - b) + (r * (1 - a) + s * a) * b; out[1] = ((q - p) * (1 - b) + (s - r) * b) / CC; out[2] = ((r - p) * (1 - a) + (s - q) * a) / CC; return out; } };
}

/* ---------- pneumatika ---------- */
const dxs = Array.from({ length: NX }, (_, i) => (i - (NX - 1) / 2) * DX), low = dxs.map(d => sqrt(R * R - d * d)); // v jednotkách modelu
const area = (g, y) => 3 * low.reduce((t, l, q) => t + max(0, g[q] - (y - l)), 0);
const stiff = sink => NREF / area(dxs.map(() => 0), R - sink), KT = stiff(TYRE.sink); // tuhosť, pri ktorej sa zaťažená pneumatika stlačí o sink
export const ROLL_R = .09, ROLL_X = .20;
const BELT = 3; // napätý pás behúňa nesie na úzkom valci viac než jednotlivé pružinky
const rollAt = (d, out) => { const s = d < 0 ? -1 : 1, e = d - s * ROLL_X; if (abs(e) < ROLL_R * .97) { const y = sqrt(ROLL_R * ROLL_R - e * e); out[0] = y; out[1] = clamp(-e / y, -1.5, 1.5); } else { out[0] = -9; out[1] = 0; } out[2] = 0; return out; };
export const ROLL_Y = (() => { let a = -.2, b = .1; const o = [0, 0, 0], pr = dxs.map(d => rollAt(d, o)[0]); for (let i = 0; i < 40; i++) { const c = (a + b) / 2; area(pr.map(v => v + c), R - TYRE.sink) * BELT * KT < NREF ? a = c : b = c; } return a; })();

/* ---------- svet ---------- */
// Kĺby a pružiny prichádzajú v jednotkách modelu, tu sa prevedú na metre.
export function createCar(b3, { def, links, kingpins, springs, shocks }, map) {
  const D = def.nw ? def : derive(def), { n, nw, nk, f, N0, axles } = D, k = D.k, tq = f * k, tau = sqrt(k), W = [...Array(nw).keys()], KN = [...Array(nk).keys()], RR = R * k, TR = D.track * k, zeros = () => W.map(() => 0);
  const S3 = p => mul(p, k), sl = l => ({ ...l, b: S3(l.b), a: S3(l.a), L: l.L * k }); links = links.map(sl); springs = springs.map(q => q.map(sl)); shocks = shocks.map(q => q.map(sl));
  const MB = D.MB, MW = D.mass.wheel, F0 = MB * GR / nw, sp = { k: SPRING.k * f / k, bump: SPRING.bump * f / k, up: SPRING.up * k, down: SPRING.down * k }, cs = SHOCK * f * tau / k, IW = 2.9 / 38 * MW * k * k;
  const wb = (D.F + D.B) * k, kOf = w => D.steered.indexOf(w >> 1) * 2 + (w & 1);
  const FINAL = 37 / 9, LOW = 2.75;
  let world = null, hf = null, hfShape = null, gb = null, B = [], J = {}, ter = mapTerrain(map, k), acc = 0, yaw0 = 0, hc = [1e9, 1e9], obst = [], oc = [1e9, 1e9];
  const YQ = () => [0, sin(yaw0 / 2), 0, cos(yaw0 / 2)], surf = W.map(() => [0, 0, 0, 0, 0, 0]), tab = {}, tys = W.map(() => ({}));
  const press = sqrt(f / (k * k)); // tlak pod kolesom voči 4x4: ťažšie auto sa v blate zaborí hlbšie
  let ty = null, kn = KT;
  const car = { setTyre(o) { for (const q in SURFACE) tab[q] = tyreModel({ ...o, surface: q }); ty = car.tyre = tab.dirt; for (const t of tys) Object.assign(t, ty); kn = stiff(ty.sink) * f / k; car.sink = ty.sink * k; car.bar = ty.psi * .0689 * f / (k * k); ty.len *= k; }, D, sink: 0, bodies: B, th: zeros(), om: zeros(), N: W.map(() => N0), slip: zeros(), v: 0, oe: 0, sun: 0, ru: 0, rth: zeros(), stats: { steps: 0 } };
  // telesá: rám, nápravy, riadiace čapy (ľ., p. pre každú riadenú nápravu), kolesá (ľ., p. pre každú nápravu)
  const side = i => i & 1 ? 1 : -1, hub0 = D.iW(0), kn0 = 1 + n;
  const HOME = [[0, 0, 0], ...axles.map(a => [a.x, R, 0]), ...KN.map(i => [axles[D.steered[i >> 1]].x, R, side(i) * D.king]), ...W.map(i => [axles[i >> 1].x, R, side(i) * D.track])].map(S3);
  const COM = [D.xm * k, .70 * k, 0];
  function body(i, p, m, I, com = [0, 0, 0]) {
    const d = b3.b3DefaultBodyDef(); d.type = b3.b3BodyType.b3_dynamicBody; d.position = p; d.rotation = YQ(); d.enableSleep = false; d.allowFastRotation = true;
    const id = b3.b3CreateBody(world, d), h = [0, 1, 2].map(a => sqrt(max(1e-4, 1.5 / m * (I[0] + I[1] + I[2] - 2 * I[a])))); // kváder s danou zotrvačnosťou
    const sd = b3.b3DefaultShapeDef(); sd.density = m / (8 * h[0] * h[1] * h[2]); sd.filter = { categoryBits: 2n, maskBits: 0n, groupIndex: -1 };
    const c = (x, y, z) => [com[0] + x * h[0], com[1] + y * h[1], com[2] + z * h[2]], pts = []; for (const x of [-1, 1]) for (const y of [-1, 1]) for (const z of [-1, 1]) pts.push(...c(x, y, z));
    const hull = b3.b3CreateHull(new Float32Array(pts)); b3.b3CreateHullShape(id, sd, hull); b3.b3DestroyHull(hull);
    return B[i] = { id, m, com, p: p.slice(), q: YQ(), v: [0, 0, 0], w: [0, 0, 0], c: add(p, com), F: [0, 0, 0], T: [0, 0, 0], p0: p.slice(), q0: YQ() };
  }
  const solid = (i, mu) => { const sd = b3.b3DefaultShapeDef(); sd.density = 0; sd.updateBodyMass = false; sd.baseMaterial.friction = mu; sd.filter = { categoryBits: 2n, maskBits: 1n, groupIndex: -1 }; sd.enableHitEvents = true; sd.baseMaterial.userMaterialId = i === 0 ? 11n : i <= n ? 12n : 13n; return sd; };
  const capsule = (i, a, b, r, mu = .5) => b3.b3CreateCapsuleShape(B[i].id, solid(i, mu), { center1: a, center2: b, radius: r });
  const joint = (def, a, b, pa, pb, qa = ID, qb = ID) => { def.base.bodyIdA = B[a].id; def.base.bodyIdB = B[b].id; def.base.localFrameA = { position: pa, quaternion: qa }; def.base.localFrameB = { position: pb, quaternion: qb }; return def; };
  const still = (p, q) => { const d = b3.b3DefaultBodyDef(); d.position = p; if (q) d.rotation = q; return b3.b3CreateBody(world, d); };
  const hard = (mu = .6, id = 1) => { const sd = b3.b3DefaultShapeDef(); sd.baseMaterial.friction = mu; sd.baseMaterial.userMaterialId = BigInt(id); /* 1 zem, 2 drevo, 3 kameň, 4 stavba */ sd.filter = { categoryBits: 1n, maskBits: 2n, groupIndex: 0 }; return sd; };
  const sf = [0, 0, 0, 0, 0, 0]; // v blate rám a skrine nápravy pôdu odhrnú, preto je pevná zem nižšie
  // Pevná zem pre rám, nápravy a ráfiky: okno 40 x 40 m, ktoré ide s autom. Nové okno sa počíta po riadkoch počas 0,35 s jazdy, naraz by to na tablete zastavilo obraz.
  // hc je stred hotového okna, uloha je rozpočítané okno, oboje v súradniciach sveta. Bez dt (štart, presun) sa okno dopočíta hneď.
  const GN = 161, GC = .25; let uloha = null;
  function groundShape(dt) {
    const f = B[0].p, O = ter.org, x0 = Math.round(f[0] / 4) * 4 + O[0], z0 = Math.round(f[2] / 4) * 4 + O[1], dx = max(abs(x0 - hc[0]), abs(z0 - hc[1])); if (!uloha) { if (dx < 8) return; uloha = { x: x0, z: z0, j: 0, a: new Float32Array(GN * GN) }; }
    if (dx > 100) uloha = { x: x0, z: z0, j: 0, a: uloha.a }; const u = uloha, po = !dt || dx >= 12 ? GN : min(GN, u.j + Math.ceil(GN * dt / .35));
    for (; u.j < po; u.j++) for (let i = 0; i < GN; i++) { const x = u.x - 20 + i * GC, z = u.z - 20 + u.j * GC; let y = map.ground(x, z, sf) - .03; y -= max(.26 * clamp((sf[0] - .2) * 2, 0, 1), map.mudDepth(x, z, sf[0], sf[1])); for (const d of map.decks) { const u = (x - d.x) * d.dx + (z - d.z) * d.dz, v = -(x - d.x) * d.dz + (z - d.z) * d.dx; if (abs(u) < d.hl && abs(v) < d.hw) y = max(y, d.y - .02); } u.a[u.j * GN + i] = y; }
    if (u.j < GN) return; if (hfShape) b3.b3DestroyBody(gb); if (hf) b3.b3DestroyHeightField(hf);
    hf = b3.b3CreateHeightField(u.a, GN, GN, [GC, 1, GC]); gb = still([u.x - 20 - O[0], 0, u.z - 20 - O[1]]); hfShape = b3.b3CreateHeightFieldShape(gb, hard(), hf); hc = [u.x, u.z]; uloha = null;
  }
  function obstacles(force) { // stromy, kamene a stavby v okolí auta
    const f = B[0].p, O = ter.org, x = f[0] + O[0], z = f[2] + O[1]; if (!force && hypot(x - oc[0], z - oc[1]) < 6) return; oc = [x, z]; for (const b of obst) b3.b3DestroyBody(b); obst = [];
    map.near(x, z, 20, (px, py, pz, h, k) => { if (k < 3) { const b = still([px - O[0], py, pz - O[1]]); b3.b3CreateCapsuleShape(b, hard(.5, 2), { center1: [0, 0, 0], center2: [0, 2.5, 0], radius: .16 + h * .006 }); obst.push(b); } else if (k === 4 && h > .8) { const b = still([px - O[0], py + h * .02, pz - O[1]]); b3.b3CreateSphereShape(b, hard(.7, 3), { center: [0, 0, 0], radius: h * .68 }); obst.push(b); } else if (k === 5) { const b = still([px - O[0], py, pz - O[1]]); b3.b3CreateSphereShape(b, hard(.55, 2), { center: [0, 0, 0], radius: h }); obst.push(b); } });
    for (const s of map.solids) if (hypot(s.p[0] - x, s.p[2] - z) < 34) { const b = still([s.p[0] - O[0], s.p[1], s.p[2] - O[1]], [0, sin(s.ry / 2), 0, cos(s.ry / 2)]), p = []; for (const i of [-1, 1]) for (const j of [-1, 1]) for (const k of [-1, 1]) p.push(i * s.h[0], j * s.h[1], k * s.h[2]); const u = b3.b3CreateHull(new Float32Array(p)); b3.b3CreateHullShape(b, hard(.5, s.zvuk || 4), u); b3.b3DestroyHull(u); obst.push(b); }
  }
  function rebase() { // počiatok fyziky ide s autom, aby čísla ostali malé a presné
    const f = B[0].p; if (hypot(f[0], f[2]) < 64) return; const dx = -Math.round(f[0] / 32) * 32, dz = -Math.round(f[2] / 32) * 32; ter.org[0] -= dx; ter.org[1] -= dz;
    for (const b of B) { for (const p of [b.p, b.p0, b.c]) { p[0] += dx; p[2] += dz; } b3.b3Body_SetTransform(b.id, b.p, b.q); } if (hfShape) b3.b3Body_SetTransform(gb, [hc[0] - 20 - ter.org[0], 0, hc[1] - 20 - ter.org[1]], ID); oc = [1e9, 1e9]; bezDruhych();
  }
  function touch(dt) { // povrch pod každým kolesom, vyjazdené koľaje a odpor vody
    const O = ter.org; for (const i of W) { const b = B[hub0 + i], x = b.p[0] + O[0], z = b.p[2] + O[1], s = map.surf(x, z, surf[i]); let on = false; for (const d of map.decks) { const u = (x - d.x) * d.dx + (z - d.z) * d.dz, v = -(x - d.x) * d.dz + (z - d.z) * d.dx; if (abs(u) < d.hl && abs(v) < d.hw) on = true; }
      const m = on ? 0 : clamp((s[0] - .2) / .5, 0, 1), base = on || s[2] > .5 ? tab.rock : tab.dirt, t = tys[i]; for (const q of ['peak', 'slide', 'roll', 'K']) t[q] = base[q] + (tab.mud[q] - base[q]) * m; t.lug = 1; t.z = 0; t.soft = m > .4; t.m = m;
      // Blato: koleso sa zabára podľa zaťaženia, preklzom sa zahrabáva až na pevné dno. Odpor rastie s hĺbkou koľaje a s rýchlosťou.
      const v = hypot(b.v[0], b.v[2]), sl = abs(car.slip[i]), Dm = on ? 0 : map.mudDepth(x, z, s[0], s[1]), have = max(0, -map.ruts.at(x, z)), q = clamp(car.N[i] / N0 * press, 0, 1.6);
      const sit = Dm * (.30 + .26 * q) + .012, dig = min(Dm + .012, max(have, sit) + sl * dt * .035 * m), dep = max(sit, dig); t.z = min(have, dep); t.D = Dm; t.gx = map.height(x + .6, z) - map.height(x - .6, z); t.gz = map.height(x, z + .6) - map.height(x, z - .6); t.gx /= 1.2; t.gz /= 1.2;
      t.roll += m * 1.05 * clamp(t.z / (2 * RR), 0, 1) ** .7 + m * v * (.006 + .03 * t.z); t.peak *= 1 - .22 * m * clamp(t.z / .3, 0, 1);
      if (!on && car.N[i] > .14 * N0 && (v > .1 || sl > .15)) { const a = qrot(b.q, [0, 0, 1]), l = hypot(a[0], a[2]) || 1; map.ruts.stamp(x, z, a[2] / l, -a[0] / l, dep, clamp((v * .9 + sl * .5) * dt * 6, 0, .6), .10 + .26 * m, k); ter.dirty(x, z); }
      const wy = map.waterAt(x, z); t.w = clamp((wy - b.p[1] + RR) / (2 * RR), 0, 1); t.wy = wy; map.wl.flow(x, z, t.fl ??= [0, 0]); }
    for (const e of bod) { const b = B[e.b], x = b.p[0] + O[0], z = b.p[2] + O[1]; map.surf(x, z, sf); e.D = map.mudDepth(x, z, sf[0], sf[1]); e.g = e.D > .02 ? map.ground(x, z) : -99; e.wy = map.waterAt(x, z); e.fl = map.wl.flow(x, z, e.fl || [0, 0]); }
  }
  const bod = [...axles.map((_, a) => 1 + a), 0].map(b => ({ b, D: 0, g: -99, wy: -99 })); // čo sa deje pod nápravami a pod rámom
  car.setTyre({ psi: 18, tread: 'mt' }); car.wheelSurf = surf; car.ground = tys; car.under = bod; car.org = ter.org;
  car.reset = (x, z, yaw) => {
    if (world) { b3.b3DestroyWorld(world); if (hf) b3.b3DestroyHeightField(hf); hf = hfShape = null; uloha = null; obst = []; cudz.clear(); }
    ter.org[0] = x; ter.org[1] = z; car.cable = null; yaw0 = yaw; ter.clear(); map.ruts.center(x, z); hc = [1e9, 1e9]; oc = [1e9, 1e9];
    const wd = b3.b3DefaultWorldDef(); wd.gravity = [0, -GR, 0]; world = b3.b3CreateWorld(wd); B.length = 0;
    const o = [0, 0, 0], turn = p => [p[0] * cos(yaw) + p[2] * sin(yaw), p[1], -p[0] * sin(yaw) + p[2] * cos(yaw)]; let y0 = -999; for (const i of W) { const w = turn(HOME[hub0 + i]); for (let a = -.3; a < .31; a += .1) for (let c = -.3; c < .31; c += .1) y0 = max(y0, ter.sample(w[0] + a * k, w[2] + c * k, o)[0] - car.sink); }
    const at = i => add(turn(HOME[i]), [0, y0, 0]);
    { const a = .3 * k * k, b = .1090 * wb * wb; body(0, at(0), MB, [a * MB, (a + b) * MB, (a / 1.91 + b) * MB], COM); }
    const kk = k * k, ma = D.mass.axle / 90 * kk, mk = D.mass.knuckle / 14 * kk;
    axles.forEach((_, a) => body(1 + a, at(1 + a), D.mass.axle, [15 * ma, 15 * ma, 1.6 * ma]));
    KN.forEach(i => body(kn0 + i, at(kn0 + i), D.mass.knuckle, [.22 * mk, .22 * mk, .25 * mk]));
    W.forEach(i => body(hub0 + i, at(hub0 + i), MW, [IW * .6035, IW * .6035, IW]));
    // dotyk pevných častí s terénom
    const cap = (i, a, b, r) => capsule(i, S3(a), S3(b), r * k), path = railPath(D), zs = D.zs;
    for (const s of [-1, 1]) for (let i = 1; i < path.length; i++) cap(0, [...path[i - 1], s * zs], [...path[i], s * zs], .05);
    for (const a of axles) for (const s of [-1, 1]) cap(0, [a.x - a.sx * .68, .425, s * zs], [a.x - a.sx * .68, .6, s * zs], .042); // držiaky spodných ramien
    for (const x of [D.F + .65, -D.B - .65]) cap(0, [x, .81, -.6], [x, .81, .6], .06); cap(0, [.6, .64, 0], [-.1, .60, -.05], .11);
    axles.forEach((a, i) => { cap(1 + i, [0, 0, -D.king + .08], [0, 0, D.king - .08], .045); b3.b3CreateSphereShape(B[1 + i].id, solid(1 + i, .5), { center: [0, 0, (a.sx > 0 ? D.dz : 0) * k], radius: .14 * k }); });
    { const m = 20, pts = []; for (const z of [-.13, .13]) for (let q = 0; q < m; q++) pts.push(cos(q / m * 2 * PI) * (R - .11) * k, sin(q / m * 2 * PI) * (R - .11) * k, z * k); // ráfik: keď sa pneumatika úplne stlačí
      const h = b3.b3CreateHull(new Float32Array(pts)); W.forEach(i => b3.b3CreateHullShape(B[hub0 + i].id, solid(hub0 + i, .6), h)); b3.b3DestroyHull(h); }
    // kabína naráža do stromov, skál a zeme; hmotnosť nepridáva, tá je už v podvozku
    for (const [x0, x1, y0, y1, w0, w1] of D.hull || []) { const pts = []; for (const x of [x0, x1]) for (const [y, w] of [[y0, w0], [y1, w1]]) for (const s of [-1, 1]) pts.push(D.F * k + x, y, s * w); const h = b3.b3CreateHull(new Float32Array(pts)); b3.b3CreateHullShape(B[0].id, solid(0, .35), h); b3.b3DestroyHull(h); }
    ntv = []; naloz();
    // ramená a Panhardove tyče
    const hinge = () => { const d = b3.b3DefaultRevoluteJointDef(); d.base.constraintHertz = 240; d.base.constraintDampingRatio = 5; return d; }; // tuhé ložiská a čapy, inak sa koleso pod záťažou v náboji vykláňa a kýva
    J.links = links.map(l => { const d = joint(b3.b3DefaultDistanceJointDef(), 0, l.axle + 1, l.b, l.a); d.length = l.L; d.base.constraintHertz = 45; d.base.constraintDampingRatio = 1; return b3.b3CreateDistanceJoint(world, d); }); // mierne poddajné silentbloky
    // riadiace čapy a ložiská kolies: os kĺbu je z
    J.steer = KN.map(i => { const a = kingpins[i & 1], t = norm(cross([0, 0, 1], a)), g = Math.acos(clamp(a[2], -1, 1)) / 2, q = [t[0] * sin(g), t[1] * sin(g), t[2] * sin(g), cos(g)];
      const d = joint(hinge(), 1 + D.steered[i >> 1], kn0 + i, [0, 0, side(i) * D.king * k], [0, 0, 0], q, q); d.enableLimit = true; return b3.b3CreateRevoluteJoint(world, d); });
    J.hub = W.map(i => { const q = kOf(i); return b3.b3CreateRevoluteJoint(world, q >= 0 ? joint(hinge(), kn0 + q, hub0 + i, [0, 0, side(i) * (D.track - D.king) * k], [0, 0, 0]) : joint(hinge(), 1 + (i >> 1), hub0 + i, [0, 0, side(i) * TR], [0, 0, 0])); });
    Object.assign(car, { ang: zeros(), st: W.map(() => [0, 0]), tw: axles.map(() => 0), lk: axles.map(() => 0), integ: 0, oe: 0, stuck: 0, h0: null }); car.om.fill(0); car.ru = 0; car.th.fill(0); car.rth.fill(0); car.sun = 0; acc = 0; read(); snap(); real(); groundShape(); obstacles(true);
  };
  // Korba a náklad: ich telesá patria rámu, hmotnosť a ťažisko sa prepočítajú z tvarov. Pri zaťažení zaberú prídavné perá, ktorých tuhosť rastie s nákladom, preto naložené auto vzadu sadne asi o polovicu zdvihu a nezostane na dorazoch.
  // Riadené nápravy majú predpätie podľa nákladu a držia výšku. Keby sadli o 4 cm, tiahlo riadenia by proti Panhardovej tyči natočilo kolesá o 0,07 až 0,12° a naložené auto by samo zatáčalo. Z toho istého dôvodu sú vpredu tuhšie aj pri odľahčení: naložené auto si pri plnom plyne sadá dozadu a zdvihnutý predok by ťahal do strany.
  // nq: podiel nákladu na jednu pružinu, nh: prídavná tuhosť, nt: násobok tlmenia
  let nakl = [], ntv = [], nq = axles.map(() => 0), nh = axles.map(() => 0), nt = axles.map(() => 1);
  function naloz() { const b = B[0]; if (!nakl.length && !ntv.length) return; for (const s of ntv) b3.b3DestroyShape(s, false); ntv = []; let M = 0, mx = 0;
    for (const [x0, x1, y0, y1, w, m] of nakl) { const pts = []; for (const x of [x0, x1]) for (const y of [y0, y1]) for (const z of [-w, w]) pts.push(D.F * k + x, y, z); const h = b3.b3CreateHull(new Float32Array(pts)), sd = solid(0, .45); sd.density = m / ((x1 - x0) * (y1 - y0) * 2 * w); ntv.push(b3.b3CreateHullShape(b.id, sd, h)); b3.b3DestroyHull(h); M += m; mx += m * (D.F * k + (x0 + x1) / 2); }
    b3.b3Body_ApplyMassFromShapes(b.id); const c = b3.b3Body_GetLocalCenterOfMass([0, 0, 0], b.id) || [0, 0, 0]; b.m = b3.b3Body_GetMass(b.id); b.com = [c[0], c[1], c[2]]; car.nakladKg = M;
    const pr = axles.filter(a => a.sx > 0), za = axles.filter(a => a.sx < 0), str = l => l.reduce((s, a) => s + a.x, 0) / l.length * k, q = M ? clamp((mx / M - str(pr)) / (str(za) - str(pr)), 0, 1.3) : 0; // aká časť nákladu leží na zadných nápravách
    axles.forEach((a, i) => { nq[i] = M * GR * (a.sx > 0 ? (1 - q) / pr.length : q / za.length) / 2; nh[i] = max(0, nq[i], a.sx > 0 ? .35 * M * GR / pr.length / 2 : 0) / (.5 * sp.up); nt[i] = 1 + .7 * (sqrt((sp.k + nh[i]) * (F0 + max(0, nq[i])) / (sp.k * F0)) - 1); }); }
  car.nakladKg = 0; car.nalozit = t => { nakl = t; obrys(); if (world && B.length) { naloz(); read(); snap(); real(); } };
  // údaje pre zvuk: fyzika ich len zapisuje, sama ich nikdy nečíta. Zvuk si ich raz za snímku vezme cez car.zvuk().
  const novy = () => ({ t: 0, mot: 0, narazy: [], doraz: axles.map(() => [0, 0]), pruz: axles.map(() => 0) }); car.zv = novy(); car.zvuk = () => { const z = car.zv; car.zv = novy(); return z; }; // mot: súčet momentu motora voči najvyššiemu, doraz: rýchlosť, akou náprava narazila na doraz (vľavo, vpravo), pruz: najrýchlejší pohyb pruženia
  let eb = null; function hits() { eb ??= b3.createEventsBuffer(); b3.getEvents(eb, world); for (let i = 0, m = b3.getNumContactHitEvents(eb); i < m && car.zv.narazy.length < 24; i++) { b3.getContactHitEventAt(HIT, eb, i); const a = Number(HIT.userMaterialIdA), b = Number(HIT.userMaterialIdB); car.zv.narazy.push([HIT.approachSpeed, max(a, b), min(a, b)]); } } // [rýchlosť m/s, čo na aute (11 rám, 12 náprava, 13 koleso), do čoho]
  const HIT = b3.createContactHitEvent(), naraz = axles.map(() => [0, 0]);
  /* ---------- autá ostatných hráčov ---------- */
  // Každý hráč počíta len svoje auto. Cudzie je tu poloha zo siete, preto dotyk rieši pružný nárazník okolo neho: silu z tej istej hĺbky počítajú obaja,
  // takže sa autá dajú tlačiť. Vnútri je pevné jadro, ktorým sa prejsť nedá. druhi: { id, p, q, v, hmot, box: [x0, x1, y0, y1, w] }, p, q a v sú vo svete.
  car.druhi = []; const cudz = new Map(), JADRO = .35; car.hmot = () => D.mass.total + car.nakladKg; const obrys = () => { const T = [...(D.hull || []), ...nakl], F = D.F * k; car.box = [min(-(D.B + .65) * k, ...T.map(h => F + h[0])), max((D.F + .65) * k, ...T.map(h => F + h[1])), .45 * k, max(1.0 * k, ...T.map(h => h[3])), (D.track + .146) * k].map(v => Math.round(v * 100) / 100); }; obrys();
  car.zem = (x, z) => x === undefined ? ter.clear() : ter.dirty(x + .5, z + .5); // iný hráč vyjazdil koľaj v štvorci 1 x 1 m
  function bezDruhych() { for (const c of cudz.values()) b3.b3DestroyBody(c.id); cudz.clear(); }
  function jadra(dt) { const O = ter.org, su = new Set(); for (const d of car.druhi) { const p = [d.p[0] - O[0], d.p[1], d.p[2] - O[1]]; if (hypot(p[0] - B[0].p[0], p[2] - B[0].p[2]) > 30) continue; su.add(d.id); let c = cudz.get(d.id); if (c && c.box !== d.box.join()) { b3.b3DestroyBody(c.id); c = null; }
      if (!c) { const o = b3.b3DefaultBodyDef(), [x0, x1, y0, y1, w] = d.box, P = []; o.type = b3.b3BodyType.b3_kinematicBody; o.position = p; o.rotation = d.q; c = { id: b3.b3CreateBody(world, o) }; for (const x of [x0 + JADRO, x1 - JADRO]) for (const y of [y0, y1 - .1]) for (const s of [-1, 1]) P.push(x, y, s * (w - JADRO)); const h = b3.b3CreateHull(new Float32Array(P)); b3.b3CreateHullShape(c.id, hard(.4, 4), h); b3.b3DestroyHull(h); c.box = d.box.join(); c.p = p; cudz.set(d.id, c); }
      else { if (len(sub(p, c.p)) > 2) b3.b3Body_SetTransform(c.id, p, d.q); b3.b3Body_SetTargetTransform(c.id, { position: p, quaternion: d.q }, dt, true); c.p = p; } }
    for (const [id, c] of cudz) if (!su.has(id)) { b3.b3DestroyBody(c.id); cudz.delete(id); } }
  const obd = (p, q, [x0, x1, , , w]) => { const X = qrot(q, [1, 0, 0]), l = hypot(X[0], X[2]) || 1, f = [X[0] / l, X[2] / l], m = (x0 + x1) / 2; return { c: [p[0] + X[0] * m, p[2] + X[2] * m], f, r: [-f[1], f[0]], a: (x1 - x0) / 2, b: w }; };
  const rohy = o => [[1, 1], [1, -1], [-1, 1], [-1, -1]].map(([i, j]) => [o.c[0] + o.f[0] * o.a * i + o.r[0] * o.b * j, o.c[1] + o.f[1] * o.a * i + o.r[1] * o.b * j]), vnutri = (o, p) => { const x = p[0] - o.c[0], z = p[1] - o.c[1]; return abs(x * o.f[0] + z * o.f[1]) <= o.a + .02 && abs(x * o.r[0] + z * o.r[1]) <= o.b + .02; };
  car.dotyk = 0; function naraznik() { car.dotyk = 0; if (!car.druhi.length) return; const O = ter.org, b = B[0], A = obd(b.p, b.q, car.box); for (const d of car.druhi) { const p = [d.p[0] - O[0], d.p[1], d.p[2] - O[1]]; if (hypot(p[0] - b.p[0], p[2] - b.p[2]) > 14 * k + 8 || abs(p[1] - b.p[1]) > 1.6) { d.dot = false; continue; }
      const C = obd(p, d.q, d.box), dx = A.c[0] - C.c[0], dz = A.c[1] - C.c[1]; let h = 1e9, n = null; for (const u of [A.f, A.r, C.f, C.r]) { const s = dx * u[0] + dz * u[1], e = [A, C].reduce((t, o) => t + o.a * abs(o.f[0] * u[0] + o.f[1] * u[1]) + o.b * abs(o.r[0] * u[0] + o.r[1] * u[1]), 0) - abs(s); if (e < h) { h = e; n = s < 0 ? [-u[0], -u[1]] : u; } if (e <= 0) break; }
      if (h <= 0) { d.dot = false; continue; } const R4 = [...rohy(A).filter(q => vnutri(C, q)), ...rohy(C).filter(q => vnutri(A, q))], c = R4.length ? [R4.reduce((t, q) => t + q[0], 0) / R4.length, R4.reduce((t, q) => t + q[1], 0) / R4.length] : [(A.c[0] + C.c[0]) / 2, (A.c[1] + C.c[1]) / 2];
      const at = [c[0], b.p[1] + .8 * k, c[1]], rv = sub(vel(b, at), d.v), vn = rv[0] * n[0] + rv[2] * n[1], M = car.hmot(), m = min(M, d.hmot), Kp = GR * m / JADRO, F = clamp(Kp * min(h, .6) - vn * .9 * sqrt(Kp * M * d.hmot / (M + d.hmot)), 0, 4 * m * GR), tx = rv[0] - n[0] * vn, tz = rv[2] - n[1] * vn, tl = hypot(tx, tz), t = .3 * F * min(1, tl / .3) / (tl || 1);
      // Náraz: hybnosť si autá vymenia hneď pri prvom dotyku, každý hráč ju pripočíta svojmu autu. Bez toho by druhé auto pôsobilo ako múr.
      const vr = (d.v[0] - b.v[0]) * n[0] + (d.v[2] - b.v[2]) * n[1]; if (!d.dot && vn < -.8) { car.zv.narazy.push([-vn, 11, 4]); if (vr > 1 && !(d.kedy > car.stats.steps - 200)) { d.kedy = car.stats.steps; d.raz = { n: 20, F: 1.1 * vr * M * d.hmot / (M + d.hmot) / (20 * STEP), u: n }; } } d.dot = true;
      if (d.raz && d.raz.n-- > 0) push(b, [d.raz.u[0] * d.raz.F, 0, d.raz.u[1] * d.raz.F], [c[0], b.c[1], c[1]]); car.dotyk = max(car.dotyk, F); push(b, [n[0] * F - tx * t, 0, n[1] * F - tz * t], at); } }
  const read = () => { for (const b of B) { b3.b3Body_GetTransform(b.p, b.q, b.id); b3.b3Body_GetLinearVelocity(b.v, b.id); b3.b3Body_GetAngularVelocity(b.w, b.id); b.c = add(b.p, qrot(b.q, b.com)); b.F.fill(0); b.T.fill(0); } };
  const real = () => { // skutočný pohyb kolesa z rozdielu polôh; rýchlosť z riešiča má pod záťažou malú stálu odchýlku a pneumatika by podľa nej pomaly liezla
    for (let i = hub0; i < hub0 + nw; i++) { const b = B[i], [x, y, z, w] = b.q, [a, c, d, e] = b.q0, g = (w * e + x * a + y * c + z * d < 0 ? -2 : 2) / STEP;
      b.vr = mul(sub(b.p, b.p0), 1 / STEP); b.wr = [(x * e - w * a - y * d + z * c) * g, (y * e - w * c - z * a + x * d) * g, (z * e - w * d - x * c + y * a) * g]; } };
  const snap = () => { for (const b of B) { b.p0 = b.p.slice(); b.q0 = b.q.slice(); } car.th0 = car.th.slice(); car.rth0 = car.rth.slice(); car.sun0 = car.sun; };
  const push = (b, f, at) => { const t = cross(sub(at, b.c), f); for (let i = 0; i < 3; i++) { b.F[i] += f[i]; b.T[i] += t[i]; } };
  const twist = (b, t) => { for (let i = 0; i < 3; i++) b.T[i] += t[i]; };
  const pt = (b, l) => add(b.p, qrot(b.q, l)), vel = (b, p) => add(b.v, cross(b.w, sub(p, b.c)));

  /* smery kolesa: Z os otáčania, X dopredu, Y hore */
  const frame = (q, out) => { const Z = qrot(q, [0, 0, 1]), Y = norm([-Z[1] * Z[0], 1 - Z[1] * Z[1], -Z[1] * Z[2]]); out.Z = Z; out.Y = Y; out.X = cross(Y, Z); return out; };
  const o3 = [0, 0, 0], fr = {};
  function under(i, x, z, ctrl) { if (ter.kind === 'rig') { rollAt((x - HOME[hub0 + i][0]) / k, o3); o3[0] = o3[0] * k + ROLL_Y * k + ctrl.rigH[i]; return o3; } return ter.sample(x, z, o3); }
  const dxk = dxs.map(d => d * k), lowk = low.map(d => d * k), DZk = DZ * k;
  car.print = (i, C, q, ctrl, out) => { const f = frame(q, {}); for (let j = 0; j < 3; j++) for (let k = 0; k < NX; k++) { const w = (j - 1) * DZk; out[j * NX + k] = under(i, C[0] + f.X[0] * dxk[k] + f.Z[0] * w - f.Y[0] * lowk[k], C[2] + f.X[2] * dxk[k] + f.Z[2] * w - f.Y[2] * lowk[k], ctrl)[0]; } return f; };
  // navijak: lano medzi rámom a kotvou len ťahá, bubon ho skracuje, kým stačí jeho sila
  // lano k autu iného hráča je dlhšie a pružnejšie (kinetické): druhé auto vidíme s oneskorením a tuhé lano by sa rozkmitalo. Obaja hráči počítajú tú istú silu, každý na svojom aute.
  const TM = MB * GR * 1.4, REEL = .8; car.cable = null;
  car.hook = (p, front) => { const x = front ? (D.F + .62) * k : -(D.B + .62) * k, c = car.cable = { p, at: [x, .74 * k, 0], T: 0, L: 0, pull: false, front }, O = ter.org; c.L = len(sub(pt(B[0], c.at), [p[0] - O[0], p[1], p[2] - O[1]])) + .15; return c; };
  car.lana = []; const PRUZ = 1.5; // laná, ktorými nás ťahajú iní: { at, p, v, L, hmot }
  function kineticke(c) { const M = min(car.hmot(), c.hmot), Tm = 1.4 * M * GR, O = ter.org, a = pt(B[0], c.at), d = sub([c.p[0] - O[0], c.p[1], c.p[2] - O[1]], a), l = len(d) || 1, u = mul(d, 1 / l), v = dot(sub(c.v, vel(B[0], a)), u), e = l - c.L; c.T = e > 0 && e < 8 ? clamp(Tm * min(1, e / PRUZ) + v * M * 1.6, 0, Tm) : 0; c.Tm = Tm; c.e = e; if (c.T) push(B[0], mul(u, c.T), a); }
  function winch() { for (const c of car.lana) kineticke(c); const c = car.cable; if (!c) return; if (c.hrac) { if (c.pull && c.T < c.Tm * .97 && c.L > 3) c.L = max(3, c.L - (c.T ? 1 : 3) * REEL * STEP); kineticke(c); if (c.e > PRUZ * 1.3) c.L += c.e - PRUZ * 1.3; return; } const O = ter.org, a = pt(B[0], c.at), d = sub([c.p[0] - O[0], c.p[1], c.p[2] - O[1]], a), l = len(d), u = mul(d, 1 / l), v = -dot(vel(B[0], a), u); if (c.pull && c.T < TM * .97 && c.L > 3) c.L = max(3, c.L - (c.T ? 1 : 3) * REEL * STEP);
    const e = l - c.L; c.T = e > 0 ? clamp(TM * e / (.22 * k) + v * MB * 3, 0, TM) : 0; if (e > .3 * k) c.L = l - .3 * k; if (c.T) push(B[0], mul(u, c.T), a); }
  car.belly = 0; const span = wb / (2.6 * k); // dlhší rám hrnie viac blata a vody
  function mire() { winch(); // skriňa nápravy a rám, ktoré sa dotknú blata, ho hrnú pred sebou a čiastočne na ňom ležia; voda auto nadnáša, brzdí a prúd ho tlačí
    car.belly = 0; for (const e of bod) { const b = B[e.b], fr0 = e.b === 0, low = b.p[1] + (fr0 ? .52 : -.13) * k, w = (fr0 ? .7 * span : .55) * k, d = clamp(e.g - low, 0, min(.35 * k, e.D + .03));
      if (d > 0 && e.D > .02) { const v = hypot(b.v[0], b.v[2]), F = w * d * (8500 + 6000 * v), q = F * min(1, v / .12) / max(v, .12); car.belly = max(car.belly, d); push(b, [-b.v[0] * q, w * .40 * 24000 * k * min(1, d / (.16 * k)) - b.v[1] * 900 * f, -b.v[2] * q], b.c); }
      const im = e.wy - low; if (im > 0) { const kk = k * k * (fr0 ? span : 1), a = (fr0 ? 1.1 * min(im / k, .35) : .2) * kk, vx = b.v[0] - e.fl[0], vz = b.v[2] - e.fl[1], v = hypot(vx, vz); push(b, [-vx * v * 500 * a, 1000 * GR * kk * k * (fr0 ? .10 * min(1, im / (.3 * k)) : .018 * min(1, im / (.28 * k))) - b.v[1] * 300 * a, -vz * v * 500 * a], b.c); } } }
  function swim(i, ty) { if (!(ty.w > .02)) return; const b = B[hub0 + i], vx = b.v[0] - ty.fl[0], vz = b.v[2] - ty.fl[1], v = hypot(vx, vz), q = ty.w * (60 + 135 * v) * k * k; push(b, [-vx * q, 1000 * GR * .115 * k ** 3 * ty.w - b.v[1] * 160 * k * k * ty.w, -vz * q], b.c); twist(b, mul(b.w, -2.5 * ty.w * k ** 4)); } // pneumatika je plná vzduchu a nadnáša
  function tyre(i, ctrl, dt) { const ty = tys[i]; swim(i, ty);
    const b = B[hub0 + i], C = b.p, { X, Y, Z } = frame(b.q, fr), rig = ter.kind === 'rig'; let P = 0, nx = 0, nz = 0; const c = [0, 0, 0];
    for (let j = 0; j < 3; j++) for (let q = 0; q < NX; q++) {
      const w = (j - 1) * DZk, x = C[0] + X[0] * dxk[q] + Z[0] * w - Y[0] * lowk[q], y = C[1] + X[1] * dxk[q] + Z[1] * w - Y[1] * lowk[q], z = C[2] + X[2] * dxk[q] + Z[2] * w - Y[2] * lowk[q], g = under(i, x, z, ctrl), p = g[0] - y;
      if (p > 0) { P += p; nx -= p * g[1]; nz -= p * g[2]; c[0] += p * x; c[1] += p * g[0]; c[2] += p * z; }
    }
    const st = car.st[i]; if (P < 1e-6) { st[0] = st[1] = 0; car.N[i] *= .8; car.slip[i] = 0; return; }
    if (ty.m > 0 && !rig) { const q = .82 * ty.m; nx += (-ty.gx * P - nx) * q; nz += (-ty.gz * P - nz) * q; } // stena koľaje v blate povolí; jej odpor je už vo valivom odpore, kopec ostáva
    const n = norm([nx / P, 1, nz / P]), cp = mul(c, 1 / P), toC = sub(cp, C), dist = len(toC), sink = max(0, RR - dist), Re = RR - sink / 3, arm = mul(toC, Re / dist); // účinný polomer odvaľovania
    const V = add(b.vr, cross(b.wr, arm)), vg = rig ? ctrl.rigV[i] : 0;
    const N = max(0, (rig ? KT * BELT * f / k : kn) * P * hypot(nx / P, 1, nz / P) - TYRE.damp * f * tau / k * (dot(V, n) - vg * n[1]) * min(1, P / (.15 * k))); car.N[i] += (N - car.N[i]) * .1;
    // trenie: poddajný behúň, ktorý drží, kým sila neprekročí hranicu prilnavosti
    const t1 = norm(add(X, n, -dot(X, n))), t2 = cross(t1, n), su = dot(V, t1) - (rig ? car.ru * ctrl.rel[i] : 0), sv = dot(V, t2);
    const wr = abs(dot(b.w, Z)) * RR, sr = abs(su) / max(wr, .3), g = clamp((hypot(su, sv) / max(abs(dot(V, t1) - su) + wr, .5) - .15) / .35, 0, 1);
    const mu = rig ? .8 : (ty.peak + (ty.slide - ty.peak) * g) * (sr > .178 ? ty.lug : 1), lim = mu * N, kt = max(30000 * f / k, rig ? 170000 * f / k : min(260000 * f / k, lim / ty.K)), ct = TYRE.ct * f * tau / k; // šmyková deformácia pôdy K podľa Janosiho
    st[0] += su * dt; st[1] = (st[1] + sv * dt) / (1 + wr * dt / (.35 * k)); let f1 = -kt * st[0] - ct * su, f2 = -kt * st[1] - ct * sv; const ff = hypot(f1, f2);
    if (ff > lim) { const q = lim / (ff || 1); f1 *= q; f2 *= q; st[0] = -f1 / kt; st[1] = -f2 / kt; }
    car.slip[i] = su; if (rig) car.ru += (-f1 * ctrl.rel[i] / (300 * f) - car.ru * .1) * dt; // valce sú spojené a v zákrute sa točia rôzne rýchlo ako cesta pod kolesami
    push(b, add(add(mul(n, N), t1, f1), t2, f2), add(C, arm));
    const w = dot(b.w, Z), Tr = (rig ? .02 : ty.roll) * N * RR;
    if (!rig && ty.soft) { const v = dot(b.v, t1); push(b, mul(t1, -Math.sign(v) * min(ty.roll * N, abs(v) * 90 * f / dt)), b.c); } // zaborené koleso tlačí pôdu pred sebou, to uberá zo záberu
    else twist(b, mul(Z, -Math.sign(w) * min(Tr, abs(w) * .25 * IW / dt)));
  }
  function suspension() {
    const f = B[0];
    for (let a = 0; a < n; a++) { const A = B[1 + a], sw = (axles[a].sx > 0 ? SWAY[0] : SWAY[1]) * tq;
      for (const s of springs[a]) { const p = pt(f, s.b), q = pt(A, s.a), d = sub(p, q), L = len(d), c = s.L - L; let F = max(0, F0 + sp.k * c + (axles[a].sx > 0 ? nq[a] : 0) + (c > 0 || axles[a].sx > 0 ? nh[a] * c : 0)); if (c > sp.up) F += sp.bump * (c - sp.up); const u = mul(d, F / L); push(f, u, p); push(A, mul(u, -1), q); }
      for (const s of shocks[a]) { const p = pt(f, s.b), q = pt(A, s.a), d = sub(p, q), L = len(d), u = mul(d, 1 / L), v = dot(sub(vel(f, p), vel(A, q)), u); let F = -cs * nt[a] * v; const kde = L > s.L + sp.down ? 1 : L < s.L - sp.up ? -1 : 0, si = s.b[2] > 0 ? 1 : 0; if (kde && !naraz[a][si]) car.zv.doraz[a][si] = max(car.zv.doraz[a][si], abs(v)); naraz[a][si] = kde; car.zv.pruz[a] = max(car.zv.pruz[a], abs(v)); if (L > s.L + sp.down) F -= sp.bump * (L - s.L - sp.down); push(f, mul(u, F), p); push(A, mul(u, -F), q); }
      const x = qrot(f.q, [1, 0, 0]), roll = dot(cross(qrot(f.q, [0, 0, 1]), qrot(A.q, [0, 0, 1])), x); twist(f, mul(x, sw * roll)); twist(A, mul(x, -sw * roll)); }
  }
  car.hold = 0; car.bk = zeros();
  const wt = tq * tau, je = 6 * tq * k; // mierky uhlového tlmenia a zotrvačnosti
  function driveline(ctrl, dt) {
    const om = car.om, car1 = i => { const q = kOf(i); return q >= 0 ? kn0 + q : 1 + (i >> 1); }, axZ = W.map(i => qrot(B[car1(i)].q, [0, 0, 1]));
    for (const i of W) om[i] = -dot(sub(B[hub0 + i].w, B[car1(i)].w), axZ[i]);
    const low4 = ctrl.tc[1] === 'L', Tm = (low4 ? 11000 : 3400) * tq * n / 2; let load = 0;
    for (let a = 0; a < n; a++) {
      const i = a * 2, m = (om[i] + om[i + 1]) / 2, A = B[1 + a]; let T = 0;
      if (axles[a].sx < 0 || ctrl.tc[0] === '4') { car.tw[a] += (car.oe - m) * dt; T = 18000 * tq * car.tw[a] + 240 * wt * (car.oe - m); const l = Tm * 1.3; if (abs(T) > l) { T = clamp(T, -l, l); car.tw[a] = T / (18000 * tq); } } else car.tw[a] = 0; // skrut hriadeľov
      load += T; let t = [T / 2, T / 2];
      if (ctrl.lock[axles[a].sx > 0 ? 0 : 1]) { const d = om[i] - om[i + 1], ll = 7000 * tq, kl = 8000 * tq; car.lk[a] += d * dt; let l = kl * car.lk[a] + 105 * wt * d; if (abs(l) > ll) { l = clamp(l, -ll, ll); car.lk[a] = l / kl; } t[0] -= l; t[1] += l; } else car.lk[a] = 0; // uzávierka spojí hriadele
      for (const s of [0, 1]) { const q = i + s; let br = 0; // brzda pri státí drží koleso na mieste
        if (car.hold > 0) { const l = car.hold * 3000 * tq, kb = 16000 * tq; car.bk[q] += om[q] * dt; br = kb * car.bk[q] + 220 * wt * om[q]; if (abs(br) > l) { br = clamp(br, -l, l); car.bk[q] = clamp(car.bk[q], -l / kb, l / kb); } } else car.bk[q] = 0;
        const w = t[s] - br - 1.5 * tq * clamp(om[q] * 5, -1, 1), z = axZ[q]; twist(B[hub0 + q], mul(z, -w)); twist(A, mul(z, w)); }
      const x = qrot(A.q, [1, 0, 0]); twist(A, mul(x, T / FINAL)); twist(B[0], mul(x, -T / FINAL)); // reakcia kardanu
    }
    const roll = abs(om.reduce((s, v) => s + v, 0)) / nw * RR;
    if (ctrl.neutral) { // neutrál: motor je odpojený, auto sa z kopca rozíde; stojí, len kým vodič brzdí (brzda pôsobí priamo na kolesá)
      car.hold = ctrl.brake ? (roll < .5 ? min(1, car.hold + dt * 2.5) : min(.3, car.hold + dt * 1.5)) : 0; car.integ = 0; const Tb = -clamp(car.oe * 4 * wt * n / 2, -60 * tq * n / 2, 60 * tq * n / 2); car.oe += (Tb - load) / je * dt; car.sun += car.oe * FINAL * dt; return; }
    if (abs(ctrl.speed) < .02 && (car.hold > 0 || roll < (ctrl.coast ? .15 : .5))) { car.hold = min(1, car.hold + dt * (ctrl.coast ? 6 : 2.5)); car.integ *= 1 - min(1, dt * 12); } else car.hold = 0; // pri státí drží brzda, nie motor
    if (ctrl.coast && !car.hold) { // pustený plyn: auto voľne dobieha, brzdí ho len valivý odpor a motor (v redukcii viac)
      const e = tq * n / 2, q = wt * n / 2, l = (low4 ? 2500 : 250) * e, wm = 32 / k; car.integ = 0; const Tb = -clamp(car.oe * (low4 ? 250 : 12) * q, -l, l) - Math.sign(car.oe) * max(0, abs(car.oe) - wm) * 500 * q; car.oe += (Tb - load) / je * dt; car.zv.mot += Tb / Tm * dt; car.sun += car.oe * FINAL * (low4 ? LOW : 1) * dt; return; }
    const kp = 5000 * wt * n / 2, want = ctrl.speed / (RR - car.sink / 3), e = want - car.oe; const Th = ctrl.speed < 0 ? Tm : Tm * (ctrl.f ?? 1), Td = ctrl.speed < 0 ? Tm * (ctrl.f ?? 1) : Tm; car.integ = clamp(car.integ + e * 9000 * tq * n / 2 * dt, -Td, Th); // regulátor otáčok drží rýchlosť aj z kopca (brzdenie motorom)
    const Te = clamp(kp * e / (1 + kp * dt / je) + car.integ, -Td, Th); car.oe += (Te - load) / je * dt; car.tah = abs(Te) / Tm; car.zv.mot += Te / Tm * dt; car.sun += car.oe * FINAL * (low4 ? LOW : 1) * dt;
  }
  function straps() { // na skúšobni auto držia popruhy, ako na valcovej stolici
    const f = B[0], x = qrot(f.q, [1, 0, 0]), yaw = Math.atan2(-x[2], x[0]); const m = MB / 1400; push(f, [m * (-20000 * f.p[0] - 6000 * f.v[0]), 0, m * (-20000 * f.p[2] - 6000 * f.v[2])], add(f.c, [0, -.1 * k, 0])); twist(f, [0, m * (-20000 * yaw - 5000 * f.w[1]) * max(1, wb * wb / 6.76), 0]);
  }
  car.step = (dt, ctrl) => { // pevný krok 240 Hz, zvyšok sa doplní interpoláciou
    acc += min(dt, .1); let m = 0; const total = floor(acc / STEP + 1e-6);
    if (total && (car.druhi.length || cudz.size)) jadra(total * STEP);
    while (acc >= STEP - 1e-9) {
      snap(); acc -= STEP; m++; const q = m / total, c = { ...ctrl, rigH: ctrl.rigH.map((h, i) => (car.h0 ? car.h0[i] : h) * (1 - q) + h * q) }; c.rigV = ctrl.rigH.map((h, i) => car.h0 ? clamp((h - car.h0[i]) / (total * STEP), -2, 2) : 0);
      for (const i of KN) { const a = -ctrl.steer[i]; b3.b3RevoluteJoint_SetLimits(J.steer[i], a - .0002, a + .0002); } // tyče riadenia držia čap v danom uhle
      suspension(); driveline(c, STEP); for (const i of W) tyre(i, c, STEP); mire(); naraznik(); if (ter.kind === 'rig') straps();
      for (const b of B) { b3.b3Body_ApplyForceToCenter(b.id, b.F, true); b3.b3Body_ApplyTorque(b.id, b.T, true); }
      b3.b3World_Step(world, STEP, 4); hits(); car.zv.t += STEP; read(); real(); car.stats.steps++;
      for (const i of W) { const a = b3.b3RevoluteJoint_GetAngle(J.hub[i]); car.th[i] -= wrap(a - car.ang[i]); car.ang[i] = a; car.rth[i] += car.ru * ctrl.rel[i] / (ROLL_R * k) * STEP; }
    }
    if (total) car.h0 = ctrl.rigH.slice();
    if (total) { touch(total * STEP); rebase(); groundShape(total * STEP); obstacles(); }
    car.v = ter.kind === 'rig' ? -car.ru : dot(B[0].v, qrot(B[0].q, [1, 0, 0])); car.k = clamp(acc / STEP, 0, 1); return total;
  };
  car.steerAngle = i => -b3.b3RevoluteJoint_GetAngle(J.steer[i]);
  car.linkError = () => max(...links.map(l => abs(len(sub(pt(B[0], l.b), pt(B[l.axle + 1], l.a))) - l.L)));
  car.wheelOf = i => B[hub0 + i];
  car.free = () => { if (world) b3.b3DestroyWorld(world); if (hf) b3.b3DestroyHeightField(hf); world = hf = null; };
  return car;
}
