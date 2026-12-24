using System;
using System.Linq;
using Dolina.Siet;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEngine;

namespace Dolina
{
    /// Výmena častí auta na rampe. Každá časť má na aute svoj bod; po ťuknutí sa šípkami vyberá a auto sa hneď zmení.
    public partial class Hra
    {
        enum Cast { Korba, Motor, Podvozok } Stroj menim; Cast cast; Zostava caka; float cakaT;
        /// Body na tej strane auta, kde stojí hráč.
        void BodyCasti(Stroj s, Action<double3, double, string, Action, string> daj)
        {
            var z = s.Vodic.Zostava; var a = s.Vodic.Auto; var D = z.Podvozok; a.Poloha(a.Ram, out var p, out var q); double F = D.Predok * D.K, w = s.Druhy.Obrys.W; double strana = V.Rot(V.Inv(q), Chodec.P - p).z < 0 ? -1 : 1; double3 Von(double x, double y, double sz) => p + V.Rot(q, new double3(x, y, sz * strana));
            var h = (z.Korba ?? z.Rozmery.korby[0]).telesa[0].h; daj(Von(F + (h[0] + h[1]) / 2, h[3] + .12 * D.K, w), 4.6, "korba", () => Otvor(s, Cast.Korba), null); daj(Von(F + (D.Nakladiak ? .1 : .35) * D.K, (D.Nakladiak ? .78 : 1) * D.K, w), 4.6, "motor", () => Otvor(s, Cast.Motor), null); daj(Von(-D.Zadok * D.K, Podvozok.R0 * D.K, w + .02), 4.6, "podvozok", () => Otvor(s, Cast.Podvozok), null);
        }
        void Otvor(Stroj s, Cast c) { if (menim == s && cast == c) { DalsiaCast(0); return; } menim = s; cast = c; caka = null; UkazCast(s.Vodic.Zostava); }
        void UkazCast(Zostava z)
        {
            string p = z.Podvozok.Id; switch (cast) { case Cast.Korba: Ovladanie.Cast($"korba_{p}_{z.KorbaId}", z.Korba?.nazov ?? "Bez korby"); break; case Cast.Motor: Ovladanie.Cast("motor", z.Motor.Nazov); break; default: Ovladanie.Cast("obrys_" + p, z.Typ.Nazov); break; }
        }
        static T Posun<T>(T[] m, T teraz, int o) => m[((Array.IndexOf(m, teraz) + o) % m.Length + m.Length) % m.Length];
        /// o: 1 ďalšia, -1 predošlá, 0 zavrie výber
        void DalsiaCast(int o)
        {
            if (o == 0 || menim == null) { menim = null; caka = null; Ovladanie.Cast(null, null); return; } var z = caka ?? menim.Vodic.Zostava; string p = z.Podvozok.Id, m = z.Motor.Id, k = z.KorbaId;
            switch (cast) { case Cast.Korba: k = Posun(Enumerable.Range(0, 9).Select(z.KorbaPodla).Where(q => q != null).ToArray(), k, o); break; case Cast.Motor: m = Posun(Katalog.Motory.Select(q => q.Id).ToArray(), m, o); break; default: p = Posun(Stroj.Podvozky[menim.Id], p, o); break; }
            var nova = new Zostava(p, m, k); nova.Naklad.Uloz(z.Naklad.Veci); caka = nova; cakaT = 0; UkazCast(nova); if (!menim.Moje) Poziadaj(menim, Spolocna.Beriem); // auto, ktoré počíta iný hráč, si najprv vypýtame
        }
        /// Vybratú časť nasadí, keď auto patrí tejto hre; výber zavrie, keď hráč odíde alebo niekto nastúpi.
        void Garaz(float dt)
        {
            if (menim == null) return; if (Sedim != null || menim.Faza != Faza.Hore || menim.Sedi[0] >= 0 || math.length(menim.Stred - Chodec.P) > 8) { DalsiaCast(0); return; }
            if (caka == null) return; if (!menim.Moje) { if ((cakaT += dt) > 2) { caka = null; UkazCast(menim.Vodic.Zostava); } return; }
            menim.Prestavaj(caka); caka = null; Vyber(menim); PrePristroje(); Uloz(); Zvuk?.Dosadni(.5);
        }
    }
}
