// Prehrávač motora zo súvislých kusov skutočnej nahrávky. Podľa otáčok a záťaže hľadá v nahrávke miesto, kde motor znie presne tak,
// nechá ho hrať ďalej a len jemne dolaďuje rýchlosť. Keď sa otáčky rozídu, prejde na iné vhodné miesto v rovnakej fáze motora.
const { min, max, abs, log, round, floor, random } = Math, clamp = (v, a, b) => min(b, max(a, v)), mix = (a, b, t) => a + (b - a) * t;
export async function nacitaj(ctx, base, ids, stare) {
  const J = await (await fetch(new URL('zvuky.json', base))).json();
  const pas = async n => { const b = await ctx.decodeAudioData(await (await fetch(new URL(n + '.mp3', base))).arrayBuffer()), d = b.getChannelData(0), N = round(b.sampleRate * .19); let m = 0; for (let i = 0; i < N; i++) if (abs(d[i]) > abs(d[m])) m = i; return { b, o: m / b.sampleRate - J.znacka / J.fs }; }; // značka na začiatku povie, o koľko MP3 zvuk posunulo
  const [sp, pv, ...m] = await Promise.all([stare ? null : pas('spolocne'), stare || !J.podvozok ? null : pas('podvozok'), ...ids.map(pas)]), B = { motory: {}, zvuky: { ...stare?.zvuky } }; // stare: už načítané spoločné zvuky sa použijú znova
  ids.forEach((id, i) => { const { b, o } = m[i], M = J.motory[id]; B.motory[id] = { b, kusy: M.kusy.map(k => { const t = k.t.map(v => v + o); return { t, z: k.z, r: k.z.map((_, i) => 120 / (t[i + 1] - t[i])) }; }) }; for (const k in M.razy) B.zvuky[k + '-' + id] = { b, od: M.razy[k].od + o, d: M.razy[k].d }; });
  if (pv) for (const k in J.podvozok) B.zvuky[k] = { b: pv.b, od: J.podvozok[k].od + pv.o, d: J.podvozok[k].d };
  if (sp) for (const k in J.zvuky) { const s = J.zvuky[k]; B.zvuky[k] = { b: sp.b, od: s.od / J.fs + sp.o, d: s.n / J.fs }; } return B;
}
// spoločný výstup: hlasitosť a poistka proti prebudeniu
export function vystup(ctx, hlas = 1) { const g = ctx.createGain(), c = ctx.createDynamicsCompressor(); g.gain.value = .85 * hlas; c.threshold.value = -6; c.knee.value = 6; c.ratio.value = 6; c.attack.value = .004; c.release.value = .2; g.connect(c).connect(ctx.destination); return g; }
const KR = 65, HORE = Float32Array.from({ length: KR }, (_, i) => Math.sin(i / (KR - 1) * Math.PI / 2) ** 1.3), DOLE = HORE.slice().reverse();
// jeden prúd zvuku (záťaž alebo voľný chod)
class Prud {
  constructor(ctx, out, M, z) { this.ctx = ctx; this.b = M.b; this.z = z; this.g = ctx.createGain(); this.g.gain.value = 0; this.g.connect(out); this.h = null; this.stare = [];
    this.K = []; for (const k of M.kusy) k.z.forEach((v, i) => { if (v === z) this.K.push({ k, i }); }); this.min = min(...this.K.map(c => c.k.r[c.i])); this.max = max(...this.K.map(c => c.k.r[c.i])); }
  // miesto v nahrávke s podobnými otáčkami a podobnou zmenou otáčok, nie to isté ako pred chvíľou
  hladaj(r, sm) { let best = null, bs = 1e9; const c = clamp(r, this.min, this.max); for (const { k, i } of this.K) {
      let e = abs(log(c / k.r[i])) * 1.5, cas = 0, j = i; for (const h of [.2, .45]) { while (j < k.r.length - 1 && cas < h) cas += 120 / k.r[j++]; if (cas < h) { e += .25; break; } if (k.z[j] !== this.z) e += .06; e += min(.35, abs(log(clamp(r * Math.exp(sm * h), this.min, this.max) / k.r[j]))); }
      for (const s of this.stare) if (s.k === k) e += .22 * max(0, 1 - abs(k.t[i] - s.t) / .5); e += random() * .05; if (e < bs) { bs = e; best = { k, i }; } } return best; }
  krok(t0, t1, f0, f1, r, sm) { // f: fáza motora v cykloch, r: otáčky na konci kroku
    let h = this.h; const dt = t1 - t0;
    if (h) { const od = abs(log(h.v)), vek = t0 - h.start, zvysok = h.k.t.at(-1) - h.p, ina = h.k.z[min(h.i, h.k.z.length - 1)] !== this.z; if (zvysok < .13 * h.v + dt * 2 || vek > .12 && od > max(.22, this.medza(r) + .12) || vek > .32 && (od > this.medza(r) + .07 || ina) || vek > h.dlho) h = this.novy(t0, f0, r, sm); }
    else h = this.novy(t0, f0, r, sm);
    // rýchlosť: aby cyklus nahrávky trval toľko, koľko cyklus motora, a drobná oprava fázy
    const k = h.k, dl = i => k.t[i + 1] - k.t[i]; let p = h.p + h.v * dt, i = h.i; while (i < k.r.length - 1 && k.t[i + 1] <= p) i++; const c = i + (p - k.t[i]) / dl(i); let e = f1 - c - h.o; e -= round(e); const m = c - .5, a = clamp(floor(m), 0, k.r.length - 1), b = min(a + 1, k.r.length - 1), rn = k.r[a] + (k.r[b] - k.r[a]) * clamp(m - a, 0, 1), v = r / rn * (1 + clamp(e * 120 / rn / .2, -.03, .03));
    h.n.playbackRate.linearRampToValueAtTime(v, t1); h.p += (h.v + v) / 2 * dt; h.v = v; while (h.i < k.r.length - 1 && k.t[h.i + 1] <= h.p) h.i++; }
  preskoc(t, m) { const h = this.h; if (h) { h.p += h.v * m; h.n.playbackRate.setValueAtTime(h.v, t); while (h.i < h.k.r.length - 1 && h.k.t[h.i + 1] <= h.p) h.i++; } }
  medza(r) { return max(0, log(r / this.max), log(this.min / r)); } // o koľko je žiadaná hodnota mimo nahrávky
  novy(t, f, r, sm) { const { k, i } = this.hladaj(r, sm), fr = f - floor(f), p = k.t[i] + fr * (k.t[i + 1] - k.t[i]), n = this.ctx.createBufferSource(), g = this.ctx.createGain(), v = r / k.r[i], x = this.h ? .09 : .02; n.buffer = this.b; n.playbackRate.setValueAtTime(v, t); g.gain.setValueCurveAtTime(HORE, t, x); n.connect(g).connect(this.g); n.start(t, p);
    if (this.h) { const s = this.h; s.g.gain.cancelScheduledValues(max(t, s.start + .1)); s.g.gain.setValueCurveAtTime(DOLE, max(t, s.start + .1), x); s.n.stop(t + x + .15); this.stare.push({ k: s.k, t: s.od }, { k: s.k, t: s.p }); while (this.stare.length > 8) this.stare.shift(); }
    return this.h = { n, g, k, i, p, od: p, v, o: 0, start: t, dlho: 4 + 5 * random() }; }
  stop(t) { this.h?.n.stop(t); this.h = null; }
}
export class ZvukVozidla {
  constructor(ctx, out, B, p) {
    this.ctx = ctx; this.B = B; const G = (v = 0) => { const g = ctx.createGain(); g.gain.value = v; return g; }, F = (type, f, q = .7, g = 0) => { const n = ctx.createBiquadFilter(); n.type = type; n.frequency.value = f; n.Q.value = q; n.gain.value = g; return n; }, on = (...n) => { n.reduce((a, b) => (a.connect(b), b)); return n[0]; };
    this.out = G(1); this.out.connect(out); this.zive = []; this.f = 0; this.r = 0; this.sm = 0;
    // výfuk: pri sériovom prejde nahrávka bez zmeny, otvorenejší pridá rezonanciu rúry a drsnosť
    this.vIn = G(1); this.rura = ctx.createDelay(.1); this.spat = G(0); this.ruraF = F('lowpass', 1400, .4); this.telo = F('peaking', 240, .5, 0); this.ostr = F('highshelf', 420, .7, 0); this.chrap = G(0); this.chrapF = F('highpass', 420, .5); const ws = ctx.createWaveShaper(); ws.curve = Float32Array.from({ length: 1025 }, (_, i) => { const x = (i / 512 - 1) * 5; return Math.tanh(x + .35) - Math.tanh(.35); }); ws.oversample = '2x'; this.vS = G(1); this.vG = G(1);
    on(this.vIn, this.rura, this.ruraF, this.spat, this.rura); this.vIn.connect(this.vS); this.spat.connect(this.vS); on(this.vS, this.telo, this.ostr, this.vG, this.out); on(this.vS, ws, this.chrapF, this.chrap, this.vG);
    const M = B.motory[p.motor]; this.hore = new Prud(ctx, this.vIn, M, 1); this.dole = new Prud(ctx, this.vIn, M, 0);
    const vrstva = (k, ...f) => { const s = B.zvuky[k], n = ctx.createBufferSource(), g = G(); n.buffer = s.b; n.loop = true; n.loopStart = s.od; n.loopEnd = s.od + s.d; n.start(ctx.currentTime + .02, s.od); on(n, ...f, g, this.out); this.zive.push(n); return { n, g }; };
    this.turbo = vrstva('vzduch', this.tF = F('bandpass', 5000, 5), this.tF2 = F('bandpass', 5000, 3)); this.kol = vrstva('kolesa', this.kF = F('lowpass', 2500, .5));
    this.nastav(p);
  }
  // zmena vylepšenia len prestaví filtre, nič sa nenačítava
  nastav(p) { this.p = p; const T = p.vyfuk.otvor, t = this.ctx.currentTime, s = (a, v) => a.setTargetAtTime(v, t, .04); s(this.rura.delayTime, 2 * p.vyfuk.dlzka / 520); s(this.spat.gain, -.12 * T); s(this.ruraF.frequency, mix(900, 2200, T)); s(this.telo.gain, 1.5 * T); s(this.ostr.gain, 5 * T); s(this.chrap.gain, .30 * T); s(this.vG.gain, p.hlas); }
  // s: rpm, zataz 0..1, tlak 0..1, v m/s
  krok(s) {
    const p = this.p, t = this.ctx.currentTime, S = (a, v) => a.setTargetAtTime(v, t, .03), zije = clamp((s.rpm - p.volnobeh * .55) / (p.volnobeh * .3), 0, 1), r1 = max(s.rpm, p.volnobeh * .5), z = clamp((s.zataz - .12) / .4, 0, 1);
    if (this.t1 === undefined) this.t1 = t + .02; else if (this.t1 < t + .004) { const n = t + .02, m = n - this.t1; this.f += this.r / 120 * m; for (const q of [this.hore, this.dole]) q.preskoc(n, m); this.t1 = n; } /* telefón sa zasekol, zvuk medzitým hral ďalej */ const t0 = this.t1, t1 = max(t + .055, t0 + .008), dt = t1 - t0, r0 = this.r || r1; // zvuk sa plánuje o 55 ms dopredu
    if (t1 - t < .12) { const sm = clamp(log(r1 / r0) / dt, -3, 3); this.sm += (sm - this.sm) * min(1, dt / .08); const f0 = this.f, f1 = f0 + (r0 + r1) / 2 / 120 * dt; if (zije > 0) for (const q of [this.hore, this.dole]) q.krok(t0, t1, f0, f1, r1, this.sm); this.f = f1; this.r = r1; this.t1 = t1; }
    S(this.hore.g.gain, zije * Math.sin(z * Math.PI / 2) * mix(.8, 1, s.zataz)); S(this.dole.g.gain, zije * Math.cos(z * Math.PI / 2));
    const u = clamp(s.rpm / p.max, 0, 1.1), T = p.turbo, ft = mix(2600, 6800, clamp(.3 * u + .8 * s.tlak, 0, 1.1)) / T.velkost ** .45; S(this.tF.frequency, ft); S(this.tF2.frequency, ft); S(this.turbo.g.gain, .3 * T.hlas * s.tlak ** 1.6);
    const v = abs(s.v || 0); S(this.kol.n.playbackRate, .55 + .05 * v); S(this.kol.g.gain, .11 * clamp(v / 12, 0, 1) ** 1.1); S(this.kF.frequency, 700 + 260 * v); }
  raz(id, g = 1, rate = 1, od = 0) { const s = this.B.zvuky[id]; if (!s) return; const n = this.ctx.createBufferSource(), a = this.ctx.createGain(); n.buffer = s.b; n.playbackRate.value = rate; a.gain.value = g; n.connect(a).connect(this.out); n.start(0, s.od + od, max(.01, s.d - od)); n.hlas = a.gain; return n; }
  zavri() { const t = this.ctx.currentTime; this.out.gain.setTargetAtTime(0, t, .04); this.hore.stop(t + .3); this.dole.stop(t + .3); for (const n of this.zive) n.stop(t + .3); setTimeout(() => this.out.disconnect(), 400); }
}
