using System;
using System.Linq;
using Dolina.Kreslenie;
using Dolina.Siet;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEngine;

namespace Dolina
{
    /// Kreslenie: kamera, vozidlá, laná, hadice a to, čo z nich počuť.
    public partial class Hra
    {
        readonly KresliAuto[] kresli = new KresliAuto[Stroj.Vozidla.Length]; readonly int[] revizie = Enumerable.Repeat(-1, Stroj.Vozidla.Length).ToArray(); readonly KresliPistol[] pistole = new KresliPistol[4]; Vodic pocut; float posun; int snimka; double kyv;
        public Spina Spina => kresli[Auto.Id].Spina; public KresliAuto Kreslene(Stroj s) => kresli[s.Id];
        /// Keď sa zostava auta zmenila alebo ho začal počítať niekto iný, vznikne jeho obraz nanovo; blato na ňom ostane.
        void Obnov()
        {
            foreach (var s in Park.Stroje)
            {
                if (revizie[s.Id] == s.Revizia && kresli[s.Id] != null) continue; revizie[s.Id] = s.Revizia; var stary = kresli[s.Id]; var k = kresli[s.Id] = new KresliAuto(Obraz, s.Vodic); if (stary != null) { Array.Copy(stary.Spina.Pasy, k.Spina.Pasy, 8); k.Spina.Kolesa = stary.Spina.Kolesa; k.Spina.Mokro = stary.Spina.Mokro; stary.Dispose(); } k.Spina.Zvonka = !s.Moje; if (s == Auto) { Ovladanie?.Auto(Vodic); Sledovacia.Nove(Vodic); }
            }
            var chce = Auto != null && Auto.Moje ? Vodic : null; if (Zvuk != null && pocut != chce) { pocut = chce; Zvuk.Auto(chce); }
        }

        void Kresli(float dt)
        {
            snimka++; bool peso = Sedim == null && !VMenu; var ka = kresli[Auto.Id]; if (peso) Oci(dt); else { var oko = ka.Oko; if (Sedim != null && Miesto == 1) oko.z = -oko.z; Sledovacia.Krok(dt, Vodic, Svet, Kamera.transform, oko); }
            Kamera.nearClipPlane = peso ? .09f : Zdnu ? .06f : .25f; Kamera.fieldOfView = peso ? 62 : Zdnu ? 67 : 52; Odsun(dt); var f = VMenu ? Auto.Stred : Kde; Obraz.Vlnky.Stred(f.x, f.z); double zdvih = 0; foreach (var s in Park.Stroje) if (s.Faza >= Faza.Zdvih) zdvih = s.Zdvih; Obraz.Rampa(zdvih); Obraz.Kresli(Kamera, dt);
            foreach (var s in Park.Stroje) KresliStroj(s, dt); Hadice(dt); KresliVeci(dt); Spolu?.Kresli(dt); Obraz.Dokonci(dt);
            if (Zvuk != null && pocut != null) { Auto.Kde(out var x, out var y, out var z, out _); Zvuk.Krok(dt, Vector3.Distance(Kamera.transform.position, Prevod.P(x, y, z)), Zdnu); var d = Auto.Doplnky; d.Otacky = Zvuk.Otacky / Vodic.Zostava.Motor.Max; d.Zataz = Zvuk.Zataz; }
        }
        void KresliStroj(Stroj s, float dt)
        {
            var k = kresli[s.Id]; var v = s.Vodic; k.Kapota = s.Kapota; float l = Vector3.Distance(Kamera.transform.position, Prevod.P(s.Druhy.P)); bool vidno = s.Vidno && l < 900; k.Ukaz(vidno); k.Zdnu = s == Auto && Zdnu; k.Obsadene = s.Sedi[0] >= 0 || s.Sedi[1] >= 0; if (!vidno) return; v.Auto.Daleko = l > 28; bool bezi = !VMenu || Spolu != null && Spolu.Bezi; k.Hybe = bezi && l < 70;
            if (!s.Moje) { if (l < 60) v.Auto.Povrch(); var D = s.Duch.Teraz.D; Array.Copy(D.Pasy, k.Spina.Pasy, 8); k.Spina.Kolesa = D.Kolesa; k.Spina.Mokro = D.Mokro; k.Otacky = D.Otacky; k.Zataz = D.Zataz; v.Riadenie.Krok(0, 0, v.Auto); }
            else
            { // dym z výfuku ide podľa tých istých otáčok a záťaže, ktoré je počuť
                var m = v.Zostava.Motor; bool ide = v.Jazdi, zvuk = Zvuk != null && s == Auto; k.Otacky = zvuk ? Zvuk.Otacky / m.Max : ide ? Math.Max(m.Volnobeh / m.Max, v.Plyn ? .75 : 0) : 0; k.Zataz = zvuk ? Zvuk.Zataz : ide && v.Plyn ? .6 + .4 * v.Auto.Tah : 0; var d = s.Doplnky; Array.Copy(k.Spina.Pasy, d.Pasy, 8); d.Kolesa = k.Spina.Kolesa; d.Mokro = k.Spina.Mokro;
            }
            if (l < 130 || snimka % 3 == 0) k.Kresli(dt); if (s.Moje) KresliLano.Kresli(v.Auto, s.Kotva); else { var o = s.Lano; if (o != null) { double3 od = Park.Hak(s, o.Vpredu), kam = o.Stroj >= 0 ? Park.Hak(Park.Stroje[o.Stroj], o.Kon) : o.Kotva; if (math.length(kam - od) < 60) KresliLano.Kresli(od, kam, v.Zostava.Podvozok.K, o.Stroj >= 0 ? 0 : s.Duch.Teraz.LanoPolomer, s.Duch.Teraz.LanoVyska); } }
        }
        public void Lano() => KresliLano.Kresli(Vodic.Auto, Auto.Kotva);
        /// Pohľad z očí hráča, pri chôdzi sa trochu kýva.
        void Oci(float dt)
        {
            kyv += (Math.Min(1, Chodec.Ide / 3) - kyv) * Math.Min(1, dt * 6); double f = Chodec.Prejdene * 4.1; var p = Chodec.Oko + new double3(Math.Sin(Chodec.Yaw), 0, Math.Cos(Chodec.Yaw)) * (Math.Sin(f) * .018 * kyv); p.y += Math.Abs(Math.Cos(f)) * .045 * kyv; Kamera.transform.SetPositionAndRotation(Prevod.P(p), Quaternion.LookRotation(Prevod.P(Chodec.Smer), Vector3.up));
        }
        /// Pištole, ktoré niekto drží alebo sú v nádrži, a ich hadice.
        void Hadice(float dt)
        {
            for (int i = 0; i < 4; i++)
            {
                Clovek kto = null; foreach (var c in Vsetci) if (c.Pistol == i) kto = c; Obraz.Pistol(i, kto == null); var p = pistole[i]; if (kto == null) { p?.Ukaz(false); continue; } p ??= pistole[i] = new KresliPistol(Obraz, KresliLano);
                if (kto.Tankuje >= 0) p.VNadrzi(kresli[kto.Tankuje].Uzol("nadrz")); else if (kto == Ja && Sedim == null && !VMenu) p.VRuke(Kamera.transform, Chodec.Prejdene * kyv); else p.Ukaz(false); // cudzej postave ju kreslí jej ruka
                var kon = kto.Tankuje >= 0 || kto == Ja && Sedim == null && !VMenu ? p.Koniec : kto.P + new double3(Math.Cos(kto.Yaw) * .4 + Math.Sin(kto.Yaw) * .2, 1.05, -Math.Sin(kto.Yaw) * .4 + Math.Cos(kto.Yaw) * .2); p.Hadica(Zaves(i, 1.5, .43), kon, Svet.Stavby.benzinka.y);
            }
        }
        bool Zdnu => Sledovacia.Vnutri && Sedim != null && !VMenu;

        /// Posunie obraz doľava, aby auto nebolo za panelom s nákladom.
        void Odsun(float dt) { float c = VMenu ? -Menu.Zakryte : Ovladanie?.Zakryte ?? 0; if (posun == 0 && c == 0) return; posun = Mathf.MoveTowards(posun, c, dt * 1.5f); Kamera.ResetProjectionMatrix(); if (posun == 0) return; var m = Kamera.projectionMatrix; m.m02 += posun; Kamera.projectionMatrix = m; }
    }
}
