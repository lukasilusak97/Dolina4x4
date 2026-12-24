using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dolina
{
    /// Mená ostatných hráčov nad ich autami.
    public partial class Ovladanie
    {
        readonly List<(RectTransform r, Text t, Image bod)> menovky = new();
        /// mena: text, farba hráča a miesto vo svete; null ich skryje
        public void Mena(List<(string, Color, Vector3)> mena)
        {
            int n = 0; var kam = Svet;
            if (mena != null && kam) foreach (var (text, farba, kde) in mena)
            {
                var p = kam.WorldToViewportPoint(kde); if (p.z < 1 || p.z > 600 || p.x < 0 || p.x > 1 || p.y < 0 || p.y > 1) continue; if (n == menovky.Count) Nova(); var m = menovky[n++]; m.r.gameObject.SetActive(true); m.t.text = text; m.bod.color = farba; float w = m.t.preferredWidth + 36; m.r.sizeDelta = new Vector2(w, 24);
                var c = ((RectTransform)platno.transform).rect; m.r.anchoredPosition = new Vector2(p.x * c.width, p.y * c.height);
            }
            for (; n < menovky.Count; n++) menovky[n].r.gameObject.SetActive(false);
        }
        void Nova()
        {
            var r = Kus("menovka", platno.transform, Vector2.zero, 0, 0, 100, 24, Panel, 12); r.pivot = new Vector2(.5f, 0); r.SetAsFirstSibling(); var b = Kus("bod", r, new Vector2(0, .5f), 8, 0, 12, 12, Biela, 6); var t = Pis(Novy("meno", r, 0, .5f, 26, 0, 10, 24), "", 14, TextAnchor.MiddleLeft); t.supportRichText = false; menovky.Add((r, t, b.GetComponent<Image>()));
        }
        public Camera Svet; // cez ktorú kameru sa pozerá na svet
    }
}
