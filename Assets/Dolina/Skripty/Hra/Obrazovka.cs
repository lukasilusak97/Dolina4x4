using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dolina
{
    /// Spoločný základ obrazoviek: plátno, tlačidlá a stavebné kusy. Rozmery sú v bodoch nezávislých od hustoty displeja.
    public abstract partial class Obrazovka
    {
        protected static readonly Color Biela = new Color32(244, 241, 232, 255), Panel = new Color32(24, 23, 18, 184), Zvyraz = new Color32(255, 90, 43, 255), Tmava = new Color32(25, 24, 19, 255), Slaba = new(244 / 255f, 241 / 255f, 232 / 255f, .14f);
        protected class Tlacidlo { public RectTransform R; public Image Pozadie; public Graphic Znak; public Action Stlac; public float Okraj = 6, Nejde; }
        protected readonly Canvas platno; protected readonly CanvasScaler mierka; protected readonly RectTransform plocha; protected readonly List<Tlacidlo> tlacidla = new(); protected readonly Prsty prsty = new(); readonly Dictionary<string, Texture2D> ikony = new(); readonly Sprite kus; readonly Font pismo;

        protected Obrazovka(string meno, Camera kamera)
        {
            var g = new GameObject(meno); platno = g.AddComponent<Canvas>(); if (kamera) { platno.renderMode = RenderMode.ScreenSpaceCamera; platno.worldCamera = kamera; platno.planeDistance = .27f; } else platno.renderMode = RenderMode.ScreenSpaceOverlay; mierka = g.AddComponent<CanvasScaler>(); mierka.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize; Prisposob(kamera ? kamera.pixelHeight : Screen.height);
            kus = Zaoblenie(); pismo = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); plocha = Cela("plocha", platno.transform);
        }
        public bool Zobrazene => platno.gameObject.activeSelf;
        /// Ukáže alebo skryje obrazovku. Prst, ktorý práve leží na displeji, na nej už nič nestlačí.
        public virtual void Zobraz(bool a) { platno.gameObject.SetActive(a); if (a) Zabudni(); }
        protected bool zabudni; public void Zabudni() => zabudni = true;
        void Prisposob(int vyska) => mierka.scaleFactor = Mathf.Clamp((Screen.dpi > 0 ? Screen.dpi : 160) / 160f, vyska / 620f, vyska / 380f);
        protected void Okraje() { var sa = Screen.safeArea; if (platno.renderMode == RenderMode.ScreenSpaceOverlay && Screen.width > 0) { plocha.anchorMin = new Vector2(sa.xMin / Screen.width, 0); plocha.anchorMax = new Vector2(sa.xMax / Screen.width, 1); } }
        protected float SirkaPlatna => ((RectTransform)platno.transform).rect.width;
        protected bool Tukni(Vector2 p) { for (int i = tlacidla.Count - 1; i >= 0; i--) if (V(tlacidla[i].R, p, tlacidla[i].Okraj)) { tlacidla[i].Stlac(); return true; } return false; }
        protected static RectTransform Cela(string meno, Transform rodic) { var r = Novy(meno, rodic); r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; return r; }
        protected bool V(RectTransform r, Vector2 p, float okraj) => r.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(r, p, platno.worldCamera, Vector4.one * -okraj);
        protected static void Stav(Tlacidlo t, bool zap, Color? inak = null) => t.Pozadie.color = zap ? Zvyraz : inak ?? Panel;

        // ---- stavebné kusy ----
        protected static RectTransform Novy(string meno, Transform rodic) { var r = new GameObject(meno).AddComponent<RectTransform>(); r.SetParent(rodic, false); return r; }
        protected static RectTransform Novy(string meno, Transform rodic, float ax, float ay, float x, float y, float w, float h) { var r = Novy(meno, rodic); r.anchorMin = r.anchorMax = r.pivot = new Vector2(ax, ay); r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h); return r; }
        protected RectTransform Kus(string meno, Transform rodic, Vector2 roh, float x, float y, float w, float h, Color c, float polomer) { var r = Novy(meno, rodic, roh.x, roh.y, x, y, w, h); var i = r.gameObject.AddComponent<Image>(); i.sprite = kus; i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 32 / polomer; i.color = c; i.raycastTarget = false; return r; }
        protected RawImage Ikona(RectTransform rodic, string meno, float w, Color c) { var r = Novy(meno, rodic, .5f, .5f, 0, 0, w, w); var i = r.gameObject.AddComponent<RawImage>(); i.texture = Obr(meno); i.color = c; i.raycastTarget = false; return i; }
        protected Texture2D Obr(string m) { if (!ikony.TryGetValue(m, out var t)) ikony[m] = t = Resources.Load<Texture2D>("ikony/" + m); return t; }
        protected Text Pis(RectTransform r, string s, int velkost, TextAnchor kde) { var t = r.gameObject.AddComponent<Text>(); t.font = pismo; t.text = s; t.fontSize = velkost; t.fontStyle = FontStyle.Bold; t.alignment = kde; t.color = Biela; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow; return t; }
        /// vnutro: polomer diery, pri 0 je kus plný
        static Sprite Zaoblenie(float vnutro = 0) { const int N = 64; var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp }; var p = new Color32[N * N]; for (int j = 0; j < N; j++) for (int i = 0; i < N; i++) { float d = Mathf.Sqrt((i - 31.5f) * (i - 31.5f) + (j - 31.5f) * (j - 31.5f)); p[j * N + i] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(32 - d) * (vnutro > 0 ? Mathf.Clamp01(d - vnutro) : 1) * 255)); } t.SetPixels32(p); t.Apply(); return Sprite.Create(t, new Rect(0, 0, N, N), Vector2.one / 2, 100, 0, SpriteMeshType.FullRect, Vector4.one * 31.5f); }
    }
}