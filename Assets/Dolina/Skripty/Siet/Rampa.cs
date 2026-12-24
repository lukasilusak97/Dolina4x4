using System;
using Dolina.Svet;
using Dolina.Vozidla;
using Unity.Mathematics;

namespace Dolina.Siet
{
    /// Rampa v garáži. Auto, ktoré vojde dnu, prevezme, postaví na dráhy a zdvihne; keď si doň vodič sadne, spustí ho a pustí.
    public class Rampa
    {
        public const double Vyska = .75, Prisun = 2.4, Zdvih = 1.8, Dlzka = 5.05, Stredom = -.05; readonly Stavby.Budova g; Stroj s; double t; double3 odP; double4 odQ; double yaw, cesta;
        public Rampa(Stavby b) => g = b.garaz;
        /// Auto je celé pri rampe a vo vnútri garáže.
        public bool Dnu(double3 p, double okraj = 0) { g.Dnu(p.x, p.z, out var x, out var z); return x > -7 && x < 3.9 + okraj && Math.Abs(z) < 2.6 + okraj; }
        static double Plynule(double a) { a = V.Clamp(a, 0, 1); return a * a * (3 - 2 * a); }
        double3 Ciel(Podvozok d, out double smer, double teraz) { smer = Math.Cos(teraz - g.ry) >= 0 ? g.ry : g.ry + Math.PI; double m = d.Stred * d.K; g.Von(Stredom, 0, out var x, out var z); return new(x - Math.Cos(smer) * m, 0, z + Math.Sin(smer) * m); }
        /// Uložená hra: auto, ktoré stálo na rampe, je na nej hneď.
        public void Zaciatok(Stroj k) { if (Dnu(k.Stred)) { NaMiesto(k); k.Faza = Faza.Hore; k.Zdvih = Vyska; k.Zdvihni(); } }
        void NaMiesto(Stroj k) { k.Kde(out _, out _, out _, out var y); var c = Ciel(k.Vodic.Zostava.Podvozok, out yaw, y); k.Postav(c.x, c.z, yaw); k.Uchop(); }

        /// k: vozidlo, ktoré počítame my
        public void Krok(double dt, Stroj k, bool volna)
        {
            if (k.Faza == Faza.Volne)
            {
                var p = k.Stred; if (!Dnu(p, 2.5)) { k.Nabite = true; return; } if (!k.Nabite || !volna || k.Sedi[0] < 0 || !Dnu(p)) return;
                k.Nabite = false; k.Vodic.Auto.Lano = null; k.Vodic.Auto.Poloha(k.Vodic.Auto.Ram, out odP, out odQ); NaMiesto(k); s = k; t = 0; k.Faza = Faza.Prisun; var f = V.Rot(odQ, new double3(1, 0, 0)); cesta = math.dot(k.Zem - odP, f); k.Vodic.Auto.Drz(odP, odQ); k.Obnov(); return;
            }
            bool vodic = k.Sedi[0] >= 0; switch (k.Faza)
            {
                case Faza.Prisun:
                    if (s != k) { k.Faza = Faza.Zdvih; break; } t += dt; double a = 1 - Math.Pow(1 - V.Clamp(t / Prisun, 0, 1), 2), b = Plynule(t / Prisun); k.Vodic.Auto.Drz(odP + (k.Zem - odP) * a, V.Zmes(odQ, k.ZemQ, b), cesta * (a - 1)); k.Obnov(); if (t >= Prisun) { k.Faza = Faza.Zdvih; k.Zdvih = 0; k.Vodic.Motor.Zhasni(); } return;
                case Faza.Zdvih: if (vodic && t > Prisun + 1) k.Faza = Faza.Dole; t += dt; k.Zdvih = Math.Min(Vyska, k.Zdvih + dt * Vyska / Zdvih); if (k.Zdvih >= Vyska) k.Faza = Faza.Hore; break;
                case Faza.Hore: if (vodic) k.Faza = Faza.Dole; return;
                case Faza.Dole: if (!vodic) { k.Faza = Faza.Zdvih; break; } k.Zdvih = Math.Max(0, k.Zdvih - dt * Vyska / Zdvih); if (k.Zdvih > 0) break; k.Vodic.Auto.Pust(); k.Faza = Faza.Volne; k.Pokoj = 0; k.Obnov(); return;
            }
            k.Zdvihni();
        }
        /// Zdvihnuté dráhy sú pre človeka prekážka.
        public void Steny(double zdvih, System.Collections.Generic.List<Stena> von) { if (zdvih < .3) return; foreach (int q in new[] { -1, 1 }) { g.Von(Stredom, q * .86, out var x, out var z); von.Add(new Stena { P = new(x, g.y, z), Yaw = g.ry, X = Dlzka, Z = .5, Y0 = g.y + zdvih - .1, Y1 = g.y + zdvih + .11 }); } }
    }
}
