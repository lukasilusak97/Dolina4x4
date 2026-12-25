using System;
using System.Collections.Generic;
using Dolina.Siet;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEngine;

namespace Dolina
{
    /// Výmena častí auta na rampe. Každá časť má bod na svojom mieste; po ťuknutí sa šípkami vyberá. Čo je kúpené, sa hneď namontuje, ostatné sa dá na paneli kúpiť.
    public partial class Hra
    {
        static readonly Dictionary<Cast, string> IkonyCasti = new() { [Cast.Korba] = "korba", [Cast.Motor] = "motor", [Cast.Prevodovka] = "prevodovka", [Cast.Pruzenie] = "pruzenie", [Cast.Uzavierky] = "uzavierka", [Cast.Pneu] = "podvozok", [Cast.Navijak] = "navijak", [Cast.Snorchel] = "snorchel", [Cast.Predok] = "naraznik", [Cast.Nadrz] = "nadrz" };
        Stroj menim; Cast cast; int vyber; float cakaT;
        /// Body na tej strane auta, kde stojí hráč. Dosah je krátky, k časti treba prísť.
        void BodyCasti(Stroj s, Action<double3, double, string, Action, string> daj)
        {
            var z = s.Vodic.Zostava; var a = s.Vodic.Auto; var D = z.Podvozok; bool n = D.Nakladiak; a.Poloha(a.Ram, out var p, out var q); double K = D.K, F = D.Predok * K, w = s.Druhy.Obrys.W, o = OkoX(s), zd = a.Zdvih; double strana = V.Rot(V.Inv(q), Chodec.P - p).z < 0 ? -1 : 1, dosah = n ? 4.8 : 4.1;
            void B(Cast c, double x, double y, double sz) => daj(p + V.Rot(q, new double3(x, y, sz * strana)), dosah, IkonyCasti[c], () => Otvor(s, c), null);
            var h = (z.Korba ?? z.Rozmery.korby[0]).telesa[0].h; B(Cast.Korba, F + (h[0] + h[1]) / 2, h[3] + .12 * K + zd, w); B(Cast.Motor, F + (n ? .45 : .2) * K, (n ? .95 : 1.12) * K + zd, w * .8); B(Cast.Pneu, F, a.Polomer * .8, w + .02); B(Cast.Pruzenie, F - .42 * K, .8 * K, w * .85);
            B(Cast.Snorchel, n ? o - 1.0 : o + .85, (n ? 1.35 : 1.3) * K + zd, w); B(Cast.Prevodovka, n ? o - .9 : o - .1, .5 * K, w * .9); B(Cast.Nadrz, n ? o - 2.2 : o - 1.0, .62 * K + zd, w); B(Cast.Uzavierky, -D.Zadok * K, Podvozok.R0 * K, w + .02); B(Cast.Navijak, F + .74 * K, .74 * K + zd, 0); B(Cast.Predok, F + .68 * K, .78 * K + zd, w * .72);
        }
        void Otvor(Stroj s, Cast c) { if (menim == s && cast == c) { DalsiaCast(0); return; } menim = s; cast = c; vyber = s.Vodic.Zostava[c]; cakaT = 0; UkazCast(); }
        void UkazCast()
        {
            var z = menim.Vodic.Zostava; string id = z.Podvozok.Id; var m = Casti.Pre(id, cast)[vyber]; bool ma = Tovary.MaCast(menim.Id, cast, vyber), sedi = z.Sedi(cast, vyber); int cena = Casti.Cena(id, cast, vyber); bool dost = Tovary.Peniaze >= cena;
            Ovladanie.Cast(cast == Cast.Korba ? $"korba_{id}_{m.Id}" : IkonyCasti[cast], m.Nazov, !sedi ? cast == Cast.Pneu ? "treba zvýšené pruženie" : "najprv menšie pneumatiky" : ma ? "" : cena + " €", !sedi || !ma && !dost, !ma && sedi && dost);
        }
        /// o: 1 ďalšia, -1 predošlá, 0 zavrie výber
        void DalsiaCast(int o)
        {
            if (o == 0 || menim == null) { menim = null; Ovladanie.Cast(null); return; } int n = Casti.Pre(menim.Vodic.Zostava.Podvozok.Id, cast).Length; vyber = ((vyber + o) % n + n) % n; cakaT = 0; UkazCast(); if (!menim.Moje) Poziadaj(menim, Spolocna.Beriem); // auto, ktoré počíta iný hráč, si najprv vypýtame
        }
        /// Kúpi práve ukázanú časť; namontuje sa, len čo ju hostiteľ potvrdí.
        void KupCast() { if (menim == null || Tovary.MaCast(menim.Id, cast, vyber)) return; Ziadaj(Ukon.KupCast, Tovary.Kod(menim.Id, cast, vyber)); if (!menim.Moje) Poziadaj(menim, Spolocna.Beriem); }
        /// Vybratú časť nasadí, keď je kúpená a auto patrí tejto hre; výber zavrie, keď hráč odíde alebo niekto nastúpi.
        void Garaz(float dt)
        {
            if (menim == null) return; if (Sedim != null || menim.Faza != Faza.Hore || menim.Sedi[0] >= 0 || math.length(menim.Stred - Chodec.P) > 8) { DalsiaCast(0); return; }
            var z = menim.Vodic.Zostava; UkazCast(); if (vyber == z[cast] || !Tovary.MaCast(menim.Id, cast, vyber) || !z.Sedi(cast, vyber)) return; if (!menim.Moje) { if ((cakaT += dt) > 2) { vyber = z[cast]; cakaT = 0; } return; }
            menim.Prestavaj(z.S(cast, vyber)); Vyber(menim); PrePristroje(); UkazCast(); Uloz(); Zvuk?.Dosadni(.5);
        }
    }
}
