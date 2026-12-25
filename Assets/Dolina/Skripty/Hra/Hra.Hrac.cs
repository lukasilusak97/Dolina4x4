using System;
using System.Collections.Generic;
using System.Linq;
using Dolina.Kreslenie;
using Dolina.Siet;
using Dolina.Svet;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEngine;

namespace Dolina
{
    /// Hráč: chodí pešo, nastupuje a vystupuje, na benzínke berie pištoľ a zasúva ju do nádrže.
    public partial class Hra
    {
        public const double DlzkaHadice = 7.5, PlnaZa = 20; // sekúnd trvá plná nádrž
        public Chodec Chodec; public readonly Clovek Ja = new(); public Stroj Sedim { get; private set; } public int Miesto { get; private set; } /* 0 vodič, 1 spolujazdec */ public readonly List<Bod> Body = new(); readonly Faza[] bolaFaza = new Faza[Stroj.Vozidla.Length]; int stojan = -1; // stojan: odkiaľ je pištoľ, ktorú hráč drží
        public bool Vediem => Sedim != null && Miesto == 0 && Sedim.Moje; int Cislo => Spolu != null && Spolu.Bezi ? Spolu.Ja : 0;
        /// Kde hráč práve je.
        public double3 Kde => Sedim != null ? Sedim.Stred : Chodec.P;

        // ---- nastupovanie ----
        /// V spoločnej hre o mieste rozhodne hostiteľ, inak platí hneď.
        void Poziadaj(Stroj s, int co) { if (co != Spolocna.Vystupujem && !s.Vlastne) return; if (Spolu != null && Spolu.Bezi) { Spolu.Chcem(s.Id, co); return; } if (co == Spolocna.Beriem) return; foreach (var q in Park.Stroje) q.Sedi[0] = q.Sedi[1] = -1; if (co < 2) s.Sedi[co] = 0; }
        public void Nastup(Stroj s, int miesto = 0) => Poziadaj(s, miesto);
        /// Z idúceho auta sa vystúpiť nedá. Vodič pri vystúpení vypne motor.
        public bool Vystup() { if (Sedim == null) return false; if (!Ovladanie.SmieVystupit) { Ovladanie.NejdeVystupit(); return false; } if (Vediem) { Vodic.Motor.Zhasni(); Vodic.Stierace = 0; } Poziadaj(Sedim, Spolocna.Vystupujem); return true; }
        void Presadni()
        {
            Stroj s = null; int m = 0; foreach (var q in Park.Stroje) for (int i = 0; i < 2; i++) if (q.Sedi[i] == Cislo && !(Spolu != null && Spolu.Pripaja)) { s = q; m = i; } if (s == Sedim && (s == null || m == Miesto)) return; var bolo = Sedim; int strana = Miesto == 0 ? -1 : 1; Sedim = s; Miesto = m;
            if (s != null) { Vyber(s); Sledovacia.Nove(Vodic); s.Nabite |= !Park.Rampa.Dnu(s.Stred, 2.5); } else if (bolo != null) { double x = OkoX(bolo); var p = Park.Vystup(bolo, strana, x, Chodec); bolo.Kde(out var ax, out _, out var az, out var yaw); Chodec.Postav(p.x, p.z, Math.Atan2(-(az - Math.Sin(yaw) * x - p.z), ax + Math.Cos(yaw) * x - p.x), p.y + .3); Chodec.Sklon = bolo.Faza != Faza.Volne ? .1 : -.12; }
            Ovladanie?.Nastav(s == null ? Rezim.Peso : m == 0 ? Rezim.Vodic : Rezim.Spolujazdec);
        }
        void Vyber(Stroj s) { if (Auto == s) return; Auto = s; Ovladanie?.Auto(Vodic); Sledovacia.Nove(Vodic); }
        double OkoX(Stroj s) => kresli[s.Id]?.Oko.x ?? 0;
        /// Po zmene miest alebo zostavy zosúladí obraz, zvuk a ovládanie.
        void PrePristroje() { Obnov(); Presadni(); }
        /// Postaví hráča k miestu, kde stojí niekto iný.
        public void KHracovi(double3 p) { if (Sedim != null) Poziadaj(Sedim, Spolocna.Vystupujem); foreach (var s in Park.Stroje) for (int i = 0; i < 2; i++) if (s.Sedi[i] == Cislo) s.Sedi[i] = -1; Sedim = null; Ovladanie.Nastav(Rezim.Peso); var st = Park.Steny(); for (double r = 1.6; r < 12; r += 1.4) for (int i = 0; i < 12; i++) { double a = i * Math.PI / 6, x = p.x + Math.Cos(a) * r, z = p.z + Math.Sin(a) * r; if (!Chodec.Volne(x, z, p.y, st)) continue; Chodec.Postav(x, z, Math.Atan2(z - p.z, p.x - x), p.y + .5); Obraz.Presun(); return; } }

        void Chod(float dt, Pohyb p)
        {
            foreach (var s in Park.Stroje) { var f = bolaFaza[s.Id]; bolaFaza[s.Id] = s.Faza; if (f == Faza.Prisun && s.Faza == Faza.Zdvih && s == Sedim) Poziadaj(s, Spolocna.Vystupujem); } // auto je na rampe, všetci von
            if (Sedim == null) { Chodec.Krok(dt, p.Chod, p.Bezi, Park.Steny()); Ja.P = Chodec.P; Ja.Yaw = Chodec.Yaw; Ja.Sklon = Chodec.Sklon; Ja.Ide = Chodec.Ide; } else { Sedim.Kde(out _, out _, out _, out var yaw); Ja.P = Sedim.Stred; Ja.Yaw = yaw; Ja.Sklon = Ja.Ide = 0; if (Ja.Pistol >= 0 && Ja.Tankuje < 0) Ja.Pistol = -1; }
            Tankuj(dt);
        }

        // ---- benzínka ----
        /// Kde visí pištoľ na stojane a kde z neho ide hadica.
        public double3 Zaves(int i, double y, double kraj = .468) { var b = Svet.Stavby.benzinka; double x = (i < 2 ? -1.5 : 1.5) + (i % 2 == 0 ? -1 : 1) * kraj; b.Von(x, -2, out var px, out var pz); return new(px, b.y + y, pz); }
        IEnumerable<Clovek> Vsetci => Spolu != null && Spolu.Bezi ? Spolu.Ludia.Append(Ja) : new[] { Ja };
        public double3 Hrdlo(Stroj s) { var p = kresli[s.Id].Uzol("nadrz").position; return new(p.x, p.y, -p.z); }
        void Tankuj(float dt)
        {
            if (Ja.Pistol >= 0) { var od = Zaves(Ja.Pistol, 1); if (math.length((Ja.Tankuje >= 0 ? Hrdlo(Park.Stroje[Ja.Tankuje]) : Chodec.P).xz - od.xz) > DlzkaHadice) { Ja.Pistol = Ja.Tankuje = -1; } } // hadica ďalej nedočiahne, pištoľ sa vráti na stojan
            foreach (var c in Vsetci) if (c.Pistol >= 0 && c.Tankuje >= 0) { var s = Park.Stroje[c.Tankuje]; if (!s.Moje || s.Vodic.Motor.Stav != StavMotora.Zhasnuty || Math.Abs(s.Vodic.Auto.Rychlost) > .3) continue; double plna = s.Vodic.Zostava.Nadrz; s.Vodic.Palivo = Math.Min(plna, s.Vodic.Palivo + plna / PlnaZa * dt); }
        }

        // ---- s čím sa dá niečo urobiť ----
        void HladajBody()
        {
            Body.Clear(); if (Sedim != null) return; var oko = Chodec.Oko; void Daj(double3 p, double dosah, string ikona, Action a, string text = null, bool zle = false) { if (math.length(p - oko) < dosah) Body.Add(new Bod { P = Prevod.P(p), Ikona = ikona, Stlac = a, Text = text, Zle = zle }); }
            if (Ja.Pistol >= 0)
            {
                int i = Ja.Pistol; if (Ja.Tankuje >= 0) { var s = Park.Stroje[Ja.Tankuje]; Daj(Hrdlo(s), 2.3, "pumpa", () => Ja.Tankuje = -1, $"{s.Palivo:0} / {s.Vodic.Zostava.Nadrz:0} l"); return; }
                Daj(Zaves(i, 1.05), 2.1, "zavesit", () => Ja.Pistol = -1); foreach (var s in Park.Stroje) if (s.Pouzitelne && s.Faza == Faza.Volne && !Vsetci.Any(c => c.Tankuje == s.Id)) { int id = s.Id; Daj(Hrdlo(s), 2.3, "pumpa", () => Ja.Tankuje = id, $"{s.Palivo:0} l"); } return;
            }
            BodyVeci(Daj); if (VRuke == null && math.length(oko.xz - Zaves(0, 0).xz) < 12) for (int i = 0; i < 4; i++) { int n = i; if (!Vsetci.Any(c => c.Pistol == n)) Daj(Zaves(i, 1.05, .52), 1.9, "pumpa", () => { Ja.Pistol = n; Ja.Tankuje = -1; }); }
            foreach (var s in Park.Stroje)
            {
                if (!s.Vidno || math.length(s.Stred - oko) > 12) continue; var o = kresli[s.Id].Oko; double bok = V.Rot(V.Inv(s.Druhy.Q), Chodec.P - s.Druhy.P).z; if (!s.Vlastne)
                { // auto na predaj
                    if (VRuke != null) continue; int cena = Katalog.Vozidlo(Stroj.Vozidla[s.Id]).Cena, id = s.Id; bool dost = Tovary.Peniaze >= cena; var k = Park.PriDverach(s, bok < 0 ? -1 : 1, o.x, -.05); k.y += Math.Min(o.y - .45, 1.7); Daj(k, 4, "kupit", dost ? () => { Ziadaj(Ukon.KupAuto, id); Zvuk?.Dosadni(.5); Uloz(); } : null, cena + " €", !dost); continue;
                }
                if (s.Faza is Faza.Volne or Faza.Hore) foreach (int q in new[] { -1, 1 })
                {
                    bool spolu = Spolu != null && Spolu.Bezi; int m = spolu && q > 0 ? 1 : 0; if (s.Sedi[m] >= 0 || bok * q < 0) continue; var p = Park.PriDverach(s, q, o.x, -.05); p.y += s.Zdvih + Math.Min(o.y - .45, 1.7); var stroj = s; Daj(p, 2.4 + s.Zdvih, m == 0 ? "nastupit" : "spolujazdec", () => Nastup(stroj, m));
                }
                if (s.Faza is Faza.Volne or Faza.Hore) BodyKapoty(s, Daj); if (s.Faza == Faza.Hore && s.Sedi[0] < 0 && s.Sedi[1] < 0 && !s.Kapota && VRuke == null) BodyCasti(s, (p, d, i, a, t) => Daj(p, d, i, a, t));
            }
        }
        void PreOvladanie()
        {
            if (Ovladanie == null) return; var p = Kde; if (Sedim != null) { Auto.Kde(out var x, out _, out var z, out _); Ovladanie.PriSklade(Vediem ? Svet.Stavby.PriSklade(x, z) : null); Ovladanie.PriPumpe(Svet.Stavby.PriPumpe(x, z) != null); } else Ovladanie.PriSklade(null);
            HladajBody(); if (Sedim == null) { Ovladanie.UkazPeso(Body); Ovladanie.UkazRuku(VRuke != null, Tovary.Peniaze); } if (!Ovladanie.OtvorenaMapa) return; var na = Park.Stroje.Where(s => s != Sedim && s.Pouzitelne).Select(s => (s.Druhy.P.x, s.Druhy.P.z, Color.white)); if (Spolu.Bezi) na = na.Concat(Spolu.Hraci.Where(h => Spolu.Kde(h.Miesto) != null).Select(h => { var q = Spolu.Kde(h.Miesto).Value; return (q.x, q.z, Spolu.Farby[h.Miesto]); })); Ovladanie.UkazMapu(p.x, p.z, Ja.Yaw, na);
        }
    }
}
