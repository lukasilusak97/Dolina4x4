using System;
using System.Collections.Generic;

namespace Dolina.Svet
{
    /// Vyjazdené stopy: okno 64 x 64 m okolo auta s bodom 12,5 cm, ktoré ide s ním. Bloky 4 x 4 m, z ktorých okno odíde, sa uložia, takže stopy na mape ostanú.
    public class Kolaje
    {
        public const int N = 512; const int BK = 32, SL = 16, Kapacita = 4000;
        public readonly byte[] Obraz = new byte[N * N]; public bool Zmena = true; public double X = 1e9, Z = 1e9; // Obraz: 128 je nula, krok 1/255 m
        readonly float[] f = new float[N * N]; readonly int[] own = new int[SL * SL]; readonly bool[] mod = new bool[SL * SL]; readonly Dictionary<int, sbyte[]> store = new(); readonly Queue<int> poradie = new();
        public Kolaje() { Vycisti(); }
        public void Vycisti() { Array.Fill(Obraz, (byte)128); Array.Clear(f, 0, f.Length); Array.Fill(own, -1); Array.Clear(mod, 0, mod.Length); store.Clear(); poradie.Clear(); X = Z = 1e9; Zmena = true; }

        public void Stred(double x, double z)
        {
            double cx = Math.Floor(x / 4) * 4, cz = Math.Floor(z / 4) * 4; if (cx == X && cz == Z) return; X = cx; Z = cz; Zmena = true; int a0 = (int)(cx / 4) - 8, b0 = (int)(cz / 4) - 8;
            for (int b = b0; b < b0 + 16; b++) for (int a = a0; a < a0 + 16; a++)
            {
                int si = a & 15, sj = b & 15, s = sj * SL + si, key = (b + 1000) * 4096 + a + 1000; if (own[s] == key) continue;
                if (mod[s]) { var u = new sbyte[BK * BK]; for (int j = 0; j < BK; j++) for (int i = 0; i < BK; i++) u[j * BK + i] = (sbyte)(Obraz[(sj * BK + j) * N + si * BK + i] - 128); if (!store.ContainsKey(own[s])) poradie.Enqueue(own[s]); store[own[s]] = u; if (store.Count > Kapacita) store.Remove(poradie.Dequeue()); }
                store.TryGetValue(key, out var d); own[s] = key; mod[s] = d != null;
                for (int j = 0; j < BK; j++) for (int i = 0; i < BK; i++) { int k = (sj * BK + j) * N + si * BK + i, v = d != null ? d[j * BK + i] : 0; f[k] = v / 255f; Obraz[k] = (byte)(128 + v); }
            }
        }
        public double V(double x, double z)
        {
            if (Math.Max(Math.Abs(x - X), Math.Abs(z - Z)) >= 31) return 0; double u = x * 8 - .5, v = z * 8 - .5; int i = (int)Math.Floor(u), j = (int)Math.Floor(v); double a = u - i, b = v - j;
            int p = (j & 511) * N, q = ((j + 1) & 511) * N, s = i & 511, t = (i + 1) & 511; return (f[p + s] * (1 - a) + f[p + t] * a) * (1 - b) + (f[q + s] * (1 - a) + f[q + t] * a) * b;
        }
        static double Sst(double a, double b, double x) { x = Math.Min(1, Math.Max(0, (x - a) / (b - a))); return x * x * (3 - 2 * x); }
        /// Koleso vtlačí pôdu a po bokoch ju vyhrnie; dno aj okraje kopírujú tvar pneumatiky.
        public void Odtlac(double x, double z, double dx, double dz, double hlbka, double k, double okraj, double g)
        {
            for (int j = (int)Math.Floor((z - .65 * g) * 8); j <= (z + .65 * g) * 8; j++) for (int i = (int)Math.Floor((x - .65 * g) * 8); i <= (x + .65 * g) * 8; i++)
            {
                double px = ((i + .5) / 8 - x) / g, pz = ((j + .5) / 8 - z) / g, l = Math.Abs(px * dx + pz * dz), s = Math.Abs(-px * dz + pz * dx); if (l > .40 || s > .62) continue;
                int q = (j & 511) * N + (i & 511); double v = f[q], in1 = 1 - Sst(.13, .29, s), e = (s - .40) / .13, up = okraj * hlbka * Math.Exp(-e * e), t = up - (Math.Max(0, hlbka - (.42 - Math.Sqrt(.1764 - l * l)) * g) + up) * in1, n = v;
                if (t < v && in1 > .02) n = v + (t - v) * k; else if (t > v && in1 < .3) n = v + (t - v) * k * .5; if (n == v) continue;
                f[q] = (float)n; Obraz[q] = (byte)Math.Min(255, Math.Max(0, 128 + n * 255 + .5)); mod[((j >> 5) & 15) * SL + ((i >> 5) & 15)] = true;
            }
            Zmena = true;
        }
    }
}