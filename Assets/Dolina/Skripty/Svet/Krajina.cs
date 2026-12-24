using System;

namespace Dolina.Svet
{
    /// Prekážka pre fyziku. Kapsula je kmeň stromu, Gula balvan alebo kus padnutého kmeňa.
    public struct Prekazka { public bool Kapsula; public double X, Y, Z, Polomer, Trenie; public int Zvuk; }

    /// Celý svet bez vykresľovania: číta ho fyzika aj grafika.
    public class Krajina
    {
        public readonly Mapa Mapa; public readonly Teren Teren; public readonly Voda Voda; public readonly Stromy Stromy; public readonly Stavby Stavby; public readonly Kolaje Kolaje = new();
        public Krajina(Mapa m, Teren t, Stromy s, Stavby b) { Mapa = m; Teren = t; Stromy = s; Stavby = b; Voda = new Voda(m); }
        public static Krajina Nacitaj() { var m = Mapa.Nacitaj(); return new Krajina(m, Teren.Nacitaj(m), Stromy.Nacitaj(), Stavby.Nacitaj()); }

        /// Presne to, čo sa kreslí a po čom idú kolesá: terén, jemný reliéf a vyjazdené stopy.
        public double Zem(double x, double z, out Povrch p) { Teren.Zisti(x, z, out p); return Teren.V(x, z) + Teren.Detail(x, z, p) + Kolaje.V(x, z); }
        public double Zem(double x, double z) => Zem(x, z, out _);

        public void Prekazky(double x, double z, double r, Action<Prekazka> f)
        {
            var s = Stromy; s.Okolo(x, z, r + 6, (i, d) =>
            {
                if (s.Druh[i] == Rastlina.Kmen)
                { // padnutý kmeň je pre fyziku rad gúľ pozdĺž osi
                    s.Lezi(Teren, i, out double y, out double sk); double t = Math.Tan(sk); for (int q = -6; q <= 6; q++) { double e = q / 6.0 * s.H[i] * .44; f(new Prekazka { X = s.X[i] + Math.Cos(s.R[i]) * e, Y = y + t * e, Z = s.Z[i] - Math.Sin(s.R[i]) * e, Polomer = .30 * (1 - q * .02), Trenie = .55, Zvuk = 2 }); }
                }
                else if (d >= r) return;
                else if (s.Druh[i] <= Rastlina.Suchar) f(new Prekazka { Kapsula = true, X = s.X[i], Y = s.Y[i], Z = s.Z[i], Polomer = .16 + s.H[i] * .006, Trenie = .5, Zvuk = 2 });
                else if (s.Druh[i] == Rastlina.Balvan && s.H[i] > .8f) f(new Prekazka { X = s.X[i], Y = s.Y[i] + s.H[i] * .02, Z = s.Z[i], Polomer = s.H[i] * .68, Trenie = .7, Zvuk = 3 });
            });
        }
    }
}