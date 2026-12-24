using System;
using Dolina.Svet;
using Unity.Mathematics;

namespace Dolina.Vozidla
{
    /// O čo sa lano zachytí: Bod vo svete, Polomer a Vyska popruhu okolo kmeňa alebo balvana, Vpredu: ktorý koniec auta je bližšie.
    public struct Kotva { public double3 Bod; public double Polomer, Vyska; public bool Vpredu; }

    public static class Navijak
    {
        const double Dosah = 30; public const double Pretrhne = 48; // m od auta
        /// Nájde strom alebo balvan v smere, ktorým sa pozerá kamera. Zboku auta sa zachytiť nedá.
        public static bool Najdi(Auto a, Stromy s, double smer, out Kotva kotva)
        {
            a.Poloha(a.Ram, out var p, out var q); var f = V.Rot(q, new double3(1, 0, 0)); double fl = Math.Sqrt(f.x * f.x + f.z * f.z), fx = f.x / fl, fz = f.z / fl, k = a.D.K, c = a.D.Stred * k, m = ((a.D.Predok + a.D.Zadok) + 1.3) * k / 2 - .1, ox = p.x + fx * c, oz = p.z + fz * c, dx = Math.Cos(smer), dz = -Math.Sin(smer), naj = double.MinValue; int kto = -1; bool vpredu = false;
            s.Okolo(ox, oz, 40, (i, l) =>
            {
                bool strom = s.Druh[i] <= Rastlina.Suchar && s.H[i] > 4; if (!strom && !(s.Druh[i] == Rastlina.Balvan && s.H[i] > 1.5f)) return; double x = s.X[i] - ox, z = s.Z[i] - oz, u = (x * dx + z * dz) / l, w = (x * fx + z * fz) / l; if (l > Dosah + m || l < m + 4 || u < .55 || Math.Abs(w) < .5) return;
                double v = u * 26 - Math.Abs(l - m - 20) * .35 + (strom ? 6 : 0); if (v > naj) { naj = v; kto = i; vpredu = w > 0; }
            });
            if (kto < 0) { kotva = default; return false; } { bool strom = s.Druh[kto] <= Rastlina.Suchar; double h = s.H[kto]; kotva = new Kotva { Bod = new double3(s.X[kto], s.Y[kto] + (strom ? .9 : h * .16), s.Z[kto]), Polomer = strom ? .2 + h * .008 : h * .64, Vyska = strom ? .5 : .4, Vpredu = vpredu }; return true; }
        }
    }
}
