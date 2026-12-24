using System;
using System.Collections.Generic;

namespace Dolina.Svet
{
    /// Hladiny jazera a riek a prúd v nich.
    public class Voda
    {
        public const int N = 512; public const double Sucho = -99; readonly Mapa m; readonly double cx, cz; readonly Dictionary<int, List<double[]>> bunky = new();
        public readonly float[] Mriezka = new float[N * N * 4]; // krok 4 m: hladina - 44, smer prúdu x, z

        public Voda(Mapa m)
        {
            this.m = m; var L = m.jazero; int n = L.Length / 2; for (int i = 0; i < n; i++) { cx += L[i * 2] / n; cz += L[i * 2 + 1] / n; }
            foreach (var r in m.rieky) for (int k = 0; k < r.p.Length; k += 4) { var p = new[] { r.p[k], r.p[k + 1], r.p[k + 2], r.p[k + 3] }; int i = Fl(p[0] / 16), j = Fl(p[1] / 16); for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) { int q = (i + a) * 4096 + j + b; if (!bunky.TryGetValue(q, out var l)) bunky[q] = l = new List<double[]>(); l.Add(p); } }
            Hladiny();
        }
        static int Fl(double v) => (int)Math.Floor(v);
        bool VJazere(double x, double z) { var L = m.jazero; int n = L.Length / 2; bool ins = false; for (int i = 0, j = n - 1; i < n; j = i++) { double az = L[i * 2 + 1], bz = L[j * 2 + 1]; if (az > z != bz > z && x < (L[j * 2] - L[i * 2]) * (z - az) / (bz - az) + L[i * 2]) ins = !ins; } return ins; }
        /// Hladina v bode, na suchu -99.
        public double V(double x, double z)
        {
            double best = 1e9, y = Sucho; if (bunky.TryGetValue(Fl(x / 16) * 4096 + Fl(z / 16), out var l)) foreach (var p in l) { double dx = p[0] - x, dz = p[1] - z, d = Math.Sqrt(dx * dx + dz * dz); if (d < best && d < p[3] + 2) { best = d; y = p[2]; } }
            if (y > Sucho) return y; double ex = x - cx, ez = z - cz; return ex * ex + ez * ez < 330 * 330 && VJazere(x, z) ? m.hladina : Sucho;
        }
        public void Prud(double x, double z, out double vx, out double vz) { int k = (Math.Min(N - 1, Math.Max(0, Fl((z + 1024) / 4))) * N + Math.Min(N - 1, Math.Max(0, Fl((x + 1024) / 4)))) * 4; vx = Mriezka[k + 1]; vz = Mriezka[k + 2]; }

        void Hladiny()
        {
            var d = Mriezka; var best = new double[N * N]; Array.Fill(best, 1e9); for (int i = 0; i < N * N; i++) d[i * 4] = -40; var L = m.jazero; double x0 = 1e9, z0 = 1e9, x1 = -1e9, z1 = -1e9; for (int i = 0; i < L.Length; i += 2) { x0 = Math.Min(x0, L[i]); x1 = Math.Max(x1, L[i]); z0 = Math.Min(z0, L[i + 1]); z1 = Math.Max(z1, L[i + 1]); }
            for (int j = Math.Max(0, Fl((z0 + 1000) / 4)); j <= Math.Min(N - 1, (z1 + 1048) / 4); j++) for (int i = Math.Max(0, Fl((x0 + 1000) / 4)); i <= Math.Min(N - 1, (x1 + 1048) / 4); i++)
            {
                double x = i * 4 - 1022, z = j * 4 - 1022, dd = 1e9; for (int a = 0; a < L.Length; a += 2) dd = Math.Min(dd, Math.Sqrt((L[a] - x) * (L[a] - x) + (L[a + 1] - z) * (L[a + 1] - z))); bool ins = VJazere(x, z); if (!ins && dd >= 16) continue; int k = j * N + i; d[k * 4] = (float)(m.hladina - 44); best[k] = ins ? 0 : dd;
            }
            foreach (var R in m.rieky)
            {
                var r = R.p; int n = r.Length / 4; for (int q = 0; q < n; q++)
                {
                    int a = Math.Max(0, q - 1) * 4, b = Math.Min(n - 1, q + 1) * 4, p = q * 4; double bx = r[b] - r[a], bz = r[b + 1] - r[a + 1], l = Math.Sqrt(bx * bx + bz * bz), w = r[p + 3] + 9;
                    for (int j = Math.Max(0, Fl((r[p + 1] - w + 1024) / 4)); j <= Math.Min(N - 1, (r[p + 1] + w + 1024) / 4); j++) for (int i = Math.Max(0, Fl((r[p] - w + 1024) / 4)); i <= Math.Min(N - 1, (r[p] + w + 1024) / 4); i++)
                    { double ex = r[p] - i * 4 + 1022, ez = r[p + 1] - j * 4 + 1022, e = Math.Sqrt(ex * ex + ez * ez); int k = j * N + i; if (e >= w || e >= best[k]) continue; best[k] = e; d[k * 4] = (float)(r[p + 2] - 44); double f = 1.2 * Math.Min(1, Math.Max(.1, 1.25 - e / r[p + 3] * (e / r[p + 3]))); d[k * 4 + 1] = (float)(bx / l * f); d[k * 4 + 2] = (float)(bz / l * f); }
                }
            }
        }
    }
}