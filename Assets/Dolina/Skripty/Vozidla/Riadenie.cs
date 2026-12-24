using System;
using Unity.Mathematics;

namespace Dolina.Vozidla
{
    /// Tyče riadenia: rameno, ťahadlo, pravý čap, spojovacia tyč, ľavý čap. Kolesá natáča len volant cez skutočnú geometriu, smer auta nič nedorovnáva.
    public class Riadenie
    {
        public const double Rameno = .15, PakaY = .042; public static readonly double3 TahadloK = new(.19, .2138, -.06); public static double3 SpojK(int s) => new(.19, .055, s * .012);
        public class RiadenaOs { public int A; public double3 Pit; public double Paka, Tahadlo, Spoj, Uhol; } // Pit: čap ramena na ráme, Uhol: natočenie ramena
        public readonly RiadenaOs[] Osi; public readonly double[] Ciel, Skut; public double Volant; readonly Podvozok D; readonly double relay, vlavo, vpravo; // Ciel: uhly, ktoré tyče vnucujú čapom; Skut: skutočné

        /// uhol: najväčšie natočenie kolies prvej nápravy (priemer ľavého a pravého), rovnaké na obe strany; 0 je krátky chod ramena ako vo webovej verzii
        public Riadenie(Podvozok d, double uhol = 34 / 57.2958)
        {
            D = d; Ciel = new double[d.Capov]; Skut = new double[d.Capov]; Osi = new RiadenaOs[d.Riadene.Length];
            for (int q = 0; q < Osi.Length; q++)
            {
                int a = d.Riadene[q]; var o = Osi[q] = new RiadenaOs { A = a, Pit = new(d.Osi[a].X + .36, d.PitY, .06 - d.Zs), Paka = Osi.Length > 1 ? .12 * (q > 0 ? 1 : d.Osi[d.Riadene[1]].Riadenie) : 0, Spoj = 2 * (d.Cap + .012) };
                o.Tahadlo = math.length(NaCape(1, 0, TahadloK) + new double3(d.Osi[a].X, Podvozok.R0, 0) - new double3(o.Pit.x - Rameno, o.Pit.y, o.Pit.z));
            }
            if (Osi.Length > 1) relay = math.length(BodPaky(Osi[0], 0) - BodPaky(Osi[1], 0)); vlavo = uhol > 0 ? Doraz(-uhol) : .62; vpravo = uhol > 0 ? Doraz(uhol) : .62;
        }
        /// Natočenie ramena, pri ktorom majú kolesá stojaceho auta v priemere daný uhol.
        double Doraz(double uhol)
        {
            var o = Osi[0]; double r = uhol, l = uhol; double Kolesa(double u) { o.Uhol = u; var pe = KoniecRamena(o) - new double3(D.Osi[o.A].X, Podvozok.R0, 0); r = Koren(d => math.length(NaCape(1, d, TahadloK) - pe) - o.Tahadlo, r); var tr = NaCape(1, r, SpojK(1)); l = Koren(d => math.length(NaCape(0, d, SpojK(-1)) - tr) - o.Spoj, l); return (l + r) / 2 - uhol; }
            double a = Koren(Kolesa, Math.Sign(uhol) * .75); o.Uhol = 0; return Math.Min(1.05, Math.Abs(a));
        }
        public void Vynuluj() { Array.Clear(Ciel, 0, Ciel.Length); Array.Clear(Skut, 0, Skut.Length); Volant = 0; foreach (var o in Osi) o.Uhol = 0; }
        /// bod na čape v súradniciach nápravy; i: 0 ľavý, 1 pravý
        public double3 NaCape(int i, double uhol, double3 b) { int s = i > 0 ? 1 : -1; return V.Okolo(b, Podvozok.OsCapu(s), -uhol) + new double3(0, 0, s * D.Cap); }
        public static double3 BodPaky(RiadenaOs o, double a) => V.Okolo(new double3(0, PakaY, o.Paka), new double3(0, 1, 0), a) + o.Pit;
        public static double3 KoniecRamena(RiadenaOs o) => V.Okolo(new double3(-Rameno, 0, 0), new double3(0, 1, 0), o.Uhol) + o.Pit;
        public static double Koren(Func<double, double> f, double x) { for (int i = 0; i < 6; i++) { double y = f(x), d = (f(x + 1e-4) - y) / 1e-4; x -= V.Clamp(y / (d == 0 ? 1e-6 : d), -.2, .2); } return x; }

        /// volant: -1 až 1. Polohy rámu a náprav berie z auta tak, ako sa práve kreslia.
        public void Krok(double dt, double volant, Auto auto)
        {
            Volant += (volant * (volant < 0 ? vlavo : vpravo) - Volant) * Math.Min(1, dt * 6); auto.Poloha(auto.Ram, out var rp, out var rq);
            for (int q = 0; q < Osi.Length; q++)
            {
                var o = Osi[q]; int iL = 2 * q, iR = iL + 1; auto.Poloha(auto.TelOs(o.A), out var ap, out var aq); var spat = V.Inv(aq);
                for (int i = 0; i < 2; i++) { auto.Poloha(auto.TelCap(iL + i), out _, out var kq); var r = V.Nas(spat, kq); Skut[iL + i] = V.Wrap(-2 * Math.Atan2(math.dot(r.xyz, Podvozok.OsCapu(i > 0 ? 1 : -1)), r.w)); }
                if (q > 0) { var p = BodPaky(Osi[0], Osi[0].Uhol); o.Uhol = Koren(a => math.length(BodPaky(o, a) - p) - relay, o.Uhol); } else o.Uhol = Volant;
                var pe = V.Rot(spat, V.Rot(rq, KoniecRamena(o)) + (rp - ap) / D.K); // koniec ramena v súradniciach nápravy
                Ciel[iR] = Koren(d => math.length(NaCape(1, d, TahadloK) - pe) - o.Tahadlo, Ciel[iR]); var tr = NaCape(1, Ciel[iR], SpojK(1)); Ciel[iL] = Koren(d => math.length(NaCape(0, d, SpojK(-1)) - tr) - o.Spoj, Ciel[iL]);
            }
        }
    }
}
