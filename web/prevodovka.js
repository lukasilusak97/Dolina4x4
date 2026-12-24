// Radenie ako v SnowRunneri. Volič povie, čo chce vodič, tu z toho vyjde ťah a najvyššia rýchlosť. Do smeru auta nič nezasahuje.
// R spiatočka, N neutrál, L redukcia (stupne L−, L, L+), H vysoký prevod, A automat
export const VOLIC = ['R', 'N', 'L', 'H', 'A'], NAZVY = { R: 'Spiatočka', N: 'Neutrál', L: 'Redukcia', H: 'Vysoký prevod', A: 'Automat' };

/* ---------- čo ktoré vozidlo má ---------- */
// awd (pohon všetkých náprav) a dif (uzávierky diferenciálov): 'stale' vždy zapnuté, 'volba' prepína vodič, 'nema'. low: stupne redukcie, -1 je L−, 0 je L, 1 je L+
// navijak: 'motor' ide len s bežiacim motorom, 'samostatny' aj so zhasnutým
export const POHON = {
  '4x4': { awd: 'volba', dif: 'volba', low: [-1, 0, 1], navijak: 'motor' }, // Jeep Wrangler Rubicon: pripájateľná predná náprava, uzávierky v redukcii
  '6x6g': { awd: 'stale', dif: 'volba', low: [-1, 0, 1], navijak: 'motor' }, // Mercedes G 63 6x6: pohon stále na šesť kolies, uzávierky na tlačidlá
  '6x6': { awd: 'volba', dif: 'volba', low: [-1, 0, 1], navijak: 'motor' }, // MAN TGS MIL sa vyrába so stálym aj pripájateľným pohonom, tento má pripájateľný
  '8x8': { awd: 'stale', dif: 'volba', low: [-1, 0, 1], navijak: 'motor' } // ten istý MAN, tu so stálym
};
// vylepšenie = rozdiel, napr. pohon('6x6', { awd: 'stale' })
export const pohon = (id, ...vylepsenia) => Object.assign({}, POHON[id], ...vylepsenia);

/* ---------- prevody ---------- */
// f: podiel najväčšieho ťahu na kolesách, v: násobok najvyššej rýchlosti terénneho prevodu alebo redukcie
export const SPIATOCKA = 3.2, H = { f: .45, f1: .8, od: .4, v: 1.15 }, A = [{ f: 1, v: .53 }, { f: .8, v: 1 }], L = { '-1': { f: 1.25, v: .5 }, 0: { f: 1, v: 1 }, 1: { f: .7, v: 1.6 } }; // SPIATOCKA je v m/s; H je na rozjazd slabé (f), plný ťah f1 má až od podielu rýchlosti od
const HORE = .47, DOLE = .36, POKOJ = .8, PRERUSENIE = .35; // podiel najvyššej rýchlosti pri radení hore a dole, najkratší čas medzi radeniami, ťah počas radenia
const ZRYCH = 4.6; // zrýchlenie v m/s2 pri plnom ťahu mimo redukcie, pre všetky podvozky rovnaké (sila rastie s hmotnosťou)
export class Prevodovka {
  constructor() { this.zarad('A'); this.v0 = 0; }
  zarad(m) { this.volba = m; this.g = 0; this.od = 9; this.treba = 0; }
  get pomaly() { return this.volba === 'L' || this.volba === 'R'; } // prepínateľné uzávierky idú len tu
  // v4H, v4L: rýchlosti vozidla v m/s, brzdeny: pripojený pohon predných kolies uberá z rýchlosti, low: stupeň redukcie, kolesa: rýchlosť kolies, v: rýchlosť auta, tah: podiel ťahu motora, cas: ako dlho auto radí
  krok(dt, { v4H, v4L, brzdeny, low, kolesa, v, tah, plyn, cas }) {
    const m = this.volba, z = brzdeny ? Math.min(10, v4H) : v4H; this.od += dt; this.neutral = m === 'N';
    this.top = this.rozsah = m === 'R' ? SPIATOCKA : m === 'L' ? v4L * L[low].v : m === 'H' ? z * H.v : z; this.f = m === 'L' ? L[low].f : m === 'H' ? H.f + (H.f1 - H.f) * Math.min(1, Math.abs(kolesa) / (this.rozsah * H.od)) : 1; // rozsah: rýchlosť pri najvyšších otáčkach, podľa nej ide zvuk
    const a = (v - this.v0) / dt; this.v0 = v;
    if (m === 'A') { const w = Math.max(0, kolesa) / z; this.treba += (tah - a / ZRYCH - this.treba) * Math.min(1, dt / .35); // ťah, ktorý treba len na udržanie rýchlosti
      if (this.od > POKOJ || !plyn) { const g = w < DOLE ? 0 : w > HORE && (!plyn || this.treba < A[1].f * .68) ? 1 : this.g; if (g !== this.g) { this.g = g; this.od = plyn ? 0 : 9; } } // do kopca, ktorý by dvojka neutiahla, ostane jednotka
      this.f = A[this.g].f * (this.od < cas ? PRERUSENIE : 1); this.top = z * A[this.g].v; }
    return this; }
}
