using System;
using System.Collections.Generic;
using System.Linq;
using Dolina.Kreslenie;
using Dolina.Siet;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEngine;

namespace Dolina
{
    /// Obchod na benzínke, veci v ruke a servis auta: pod kapotou sa dolievajú kvapaliny, mení batéria a filter a vypúšťa starý olej.
    public partial class Hra
    {
        const double PrazdnaZa = 6; /* sekúnd sa vylieva plná nádoba */ static readonly string[] PodKapotou = { "olej", "chladiaca", "ostrekovac", "brzdova", "bateria", "filter" };
        Tovary Tovary => Park.Tovary; public Vec VRuke => Sedim == null ? Tovary.VRuke(Cislo) : null; Stroj lejeDo, cakaAuto; Vec leje; Action cakaCo; float cakaS; int prenos = -1;
        /// V spoločnej hre o veciach a peniazoch rozhoduje hostiteľ.
        void Ziadaj(Ukon u, int id = 0, double3 p = default, double cislo = 0) { if (Spolu != null && Spolu.Bezi) Spolu.Ziadaj(u, id, p, cislo); else Tovary.Vykonaj(Cislo, u, id, p, cislo, Kde); }
        /// Na aute mení len ten, kto ho počíta; cudzie si najprv vypýtame.
        void SMojim(Stroj s, Action a) { if (s.Moje) { a(); return; } cakaAuto = s; cakaCo = a; cakaS = 0; Poziadaj(s, Spolocna.Beriem); }
        double3 Uzol(Stroj s, string meno) { var p = kresli[s.Id].Uzol(meno).position; return new(p.x, p.y, -p.z); }

        public void Poloz()
        {
            var v = VRuke; if (v == null) return; Dolial(); var st = Park.Steny(); double3 p = Chodec.P; foreach (double r in new[] { .75, .45 }) { double x = Chodec.P.x + Math.Cos(Chodec.Yaw) * r, z = Chodec.P.z - Math.Sin(Chodec.Yaw) * r; if (!Chodec.Volne(x, z, Chodec.P.y, st)) continue; p = new(x, Chodec.Podlaha(x, z), z); break; } Ziadaj(Ukon.Poloz, v.Id, p, V.Wrap(Chodec.Yaw + Math.PI));
        }
        /// Skončí dolievanie a oznámi, koľko v nádobe ostalo.
        void Dolial() { if (leje == null) return; Tovary.Lejem = -1; var v = leje; leje = null; lejeDo = null; Ziadaj(Ukon.Obsah, v.Id, default, v.Obsah); Uloz(); }
        void Servisuj(float dt)
        {
            if (cakaCo != null) { if (cakaAuto.Moje) { var a = cakaCo; cakaCo = null; a(); } else if ((cakaS += dt) > 2) cakaCo = null; }
            if (Sedim == null) prenos = -1; else if (Tovary.VRuke(Cislo) is { } drzi && Tovary.Vo(Sedim.Id).Count() < Tovary.VAute && prenos != drzi.Id) { prenos = drzi.Id; Ziadaj(Ukon.DoAuta, drzi.Id, default, Sedim.Id); } // čo mal v ruke, zoberie so sebou do auta
            if (leje == null) return; var v = VRuke; var d = leje.Typ.Diel; if (v == null || v.Id != leje.Id || !lejeDo.Moje || !lejeDo.Kapota || math.length(Uzol(lejeDo, "b_" + leje.Typ.Id) - Chodec.Oko) > 3) { Dolial(); return; }
            leje = v; var s = lejeDo.Vodic.Servis; double nadrzka = lejeDo.Vodic.Zostava.Litrov(d), o = Math.Min(Math.Min(dt / PrazdnaZa, v.Obsah) * v.Typ.Litrov / nadrzka, 1 - s[d]); s.Dolej(d, o); v.Obsah -= o * nadrzka / v.Typ.Litrov; if (v.Obsah < .002 || s[d] >= .9999) Dolial();
        }
        void Vymen(Stroj s, Vec v) => SMojim(s, () => { if (VRuke?.Id != v.Id) return; var q = s.Vodic.Servis; q[v.Typ.Diel] = 1; if (v.Typ.Diel == Diel.Bateria) q[Diel.Nabitie] = 1; Ziadaj(Ukon.Obsah, v.Id, default, 0); Zvuk?.Dosadni(.5); Uloz(); });
        void Lej(Stroj s, Vec v) { if (leje != null) Dolial(); else SMojim(s, () => { if (VRuke?.Id != v.Id || s.Vodic.Servis[v.Typ.Diel] >= .9999) return; leje = VRuke; lejeDo = s; Tovary.Lejem = v.Id; }); }

        delegate void Daj(double3 p, double dosah, string ikona, Action a, string text = null, bool zle = false);
        /// Regál v obchode, veci na zemi a miesto na veci v aute.
        void BodyVeci(Daj daj)
        {
            var v = VRuke; var b = Svet.Stavby.benzinka; if (v == null)
            {
                b.Dnu(Chodec.P.x, Chodec.P.z, out _, out double hlbka); if (hlbka > 5.6 && math.length(Chodec.P.xz - new double2(b.x, b.z)) < 12) for (int i = 0; i < Tovary.Typy.Length; i++) { int n = i; Svet.Stavby.Regal(i, out var x, out var y, out var z); daj(new(x, y + .16, z), 2.5, Tovary.Typy[i].Id, () => Ziadaj(Ukon.Kup, n), Tovary.Typy[i].Cena + " €"); }
                foreach (var q in Tovary.Veci) if (q.Drzi < 0 && q.Auto < 0) { int id = q.Id; daj(q.P + new double3(0, .25, 0), 2.4, q.Typ.Id, () => Ziadaj(Ukon.Vezmi, id), Ostalo(q)); }
            }
            foreach (var s in Park.Stroje)
            { // miesto na veci je na boku za dverami
                if (!s.Pouzitelne || s.Faza != Faza.Volne || math.length(s.Stred - Chodec.P) > 9) continue; int i = 0; double strana = V.Rot(V.Inv(s.Druhy.Q), Chodec.P - s.Druhy.P).z < 0 ? -1 : 1, ox = OkoX(s); double3 Miesto(int k) => s.Druhy.P + V.Rot(s.Druhy.Q, new double3(ox - (s.Vodic.Zostava.Podvozok.Nakladiak ? 1.3 : .95) - k * .42, 1.0, strana * s.Druhy.Obrys.W));
                foreach (var q in Tovary.Vo(s.Id)) { int id = q.Id; if (v == null) daj(Miesto(i), 2.3, q.Typ.Id, () => Ziadaj(Ukon.Vezmi, id), Ostalo(q)); i++; } if (v != null && i < Tovary.VAute) { int auto = s.Id; daj(Miesto(0), 2.3, "debna", () => { Dolial(); Ziadaj(Ukon.DoAuta, v.Id, default, auto); }, $"{i} / {Tovary.VAute}"); }
            }
        }
        /// Koľko ostalo v načatej nádobe.
        static string Ostalo(Vec v) => v.Typ.Litrov > 0 && v.Obsah < .995 ? $"{v.Obsah * v.Typ.Litrov:0.0} l" : null;
        /// Kapota a to, čo je pod ňou.
        void BodyKapoty(Stroj s, Daj daj)
        {
            if (s.Sedi[0] >= 0) return; var o = s.Druhy.Obrys; bool n = s.Vodic.Zostava.Podvozok.Nakladiak; double K = s.Vodic.Zostava.Podvozok.K; var P = s.Druhy.P + V.Rot(s.Druhy.Q, new double3(o.X1 - .1, n ? s.Kapota ? 1.0 : 1.55 : s.Kapota ? .95 : 1.2 * K, s.Kapota ? -o.W * .72 : 0)); daj(P, 2.7, s.Kapota ? "zavriet" : "kapota", () => { Dolial(); SMojim(s, () => { s.Kapota = !s.Kapota; Zvuk?.Dosadni(.45); }); }); if (!s.Kapota) return;
            var q = s.Vodic.Servis; var v = VRuke; for (int i = 0; i < PodKapotou.Length; i++)
            {
                var t = Tovary.Typy[i]; double l = s.Vodic.Zostava.Litrov(t.Diel), h = t.Diel == Diel.Bateria ? Math.Min(q[Diel.Bateria], q[Diel.Nabitie]) : q[t.Diel]; Action a = null; if (v != null && v.Typ == t) a = l == 0 ? () => Vymen(s, v) : () => Lej(s, v);
                daj(Uzol(s, "b_" + PodKapotou[i]), 2.9, t.Id, a, l > 0 ? $"{h * l:0.0} / {l:0} l" : $"{h * 100:0} %", h < .25);
            }
            if (s.Vodic.Motor.Stav == StavMotora.Zhasnuty && q[Diel.Olej] > .01) daj(Uzol(s, "b_vypust"), 2.9, "vypustit", () => SMojim(s, () => s.Vodic.Servis.Vypusta = !s.Vodic.Servis.Vypusta), $"{q[Diel.CistotaOleja] * 100:0} %", q[Diel.CistotaOleja] < .15);
        }

        // ---- obraz ----
        KresliTovar tovar; float dvere;
        void KresliVeci(float dt)
        {
            tovar ??= new KresliTovar(Obraz); tovar.Zacni(); foreach (var v in Tovary.Veci)
            {
                if (v.Auto >= 0) continue; if (v.Drzi < 0) { if (math.length(v.P - Kde) < 120) tovar.Na(v.Id, v.Typ.Id, Prevod.P(v.P), Prevod.Y(v.Yaw)); continue; }
                if (v.Drzi == Cislo) { if (Sedim != null || VMenu) continue; if (leje != null && leje.Id == v.Id) tovar.Leje(v.Id, v.Typ.Id, kresli[lejeDo.Id].Uzol("b_" + v.Typ.Id).position, Kamera.transform, Time.time, lejeDo.Vodic.Zostava.Podvozok.Nakladiak ? .25f : 0); else tovar.VRuke(v.Id, v.Typ.Id, Kamera.transform, Chodec.Prejdene); }
                else if (Spolu != null && Spolu.Clovek(v.Drzi) is { } c && !Park.Stroje.Any(s => s.Sedi[0] == v.Drzi || s.Sedi[1] == v.Drzi)) tovar.Na(v.Id, v.Typ.Id, Prevod.P(c.P + new double3(Math.Cos(c.Yaw) * .42, .92, -Math.Sin(c.Yaw) * .42)), Prevod.Y(c.Yaw));
            }
            tovar.Dokonci(); var b = Svet.Stavby.benzinka; b.Von(.15, 5.6, out var dx, out var dz); bool pri = Sedim == null && math.length(Chodec.P.xz - new double2(dx, dz)) < 2.4 || Vsetci.Any(c => c != Ja && math.length(c.P.xz - new double2(dx, dz)) < 2.4); dvere = Mathf.MoveTowards(dvere, pri ? 1 : 0, dt * 1.9f); Obraz.Dvere(Mathf.SmoothStep(0, 1, dvere));
        }
        /// Peniaze za náklad, ktorý hráč doviezol z iného skladu.
        void Zarob(int kolko) { if (kolko > 0) Ziadaj(Ukon.Zarob, 0, default, kolko); }
    }
}
