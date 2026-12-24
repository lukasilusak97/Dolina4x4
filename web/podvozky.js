// Typy podvozkov. Bez three.js, aby ich vedela načítať aj hra.
// Dĺžky náprav sú v modelových jednotkách: 1 jednotka = k metrov. Koleso má v modeli vždy polomer 0,42.
// axles idú spredu dozadu. x: poloha (0 = prídavná prevodovka), sx: 1 = ramená smerujú dozadu, -1 = dopredu,
// steer: podiel natočenia prvej nápravy (0 = pevná), thru: náprava posiela pohon ďalej na susednú nápravu.
// mass v kilogramoch: total celý podvozok, axle náprava, knuckle jeden čap, wheel jedno koleso.
const LIST = [
  { id: '4x4', name: '4×4', desc: 'Terénne auto', k: 1, track: .80, king: .68, zs: .42, dz: -.2, tyre: '33×11.5 R16 LT',
    modes: { '2H': '4×2', '4H': '4×4', '4L': '4×4 L' }, mass: { total: 1760, axle: 90, knuckle: 14, wheel: 38 }, pitY: .6581,
    axles: [{ x: 1.3, sx: 1, steer: 1 }, { x: -1.3, sx: -1, steer: 0 }], src: [] },
  { id: '6x6g', name: '6×6', desc: 'Terénne auto', ref: 'Mercedes G 63 6x6', // rázvor 3196 + 1100 mm, šírka 2110 mm, pneumatiky 37", 3775 až 4105 kg
    k: 1.119, track: .797, king: .677, zs: .42, dz: -.2, tyre: '37×12.5 R18',
    modes: { '2H': '6×4', '4H': '6×6', '4L': '6×6 L' }, mass: { total: 4000, axle: 160, knuckle: 24, wheel: 60 }, pitY: .662,
    axles: [{ x: 1.428, sx: 1, steer: 1 }, { x: -1.428, sx: -1, steer: 0, thru: 1 }, { x: -2.411, sx: -1, steer: 0 }],
    src: ['https://6-wheel-drive.org/vehicles/mercedes-g63-amg-6x6.html'] },
  { id: '6x6', name: '6×6', desc: 'Nákladiak', ref: 'MAN TGS MIL 6x6', // rázvor 3900 + 1400 mm, šírka 2550 mm, 14.00 R20, 33 000 - 22 000 kg
    k: 1.5, track: .70, king: .58, zs: .32, dz: -.12, tyre: '14.00 R20',
    modes: { '2H': '6×4', '4H': '6×6', '4L': '6×6 L' }, mass: { total: 11000, axle: 560, knuckle: 60, wheel: 150 }, pitY: .662,
    axles: [{ x: 1.3, sx: 1, steer: 1 }, { x: -1.3, sx: -1, steer: 0, thru: 1 }, { x: -2.2333, sx: -1, steer: 0 }],
    src: ['https://www.rheinmetall.com/Rheinmetall%20Group/brochure-download/Vehicle-Systems/D1215e0626-TGS-MIL-6x6.pdf'] },
  { id: '8x8', name: '8×8', desc: 'Nákladiak', ref: 'MAN TGS MIL 8x8', // rázvor 1800 + 3600 + 1400 mm, šírka 2550 mm, 14.00 R20, 41 000 - 28 500 kg
    k: 1.5, track: .70, king: .58, zs: .32, dz: -.12, tyre: '14.00 R20',
    modes: { '2H': '8×4', '4H': '8×8', '4L': '8×8 L' }, mass: { total: 12500, axle: 480, knuckle: 60, wheel: 150 }, pitY: .657,
    axles: [{ x: 2.4, sx: 1, steer: 1 }, { x: 1.2, sx: 1, steer: .705, thru: 1 }, { x: -1.2, sx: -1, steer: 0, thru: 1 }, { x: -2.1333, sx: -1, steer: 0 }],
    src: ['https://www.rheinmetall.com/Rheinmetall%20Group/brochure-download/Vehicle-Systems/D1216e0626-TGS-MIL-8x8.pdf'] }
];
export const PODVOZKY = Object.fromEntries(LIST.map(d => [d.id, d]));
// odvodené hodnoty v metroch pre hru: pneumatika, rozmery, hnanie náprav, rýchlosti v m/s
for (const d of LIST) {
  const x = d.axles.map(a => a.x), r = v => Math.round(v * 100) / 100;
  d.wheel = { R: r(.42 * d.k), w: r(.29 * d.k), label: d.tyre }; d.size = { L: r((Math.max(...x) - Math.min(...x) + 1.3) * d.k), W: r((d.track + .146) * 2 * d.k), H: r(1.03 * d.k) };
  d.mid = (Math.max(...x) + Math.min(...x)) / 2; d.axles.forEach(a => { a.drive = a.sx > 0 ? 'front' : true; }); d.v4H = d.k > 1.3 ? 22 : 25; d.v4L = r(d.v4H / 2.75);
}
// odvodené hodnoty: počty, hmotnosti a mierky síl voči 4x4 (dĺžka k, sila f, čas odmocnina z k)
export function derive(d) {
  const n = d.axles.length, steer = d.axles.map((a, i) => a.steer ? i : -1).filter(i => i >= 0), nk = steer.length * 2, m = d.mass, un = n * m.axle + nk * m.knuckle + 2 * n * m.wheel;
  const N0 = m.total * 9.81 / (2 * n), front = d.axles.filter(a => a.sx > 0), rear = d.axles.filter(a => a.sx < 0), xm = d.axles.reduce((s, a) => s + a.x, 0) / n;
  return { ...d, n, nw: 2 * n, nk, steered: steer, MB: m.total - un, N0, f: N0 / 4316.4, xm, hf: Math.min(...front.map(a => a.x)), hr: -Math.max(...rear.map(a => a.x)), F: d.axles[0].x, B: -d.axles[n - 1].x,
    xr: rear.reduce((s, a) => s + a.x, 0) / rear.length, iA: a => 1 + a, iK: (a, s) => 1 + n + 2 * steer.indexOf(a) + s, iW: w => 1 + n + nk + w };
}
// výška stredu pozdĺžnika rámu v mieste x: medzi vnútornými nápravami klesne, nad nápravami ide hore
export const railPath = d => [[d.F + .6, .80], [d.F + .3, .84], [d.F, .86], ...(d.F > d.hf + .1 ? [[(d.F + d.hf) / 2, .86], [d.hf, .86]] : []), [d.hf - .25, .85], [d.hf - .5, .73], [d.hf - .7, .665], [.3, .66], [-.3, .66],
  [.7 - d.hr, .665], [.5 - d.hr, .73], [.25 - d.hr, .85], [-d.hr, .86], ...(d.B > d.hr + .1 ? [[-(d.B + d.hr) / 2, .86], [-d.B, .86]] : []), [-d.B - .3, .84], [-d.B - .6, .82]];
export const railY = (d, x) => { const p = railPath(d); for (let i = 1; i < p.length; i++) if (x >= p[i][0]) { const t = (x - p[i][0]) / (p[i - 1][0] - p[i][0]); return p[i][1] + (p[i - 1][1] - p[i][1]) * Math.min(1, t); } return p[p.length - 1][1]; };

/* ---------- body zavesenia ---------- */
// Ramená ležia v pokoji vodorovne. Keby klesali k náprave, náklon rámu pri zábere by natáčal nápravy a auto by samo zatáčalo.
// Panhardova tyč a tiahlo riadenia sú takmer vodorovné, preto ich pohyb nápravy pri zábere nevychýli do strany.
export const ARM_LO = .415, ARM_UP = .585, PAN_Y = .215, DRAG_Y = .2138, R0 = .42;
// [bod na ráme, bod na náprave]; náprava má počiatok v osi kolies
export function points(d, i) {
  const { x, sx } = d.axles[i], z = d.zs;
  return { low: s => [[x - sx * .68, ARM_LO, s * z], [-sx * .085, ARM_LO - R0, s * z]], up: s => [[x - sx * .58, ARM_UP, s * (z - .09)], [-sx * .02, ARM_UP - R0, s * (z - .09)]],
    pan: [[x + sx * .10, .665, -sx * (z - .02)], [sx * .10, PAN_Y, sx * (z - .06)]], shock: s => [[x - sx * .16, 1.0, s * (z + .09)], [-sx * .115, -.035, s * (z + .095)]], spring: s => [[x, .775, s * z], [0, .055, s * z]] };
}
export const kingpin = s => { const v = [-.09, 1, -s * .13], l = Math.hypot(...v); return v.map(c => c / l); };
// kĺby pre createCar
export function hardpoints(d) {
  const L = (i, [b, a]) => ({ axle: i, b, a, L: Math.hypot(b[0] - a[0] - d.axles[i].x, b[1] - a[1] - R0, b[2] - a[2]) }), P = d.axles.map((_, i) => points(d, i)), two = f => [-1, 1].map(f);
  return { def: d, kingpins: two(kingpin), links: P.flatMap((p, i) => [...two(p.low), ...two(p.up), p.pan].map(q => L(i, q))), springs: P.map((p, i) => two(p.spring).map(q => L(i, q))), shocks: P.map((p, i) => two(p.shock).map(q => L(i, q))) };
}
