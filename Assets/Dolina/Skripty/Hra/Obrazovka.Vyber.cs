using UnityEngine;
using UnityEngine.UI;

namespace Dolina
{
    /// Výber tlačidiel ovládačom: biely rámik skáče na najbližšie tlačidlo v danom smere, A ho stlačí.
    public abstract partial class Obrazovka
    {
        Tlacidlo vybrane; RectTransform ram; RectTransform oblast; Sprite obrys;
        /// Meno vybraného tlačidla, pre skúšky.
        public string Vybrane => vybrane?.R.name;
        protected void ZabudniVyber() { vybrane = null; if (ram) ram.gameObject.SetActive(false); }
        bool Da(Tlacidlo t, RectTransform kde) => t.R.gameObject.activeInHierarchy && t.R.IsChildOf(kde);
        Vector2 Stred(Tlacidlo t) => platno.transform.InverseTransformPoint(t.R.TransformPoint(t.R.rect.center));

        /// kde: panel, v ktorom sa vyberá; null výber skryje. Vráti true, keď sa tlačidlo stlačilo.
        protected bool Vyberaj(RectTransform kde, bool smie)
        {
            if (kde == null || !Ovladac.Hra) { ZabudniVyber(); return false; } if (kde != oblast) { oblast = kde; vybrane = null; }
            if (vybrane == null || !Da(vybrane, kde)) { vybrane = null; foreach (var t in tlacidla) if (Da(t, kde) && (vybrane == null || Skor(Stred(t), Stred(vybrane)))) vybrane = t; if (vybrane == null) { ZabudniVyber(); return false; } }
            else if (smie && Ovladac.Smer != default) Posun(kde, Ovladac.Smer);
            Oramuj(); if (!smie || Ovladac.G?.buttonSouth.wasPressedThisFrame != true) return false; vybrane.Stlac(); return true;
        }
        static bool Skor(Vector2 a, Vector2 b) => a.y > b.y + 8 || a.y > b.y - 8 && a.x < b.x; // vyššie, potom viac vľavo
        void Posun(RectTransform kde, Vector2Int s)
        {
            var od = Stred(vybrane); Tlacidlo naj = null; float cena = float.MaxValue; foreach (var t in tlacidla) { if (t == vybrane || !Da(t, kde)) continue; var d = Stred(t) - od; float pozdlz = Vector2.Dot(d, s), nabok = Mathf.Abs(s.x != 0 ? d.y : d.x); if (pozdlz < 6 || s.x != 0 && nabok > 30) continue; float c = pozdlz + (s.x != 0 ? 3 : .6f) * nabok; if (c < cena) { cena = c; naj = t; } }
            if (naj != null) vybrane = naj;
        }
        void Oramuj()
        {
            if (!ram) { obrys = Zaoblenie(27.5f); ram = Kus("výber", platno.transform, new Vector2(.5f, .5f), 0, 0, 10, 10, Biela, 20); ram.GetComponent<Image>().sprite = obrys; }
            var r = vybrane.R; ram.gameObject.SetActive(true); ram.SetAsLastSibling(); ram.localPosition = platno.transform.InverseTransformPoint(r.TransformPoint(r.rect.center)); ram.sizeDelta = r.rect.size + Vector2.one * 8;
        }
    }
}
