// Kľúčik: 0 zhasnutý, 1 štartuje, 2 beží. Hra aj zvuk čítajú ten istý stav a čas, preto auto nemá ťah skôr, než štartovanie doznie.
export class Motor {
  constructor() { this.stav = 0; this.t = 0; }
  nastartuj(cas) { if (this.stav) return; this.stav = 1; this.t = 0; this.cas = cas; } // cas: start z profily.js
  zhasni() { this.stav = 0; this.t = 0; }
  krok(dt) { if (this.stav === 1 && (this.t += dt) >= this.cas.ide) this.stav = 2; return this.stav === 2; }
}
