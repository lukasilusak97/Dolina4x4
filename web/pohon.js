// Zvukový motor a prevodovka: z otáčok kardanu, záťaže a plynu spočíta otáčky motora, prevod a tlak turba. Jazdu nemení.
const { min, max, abs, exp } = Math, clamp = (v, a, b) => min(b, max(a, v)), mix = (a, b, t) => a + (b - a) * t;
export class Pohon {
  constructor(p) { this.p = p; this.rpm = 0; this.g = 0; this.zataz = 0; this.tlak = 0; this.bezi = false; this.radi = 0; this.od = 9; this.plyn = 0; this.udalosti = []; this.w1 = 0; this.volne = true; }
  nastav(p) { this.p = p; this.g = min(this.g, p.prevody.length - 1); }
  start() { this.bezi = true; this.rpm = max(this.rpm, this.p.volnobeh * .6); this.g = 0; }
  stop() { this.bezi = false; }
  // kardan: ot/min; zataz: -1 až 1 podľa ťahu motora; plyn 0 až 1; volno: neutrál; brzdi: motor ostane spojený s kolesami aj bez plynu; stupen: skutočne zaradený stupeň z hry, bez neho si automat radí sám
  krok(dt, { kardan, zataz, plyn, volno, brzdi, stupen }) {
    const p = this.p, P = p.prevody, k = t => 1 - exp(-dt / t), id = p.volnobeh; let z = zataz; this.od += dt; this.radi = max(0, this.radi - dt);
    if (!this.bezi) { this.rpm += (0 - this.rpm) * k(.28); if (this.rpm < 40) this.rpm = 0; z = 0; }
    else if (volno) { const cil = id + plyn * (p.max * .93 - id), d = cil - this.rpm; this.rpm += clamp(d * 5, -p.max * .75, p.max * 1.15) * dt; z = d > 0 ? clamp(.12 + d / (p.max * .22), 0, 1) : clamp(.14 + d / (p.max * .1), 0, .14); this.g = 0; }
    else {
      // Automat: pod plynom drží motor v ťahu, preraďuje bez prerušenia a otáčky pri tom len plynulo klesnú. Po pustení plynu sa spojka rozpojí
      // a motor klesne na voľnobeh, nikdy sa sám nevytočí. V redukcii (brzdi) ostáva spojený s kolesami.
      const w = abs(kardan), n = P.length - 1, hore = p.max * .80, kol = g => w * P[g]; let cil = id, tau = .3;
      const dany = stupen !== undefined; if (dany) { const g = min(stupen, n); if (g !== this.g) { this.g = g; this.od = 0; if (plyn > .05 && !this.volne) this.radi = p.radenie; } }
      if (plyn > .05) {
        if (this.volne && !dany) { this.g = 0; while (this.g < n && kol(this.g) > hore * .92) this.g++; this.od = 9; } this.volne = false; // stupeň podľa rýchlosti, bez postupného preraďovania
        if (!dany && this.od > .8) { if (this.g < n && kol(this.g) > hore) { this.g++; this.od = 0; this.radi = p.radenie; } else if (this.g > 0 && kol(this.g) < hore * P[this.g] / P[this.g - 1] * .80) { this.g--; this.od = 0; } }
        const m = p.max * .58; cil = kol(this.g); if (cil < m) cil = m - (m - cil) * .45; /* menič pri malej rýchlosti prekĺzava, motor je vyššie ako kolesá */ tau = this.radi > 0 ? p.radenie * .5 : .16; if (this.radi > 0) z *= .8;
      } else { this.volne = true; if (brzdi) { cil = max(id, min(kol(this.g), p.max)); tau = .25; } }
      this.rpm += clamp((min(cil, p.max * 1.08) - this.rpm) * k(tau), -p.max * 1.1 * dt, p.max * .95 * dt); // zotrvačnosť motora: otáčky nikdy neskočia
    }
    this.zataz += (max(z, 0) - this.zataz) * k(z > this.zataz ? .10 : .07);
    const cil = clamp(1.25 * this.zataz * clamp((this.rpm - id * .9) / (p.max * .55), 0, 1), 0, 1); this.tlak += (cil - this.tlak) * k(cil > this.tlak ? .34 * p.turbo.velkost : .20);
    if (plyn < .1 && this.plyn >= .1 && this.tlak > .25) this.udalosti.push(['odfuk', this.tlak * p.turbo.odfuk]); this.plyn = plyn;
    const s = Math.sqrt(dt); this.w1 += -this.w1 * dt / .5 + .006 * s * (Math.random() + Math.random() + Math.random() - 1.5) * 2; this.ot = this.rpm * (1 + clamp(this.w1, -.008, .008)); return this; // ot: otáčky s náhodným kolísaním (nie sínusovým, to je počuť), tie idú do zvuku
  }
}
