// Korby a materiál: čo sa kam zmestí a koľko to váži. Bez three.js. Modely kreslí korby.js, silu počíta fyzika.js (car.nalozit).
// Rozmery sú v metroch od prvej nápravy ako v kabiny.js: x dopredu, y výška nad zemou. Jedno miesto má na nákladiaku 1,25 m.
// Terénne autá vozia menšie balenie toho istého materiálu: dĺžka 0,64-násobok, hmotnosť desatina.
export const MIESTO = 1.25, SIRKA = 2.2;
export const TRIEDA = { '4x4': { m: .64, t: .10 }, '6x6g': { m: .64, t: .10 }, '6x6': { m: 1, t: 1 }, '8x8': { m: 1, t: 1 } }; // m: mierka balenia, t: podiel hmotnosti
// miest: koľko miest zaberie, kg: hmotnosť na nákladiaku, v: výška, s: polovica šírky, dlhy: smie na klanicovú korbu, klanice: inam nesmie
export const MATERIALY = {
  tehly: { nazov: 'Tehly', miest: 1, kg: 2400, v: 1.02, s: 1.04 },
  cement: { nazov: 'Cement', miest: 1, kg: 2600, v: .92, s: 1.04 },
  sudy: { nazov: 'Sudy s olejom', miest: 1, kg: 1800, v: 1.04, s: 1.08 },
  diely: { nazov: 'Náhradné diely', miest: 1, kg: 1200, v: 1.05, s: 1.04 },
  dosky: { nazov: 'Dosky', miest: 2, kg: 3000, v: 1.0, s: 1.02, dlhy: 1 },
  nosniky: { nazov: 'Oceľové nosníky', miest: 2, kg: 4800, v: .62, s: .98, dlhy: 1 },
  panely: { nazov: 'Betónové panely', miest: 2, kg: 5200, v: .86, s: 1.05 },
  gulatina: { nazov: 'Guľatina', miest: 3, kg: 7000, v: 1.3, s: .98, dlhy: 1, klanice: 1 },
  rury: { nazov: 'Veľké rúry', miest: 3, kg: 5400, v: 1.24, s: .99, dlhy: 1 },
  kontajner: { nazov: 'Kontajner', miest: 3, kg: 5500, v: 1.75, s: 1.08 }
};
// Ktorý sklad čo má; kľúč je miesto z map.json
export const SKLADY = { garage: ['diely', 'sudy', 'dosky', 'kontajner'], saw: ['dosky', 'gulatina', 'diely'], quarry: ['tehly', 'cement', 'panely'], farm: ['sudy', 'tehly', 'diely'], cabin: ['nosniky', 'rury', 'cement'] };
// x0: predok korby, y: horná plocha podlahy, w: polovica šírky, bok: výška bočníc, celo: výška čela, kg: hmotnosť korby. Prvá v zozname je základná.
const K = (typ, nazov, miest, x0, y, w, kg, o) => ({ id: typ, typ, nazov, miest, x0, y, w, kg, bok: 0, celo: 0, ...o });
export const KORBY = {
  '4x4': [K('zakladna', 'Základná', 2, -1.82, 1.12, .86, 90, { bok: .30, celo: .52 })],
  '6x6g': [K('zakladna', 'Základná', 2, -2.96, 1.28, .93, 120, { bok: .32, celo: .55 }), K('valnik', 'Valník', 3, -2.56, 1.28, .93, 190, { bok: .50, celo: .72 })],
  '6x6': [K('zakladna', 'Základná', 2, -3.28, 1.64, 1.22, 700, { bok: .50, celo: 1.0 }), K('valnik', 'Valník', 3, -2.30, 1.64, 1.22, 1100, { bok: .85, celo: 1.25 }), K('plosina', 'Plošina', 4, -1.04, 1.64, 1.22, 1000, { celo: 1.15 }), K('klanice', 'Klanicová', 3, -2.30, 1.64, 1.18, 900, { celo: 1.45 })],
  '8x8': [K('zakladna', 'Základná', 2, -4.86, 1.64, 1.22, 700, { bok: .50, celo: 1.0 }), K('valnik', 'Valník', 4, -2.62, 1.64, 1.22, 1400, { bok: .85, celo: 1.25 }), K('plosina', 'Plošina', 5, -1.42, 1.64, 1.22, 1250, { celo: 1.15 }), K('klanice', 'Klanicová', 5, -1.42, 1.64, 1.18, 1300, { celo: 1.45 })]
};
export const BEZ = { id: 'bez', typ: 'bez', nazov: 'Bez korby', miest: 0, kg: 0 };
export const korba = (auto, id) => id === 'bez' ? BEZ : KORBY[auto].find(k => k.id === id) || KORBY[auto][0];
export const miesta = veci => veci.reduce((s, v) => s + MATERIALY[v].miest, 0);
export const vaha = (auto, v) => Math.round(MATERIALY[v].kg * TRIEDA[auto].t / 10) * 10;
export const vahaNakladu = (auto, veci) => veci.reduce((s, v) => s + vaha(auto, v), 0);
export const dlzka = (auto, k) => k.miest * MIESTO * TRIEDA[auto].m + 2 * hr(auto); // vonkajšia dĺžka korby
export const hr = auto => .05 * TRIEDA[auto].m + .02; // hrúbka čela
// Prečo sa vec nedá naložiť; prázdny text znamená, že sa dá.
export function prekazka(k, veci, v) { const M = MATERIALY[v]; if (!k.miest) return 'Treba korbu'; if (M.klanice && k.typ !== 'klanice') return 'Len na klanicovú'; if (k.typ === 'klanice' && !M.dlhy) return 'Na klanice nejde'; if (M.miest > k.miest) return `Treba ${M.miest} miesta`; return miesta(veci) + M.miest > k.miest ? 'Nezmestí sa' : ''; }
// Kde ktorá vec leží: x je jej predný okraj. Veci sa ukladajú spredu tesne za sebou.
export function rozloz(auto, k, veci) { const m = TRIEDA[auto].m; let x = k.x0 - hr(auto); return veci.map(v => { const M = MATERIALY[v], L = M.miest * MIESTO * m, o = { v, x, L, y: k.y, m }; x -= L; return o; }); }
// Telesá pre fyziku: [x od, x do, y od, y do, polovica šírky, hmotnosť]. Bočnice a čelo nemajú vlastnú hmotnosť, tá je v podlahe.
export function telesa(auto, k, veci) { if (!k.miest) return []; const L = dlzka(auto, k), a = k.x0 - L, b = k.x0, h = hr(auto), T = [[a, b, k.y - .12, k.y, k.w, k.kg]]; if (k.celo) T.push([b - h, b, k.y, k.y + k.celo, k.w * .98, 0]); if (k.bok) T.push([a, b, k.y, k.y + k.bok, k.w, 0]);
  for (const o of rozloz(auto, k, veci)) { const M = MATERIALY[o.v]; T.push([o.x - o.L + .02, o.x - .02, o.y, o.y + M.v * o.m, M.s * o.m, vaha(auto, o.v)]); } return T; }
// ikony materiálu, 32 x 32
export const IKONY = {
  tehly: '<path d="M4 9h24v15H4zM4 14h24M4 19h24M12 9v5M20 9v5M8 14v5M16 14v5M24 14v5M12 19v5M20 19v5"/>',
  cement: '<path d="M6 20c-2 0-2 6 0 6h20c2 0 2-6 0-6zM8 13c-2 0-2 6 0 6h16c2 0 2-6 0-6zM10 6c-2 0-2 6 0 6h12c2 0 2-6 0-6z"/>',
  sudy: '<path d="M8 5h16v22H8zM8 12h16M8 20h16"/><circle cx="16" cy="16" r="1.6"/>',
  diely: '<path d="M5 7h22v18H5zM5 12h22M5 20h22M7 20l18-8"/>',
  dosky: '<path d="M3 12l6-5h20l-6 5zM3 12v3h20v-3M23 15l6-5V7M3 15v4h20v-4M23 19l6-5v-4M3 19v4h20v-4M23 23l6-5v-4"/>',
  nosniky: '<path d="M7 6h18v4h-6v12h6v4H7v-4h6V10H7z"/>',
  panely: '<path d="M3 8h26v4H3zM3 15h26v4H3zM3 22h26v4H3z"/><path d="M10 8V5M22 8V5"/>',
  gulatina: '<circle cx="10" cy="21" r="5"/><circle cx="22" cy="21" r="5"/><circle cx="16" cy="11" r="5"/><path d="M10 21h.1M22 21h.1M16 11h.1"/>',
  rury: '<circle cx="9.5" cy="21" r="5.5"/><circle cx="22.5" cy="21" r="5.5"/><circle cx="16" cy="10" r="5.5"/><circle cx="9.5" cy="21" r="2.6"/><circle cx="22.5" cy="21" r="2.6"/><circle cx="16" cy="10" r="2.6"/>',
  kontajner: '<path d="M2 8h28v16H2zM7 11v10M12 11v10M17 11v10M22 8v16M26 8v16"/>'
};
export const ikona = v => `<svg viewBox="0 0 32 32" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${IKONY[v]}</svg>`;
