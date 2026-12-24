using System;
using System.Collections.Generic;
using Dolina.Vozidla;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dolina
{
    /// Tlačidlá a ukazovatele na obrazovke. Na tlačidlách sú len ikony a písmená stupňov. Rozmery sú v bodoch nezávislých od hustoty displeja.
    public partial class Ovladanie
    {
        static readonly Color Biela = new Color32(244, 241, 232, 255), Panel = new Color32(24, 23, 18, 184), Zvyraz = new Color32(255, 90, 43, 255), Tmava = new Color32(25, 24, 19, 255);
        class Tlacidlo { public RectTransform R; public Image Pozadie; public Graphic Znak; public Action Stlac; public float Okraj = 6, Nejde; }
        readonly Canvas platno; readonly CanvasScaler mierka; readonly RectTransform plocha; readonly List<Tlacidlo> tlacidla = new(); readonly Prsty prsty = new(); readonly Dictionary<int, string> drzi = new(); readonly Dictionary<string, Texture2D> ikony = new(); readonly Sprite kus; readonly Font pismo;
        readonly RectTransform jazda, volant, gombik, plyn, brzda, radenie, posuvnik, redukcia, garaz; readonly Image imPlyn, imBrzda; readonly Text rychlost; readonly Text[] stupne = new Text[5], nizke = new Text[3]; readonly RawImage pohon; readonly Tlacidlo tMotor, tPohon, tUzav, tSvetla, tZvuk, tVratit, tGaraz, tNavijak, tNaklad; readonly Dictionary<string, Tlacidlo> auta = new();
        float volantX, zatoc, posuv = 4, zoomPred; Vodic v; public bool Svetla, Ticho; public Action Zvuk; public Action<string> Vymen; public Action Vratit; public Action<Vector2> Otoc; public Action<float> Priblizenie;

        public Ovladanie(Camera kamera = null)
        {
            var g = new GameObject("Ovládanie"); platno = g.AddComponent<Canvas>(); if (kamera) { platno.renderMode = RenderMode.ScreenSpaceCamera; platno.worldCamera = kamera; platno.planeDistance = 1; } else platno.renderMode = RenderMode.ScreenSpaceOverlay; mierka = g.AddComponent<CanvasScaler>(); mierka.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; Prisposob(kamera ? kamera.pixelHeight : Screen.height);
            kus = Zaoblenie(); pismo = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); plocha = Novy("plocha", platno.transform); plocha.anchorMin = Vector2.zero; plocha.anchorMax = Vector2.one; plocha.offsetMin = plocha.offsetMax = Vector2.zero;
            jazda = Novy("jazda", plocha); jazda.anchorMin = Vector2.zero; jazda.anchorMax = Vector2.one; jazda.offsetMin = jazda.offsetMax = Vector2.zero;
            rychlost = Pis(Novy("rýchlosť", jazda, 0, 1, 22, -14, 150, 44), "0", 34, TextAnchor.MiddleLeft); Vector2 ld = Vector2.zero, pd = new(1, 0), ph = Vector2.one;
            volant = Kus("volant", jazda, ld, 18, 18, 210, 80, Panel, 40); Ikona(volant, "volant", 34, new Color(1, 1, 1, .22f)); gombik = Kus("gombík", volant, new Vector2(.5f, .5f), 0, 0, 64, 64, Biela, 32); Ikona(gombik, "volant", 38, Tmava);
            brzda = Kus("brzda", jazda, pd, -104, 18, 76, 88, Panel, 18); Ikona(brzda, "brzda", 40, Biela); imBrzda = brzda.GetComponent<Image>(); plyn = Kus("plyn", jazda, pd, -18, 18, 76, 88, Panel, 18); Ikona(plyn, "plyn", 40, Biela); imPlyn = plyn.GetComponent<Image>();
            radenie = Kus("radenie", jazda, new Vector2(.5f, 0), 0, 18, 250, 50, Panel, 25); posuvnik = Kus("posuvník", radenie, new Vector2(0, .5f), 5, 0, 44, 40, Zvyraz, 20);
            for (int i = 0; i < 5; i++) { var m = (Volic)i; var r = Novy(m.ToString(), radenie, 0, .5f, 3 + i * 49, 0, 48, 50); stupne[i] = Pis(r, m.ToString(), 21, TextAnchor.MiddleCenter); tlacidla.Add(new Tlacidlo { R = r, Okraj = 4, Stlac = () => Zarad(m, 0) }); }
            redukcia = Kus("redukcia", jazda, new Vector2(.5f, 0), 0, 74, 156, 44, Panel, 22); for (int i = 0; i < 3; i++) { int l = i - 1; var r = Novy("L" + i, redukcia, 0, .5f, 3 + i * 50, 0, 50, 44); nizke[i] = Pis(r, i == 0 ? "L−" : i == 1 ? "L" : "L+", 18, TextAnchor.MiddleCenter); tlacidla.Add(new Tlacidlo { R = r, Okraj = 3, Stlac = () => Zarad(Volic.L, l) }); }
            int n = 0; Tlacidlo Horne(string ikona, Action a) { var r = Kus(ikona, jazda, ph, -16 - n++ * 60, -14, 52, 52, Panel, 16); var t = new Tlacidlo { R = r, Pozadie = r.GetComponent<Image>(), Znak = Ikona(r, ikona, 30, Biela), Stlac = a, Okraj = 4 }; tlacidla.Add(t); return t; }
            tMotor = Horne("motor", () => { if (v.Motor.Stav == StavMotora.Zhasnuty) v.Motor.Nastartuj(v.Zostava.Motor); else v.Motor.Zhasni(); }); tPohon = Horne("pohon2_0", () => { if (v.Zostava.Typ.Awd == Vybava.Volba) v.Vsetky = !v.Vsetky; }); pohon = (RawImage)tPohon.Znak;
            tUzav = Horne("uzavierka", () => { if (v.Zostava.Typ.Uzavierky != Vybava.Volba) return; if (!v.Prevodovka.Pomaly) { Zarad(Volic.L, 0); v.Uzavierky = true; } else v.Uzavierky = !v.Uzavierky; }); tSvetla = Horne("svetla", () => Svetla = !Svetla); tZvuk = Horne("zvuk", () => Zvuk?.Invoke()); tGaraz = Horne("nakladiak", () => garaz.gameObject.SetActive(!garaz.gameObject.activeSelf)); tNavijak = Horne("navijak", () => { if (Navijak != null && !Navijak()) Nejde(tNavijak); }); tNaklad = Horne("nalozit", OtvorNaklad);
            { var r = Kus("vrátiť", jazda, new Vector2(.5f, .5f), 0, 40, 76, 76, Zvyraz, 38); tVratit = new Tlacidlo { R = r, Znak = Ikona(r, "vratit", 42, Biela), Stlac = () => Vratit?.Invoke() }; tlacidla.Add(tVratit); }
            garaz = Kus("vozidlá", jazda, new Vector2(1, 1), -16, -74, 4 * 96 + 16, 172, Panel, 20); for (int i = 0; i < Katalog.Vozidla.Length; i++) { string id = Katalog.Vozidla[i].Id; var r = Kus(id, garaz, new Vector2(0, 1), 10 + i * 96, -8, 92, 76, Color.clear, 16); var t = new Tlacidlo { R = r, Pozadie = r.GetComponent<Image>(), Znak = Ikona(r, "obrys_" + id, 68, Biela), Okraj = 0, Stlac = () => { garaz.gameObject.SetActive(false); if (v.Zostava.Podvozok.Id != id) Vymen?.Invoke(id); } }; auta[id] = t; tlacidla.Add(t); }
            PostavNaklad(); garaz.gameObject.SetActive(false); tVratit.R.gameObject.SetActive(false);
        }
        public void Otvor(bool a) => garaz.gameObject.SetActive(a);
        void Prisposob(int vyska) => mierka.scaleFactor = Mathf.Clamp((Screen.dpi > 0 ? Screen.dpi : 160) / 160f, vyska / 620f, vyska / 380f);
        public void Auto(Vodic vodic) { v = vodic; Naklad(false); UkazKorby(); }
        void Zarad(Volic m, int low) { v.Low = m == Volic.L ? low : 0; if (m != v.Prevodovka.Volba) v.Prevodovka.Zarad(m); if (!v.Prevodovka.Pomaly) v.Uzavierky = false; }

        // ---- stavebné kusy ----
        static RectTransform Novy(string meno, Transform rodic) { var r = new GameObject(meno).AddComponent<RectTransform>(); r.SetParent(rodic, false); return r; }
        static RectTransform Novy(string meno, Transform rodic, float ax, float ay, float x, float y, float w, float h) { var r = Novy(meno, rodic); r.anchorMin = r.anchorMax = r.pivot = new Vector2(ax, ay); r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); return r; }
        RectTransform Kus(string meno, Transform rodic, Vector2 roh, float x, float y, float w, float h, Color c, float polomer) { var r = Novy(meno, rodic, roh.x, roh.y, x, y, w, h); var i = r.gameObject.AddComponent<Image>(); i.sprite = kus; i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 32 / polomer; i.color = c; i.raycastTarget = false; return r; }
        RawImage Ikona(RectTransform rodic, string meno, float w, Color c) { var r = Novy(meno, rodic, .5f, .5f, 0, 0, w, w); var i = r.gameObject.AddComponent<RawImage>(); i.texture = Obr(meno); i.color = c; i.raycastTarget = false; return i; }
        Texture2D Obr(string m) { if (!ikony.TryGetValue(m, out var t)) ikony[m] = t = Resources.Load<Texture2D>("ikony/" + m); return t; }
        Text Pis(RectTransform r, string s, int velkost, TextAnchor kde) { var t = r.gameObject.AddComponent<Text>(); t.font = pismo; t.text = s; t.fontSize = velkost; t.fontStyle = FontStyle.Bold; t.alignment = kde; t.color = Biela; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; return t; }
        static Sprite Zaoblenie() { const int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var p = new Color32[N * N]; for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) p[j * N + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(32 - Mathf.Sqrt((i - 31.5f) * (i - 31.5f) + (j - 31.5f) * (j - 31.5f))) * 255)); t.SetPixels32(p); t.Apply(); return Sprite.Create(t, new Rect(0, 0, N, N), Vector2.one / 2, 100, 0, SpriteMeshType.FullRect, Vector4.one * 31.5f); }

        // ---- vstup ----
        bool V(RectTransform r, Vector2 p, float okraj) => r.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(r, p, platno.worldCamera, Vector4.one * -okraj);
        string Kam(Vector2 p)
        {
            for (int i = tlacidla.Count - 1; i >= 0; i--) if (V(tlacidla[i].R, p, tlacidla[i].Okraj)) { tlacidla[i].Stlac(); return "tlačidlo"; }
            if (V(navijat, p, 5)) return "navijat"; if (V(plyn, p, 5)) return "plyn"; if (V(brzda, p, 5)) return "brzda"; if (V(volant, p, 26)) { volantX = p.x; return "volant"; } if (V(garaz, p, 0) || V(radenie, p, 0) || V(naklad, p, 0)) return "tlačidlo"; garaz.gameObject.SetActive(false); return "kamera";
        }
        public Vstup Citaj(float dt)
        {
            prsty.Citaj(); bool g = false, b = false, nav = false; float ciel = 0; bool vol = false; Prsty.Prst k1 = default; int kamier = 0; float zoom = 0; var zive = new HashSet<int>();
            foreach (var p in prsty.Vsetky)
            {
                zive.Add(p.Id); if (p.Novy || !drzi.ContainsKey(p.Id)) drzi[p.Id] = Kam(p.P); var kde = drzi[p.Id]; if (kde == "plyn" || kde == "brzda") { if (V(plyn, p.P, 5)) drzi[p.Id] = kde = "plyn"; else if (V(brzda, p.P, 5)) drzi[p.Id] = kde = "brzda"; } // prst môže prejsť z pedála na pedál
                switch (kde) { case "plyn": g = true; break; case "brzda": b = true; break; case "navijat": nav = true; break; case "volant": vol = true; ciel = Mathf.Clamp((p.P.x - volantX) / (68 * mierka.scaleFactor), -1, 1); break; case "kamera": if (++kamier == 1) { k1 = p; } else zoom = Vector2.Distance(k1.P, p.P); break; }
            }
            foreach (var id in new List<int>(drzi.Keys)) if (!zive.Contains(id)) drzi.Remove(id);
            if (kamier == 1) Otoc?.Invoke(k1.D / mierka.scaleFactor); else if (kamier > 1 && zoomPred > 0 && zoom > 0) Priblizenie?.Invoke(zoomPred / zoom); zoomPred = kamier > 1 ? zoom : 0;
            var m = Mouse.current; if (m != null) { float s = m.scroll.ReadValue().y; if (s != 0) Priblizenie?.Invoke(s > 0 ? .9f : 1.1f); }
            var kb = Keyboard.current; float kl = 0; if (kb != null) { if (kb.wKey.isPressed || kb.upArrowKey.isPressed) g = true; if (kb.sKey.isPressed || kb.downArrowKey.isPressed || kb.spaceKey.isPressed) b = true; if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) kl--; if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) kl++; }
            if (vol) zatoc = ciel; else zatoc = Mathf.MoveTowards(zatoc, kl, dt * (kl != 0 ? 3 : 8)); float a = Mathf.Abs(zatoc); return new Vstup { Volant = a < .08f ? 0 : Math.Sign(zatoc) * (a - .08f) / .92f, Plyn = g, Brzda = b, Navijaj = nav };
        }

        public void Ukaz(Vstup s, float dt)
        {
            var sa = Screen.safeArea; if (platno.renderMode == RenderMode.ScreenSpaceOverlay && Screen.width > 0) { plocha.anchorMin = new Vector2(sa.xMin / Screen.width, 0); plocha.anchorMax = new Vector2(sa.xMax / Screen.width, 1); }
            gombik.anchoredPosition = new Vector2(zatoc * 68, 0); gombik.localRotation = Quaternion.Euler(0, 0, -zatoc * 110); imPlyn.color = s.Plyn ? Zvyraz : Panel; imBrzda.color = s.Brzda ? Zvyraz : Panel; rychlost.text = Mathf.RoundToInt((float)Math.Abs(v.Auto.Rychlost) * 3.6f).ToString();
            int q = (int)v.Prevodovka.Volba; posuv = Mathf.Lerp(posuv, q, Mathf.Min(1, dt * 14)); posuvnik.anchoredPosition = new Vector2(5 + posuv * 49, 0); for (int i = 0; i < 5; i++) stupne[i].color = i == q ? Tmava : Biela; bool l = v.Prevodovka.Volba == Volic.L; redukcia.gameObject.SetActive(l); for (int i = 0; i < 3; i++) nizke[i].color = i - 1 == v.Low ? Zvyraz : Biela;
            var st = v.Motor.Stav; Stav(tMotor, st == StavMotora.Zhasnuty || st == StavMotora.Startuje && Mathf.Repeat((float)v.Motor.T * 3, 1) < .5f); string ik = $"pohon{Math.Min(4, v.Zostava.Podvozok.N)}_{(v.HnaneVsetky ? 1 : 0)}"; pohon.texture = Obr(ik); Stav(tPohon, v.HnaneVsetky && v.Zostava.Typ.Awd == Vybava.Volba); bool uz = v.Zostava.Typ.Uzavierky == Vybava.Stale || v.Uzavierky; Stav(tUzav, uz); tUzav.Znak.color = uz || v.Prevodovka.Pomaly ? Biela : new Color(Biela.r, Biela.g, Biela.b, .45f); Stav(tSvetla, Svetla); tZvuk.Znak.color = Ticho ? new Color(Biela.r, Biela.g, Biela.b, .3f) : Biela;
            tVratit.R.gameObject.SetActive(v.Prevrateny > 1.5); foreach (var a in auta) Stav(a.Value, a.Key == v.Zostava.Podvozok.Id, Color.clear); UkazNaklad(s, dt);
        }
        static void Stav(Tlacidlo t, bool zap, Color? inak = null) => t.Pozadie.color = zap ? Zvyraz : inak ?? Panel;
    }
}