using System;
using System.Collections.Generic;
using Dolina.Vozidla;
using UnityEngine;

namespace Dolina.Kreslenie
{
    /// Palubná doska jedného auta: ručičky, kontrolky, podsvietenie, páky a pedále. Ukazuje len to, čo je v Servise a vo Vodičovi, nič si nevymýšľa.
    /// Uzly r_<meno> sú ručičky, stupnice kreslí nastroje/pristroje.py. Svetlá v modeli: 13 ciferníky, 14 ručičky, 15 displej a stropné svetlo, 16 až 31 kontrolky.
    public class Pristroje
    {
        public enum Kontrolka { Bateria, Olej, Teplota, Brzdy, Filter, Ostrekovac, Nafta, Motor, Stretavacie, Dialkove, Rampa, Majak, Vystrazne, Uzavierky, Pohon, Redukcia }
        public const int Kontroliek = 16; const int Prva = 16; const double Velky = Math.PI * .75, Maly = Math.PI / 2; // krajné uhly ručičiek
        class Rucicka { public string Meno; public double Od, Do, Uhol, Hodnota, Rychlo; }
        readonly List<Rucicka> rucicky = new(); readonly Vodic v; readonly Action<string, Quaternion> otoc; readonly bool vzduchovy; double cas, vzduch = 7.5, skuska, plyn, brzda, spojka, radenie, redukcia; bool predtym; Volic volba;
        public readonly bool[] Svieti = new bool[Kontroliek];

        public Pristroje(Vodic v, Func<string, bool> ma, Action<string, Quaternion> otoc)
        {
            this.v = v; this.otoc = otoc; volba = v.Prevodovka.Volba; void R(string meno, double od, double doo, double uhol, double rychlo) { if (ma("r_" + meno)) rucicky.Add(new Rucicka { Meno = "r_" + meno, Od = od, Do = doo, Uhol = uhol, Hodnota = od, Rychlo = rychlo }); }
            R("rychlost", 0, 100, Velky, 6); R("otacky", 0, 3000, Velky, 14); R("nafta", 0, 1, Maly, 1.5); R("teplota", 40, 120, Maly, 1.5); R("olej", 0, 6, Maly, 5); R("volty", 8, 16, Maly, 5); R("vzduch", 0, 10, Maly, 4); vzduchovy = ma("r_vzduch");
        }
        /// Čo ručička práve ukazuje, v jednotkách svojho budíka.
        public double Ukazuje(string meno) { foreach (var r in rucicky) if (r.Meno == "r_" + meno) return r.Hodnota; return double.NaN; }

        /// otacky: podiel najvyšších otáčok; sedi: niekto je v kabíne a kľúčik je otočený
        public void Krok(double dt, double otacky, bool sedi, Vector4[] ziara)
        {
            cas = (cas + dt) % 1000; var s = v.Servis; var stav = v.Motor.Stav; bool bezi = v.Jazdi || otacky > .1, startuje = stav == StavMotora.Startuje, prud = (bezi || startuje || sedi) && s[Diel.Nabitie] > .01; if (startuje && !predtym) skuska = 1.2; predtym = startuje; skuska = Math.Max(0, skuska - dt);
            double nafta = v.Palivo / v.Zostava.Typ.Nadrz, tlak = bezi ? (1.4 + 3.4 * Math.Min(1, otacky)) * Math.Min(1, s[Diel.Olej] / .25) * (.75 + .25 * s[Diel.CistotaOleja]) : 0;
            double volty = startuje ? 9.6 : bezi ? 12.4 + 1.8 * Math.Min(1, s[Diel.Bateria] / .3) : 10.6 + 2 * s[Diel.Nabitie]; if (v.Brzdi) vzduch -= dt * .25; if (bezi) vzduch += dt * .35; vzduch = V.Clamp(vzduch, 3.5, 5.2 + 2.8 * s[Diel.Brzdova]);
            foreach (var r in rucicky)
            {
                double c = r.Meno switch { "r_rychlost" => Math.Abs(v.Auto.Rychlost) * 3.6, "r_otacky" => bezi || startuje ? otacky * v.Zostava.Motor.Max : 0, "r_nafta" => prud ? nafta : 0, "r_teplota" => prud ? s.Teplota < .5 ? 40 + s.Teplota * 90 : 85 + (s.Teplota - .5) * 60 : 40, "r_olej" => tlak, "r_volty" => prud ? volty : 8, _ => vzduch };
                r.Hodnota += (V.Clamp(c, r.Od, r.Do) - r.Hodnota) * Math.Min(1, dt * r.Rychlo); otoc(r.Meno, Prevod.X(r.Uhol - 2 * r.Uhol * (r.Hodnota - r.Od) / (r.Do - r.Od)));
            }
            bool blik = cas % .7 < .35; void K(Kontrolka k, bool a) => Svieti[(int)k] = prud && (a || skuska > 0 && k <= Kontrolka.Motor);
            K(Kontrolka.Bateria, !bezi || s.KontrolkaBaterie); K(Kontrolka.Olej, !bezi || s.KontrolkaOleja); K(Kontrolka.Teplota, s.KontrolkaTeploty && (s.Teplota < .9 || blik)); K(Kontrolka.Brzdy, s[Diel.Brzdova] < .25); K(Kontrolka.Filter, s[Diel.Filter] < .3); K(Kontrolka.Ostrekovac, s[Diel.Ostrekovac] < .1); K(Kontrolka.Nafta, nafta < .15); K(Kontrolka.Motor, s.Tah < .92 || s.JePrehriaty);
            bool L(Svetlo q) => (v.Svetla & q) != 0; K(Kontrolka.Stretavacie, L(Svetlo.Stretavacie)); K(Kontrolka.Dialkove, L(Svetlo.Dialkove)); K(Kontrolka.Rampa, L(Svetlo.Rampa)); K(Kontrolka.Majak, L(Svetlo.Majak)); K(Kontrolka.Vystrazne, L(Svetlo.Vystrazne) && blik);
            var u = v.Zostava.Typ.Uzavierky; K(Kontrolka.Uzavierky, u == Vybava.Stale || v.Uzavierky); K(Kontrolka.Pohon, v.HnaneVsetky); K(Kontrolka.Redukcia, v.Prevodovka.Volba == Volic.L);

            bool noc = L(Svetlo.Stretavacie) || L(Svetlo.Dialkove); float z = noc ? 1 : 0; ziara[13] = prud ? new Vector4(1, .93f, .78f) * Mathf.Lerp(.25f, .55f, z) : default; ziara[14] = prud ? new Vector4(1, .20f, .06f) * Mathf.Lerp(.25f, .8f, z) : default; ziara[15] = prud ? new Vector4(1, .9f, .7f) * Mathf.Lerp(.35f, .6f, z) : default;
            for (int i = 0; i < Kontroliek; i++) ziara[Prva + i] = Svieti[i] ? Vector4.one * 1.5f : default;

            double k6 = Math.Min(1, dt * 12), k3 = Math.Min(1, dt * 7); var g = v.Prevodovka.Volba; if (g != volba) { volba = g; spojka = 1; } plyn += ((v.Plyn && bezi ? 1 : 0) - plyn) * k6; brzda += ((v.Brzdi ? 1 : 0) - brzda) * k6; spojka = Math.Max(0, spojka - dt * 1.8);
            radenie += (g switch { Volic.R => .26, Volic.N => 0, Volic.L => .15, Volic.H => -.24, _ => -.12 } - radenie) * k3; redukcia += ((g == Volic.L ? .28 : v.Vsetky ? -.10 : -.25) - redukcia) * k3;
            otoc("p_plyn", Prevod.Z(plyn * .30)); otoc("p_brzda", Prevod.Z(brzda * .28)); otoc("spojka", Prevod.Z(Math.Sin(Math.Min(1, spojka * 1.4) * Math.PI / 2) * .32)); otoc("radenie", Prevod.Z(radenie)); otoc("redukcia", Prevod.Z(redukcia));
        }
    }
}
