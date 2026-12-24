using System;
using Dolina.Vozidla;

namespace Dolina.Zvuk
{
    /// Z otáčok kardanu, záťaže a plynu spočíta otáčky motora, ktoré je počuť. Jazdu nemení.
    public class Pohon
    {
        readonly TypMotora m; readonly TypVozidla t; readonly double[] prevody; readonly Random nah = new(7); double radi, kolise; bool volne = true;
        public double Otacky, Pocut, Zataz; public int Stupen; public bool Bezi; // Pocut: otáčky s náhodným kolísaním, pravidelné by bolo počuť
        public Pohon(Zostava z) { m = z.Motor; t = z.Typ; prevody = z.Prevody; }
        public void Start() { Bezi = true; Otacky = Math.Max(Otacky, m.Volnobeh * .6); Stupen = 0; }
        public void Stop() => Bezi = false;
        /// kardan: ot/min, zataz: 0 až 1, volno: neutrál, spojeny: redukcia, motor ostáva spojený s kolesami aj bez plynu, stupen: zaradený stupeň
        public void Krok(double dt, double kardan, double zataz, bool plyn, bool volno, bool spojeny, int stupen)
        {
            double K(double tau) => 1 - Math.Exp(-dt / tau); double id = m.Volnobeh, z = zataz; radi = Math.Max(0, radi - dt);
            if (!Bezi) { Otacky -= Otacky * K(.28); if (Otacky < 40) Otacky = 0; z = 0; }
            else if (volno) { double d = id + (plyn ? m.Max * .93 - id : 0) - Otacky; Otacky += V.Clamp(d * 5, -m.Max * .75, m.Max * 1.15) * dt; z = d > 0 ? V.Clamp(.12 + d / (m.Max * .22), 0, 1) : V.Clamp(.14 + d / (m.Max * .1), 0, .14); Stupen = 0; }
            else
            { // pod plynom drží automat motor v ťahu a otáčky pri radení len plynulo klesnú; po pustení plynu klesne na voľnobeh a nikdy sa sám nevytočí
                double ciel = id, tau = .3; int g = Math.Min(stupen, prevody.Length - 1); if (g != Stupen) { Stupen = g; if (plyn && !volne) radi = t.Radenie; } double kol = Math.Abs(kardan) * prevody[g];
                if (plyn) { volne = false; double h = m.Max * .58; ciel = kol < h ? h - (h - kol) * .45 : kol; tau = radi > 0 ? t.Radenie * .5 : .16; if (radi > 0) z *= .8; } // menič pri malej rýchlosti prekĺzava, motor je vyššie ako kolesá
                else { volne = true; if (spojeny) { ciel = Math.Max(id, Math.Min(kol, m.Max)); tau = .25; } }
                Otacky += V.Clamp((Math.Min(ciel, m.Max * 1.08) - Otacky) * K(tau), -m.Max * 1.1 * dt, m.Max * .95 * dt); // zotrvačnosť motora
            }
            Zataz += (Math.Max(z, 0) - Zataz) * K(z > Zataz ? .10 : .07); kolise += -kolise * dt / .5 + .006 * Math.Sqrt(dt) * (nah.NextDouble() + nah.NextDouble() + nah.NextDouble() - 1.5) * 2; Pocut = Otacky * (1 + V.Clamp(kolise, -.008, .008));
        }
    }
}