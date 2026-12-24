using System;

namespace Dolina.Vozidla
{
    /// Trenie na jednom povrchu.
    public struct Trenie { public double Vrchol, Smyk, Odpor, K; }

    /// Trenie a tuhosť pneumatiky podľa povrchu, tlaku a dezénu (blatový, 18 psi).
    /// Vrchol, šmyk a valivý odpor: hpwizard.com/tire-friction-coefficient.html. Stopa a ťah podľa tlaku: unsealed4x4.com.au. Hlina K = 15 mm: Senatore 2010. Násobky dezénu sú odhad.
    public static class Pneumatika
    {
        public const int NX = 25; public const double DX = .03, DZ = .10, Tlmenie = 1100, Ct = 2500, Psi = 18; // v modelových jednotkách
        public static readonly double[] Dx = new double[NX], Dole = new double[NX]; public static readonly double Sadne, Tuhost; public static readonly Trenie Hlina, Blato, Skala;

        static Pneumatika()
        {
            for (int i = 0; i < NX; i++) { Dx[i] = (i - (NX - 1) / 2) * DX; Dole[i] = Math.Sqrt(Podvozok.R0 * Podvozok.R0 - Dx[i] * Dx[i]); }
            double len = Podvozok.NRef / 9.81 / (23.5 * (.403 + .02128 * Psi)) / 100; Sadne = len / .75 * (len / .75) / (8 * Podvozok.R0); // skutočná stopa je kratšia než tetiva kruhu
            double y = Podvozok.R0 - Sadne, a = 0; foreach (var l in Dole) a += Math.Max(0, l - y); Tuhost = Podvozok.NRef / (3 * a);
            Hlina = T(.68, .65, .05, .015, .4, 1.05, .3); Blato = T(.55, .42, .08, .015, .25, 1.1, .3); Skala = T(.85, .75, .015, .010, .2, .96, -.4);
        }
        static Trenie T(double vrchol, double smyk, double odpor, double k, double tlak, double dezen, double e) { double f = Math.Pow(Psi / 35, -tlak) * dezen; return new Trenie { Vrchol = vrchol * f, Smyk = smyk * f, Odpor = odpor * Math.Pow(Psi / 35, e), K = k }; }
        public static Trenie Zmes(in Trenie a, in Trenie b, double t) => new() { Vrchol = a.Vrchol + (b.Vrchol - a.Vrchol) * t, Smyk = a.Smyk + (b.Smyk - a.Smyk) * t, Odpor = a.Odpor + (b.Odpor - a.Odpor) * t, K = a.K + (b.K - a.K) * t };
    }

    /// Čo má koleso práve pod sebou.
    public class PodKolesom
    {
        public Trenie T = Pneumatika.Hlina; public double Blato, Kolaj, Hlbka, Gx, Gz, Ponor, Hladina = -99, PrudX, PrudZ; public bool Makke; public Svet.Povrch Povrch;
    }
}
