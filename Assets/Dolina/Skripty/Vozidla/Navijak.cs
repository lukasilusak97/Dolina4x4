using System;
using Dolina.Svet;
using Unity.Mathematics;

namespace Dolina.Vozidla
{
    /// O čo sa lano zachytí: Bod vo svete, Polomer a Vyska popruhu okolo kmeňa alebo balvana, Vpredu: ktorý koniec auta je bližšie.
    public struct Kotva { public double3 Bod; public double Polomer, Vyska; public bool Vpredu; }

    public static class Navijak
    {
        public const double Pretrhne = 1.6; // koľkonásobok dĺžky lana ešte vydrží
        /// Miesto na inom aute, najbližšie v smere, ktorým sa pozerá kamera.
        public struct Hak { public int Stroj; public double3 Bod; public bool Kon; }
        public static bool NajdiAuto(Auto a, System.Collections.Generic.IEnumerable<Hak> haky, double smer, double Dosah, out Hak hak, out bool vpredu)
        {
            a.Poloha(a.Ram, out var p, out var q); double dx = Math.Cos(smer), dz = -Math.Sin(smer), naj = 1e9; hak = default; vpredu = false;
            foreach (var h in haky) for (int s = 0; s < 2; s++) { var b = p + V.Rot(q, a.Hak(s == 0)); double x = h.Bod.x - b.x, z = h.Bod.z - b.z, l = Math.Sqrt(x * x + z * z), sx = h.Bod.x - p.x, sz = h.Bod.z - p.z, sl = Math.Sqrt(sx * sx + sz * sz); if (l > Dosah || Math.Abs(h.Bod.y - b.y) > 15 || (sx * dx + sz * dz) / (sl + 1e-9) < .55 || l >= naj) continue; naj = l; hak = h; vpredu = s == 0; }
            return naj < 1e9;
        }
        /// Nájde strom alebo balvan v smere, ktorým sa pozerá kamera. Zboku auta sa zachytiť nedá.
        public static bool Najdi(Auto a, Stromy s, double smer, double Dosah, out Kotva kotva)
        {
            a.Poloha(a.Ram, out var p, out var q); var f = V.Rot(q, new double3(1, 0, 0)); double fl = Math.Sqrt(f.x * f.x + f.z * f.z), fx = f.x / fl, fz = f.z / fl, k = a.D.K, c = a.D.Stred * k, m = ((a.D.Predok + a.D.Zadok) + 1.3) * k / 2 - .1, ox = p.x + fx * c, oz = p.z + fz * c, dx = Math.Cos(smer), dz = -Math.Sin(smer), naj = double.MinValue; int kto = -1; bool vpredu = false;
            s.Okolo(ox, oz, Dosah + 10, (i, l) =>
            {
                bool strom = s.Druh[i] <= Rastlina.Suchar && s.H[i] > 4; if (!strom && !(s.Druh[i] == Rastlina.Balvan && s.H[i] > 1.5f)) return; double x = s.X[i] - ox, z = s.Z[i] - oz, u = (x * dx + z * dz) / l, w = (x * fx + z * fz) / l; if (l > Dosah + m || l < m + 4 || u < .55 || Math.Abs(w) < .5) return;
                double v = u * 26 - Math.Abs(l - m - 20) * .35 + (strom ? 6 : 0); if (v > naj) { naj = v; kto = i; vpredu = w > 0; }
            });
            if (kto < 0) { kotva = default; return false; } { bool strom = s.Druh[kto] <= Rastlina.Suchar; double h = s.H[kto]; kotva = new Kotva { Bod = new double3(s.X[kto], s.Y[kto] + (strom ? .9 : h * .16), s.Z[kto]), Polomer = strom ? .2 + h * .008 : h * .64, Vyska = strom ? .5 : .4, Vpredu = vpredu }; return true; }
        }
    }
}
