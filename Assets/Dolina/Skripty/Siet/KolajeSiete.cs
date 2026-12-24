using System;
using System.Collections.Generic;
using System.Linq;
using Dolina.Svet;

namespace Dolina.Siet
{
    /// Spoločné koľaje. Posielajú sa štvorce 1 x 1 m a každý má verziu, ktorá sa pri odoslaní zvýši. Platí vyššia; pri rovnakej išli dvaja naraz, ostane
    /// hlbšia stopa a výsledok sa pošle znova, takže u všetkých vyjde to isté.
    public class KolajeSiete
    {
        const int Kus = 3 + 2 + Kolaje.Body, Naraz = 120; readonly Kolaje k; readonly Dictionary<int, ushort> verzie = new(); readonly Dictionary<int, double> kedy = new(); readonly sbyte[] d = new sbyte[Kolaje.Body], moje = new sbyte[Kolaje.Body]; readonly List<int> vyber = new();
        public KolajeSiete(Kolaje k) { this.k = k; k.Zmeny = new(); k.Kapacita = 12000; }
        public void Koniec() { k.Zmeny = null; k.Prislo = null; }

        /// Zmeny, ktoré treba poslať, alebo null. Štvorec čaká, kým cezeň koleso prejde, a ide najviac trikrát za sekundu.
        public byte[] Nove(double cas)
        {
            vyber.Clear(); foreach (var q in k.Zmeny.Keys.ToArray()) { double od = k.Zmeny[q]; if (od == 0) k.Zmeny[q] = cas; else if (vyber.Count < Naraz && cas - od > .12 && (!kedy.TryGetValue(q, out var t) || cas - t > .35)) vyber.Add(q); }
            if (vyber.Count == 0) return null; foreach (var q in vyber) { verzie.TryGetValue(q, out var v); verzie[q] = (ushort)Math.Min(65535, v + 1); k.Zmeny.Remove(q); kedy[q] = cas; }
            if (kedy.Count > 3000) foreach (var q in kedy.Where(p => cas - p.Value > 1).Select(p => p.Key).ToArray()) kedy.Remove(q); return Zabal(vyber);
        }
        byte[] Zabal(List<int> co)
        {
            var b = new byte[co.Count * Kus]; int o = 0; foreach (var q in co) { k.Citaj(q, d); int v = verzie.TryGetValue(q, out var w) ? w : 1; b[o++] = (byte)q; b[o++] = (byte)(q >> 8); b[o++] = (byte)(q >> 16); b[o++] = (byte)v; b[o++] = (byte)(v >> 8); Buffer.BlockCopy(d, 0, b, o, d.Length); o += d.Length; } return b;
        }
        /// Všetky koľaje pre nováčika, na konci zoznamu sú tie najbližšie k bodu, kde začne.
        public List<int> Vsetky(double x, double z) => k.Vsetky().OrderByDescending(q => { double a = (q & 2047) - 1024 - x, b = (q >> 11) - 1024 - z; return a * a + b * b; }).ToList();
        public byte[] Dalsie(List<int> rad) { int n = Math.Min(Naraz, rad.Count); vyber.Clear(); vyber.AddRange(rad.GetRange(rad.Count - n, n)); rad.RemoveRange(rad.Count - n, n); return Zabal(vyber); }

        public void Prijmi(byte[] b)
        {
            for (int o = 0; o + Kus <= b.Length; o += Kus)
            {
                int q = b[o] | b[o + 1] << 8 | b[o + 2] << 16, w = b[o + 3] | b[o + 4] << 8; if (q >= 2048 * 2048) continue; verzie.TryGetValue(q, out var m); if (w < m) continue; Buffer.BlockCopy(b, o + 5, d, 0, d.Length);
                verzie[q] = (ushort)w; bool caka = k.Zmeny.ContainsKey(q); k.Zapis(q, d, w == m || caka); if (w == m && !caka) { k.Citaj(q, moje); if (!moje.AsSpan().SequenceEqual(d)) k.Zmeny[q] = 0; }
            }
        }
    }
}
