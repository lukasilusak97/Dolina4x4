using System;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEngine;
using D = Dolina.Kreslenie.Castice.Druh;

namespace Dolina.Kreslenie
{
    /// Čo auto okolo seba rozvíri: voda, blato a prach od kolies a dym z výfuku.
    public class Stopa
    {
        readonly Vodic v; readonly Auto a; readonly Castice c; readonly Vlnky w; readonly bool jeVyfuk; readonly double3 vyfuk, smer; readonly double q; double plniaci, dymi, otacky0; const double Vydych = .042;
        public Stopa(Vodic v, Castice c, Vlnky w, Transform vyfuk) { this.v = v; a = v.Auto; this.c = c; this.w = w; q = a.D.K; if (!vyfuk) return; jeVyfuk = true; var p = vyfuk.localPosition; var s = vyfuk.localRotation * Vector3.right; this.vyfuk = new(p.x, p.y, -p.z); smer = new(s.x, s.y, -s.z); }

        /// otacky: podiel najvyšších, zataz: 0 až 1
        public void Krok(double dt, double otacky, double zataz)
        {
            if (dt <= 0) return; a.Poloha(a.Ram, out var rp, out var rq); double3 f = V.Rot(rq, new double3(1, 0, 0)), rych = a.Ram.Rych; f = V.Norm(new double3(f.x, 0, f.z)); Kolesa(dt, f, new double3(-f.z, 0, f.x), rych); if (jeVyfuk) Dym(dt, rp, rq, rych, otacky, zataz);
        }
        /// Turbo dodáva vzduch neskôr, než príde nafta: po pridaní plynu a pri plnej záťaži ide z výfuku čierny dym.
        void Dym(double dt, double3 rp, double4 rq, double3 rych, double ot, double zataz)
        {
            var m = v.Zostava.Motor; if (otacky0 < .1 && ot >= .1) { otacky0 = ot; for (int i = 0; i < 9; i++) Kudol(rp, rq, rych, .55, 1.2, c.U(0, .12)); } otacky0 = ot; if (ot < .1) { plniaci = dymi = 0; return; } // po naštartovaní vyfúkne
            double chudo = Math.Max(0, zataz - plniaci); plniaci += (zataz - plniaci) * Math.Min(1, dt / (m.Turbo * 1.3)); double cierny = V.Clamp(chudo * 1.25 + V.Clamp((zataz - .55) / .45, 0, 1) * (.34 - .16 * Math.Min(1, ot)), 0, 1);
            for (dymi += dt; dymi >= Vydych; dymi -= Vydych) Kudol(rp, rq, rych, cierny, .7 + 3.2 * ot * (.35 + zataz), dymi);
        }
        double para;
        /// Z prehriateho motora ide spod kapoty biela para.
        public void Para(double dt, Vector3 kapota, double teplota)
        {
            for (para += dt * (8 + 120 * (teplota - .85)); para >= 1; para--) c.Pridaj(D.Dym, new double3(kapota.x + c.U(-.3, .3), kapota.y, -kapota.z + c.U(-.3, .3)), a.Ram.Rych * .85 + new double3(c.U(-.2, .2), c.U(.7, 1.3), c.U(-.2, .2)), .18, c.U(1.2, 2.2), new Color(.80f, .81f, .82f, .42f));
        }
        void Kudol(double3 rp, double4 rq, double3 rych, double cierny, double sila, double pred)
        {
            var p = rp + V.Rot(rq, vyfuk) - rych * pred; var s = V.Rot(rq, smer) * (sila * c.U(.8, 1.2)) + rych * .55 + new double3(c.U(-.2, .2), c.U(-.1, .3), c.U(-.2, .2)); float g = Mathf.Lerp(.30f, .016f, Mathf.Clamp01((float)cierny * 2.2f)); double k = Math.Min(1.25, q);
            c.Pridaj(D.Dym, p, s, (.13 + .10 * cierny) * k, .8 + 1.9 * cierny + c.U(0, .5), new Color(g, g, g * 1.04f, (float)(.055 + .74 * Math.Pow(cierny, .8))));
        }

        void Kolesa(double dt, double3 f, double3 r, double3 rych)
        {
            double sp = Math.Sqrt(rych.x * rych.x + rych.z * rych.z), dir = a.Rychlost < 0 ? -1 : 1, e = Math.Min(9, sp), k60 = dt * 60, R = a.D.Koleso; double U(double x, double y) => c.U(x, y);
            for (int i = 0; i < a.Pod.Length; i++)
            {
                var t = a.Pod[i]; a.Poloha(a.TelKoleso(i), out var p, out _); double side = i % 2 > 0 ? 1 : -1, spin = Math.Abs(a.Preklz[i]); var vp = new double3(rych.x, 0, rych.z);
                if (t.Ponor > .02 && t.Ponor < 1)
                { // koleso vodu rozhrnie do strán a za sebou nechá brázdu
                    double k = Math.Min(1, t.Ponor * 2.5); if (sp > .25 || spin > .4)
                    {
                        double d = Math.Min(1.6, e * .30 + spin * .1) * k; var n = p + vp * .05 + f * (dir * .25 * q); w.Pridaj(n.x, n.z, .5 * q, d * dt * 26, Math.Min(.9, (e * .10 + spin * .12) * k) * dt * 14); n = p - f * (dir * .35 * q); w.Pridaj(n.x, n.z, .5 * q, -d * dt * 22, 0);
                    }
                    double mn = (Math.Max(0, e - 1.2) * .9 + spin * .5) * k * k60 * .5; for (int j = c.Kolko(Math.Min(7, mn)); j > 0; j--)
                    {
                        var s = vp * U(.35, .8) + r * (U(.25, 1) * e * .42 * side) + new double3(U(-.4, .4), U(.4, 1) * (.8 + e * .42), U(-.4, .4)); var z = new double3(p.x, t.Hladina + .03, p.z) + r * (side * .16) + f * U(-.3, .35); c.Pridaj(D.Kvapka, z, s, U(.03, .09), Math.Min(U(.5, 1), s.y / 4.9 + .05), new Color(.50f, .49f, .44f, (float)U(.5, .85))); // kvapka zmizne, keď dopadne späť na hladinu
                    }
                    if (e > 3 && U(0, 1) < e * k * dt * 4) c.Pridaj(D.Hmla, new double3(p.x, t.Hladina + .18, p.z) + r * (side * .3), vp * .45 + r * (side * e * .16) + new double3(0, .5 + e * .13, 0), U(.5, .9) + e * .06, U(.5, .9), new Color(.40f, .40f, .37f, .2f));
                }
                else if (a.Zataz[i] > 300 && t.Blato > .15)
                {
                    double k = (spin * .55 + Math.Max(0, sp - 1.5) * .16) * t.Blato * k60 * .4, back = spin > .3 ? Math.Sign(a.Preklz[i]) : -dir;
                    for (int j = c.Kolko(Math.Min(6, k)); j > 0; j--) { double g = Math.Min(8, 1 + spin * .8 + sp * .35) * U(.35, 1), mok = U(.7, 1.25); var s = vp * .5 + f * (back * g * .75) + r * (U(-1, 1) * g * .3) + new double3(0, g * U(.35, .75) + .5, 0); c.Pridaj(D.Hrudka, p + f * (back * .36 * q) + r * U(-.13, .13) - new double3(0, .22 * q, 0), s, U(.03, .06) + Math.Pow(U(0, 1), 4) * .10, Math.Min(1.5, (s.y + Math.Sqrt(s.y * s.y + 19.6 * (R - .22 * q))) / 9.8), new Color((float)(.085 * mok), (float)(.060 * mok), (float)(.037 * mok))); }
                }
                else if (a.Zataz[i] > 300 && t.Povrch.Cesta > .4 && t.Povrch.Les < .7)
                {
                    double k = (Math.Max(0, sp - 3) * .10 + spin * .35) * dt * 10; for (int j = c.Kolko(Math.Min(2, k)); j > 0; j--) c.Pridaj(D.Prach, p - f * (dir * .4 * q) - new double3(0, .28 * q, 0), vp * .22 + new double3(U(-.3, .3), U(.2, .7), U(-.3, .3)), U(.5, .9), U(1.1, 1.9), new Color(.34f, .29f, .22f, .13f));
                }
            }
        }
    }
}
