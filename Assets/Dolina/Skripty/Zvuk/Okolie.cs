using System;
using Dolina.Vozidla;

namespace Dolina.Zvuk
{
    /// Zvuky okolo auta: kolesá na ceste, v blate a vo vode, prešmykovanie, dorazy pruženia, nárazy, vŕzganie, navijak a vzduchové brzdy.
    /// Fyzika určuje len to, kedy a ako nahlas hrajú. Pre jednotlivé vozidlá sa nič nenastavuje, výška tónu ide podľa mierky podvozka.
    public class Okolie
    {
        readonly Nahravky nahravky; readonly Miesac miesac; readonly Random nah = new(3); readonly System.Collections.Generic.Dictionary<string, double> kedy = new(); readonly bool[] mokre; readonly double vyska, N0; readonly bool vzduch; double cas, brzdil; string posledny;
        readonly Slucka cesta, smyk, blato, sklz, voda, navijak; public Slucka[] Slucky => new[] { cesta, smyk, blato, sklz, voda, navijak };
        public Okolie(Nahravky n, Miesac m, Zostava z)
        {
            nahravky = n; miesac = m; vyska = Math.Pow(z.Podvozok.K, -.35); vzduch = z.Typ.VzduchoveBrzdy; N0 = z.Podvozok.N0; mokre = new bool[z.Podvozok.Kolies]; Slucka S(string id, float f = 18000, bool vysoky = false) => new(n.Podla(id), f, vysoky, nah.NextDouble());
            cesta = S("cesta"); smyk = S("cesta", 700, true); blato = S("blato"); sklz = S("blato-sklz"); voda = S("voda"); navijak = S("navijak"); navijak.Tau = .1f;
        }
        static double Cl(double v, double a = 0, double b = 1) => V.Clamp(v, a, b);
        void Raz(string id, double g, double rychlost = 1, double pauza = .14)
        {
            if (g < .03 || kedy.TryGetValue(id, out var k) && cas < k) return; kedy[id] = cas + pauza; Usek u = nahravky.Podla(id); if (u == null) { int o = nah.Next(3); for (int i = 0; i < 3 && u == null; i++) { string m = id + "-" + (1 + (o + i) % 3); if (m == posledny || (u = nahravky.Podla(m)) == null) continue; posledny = m; } }
            miesac.Zahraj(u, (float)Math.Min(1, g), rychlost * vyska * (.94 + .12 * nah.NextDouble()));
        }
        /// Náklad alebo korba dosadla na rám.
        public void Dosadni(double g) { Raz("drevo", g * .7); Raz("doraz", g * .8); }
        public void Krok(double dt, Auto a, PreZvuk f, bool brzda)
        {
            cas += dt; int n = mokre.Length; double c = 0, s = 0, b = 0, bs = 0, w = 0, r = 0;
            for (int i = 0; i < n; i++)
            {
                var k = a.TelKoleso(i); var p = a.Pod[i]; double vk = Math.Sqrt(k.Rych.x * k.Rych.x + k.Rych.z * k.Rych.z), sk = Math.Abs(a.Preklz[i]), na = Cl(a.Zataz[i] / N0 * 2), mo = Cl(p.Ponor * 3), such = (1 - p.Blato) * (1 - mo) * na, o = p.Blato * na * (1 - .6 * mo) / n, va = Math.Pow(Cl(vk / 7, 0, 1.2), .8); r += vk / n;
                c += such * Math.Pow(Cl(vk / 12, 0, 1.1), 1.2) / n; s += such * Cl((sk - .6) / 5) / n; b += o * va; bs += o * Math.Max(Math.Pow(Cl((sk - .3) / 4), .7), va * Cl(p.Kolaj / .25, 0, .6)); // hlbšia koľaj a preklz pridajú mokré mlieskanie
                w += mo * Math.Pow(Cl((vk + sk * .4) / 6, 0, 1.2), .9) / n; if (mo > .15 && !mokre[i] && vk > 1.5) Raz("splech", Cl(vk / 9, .1, .9), 1, .5); mokre[i] = mo > (mokre[i] ? .02 : .15);
            }
            static void Nastav(Slucka q, double hlas, double rychlost, double frekv = 0) { q.Hlas = (float)hlas; q.Rychlost = (float)rychlost; if (frekv > 0) q.Frekv = (float)frekv; }
            Nastav(cesta, .75 * c, (.72 + .028 * r) * vyska, 900 + 500 * r); Nastav(smyk, 1.1 * s, 1.25 * vyska); Nastav(blato, 1.1 * b, Cl(.72 + .035 * r, .72, 1.15) * vyska, 1500 + 900 * r); Nastav(sklz, 1.2 * bs, Cl(.75 + .03 * (r + 5 * bs), .75, 1.1) * vyska); Nastav(voda, 1.3 * w, Cl(.8 + .04 * r, .8, 1.2));
            // pruženie a nárazy: z jedného kroku zaznie len najsilnejší z každého druhu
            double d = 0, pr = 0; foreach (var q in f.Doraz) d = Math.Max(d, q); foreach (var q in f.Pruzenie) pr = Math.Max(pr, q); if (d > .7) Raz("doraz", Math.Pow(Cl((d - .5) / 5, .05, 1), .7) * .8); else if (pr > .35 && nah.NextDouble() < dt * 1.2) Raz("pruzina", Cl(pr / 2.5, .1, .5), 1, 1.2);
            double zem = 0, drevo = 0, kamen = 0, kov = 0; foreach (var (q, co, kam) in f.Narazy) { if (co == 13 || kam < 2) zem = Math.Max(zem, q); else if (kam == 3) kamen = Math.Max(kamen, q); else if (kam == 4) kov = Math.Max(kov, q); if (kam == 2) drevo = Math.Max(drevo, co == 13 ? q * .6 : q); }
            double H(double q) => Math.Pow(Cl((q - .8) / 6), .7); Raz("doraz", H(zem) * .7); if (H(drevo) > 0) { Raz("drevo", H(drevo) * .7); Raz("doraz", H(drevo) * .8); } Raz("kamen", H(kamen) * .7); Raz("kov", H(Math.Max(kamen, kov)) * .7, 1, .25);
            bool taha = a.Lano != null && a.Lano.Taha; navijak.Hlas = taha ? .8f : 0; if (taha) navijak.Rychlost = (float)(1.15 - .4 * Cl(a.Lano.Sila / (a.D.Ram * Podvozok.G * 1.4)));
            if (!vzduch) return; if (brzda && a.Rychlost > .8) brzdil += dt; else if (!brzda) { if (brzdil > .35) Raz("vzduch-brzda", Cl(.3 + brzdil * .2, 0, .6), 1 / vyska, .8); brzdil = 0; }
        }
    }
}