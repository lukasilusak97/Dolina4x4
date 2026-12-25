using System;

namespace Dolina.Vozidla
{
    public enum Volic { R, N, L, H, A } // spiatočka, neutrál, redukcia (L−, L, L+), vysoký prevod, automat

    /// Volič povie, čo chce vodič, tu z toho vyjde ťah a najvyššia rýchlosť. Do smeru auta nič nezasahuje.
    public class Prevodovka
    {
        public const double Spiatocka = 3.2; // m/s
        static readonly (double f, double v)[] A = { (1, .53), (.8, 1) }, L = { (1.25, .5), (1, 1), (.7, 1.6) }; // f: podiel najväčšieho ťahu, v: násobok najvyššej rýchlosti
        const double Hf = .45, Hf1 = .8, Hod = .4, Hv = 1.15; // H je na rozjazd slabé, plný ťah má až od podielu rýchlosti
        const double Hore = .47, Dole = .36, Pokoj = .8, Prerusenie = .35, Zrych = 4.6; // podiel rýchlosti pri radení, najkratší čas medzi radeniami, ťah počas radenia, zrýchlenie pri plnom ťahu

        public Volic Volba { get; private set; } public int Stupen; public double Tah = 1, Max, Rozsah = 1; double od = 9, treba, v0;
        public Prevodovka() => Zarad(Volic.A);
        public void Zarad(Volic m) { Volba = m; Stupen = 0; od = 9; treba = 0; }
        public bool Neutral => Volba == Volic.N;
        public bool Pomaly => Volba == Volic.L || Volba == Volic.R; // uzávierky idú len tu

        /// sila: násobok motora, silnejší ide aj o niečo rýchlejšie; brzdeny: pripojený predný pohon uberá z rýchlosti, low: -1 až 1, kolesa: rýchlosť kolies, v: rýchlosť auta, tah: podiel ťahu motora, cas: ako dlho auto radí
        public void Krok(double dt, TypVozidla t, double sila, bool brzdeny, int low, double kolesa, double v, double tah, bool plyn, double cas)
        {
            double z = (brzdeny ? Math.Min(10, t.V4H) : t.V4H) * (1 + (sila - 1) * .4); od += dt; Max = Rozsah = Volba == Volic.R ? Spiatocka : Volba == Volic.L ? t.V4L * L[low + 1].v : Volba == Volic.H ? z * Hv : z;
            Tah = Volba == Volic.L ? L[low + 1].f : Volba == Volic.H ? Hf + (Hf1 - Hf) * Math.Min(1, Math.Abs(kolesa) / (Rozsah * Hod)) : 1; double a = (v - v0) / dt; v0 = v; if (Volba != Volic.A) return;
            double w = Math.Max(0, kolesa) / z; treba += (tah - a / Zrych - treba) * Math.Min(1, dt / .35); // ťah, ktorý treba len na udržanie rýchlosti
            if (od > Pokoj || !plyn) { int g = w < Dole ? 0 : w > Hore && (!plyn || treba < A[1].f * .68) ? 1 : Stupen; if (g != Stupen) { Stupen = g; od = plyn ? 0 : 9; } } // do kopca, ktorý by dvojka neutiahla, ostane jednotka
            Tah = A[Stupen].f * (od < cas ? Prerusenie : 1); Max = z * A[Stupen].v;
        }
    }

    public enum StavMotora { Zhasnuty, Startuje, Bezi }
    /// Kľúčik. Hra aj zvuk čítajú ten istý stav a čas, preto auto nemá ťah skôr, než štartovanie doznie.
    public class Klucik
    {
        public StavMotora Stav; public double T; double ide;
        public void Nastartuj(TypMotora m) { if (Stav != StavMotora.Zhasnuty) return; Stav = StavMotora.Startuje; T = 0; ide = m.Ide; }
        public void Zhasni() { Stav = StavMotora.Zhasnuty; T = 0; }
        public bool Krok(double dt) { if (Stav == StavMotora.Startuje && (T += dt) >= ide) Stav = StavMotora.Bezi; return Stav == StavMotora.Bezi; }
    }
}
