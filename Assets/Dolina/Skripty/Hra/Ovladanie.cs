using System;
using System.Collections.Generic;
using Dolina.Vozidla;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dolina
{
    /// Tlačidlá a ukazovatele na obrazovke. Na tlačidlách sú len ikony a písmená stupňov. Rozmery sú v bodoch nezávislých od hustoty displeja.
    public partial class Ovladanie : Obrazovka
    {
        readonly Dictionary<int, string> drzi = new();
        readonly RectTransform jazda, riadi, volant, gombik, plyn, brzda, radenie, posuvnik, redukcia; readonly Image imPlyn, imBrzda; readonly Text rychlost; readonly Text[] stupne = new Text[5], nizke = new Text[3]; readonly RawImage pohon; readonly Tlacidlo tMotor, tPohon, tUzav, tSvetla, tVratit, tNavijak, tNaklad;
        float volantX, zatoc, posuv = 4, zoomPred; Vodic v; public bool Ticho; public Action Vratit, Menu; public Action<Vector2> Otoc; public Action<float> Priblizenie;

        public Ovladanie(Camera kamera = null) : base("Ovládanie", kamera)
        {
            jazda = Cela("jazda", plocha); riadi = Cela("riadi", jazda);
            rychlost = Pis(Novy("rýchlosť", jazda, 0, 1, 84, -14, 150, 44), "0", 34, TextAnchor.MiddleLeft); Vector2 ld = Vector2.zero, pd = new(1, 0), ph = Vector2.one;
            volant = Kus("volant", riadi, ld, 18, 18, 210, 80, Panel, 40); Ikona(volant, "volant", 34, new Color(1, 1, 1, .22f)); gombik = Kus("gombík", volant, new Vector2(.5f, .5f), 0, 0, 64, 64, Biela, 32); Ikona(gombik, "volant", 38, Tmava);
            brzda = Kus("brzda", riadi, pd, -104, 18, 76, 88, Panel, 18); Ikona(brzda, "brzda", 40, Biela); imBrzda = brzda.GetComponent<Image>(); plyn = Kus("plyn", riadi, pd, -18, 18, 76, 88, Panel, 18); Ikona(plyn, "plyn", 40, Biela); imPlyn = plyn.GetComponent<Image>();
            radenie = Kus("radenie", riadi, new Vector2(.5f, 0), 0, 18, 250, 50, Panel, 25); posuvnik = Kus("posuvník", radenie, new Vector2(0, .5f), 5, 0, 44, 40, Zvyraz, 20);
            for (int i = 0; i < 5; i++) { var m = (Volic)i; var r = Novy(m.ToString(), radenie, 0, .5f, 3 + i * 49, 0, 48, 50); stupne[i] = Pis(r, m.ToString(), 21, TextAnchor.MiddleCenter); tlacidla.Add(new Tlacidlo { R = r, Okraj = 4, Stlac = () => Zarad(m, 0) }); }
            redukcia = Kus("redukcia", riadi, new Vector2(.5f, 0), 0, 74, 156, 44, Panel, 22); for (int i = 0; i < 3; i++) { int l = i - 1; var r = Novy("L" + i, redukcia, 0, .5f, 3 + i * 50, 0, 50, 44); nizke[i] = Pis(r, i == 0 ? "L−" : i == 1 ? "L" : "L+", 18, TextAnchor.MiddleCenter); tlacidla.Add(new Tlacidlo { R = r, Okraj = 3, Stlac = () => Zarad(Volic.L, l) }); }
            int n = 0; Tlacidlo Horne(string ikona, Action a, bool kazdy = false) { var r = Kus(ikona, kazdy ? jazda : riadi, ph, -16 - n++ * 60, -14, 52, 52, Panel, 16); var t = new Tlacidlo { R = r, Pozadie = r.GetComponent<Image>(), Znak = Ikona(r, ikona, 30, Biela), Stlac = a, Okraj = 4 }; tlacidla.Add(t); return t; }
            tVystup = Horne("vystupit", () => Vystup?.Invoke(), true); tMapa = Horne("mapa", () => Mapa(true), true); tPohlad = Horne("pohlad", () => Pohlad?.Invoke(), true);
            tMotor = Horne("motor", () => { if (v.Motor.Stav == StavMotora.Zhasnuty) { if (!v.Nastartuj()) Nejde(tMotor); } else v.Motor.Zhasni(); }); tPohon = Horne("pohon2_0", () => { if (v.Zostava.Typ.Awd == Vybava.Volba) v.Vsetky = !v.Vsetky; }); pohon = (RawImage)tPohon.Znak;
            tUzav = Horne("uzavierka", () => { if (!v.Zostava.UzavZad) return; if (!v.Prevodovka.Pomaly && v.Zostava.Redukcia) { Zarad(Volic.L, 0); v.Uzavierky = true; } else v.Uzavierky = !v.Uzavierky; }); tSvetla = Horne("svetla", () => Prepni(svetla)); tStierace = Horne("stierace", DalsieStierace); tNavijak = Horne("navijak", () => { if (Navijak != null && !Navijak()) Nejde(tNavijak); }); tNaklad = Horne("nalozit", OtvorNaklad);
            { var r = Kus("menu", jazda, new Vector2(0, 1), 16, -14, 52, 52, Panel, 16); tlacidla.Add(new Tlacidlo { R = r, Znak = Ikona(r, "menu", 28, Biela), Stlac = () => Menu?.Invoke(), Okraj = 4 }); }
            { var r = Kus("vrátiť", riadi, new Vector2(.5f, .5f), 0, 40, 76, 76, Zvyraz, 38); tVratit = new Tlacidlo { R = r, Znak = Ikona(r, "vratit", 42, Biela), Stlac = () => Vratit?.Invoke() }; tlacidla.Add(tVratit); }
            PostavNaklad(); PostavPeso(); PostavPristroje(); tVratit.R.gameObject.SetActive(false);
        }
        public void Auto(Vodic vodic) { v = vodic; Naklad(false); Zostav(); }
        /// Na obrazovke je len to, čo auto naozaj má; tlačidlá sa posunú k sebe.
        void Zostav()
        {
            var z = v.Zostava; tUzav.R.gameObject.SetActive(z.UzavZad); tNavijak.R.gameObject.SetActive(z.Lano > 0); int n = 0; foreach (var t in new[] { tVystup, tMapa, tPohlad, tMotor, tPohon, tUzav, tSvetla, tStierace, tNavijak, tNaklad }) { if (t == tUzav && !z.UzavZad || t == tNavijak && z.Lano == 0) continue; t.R.anchoredPosition = new Vector2(-16 - n++ * 60, -14); }
            n = 0; for (int i = 0; i < Druhy.Length; i++) { bool je = Druhy[i].s != Svetlo.Rampa || z.Rampa; tDruhy[i].R.gameObject.SetActive(je); if (je) tDruhy[i].R.anchoredPosition = new Vector2(6 + n++ * 60, 0); } svetla.sizeDelta = new Vector2(n * 60 + 8, 60); if (!z.Rampa) v.Svetla &= ~Svetlo.Rampa;
        }
        void Zarad(Volic m, int low) { if (m == Volic.L && !v.Zostava.Redukcia) return; v.Low = m == Volic.L ? low : 0; if (m != v.Prevodovka.Volba) v.Prevodovka.Zarad(m); if (!v.Prevodovka.Pomaly && v.Zostava.Redukcia) v.Uzavierky = false; }

        // ---- vstup ----
        string Kam(Vector2 p)
        {
            if (mapa.gameObject.activeSelf) { Mapa(false); return "nič"; } if (Tukni(p)) return "tlačidlo";
            if (V(navijat, p, 5)) return "navijat"; if (V(plyn, p, 5)) return "plyn"; if (V(brzda, p, 5)) return "brzda"; if (V(volant, p, 26)) { volantX = p.x; return "volant"; } if (V(svetla, p, 0) || V(radenie, p, 0) || V(naklad, p, 0)) return "tlačidlo"; Prepni(null); return "kamera";
        }
        public Vstup Citaj(float dt)
        {
            prsty.Citaj(); bool g = false, b = false, nav = false; float ciel = 0; bool vol = false; Prsty.Prst k1 = default; int kamier = 0; float zoom = 0; var zive = new HashSet<int>(); TlacidlaOvladaca(dt, !zabudni); if (zabudni) { zabudni = false; drzi.Clear(); foreach (var p in prsty.Vsetky) drzi[p.Id] = "nič"; }
            foreach (var p in prsty.Vsetky)
            {
                zive.Add(p.Id); if (p.Novy || !drzi.ContainsKey(p.Id)) drzi[p.Id] = Kam(p.P); var kde = drzi[p.Id]; if (kde == "plyn" || kde == "brzda") { if (V(plyn, p.P, 5)) drzi[p.Id] = kde = "plyn"; else if (V(brzda, p.P, 5)) drzi[p.Id] = kde = "brzda"; } // prst môže prejsť z pedála na pedál
                switch (kde) { case "plyn": g = true; break; case "brzda": b = true; break; case "navijat": nav = true; break; case "volant": vol = true; ciel = Mathf.Clamp((p.P.x - volantX) / (68 * mierka.scaleFactor), -1, 1); break; case "kamera": if (++kamier == 1) { k1 = p; } else zoom = Vector2.Distance(k1.P, p.P); break; }
            }
            foreach (var id in new List<int>(drzi.Keys)) if (!zive.Contains(id)) drzi.Remove(id);
            if (kamier == 1) Otoc?.Invoke(k1.D / mierka.scaleFactor); else if (kamier > 1 && zoomPred > 0 && zoom > 0) Priblizenie?.Invoke(zoomPred / zoom); zoomPred = kamier > 1 ? zoom : 0;
            var m = Mouse.current; if (m != null) { float s = m.scroll.ReadValue().y; if (s != 0) Priblizenie?.Invoke(s > 0 ? .9f : 1.1f); }
            var kb = Keyboard.current; float kl = 0; if (kb != null) { if (kb.wKey.isPressed || kb.upArrowKey.isPressed) g = true; if (kb.sKey.isPressed || kb.downArrowKey.isPressed || kb.spaceKey.isPressed) b = true; if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kl--; if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kl++; }
            float sila = 1, silaB = 1; if (Ovladac.Hra) { float t = Ovladac.Plyn, z = Ovladac.Brzda; if (t > 0 && !g) { g = true; sila = t; } if (z > 0 && !b) { b = true; silaB = z; } if (v.Auto.Lano != null && Panely == null && Ovladac.G.buttonSouth.isPressed) nav = true; }
            if (vol) zatoc = ciel; else if (Ovladac.Hra && kl == 0) zatoc = Ovladac.Volant; else zatoc = Mathf.MoveTowards(zatoc, kl, dt * (kl != 0 ? 3 : 8)); float a = Mathf.Abs(zatoc); return new Vstup { Volant = !vol && Ovladac.Hra ? zatoc : a < .08f ? 0 : Math.Sign(zatoc) * (a - .08f) / .92f, Plyn = g, Brzda = b, Navijaj = nav, SilaPlynu = sila, SilaBrzdy = silaB };
        }

        public void Ukaz(Vstup s, float dt)
        {
            Okraje();
            gombik.anchoredPosition = new Vector2(zatoc * 68, 0); gombik.localRotation = Quaternion.Euler(0, 0, -zatoc * 110); imPlyn.color = s.Plyn ? Zvyraz : Panel; imBrzda.color = s.Brzda ? Zvyraz : Panel; rychlost.text = Mathf.RoundToInt((float)Math.Abs(v.Auto.Rychlost) * 3.6f).ToString();
            int q = (int)v.Prevodovka.Volba; posuv = Mathf.Lerp(posuv, q, Mathf.Min(1, dt * 14)); posuvnik.anchoredPosition = new Vector2(5 + posuv * 49, 0); for (int i = 0; i < 5; i++) stupne[i].color = i == q ? Tmava : i == (int)Volic.L && !v.Zostava.Redukcia ? new Color(Biela.r, Biela.g, Biela.b, .22f) : Biela; bool l = v.Prevodovka.Volba == Volic.L; redukcia.gameObject.SetActive(l); for (int i = 0; i < 3; i++) nizke[i].color = i - 1 == v.Low ? Zvyraz : Biela;
            var st = v.Motor.Stav; Stav(tMotor, st == StavMotora.Zhasnuty || st == StavMotora.Startuje && Mathf.Repeat((float)v.Motor.T * 3, 1) < .5f); string ik = $"pohon{Math.Min(4, v.Zostava.Podvozok.N)}_{(v.HnaneVsetky ? 1 : 0)}"; pohon.texture = Obr(ik); Stav(tPohon, v.HnaneVsetky && v.Zostava.Typ.Awd == Vybava.Volba); bool uz = v.Uzavierky; Stav(tUzav, uz); tUzav.Znak.color = v.SmieUzavriet ? Biela : new Color(Biela.r, Biela.g, Biela.b, .45f); Stav(tSvetla, v.Svetla != 0);
            tVratit.R.gameObject.SetActive(v.Prevrateny > 1.5); UkazNaklad(s, dt); UkazPristroje(dt);
        }
    }
}