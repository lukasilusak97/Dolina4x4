// Sieť pre spoločnú hru (najviac 4 hráči). Bez three.js, dá sa skúšať aj mimo prehliadača (nastroje/siet_skuska.mjs).
// Všetko ide cez „prítomnosť“ v miestnosti artefaktu: každý hráč drží jeden malý objekt (najviac 4 KiB) a ostatní vidia jeho poslednú podobu.
// Medzistavy sa môžu stratiť, preto sa posielajú len úplné údaje a koľaje ostanú v objekte, kým ich všetci nepotvrdia.
export const MAX = 4, TIK = 60; // ms medzi odoslaniami
const { min, max, abs, floor, hypot } = Math, LIMIT = 3900, DAVKA = 1100, HODNE = 4000;
const cislo = (v, a, b, d = 0) => typeof v === 'number' && isFinite(v) ? min(b, max(a, v)) : d;
export const na64 = u => { let s = ''; for (let i = 0; i < u.length; i++) s += String.fromCharCode(u[i]); return btoa(s); };
export const z64 = s => { const b = atob(s), u = new Uint8Array(b.length); for (let i = 0; i < u.length; i++) u[i] = b.charCodeAt(i); return u; };

/* ---------- štvorec koľají 1 x 1 m: číslo, verzia, maska nenulových riadkov a rozdiely od odhadu zo susedov ---------- */
// Koľaj je hladká, preto sa väčšina rozdielov zmestí do štyroch bitov; 15 znamená, že nasleduje celá hodnota.
const odhad = (d, i, j) => { const k = j * 8 + i, l = i ? d[k - 1] : 0, u = j ? d[k - 8] : 0; return i && j ? min(max(l, u), max(min(l, u), l + u - d[k - 9])) : l || u; };
export function zabal(kluce, citaj, limit, verzia) { // vráti [text, počet použitých kľúčov]
  const o = [], d = new Int8Array(64); let n = 0; for (const k of kluce) { if (o.length > limit) break; n++; citaj(k, d); const w = verzia(k); let m = 0; for (let i = 0; i < 64; i++) if (d[i]) m |= 1 << (i >> 3); o.push(k & 255, k >> 8 & 255, k >> 16 & 255, w & 255, w >> 8 & 255, m);
    const b = []; for (let j = 0; j < 8; j++) if (m >> j & 1) for (let i = 0; i < 8; i++) { const r = d[j * 8 + i] - odhad(d, i, j); if (r > -8 && r < 8) b.push(r + 7); else { const v = d[j * 8 + i] & 255; b.push(15, v >> 4, v & 15); } } if (b.length & 1) b.push(0); for (let i = 0; i < b.length; i += 2) o.push(b[i] << 4 | b[i + 1]); }
  return [na64(Uint8Array.from(o)), n]; }
export function rozbal(text, f) { const u = z64(text); let p = 0; while (p + 6 <= u.length) { const k = u[p] | u[p + 1] << 8 | u[p + 2] << 16, w = u[p + 3] | u[p + 4] << 8, m = u[p + 5], d = new Int8Array(64); p += 6; let h = 0; const nib = () => { if (p >= u.length) throw new Error('krátke dáta'); h ^= 1; return h ? u[p] >> 4 : u[p++] & 15; };
    for (let j = 0; j < 8; j++) if (m >> j & 1) for (let i = 0; i < 8; i++) { const r = nib(); d[j * 8 + i] = r === 15 ? nib() << 4 | nib() : r - 7 + odhad(d, i, j); } if (h) p++; if (k < 2048 * 2048) f(k, d, w); } }

/* ---------- jedna hra ---------- */
// ruts: koľaje sveta (svet.js). stav(): { c: vozidlo, s: poloha, l: lano, x, z } tohto hráča. udalost(druh, hráč): 'stav', 'odisiel', 'hotovo', 'koniec'
export class Siet {
  constructor({ miestnost, ja, ruts, stav, udalost, zaloz, obnov, cas = () => performance.now() }) {
    Object.assign(this, { R: miestnost, ja, ruts, stav, udalost, cas, obnov }); this.hraci = new Map(); this.zac = cas(); this.miesto = zaloz ? 0 : -1; this.ok = !!zaloz; this.seq = 0; this.okno = []; this.moje = new Map(); this.verzie = new Map(); this.kedy = new Map(); this.znova = new Set(); this.obnova = []; this.koniec = false;
    ruts.zmeny = new Map(); ruts.kapacita = 12000; if (!zaloz) ruts.vymaz(); }
  get hostitel() { let h = this.ok ? { peer: this.ja, miesto: this.miesto } : null; for (const p of this.hraci.values()) if (p.ok && (!h || p.miesto < h.miesto || p.miesto === h.miesto && p.peer < h.peer)) h = p; return h?.peer; }
  // ostatní hráči: zavolaj pri každej zmene v miestnosti aj pred každým odoslaním
  prijmi() { if (this.koniec) return; const t = this.cas(), vidim = new Set();
    for (const q of this.R.peers()) { if (q.sameTab || q.peer === this.ja || q.kind === 'agent') continue; vidim.add(q.peer); let p = this.hraci.get(q.peer);
      if (!p) this.hraci.set(q.peer, p = { peer: q.peer, od: t, ack: this.seq0(), zmena: t, last: 0, miesto: -1, ok: false }); if (p.data === q.presence) continue; const d = p.data = q.presence; p.by = q.by; if (d.v !== 1) continue;
      p.miesto = cislo(d.m, -1, MAX - 1, -1) | 0; p.ok = d.ok === 1; p.c = d.c; p.s = typeof d.s === 'string' ? d.s : null; p.l = d.l || null; p.x = cislo(d.x, -1100, 1100); p.z = cislo(d.z, -1100, 1100);
      const a = cislo(d.a?.[this.ja], 0, this.seq, -1); if (a > p.ack) { p.ack = a; p.zmena = t; if (p.stoji !== undefined) { for (const [k, s] of this.moje) if (s > p.stoji && s <= a) this.znova.add(k); p.stoji = undefined; } }
      if (Array.isArray(d.r)) for (const b of d.r) if (Array.isArray(b) && b[0] > p.last) { p.last = cislo(b[0], 0, 1e12); try { this.davka(b, p); } catch { } }
      this.udalost('stav', p); }
    for (const [k, p] of this.hraci) if (!vidim.has(k)) { this.hraci.delete(k); this.obnova = this.obnova.filter(o => o.pre !== k); this.udalost('odisiel', p); } }
  // Každý štvorec má verziu, ktorá sa pri každom odoslaní zvýši. Platí vyššia; pri rovnakej išli dvaja naraz, ostane hlbšia stopa a výsledok sa pošle znova, takže u všetkých vyjde to isté.
  davka([, druh, data], p) {
    if (druh === 2) { if (data === this.ja && !this.ok) { this.ok = true; this.udalost('hotovo'); } return; }
    const Z = this.ruts.zmeny, V = this.verzie, d2 = new Int8Array(64); rozbal(data, (k, d, w) => { const m = V.get(k) || 0; if (w < m) return; V.set(k, w); const caka = Z.has(k); this.ruts.zapis(k, d, w === m || caka ? 'vacsi' : 'prepis'); if (w === m && !caka) { this.ruts.citaj(k, d2); if (d2.some((v, i) => v !== d[i])) Z.set(k, 0); } for (const o of this.obnova) if (o.od + 5000 > this.cas()) { o.mam.delete(k); o.k.push(k); } }); }
  seq0() { return this.okno.length ? this.okno[0][0] - 1 : this.seq; }
  volne() { const m = new Set([...this.hraci.values()].map(p => p.miesto)); for (let i = 0; i < MAX; i++) if (!m.has(i)) return i; return -1; }
  skonci(preco) { if (this.koniec) return; this.koniec = true; this.ruts.zmeny = null; this.udalost('koniec', preco); }
  tik() { if (this.koniec) return; this.prijmi(); const t = this.cas(), H = [...this.hraci.values()], vek = t - this.zac;
    // miesto 0 až 3 určuje farbu a poradie; pri zhode ho uvoľní ten, kto prišiel neskôr
    if (this.miesto < 0) { if (vek < 1500) { this.posli(); return; } if (!H.some(p => p.miesto >= 0) && this.obnov && vek > 3000) this.miesto = H.filter(p => p.peer < this.ja).length; /* stránka sa všetkým naraz obnovila, hra pokračuje */ else if (!H.some(p => p.miesto >= 0)) { if (vek > 6000) this.skonci('prazdna'); else this.posli(); return; } else this.miesto = this.volne(); if (this.miesto < 0 || this.miesto >= MAX) { this.skonci('plna'); return; } this.udalost('vnutri'); }
    else if (H.some(p => p.miesto === this.miesto && (p.ok !== this.ok ? p.ok : p.peer < this.ja))) { this.miesto = this.volne(); if (this.miesto < 0) { this.skonci('plna'); return; } }
    if (!this.ok && !H.some(p => p.ok) && vek > 4000 && H.every(p => p.miesto < 0 || p.miesto > this.miesto)) { this.ok = true; this.udalost('hotovo'); } // hostiteľ odišiel skôr, než stihol poslať koľaje
    // hostiteľ pošle nováčikovi všetky koľaje, najprv tie okolo neho
    if (this.ok && this.hostitel === this.ja) for (const p of H) if (!p.ok && p.miesto >= 0 && !this.obnova.some(o => o.pre === p.peer) && !(p.poslane > t - 6000)) { const k = this.ruts.vsetky(), d = q => hypot((q & 2047) - 1024 - p.x, (q >> 11) - 1024 - p.z); this.obnova.push({ pre: p.peer, od: t, mam: new Set(), k: k.map(q => [d(q), q]).sort((a, b) => b[0] - a[0]).map(q => q[1]) }); } // berie sa od konca
    this.obnova = this.obnova.filter(o => !this.hraci.get(o.pre)?.ok);
    // potvrdené dávky sa z okna vyhodia; kto dlho nepotvrdzuje (telefón v pozadí), toho nečakáme a koľaje dostane po návrate
    let a = this.seq; for (const p of H) { if (p.ack >= this.seq) p.zmena = t; if (p.stoji === undefined && t - p.zmena > HODNE) p.stoji = p.ack; if (p.stoji === undefined) a = min(a, p.ack); } while (this.okno.length && this.okno[0][0] <= a) this.okno.shift();
    this.posli(); }
  posli() { const t = this.cas(), m = this.stav(), a = {}; for (const p of this.hraci.values()) a[p.peer] = p.last; const o = { v: 1, m: this.miesto, ok: +this.ok, a, c: m.c, s: m.s, l: m.l || null, x: Math.round(m.x), z: Math.round(m.z) };
    let miesta = LIMIT - JSON.stringify(o).length; for (const b of this.okno) miesta -= b[2].length + 24; if (this.hraci.size) while (miesta > 300 && this.pridaj(t, min(DAVKA, miesta - 60))) miesta -= this.okno.at(-1)[2].length + 24;
    if (!this.hraci.size) { for (const k of this.ruts.zmeny.keys()) this.moje.set(k, this.seq), this.verzie.set(k, min(65535, (this.verzie.get(k) || 0) + 1)); this.ruts.zmeny.clear(); } // sám v hre: koľaje dostane nováčik naraz
    o.r = this.okno; const s = JSON.stringify(o); if (s === this.posl && t - this.kedyP < 1000) return; this.posl = s; this.kedyP = t; this.R.presence({ ...o, r: this.okno.slice() })?.catch?.(() => { }); }
  pridaj(t, znakov) { const limit = floor(znakov * .75) - 75, citaj = (k, d) => this.ruts.citaj(k, d), V = this.verzie, ver = k => V.get(k) || 1, Z = this.ruts.zmeny, k = []; if (limit < 40) return false;
    for (const [q, od] of Z) { if (k.length > 60) break; if (od === undefined || od === 0) { Z.set(q, t); continue; } if (t - od > 120 && t - (this.kedy.get(q) || -1e9) > 350) k.push(q); }
    for (const q of this.znova) { if (k.length > 60) break; if (!Z.has(q)) k.push(q); }
    if (k.length) { const [s, n] = zabal(k, citaj, limit, q => { if (Z.has(q)) V.set(q, min(65535, (V.get(q) || 0) + 1)); return ver(q); }); this.okno.push([++this.seq, 0, s]); for (const q of k.slice(0, n)) { Z.delete(q); this.znova.delete(q); this.moje.set(q, this.seq); this.kedy.set(q, t); } if (this.kedy.size > 3000) for (const [q, c] of this.kedy) if (t - c > 1000) this.kedy.delete(q); return true; }
    const o = this.obnova[0]; if (!o) return false; const c = []; while (o.k.length && c.length < 60) { const q = o.k.pop(); if (!o.mam.has(q)) c.push(q); }
    if (c.length) { const [s, n] = zabal(c, citaj, limit, ver); for (const q of c.slice(0, n)) for (const p of this.obnova) p.mam.add(q); /* tú istú dávku dostanú všetci nováčikovia */ o.k.push(...c.slice(n).reverse()); this.okno.push([++this.seq, 1, s]); return true; }
    if (t - o.od < 1500) return false; this.obnova.shift(); const p = this.hraci.get(o.pre); if (p) p.poslane = t; this.okno.push([++this.seq, 2, o.pre]); return true; }
}
