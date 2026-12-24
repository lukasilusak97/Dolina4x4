using System;

namespace Dolina.Zvuk
{
    /// Jeden prúd zvuku motora (pod záťažou alebo naprázdno) zo súvislých kusov skutočnej nahrávky. Podľa otáčok hľadá miesto, kde motor znie presne tak,
    /// nechá ho hrať ďalej a len jemne dolaďuje rýchlosť. Keď sa otáčky rozídu, prejde na iné vhodné miesto v rovnakej fáze motora. Beží vo vlákne zvuku.
    public class Prud
    {
        class Hlas { public Kus K; public int I; public double P, V, V0, Od, Vek, Dlho, Nabeh, Doznieva = -1; } // časy v sekundách nahrávky a hry
        readonly MotorZvuk m; readonly int z; readonly (Kus k, int i)[] miesta; readonly double min = 1e9, max; readonly Hlas[] hlasy = { new(), new(), new(), new() }; Hlas h; readonly (Kus k, double t)[] stare = new (Kus, double)[8]; int nStare; uint nah;
        public int Prechodov;
        public Prud(MotorZvuk m, int z) { this.m = m; this.z = z; nah = (uint)(z + 1) * 7919; var l = new System.Collections.Generic.List<(Kus, int)>(); foreach (var k in m.Kusy) for (int i = 0; i < k.Zataz.Length; i++) if (k.Zataz[i] == z) { l.Add((k, i)); min = Math.Min(min, k.Ot[i]); max = Math.Max(max, k.Ot[i]); } miesta = l.ToArray(); }
        double Nahoda() { nah ^= nah << 13; nah ^= nah >> 17; nah ^= nah << 5; return nah / 4294967296.0; }
        static double Cl(double v, double a, double b) => v < a ? a : v > b ? b : v;
        double Mimo(double r) => Math.Max(0, Math.Max(Math.Log(r / max), Math.Log(min / r))); // o koľko sú žiadané otáčky mimo nahrávky

        /// miesto s podobnými otáčkami a podobnou zmenou otáčok, nie to isté ako pred chvíľou
        (Kus k, int i) Hladaj(double r, double sm)
        {
            (Kus, int) naj = miesta[0]; double ne = 1e9, c = Cl(r, min, max), r2 = Cl(r * Math.Exp(sm * .2), min, max), r3 = Cl(r * Math.Exp(sm * .45), min, max);
            foreach (var (k, i) in miesta)
            {
                double e = Math.Abs(Math.Log(c / k.Ot[i])) * 1.5, cas = 0; if (e >= ne) continue; int j = i;
                for (int q = 0; q < 2; q++) { double dal = q == 0 ? .2 : .45; while (j < k.Ot.Length - 1 && cas < dal) cas += 120 / k.Ot[j++]; if (cas < dal) { e += .25; break; } if (k.Zataz[j] != z) e += .06; e += Math.Min(.35, Math.Abs(Math.Log((q == 0 ? r2 : r3) / k.Ot[j]))); }
                foreach (var s in stare) if (s.k == k) e += .22 * Math.Max(0, 1 - Math.Abs(k.T[i] - s.t) / .5); e += Nahoda() * .05; if (e < ne) { ne = e; naj = (k, i); }
            }
            return naj;
        }
        void Novy(double f, double r, double sm)
        {
            var (k, i) = Hladaj(r, sm); Hlas n = null; foreach (var q in hlasy) if (q.K == null) { n = q; break; } if (n == null) { foreach (var q in hlasy) if (q != h && (n == null || q.Doznieva > n.Doznieva)) n = q; }
            if (h != null) { h.Doznieva = Math.Min(0, h.Vek - .1); Zapis(h.K, h.Od); Zapis(h.K, h.P); } n.K = k; n.I = i; n.P = n.Od = k.T[i] + (f - Math.Floor(f)) * (k.T[i + 1] - k.T[i]); n.V = n.V0 = r / k.Ot[i]; n.Vek = 0; n.Dlho = 4 + 5 * Nahoda(); n.Nabeh = h != null ? .09 : .02; n.Doznieva = -99; h = n; Prechodov++;
        }
        void Zapis(Kus k, double t) => stare[nStare++ & 7] = (k, t);
        public void Ticho() { foreach (var q in hlasy) q.K = null; h = null; }

        /// Prichystá krok dĺžky dt: f0 a f1 je fáza motora v cykloch, r otáčky, sm ich zmena.
        public void Krok(double dt, double f0, double f1, double r, double sm)
        {
            foreach (var q in hlasy) if (q.K != null) q.V0 = q.V; if (h == null) Novy(f0, r, sm);
            else { double od = Math.Abs(Math.Log(h.V)), zvysok = h.K.T[^1] - h.P, mimo = Mimo(r); bool ina = h.K.Zataz[Math.Min(h.I, h.K.Zataz.Length - 1)] != z; if (zvysok < .13 * h.V + dt * 2 || h.Vek > .12 && od > Math.Max(.22, mimo + .12) || h.Vek > .32 && (od > mimo + .07 || ina) || h.Vek > h.Dlho) Novy(f0, r, sm); }
            // rýchlosť: aby cyklus nahrávky trval toľko, koľko cyklus motora, a drobná oprava fázy
            var k = h.K; double p = h.P + h.V * dt; int i = h.I; while (i < k.Ot.Length - 1 && k.T[i + 1] <= p) i++; double c = i + (p - k.T[i]) / (k.T[i + 1] - k.T[i]), e = f1 - c; e -= Math.Round(e); double m = c - .5; int a = (int)Cl(Math.Floor(m), 0, k.Ot.Length - 1), b = Math.Min(a + 1, k.Ot.Length - 1); double rn = k.Ot[a] + (k.Ot[b] - k.Ot[a]) * Cl(m - a, 0, 1);
            h.V = r / rn * (1 + Cl(e * 120 / rn / .2, -.03, .03));
        }
        /// Pridá zvuk pripraveného kroku; hlasitosť ide plynulo z g0 na g1.
        public void Hraj(float[] von, int n, double dt, float g0, float g1)
        {
            foreach (var q in hlasy)
            {
                if (q.K == null) continue; double fs = m.Z.Fs, p = q.P * fs, d = dt / n; for (int s = 0; s < n; s++) { float u = (float)s / n, g = g0 + (g1 - g0) * u; double vek = q.Vek + s * d; g *= Krivka(vek / q.Nabeh); if (q.Doznieva > -90) g *= Krivka(1 - (q.Doznieva + s * d) / .09); von[s] += m.Z.V(p) * g; p += (q.V0 + (q.V - q.V0) * u) * d * fs; }
                q.P = p / fs; q.Vek += dt; while (q.I < q.K.Ot.Length - 1 && q.K.T[q.I + 1] <= q.P) q.I++; if (q.Doznieva > -90 && (q.Doznieva += dt) > .1) q.K = null;
            }
        }
        static float Krivka(double x) => x <= 0 ? 0 : x >= 1 ? 1 : (float)Math.Pow(Math.Sin(x * Math.PI / 2), 1.3);
    }
}