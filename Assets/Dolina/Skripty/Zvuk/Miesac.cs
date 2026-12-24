using System;

namespace Dolina.Zvuk
{
    /// Nekonečná slučka s filtrom: cesta, blato, voda, navijak. Ciele nastavuje hra, vlákno zvuku sa k nim plynulo blíži.
    public class Slucka
    {
        readonly Usek u; readonly bool vysoky; double p; float g, r = 1, f; public volatile float Hlas, Rychlost = 1, Frekv; public float Tau = .06f; float x1, x2, y1, y2;
        public Slucka(Usek u, float frekv, bool vysoky = false, double zaciatok = 0) { this.u = u; this.vysoky = vysoky; Frekv = f = frekv; p = (u.Od + zaciatok * u.D) * u.Z.Fs; }
        public void Hraj(float[] von, int n, float fs)
        {
            float k = 1 - (float)Math.Exp(-n / fs / Tau), g0 = g; g += (Hlas - g) * k; r += (Rychlost - r) * k; f += (Frekv - f) * k; double krok = r * u.Z.Fs / fs; if (g0 < 1e-4f && g < 1e-4f) { x1 = x2 = y1 = y2 = 0; p += krok * n; Zatoc(); return; }
            double w = 2 * Math.PI * Math.Min(f, fs * .45) / fs, al = Math.Sin(w) / 2 / Math.Pow(10, .5 / 20), co = Math.Cos(w), a0 = 1 + al; float b1 = (float)((vysoky ? -(1 + co) : 1 - co) / a0), b0 = Math.Abs(b1) / 2, a1 = (float)(-2 * co / a0), a2 = (float)((1 - al) / a0);
            for (int s = 0; s < n; s++) { float x = u.Z.V(p), y = b0 * (x + x2) + b1 * x1 - a1 * y1 - a2 * y2; x2 = x1; x1 = x; y2 = y1; y1 = y; von[s] += y * (g0 + (g - g0) * s / n); p += krok; Zatoc(); }
        }
        void Zatoc() { double k = (u.Od + u.D) * u.Z.Fs; while (p >= k) p -= u.D * u.Z.Fs; }
    }

    /// Skladá výsledný zvuk. Hra (hlavné vlákno) len zapisuje ciele a jednorazové zvuky, Hraj beží vo vlákne zvuku a nič si v ňom nepýta z pamäte.
    public class Miesac
    {
        const int Blok = 256; // vzoriek na jeden krok riadenia, asi 5 ms
        class Raz { public Usek U; public double P, Rychlost; public float Hlas, Mizne = 1; public bool Ticho; }
        readonly Raz[] razy = new Raz[16]; readonly object zamok = new(); readonly float[] motor = new float[Blok]; readonly int fs; int zostalo;
        Prud hore, dole; double faza, ot, sm; float gh, gd, svet = 1, dial = 20000, hlas, obal, lp;
        public Slucka[] Slucky = Array.Empty<Slucka>();
        public volatile float Otacky, Zataz, Volnobeh = 800, Vzdialenost = 1, Dialka = 20000, Hlasitost = 1; public volatile bool Vypnuty; public volatile int Volani; /* koľkokrát si zariadenie vypýtalo zvuk */ public int Prechodov => (hore?.Prechodov ?? 0) + (dole?.Prechodov ?? 0);
        public Miesac(int fs) { this.fs = fs; for (int i = 0; i < razy.Length; i++) razy[i] = new Raz(); }

        public void Vymen(MotorZvuk m, double volnobeh, Slucka[] slucky) { var h = m == null ? null : new Prud(m, 1); var d = m == null ? null : new Prud(m, 0); lock (zamok) { hore = h; dole = d; Slucky = slucky ?? Array.Empty<Slucka>(); Volnobeh = (float)volnobeh; ot = sm = 0; Otacky = 0; gh = gd = 0; foreach (var r in razy) r.U = null; } }
        /// Spustí jednorazový zvuk a vráti jeho číslo, ktorým sa dá stíšiť.
        public int Zahraj(Usek u, float g, double rychlost = 1, double od = 0) { if (u == null) return -1; lock (zamok) { for (int i = 0; i < razy.Length; i++) { var r = razy[i]; if (r.U != null) continue; r.P = (u.Od + od) * u.Z.Fs; r.Rychlost = rychlost; r.Hlas = g; r.Mizne = 1; r.Ticho = false; r.U = u; return i; } } return -1; }
        public void Stis(int i) { if (i >= 0) lock (zamok) razy[i].Ticho = true; }

        public void Hraj(float[] von, int kanalov)
        {
            Volani++; if (Vypnuty) return;
            lock (zamok)
            {
                int n = von.Length / kanalov; for (int o = 0; o < n;) { if (zostalo == 0) { Priprav(); zostalo = Blok; } int h = Math.Min(zostalo, n - o), z = Blok - zostalo; for (int s = 0; s < h; s++) { float v = motor[z + s]; for (int c = 0; c < kanalov; c++) von[(o + s) * kanalov + c] += v; } o += h; zostalo -= h; }
            }
        }
        void Priprav()
        {
            double dt = (double)Blok / fs; float K(double tau) => 1 - (float)Math.Exp(-dt / tau); Array.Clear(motor, 0, Blok);
            if (hore != null)
            {
                double c = Otacky, zije = Cl((c - Volnobeh * .55) / (Volnobeh * .3)), r0 = ot, r1 = Math.Max(c, Volnobeh * .5); if (r0 <= 0) r0 = r1; r1 = r0 + (r1 - r0) * K(.02); double s = Math.Max(-3, Math.Min(3, Math.Log(r1 / r0) / dt)); sm += (s - sm) * Math.Min(1, dt / .08);
                double f1 = faza + (r0 + r1) / 240 * dt, z = Cl((Zataz - .12) / .4); float h0 = gh, d0 = gd; gh += ((float)(zije * Math.Sin(z * Math.PI / 2) * (.8 + .2 * Zataz)) - gh) * K(.03); gd += ((float)(zije * Math.Cos(z * Math.PI / 2)) - gd) * K(.03);
                if (zije > 0 || gh + gd > 1e-3f) { hore.Krok(dt, faza, f1, r1, sm); dole.Krok(dt, faza, f1, r1, sm); hore.Hraj(motor, Blok, dt, h0, gh); dole.Hraj(motor, Blok, dt, d0, gd); } else { hore.Ticho(); dole.Ticho(); }
                faza = f1 % 1024; ot = r1;
            }
            foreach (var s in Slucky) s.Hraj(motor, Blok, fs);
            foreach (var r in razy)
            {
                if (r.U == null) continue; double kon = (r.U.Od + r.U.D) * r.U.Z.Fs, k = r.Rychlost * r.U.Z.Fs / fs, dozn = .004 * fs * k; float m0 = r.Mizne; if (r.Ticho) r.Mizne *= 1 - K(.15); for (int s = 0; s < Blok && r.P < kon; s++) { motor[s] += r.U.Z.V(r.P) * r.Hlas * (m0 + (r.Mizne - m0) * s / Blok) * (float)Math.Min(1, (kon - r.P) / dozn); r.P += k; } if (r.P >= kon || r.Mizne < .002f) r.U = null;
            }
            // vzdialenosť, celková hlasitosť a poistka proti prebudeniu
            float s0 = svet * hlas; svet += (Vzdialenost - svet) * K(.1); dial += (Dialka - dial) * K(.1); hlas += (Hlasitost * .85f - hlas) * K(.03); float s1 = svet * hlas, kl = dial > 15000 ? 1 : 1 - (float)Math.Exp(-2 * Math.PI * dial / fs), utok = 1 - (float)Math.Exp(-1 / (.004 * fs)), pokoj = 1 - (float)Math.Exp(-1 / (.2 * fs));
            for (int s = 0; s < Blok; s++) { lp += (motor[s] - lp) * kl; float v = lp * (s0 + (s1 - s0) * s / Blok), a = Math.Abs(v); obal += (a - obal) * (a > obal ? utok : pokoj); if (obal > .5f) v *= (float)Math.Pow(obal / .5f, 1 / 6.0 - 1); v *= 1.06f; motor[s] = v > .98f ? .98f : v < -.98f ? -.98f : v; } // nad -6 dB rastie hlasitosť šesťkrát pomalšie
        }
        static double Cl(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
    }
}