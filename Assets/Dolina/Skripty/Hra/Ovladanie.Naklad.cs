using System;
using System.Globalization;
using Dolina.Svet;
using Dolina.Vozidla;
using UnityEngine;
using UnityEngine.UI;

namespace Dolina
{
    /// Navijak, výber korby a nakladanie v sklade.
    public partial class Ovladanie
    {
        const int Najviac = 5; // miest na korbe aj korieb pre jedno vozidlo
        RectTransform navijat, naklad, bodky; Image imNavijat; Text vaha; readonly Tlacidlo[] tKorby = new Tlacidlo[Najviac], tMiesta = new Tlacidlo[Najviac], tVeci = new Tlacidlo[4]; readonly Image[] volne = new Image[Najviac], pipy = new Image[Najviac]; readonly Text[] nazvy = new Text[4], vahy = new Text[4]; readonly Image[,] zaberie = new Image[4, 3]; Stavby.Sklad sklad;
        public Func<bool> Navijak; public Action<string> Korba; public Action ZmenaNakladu; public Action<bool> NakladOtvoreny; public bool Naklada => naklad.gameObject.activeSelf;
        static readonly Color Slaba = new(244 / 255f, 241 / 255f, 232 / 255f, .14f);

        void PostavNaklad()
        {
            navijat = Kus("navíjať", jazda, new Vector2(1, 0), -18, 118, 76, 76, Panel, 18); Ikona(navijat, "navijat", 42, Biela); imNavijat = navijat.GetComponent<Image>(); navijat.gameObject.SetActive(false);
            bodky = Novy("miesta", jazda, 0, 1, 24, -60, 100, 9); for (int i = 0; i < Najviac; i++) pipy[i] = Kus("miesto", bodky, new Vector2(0, .5f), i * 19, 0, 16, 8, Slaba, 4).GetComponent<Image>();
            for (int i = 0; i < Najviac; i++) { int n = i; var r = Kus("korba" + i, garaz, new Vector2(0, 0), 10 + i * 77, 8, 72, 72, Color.clear, 14); var t = tKorby[i] = new Tlacidlo { R = r, Pozadie = r.GetComponent<Image>(), Znak = Ikona(r, "korba_4x4_bez", 60, Biela), Okraj = 0 }; t.Stlac = () => { string id = KorbaPodla(n); if (id == null || id == v.Zostava.KorbaId) return; if (Stoji) Korba?.Invoke(id); else Nejde(t); }; tlacidla.Add(t); }

            const float W = 352, B = (W - 32) / 2; naklad = Kus("náklad", plocha, new Vector2(1, .5f), -12, 0, W, 364, Panel, 22); Vector2 lh = new(0, 1);
            for (int i = 0; i < Najviac; i++) { volne[i] = Kus("voľné" + i, naklad, lh, 12, -12, 60, 56, Slaba, 12).GetComponent<Image>(); }
            for (int i = 0; i < Najviac; i++) { int n = i; var r = Kus("vyložiť" + i, naklad, lh, 12, -12, 60, 56, Biela, 12); tMiesta[i] = new Tlacidlo { R = r, Znak = Ikona(r, "vec_tehly", 40, Tmava), Okraj = 2, Stlac = () => Zmen(k => k.Vyloz(n)) }; tlacidla.Add(tMiesta[i]); }
            vaha = Pis(Novy("váha", naklad, 0, 1, 14, -72, W - 28, 24), "", 16, TextAnchor.MiddleLeft);
            for (int i = 0; i < 4; i++)
            {
                int n = i; var r = Kus("vec" + i, naklad, lh, 12 + i % 2 * (B + 8), -100 - i / 2 * 94, B, 86, Slaba, 16); var iko = Ikona(r, "vec_tehly", 38, Biela); Kam(iko.rectTransform, 10, -8); nazvy[i] = Pis(Novy("názov", r, 0, 0, 12, 7, B - 20, 20), "", 14, TextAnchor.MiddleLeft); vahy[i] = Pis(Novy("váha", r, 1, 1, -12, -8, 90, 20), "", 15, TextAnchor.MiddleRight);
                for (int j = 0; j < 3; j++) zaberie[i, j] = Kus("zaberie", r, Vector2.one, -12 - j * 15, -36, 12, 7, Biela, 3.5f).GetComponent<Image>(); tVeci[i] = new Tlacidlo { R = r, Pozadie = r.GetComponent<Image>(), Znak = iko, Okraj = 2, Stlac = () => { var t = Naklad4(n); if (t != null && v.Zostava.Naklad.Zmesti(t)) Zmen(k => k.Pridaj(t)); } }; tlacidla.Add(tVeci[i]);
            }
            Tlacidlo Dole(string meno, string ikona, float x, Color c, Action a) { var r = Kus(meno, naklad, Vector2.zero, x, 12, B, 56, c, 16); var t = new Tlacidlo { R = r, Znak = Ikona(r, ikona, 32, Biela), Okraj = 2, Stlac = a }; tlacidla.Add(t); return t; }
            Dole("vyložiť všetko", "vylozit", 12, Slaba, () => { if (v.Zostava.Naklad.Veci.Count > 0) Zmen(k => k.Vyloz()); }); Dole("zavrieť", "zavriet", 20 + B, Zvyraz, () => Naklad(false)); naklad.gameObject.SetActive(false);
        }
        static void Kam(RectTransform r, float x, float y) { r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1); r.anchoredPosition = new Vector2(x, y); }
        bool Stoji => Math.Abs(v.Auto.Rychlost) < .6;
        string KorbaPodla(int i) { var k = v.Zostava.Rozmery.korby; return i < k.Length ? k[i].id : i == k.Length ? "bez" : null; }
        TypNakladu Naklad4(int i) => sklad != null && i < sklad.ma.Length ? Vozidla.Naklad.Typ(sklad.ma[i]) : null;
        void Zmen(Action<Naklad> f) { f(v.Zostava.Naklad); ZmenaNakladu?.Invoke(); UkazVeci(); }
        /// Tlačidlo krátko zasvieti načerveno: teraz sa to nedá.
        static void Nejde(Tlacidlo t) => t.Nejde = .45f;

        void OtvorNaklad() { if (Stoji && sklad != null) Naklad(true); else Nejde(tNaklad); }
        public void Naklad(bool a) { if (naklad.gameObject.activeSelf == a) return; naklad.gameObject.SetActive(a); jazda.gameObject.SetActive(!a); if (a) UkazVeci(); NakladOtvoreny?.Invoke(a); }
        /// Šírka panela v podiele obrazu; o jeho polovicu sa auto posunie, aby ho panel nezakryl.
        public float Zakryte => naklad.gameObject.activeSelf ? (naklad.sizeDelta.x + 12) / ((RectTransform)platno.transform).rect.width : 0;

        static string Tony(double kg) => (kg / 1000).ToString(kg < 1000 ? "0.00" : "0.0", CultureInfo.InvariantCulture).Replace('.', ',') + " t";
        void UkazKorby()
        {
            for (int i = 0; i < Najviac; i++) { string id = KorbaPodla(i); tKorby[i].R.gameObject.SetActive(id != null); if (id == null) continue; ((RawImage)tKorby[i].Znak).texture = Obr($"korba_{v.Zostava.Podvozok.Id}_{id}"); }
        }
        void UkazVeci()
        {
            var n = v.Zostava.Naklad; const float W = 352 - 24, G = 6; int m = Math.Max(1, n.Miest), od = 0; float w = (W - G * (m - 1)) / m;
            for (int i = 0; i < Najviac; i++) { volne[i].gameObject.SetActive(i < n.Miest); volne[i].rectTransform.anchoredPosition = new Vector2(12 + i * (w + G), -12); volne[i].rectTransform.sizeDelta = new Vector2(w, 56); }
            for (int i = 0; i < Najviac; i++) { bool je = i < n.Veci.Count; var t = tMiesta[i]; t.R.gameObject.SetActive(je); if (!je) continue; var typ = n.Veci[i]; t.R.anchoredPosition = new Vector2(12 + od * (w + G), -12); t.R.sizeDelta = new Vector2(typ.Miest * (w + G) - G, 56); ((RawImage)t.Znak).texture = Obr("vec_" + typ.Id); od += typ.Miest; }
            vaha.text = $"{Tony(n.Kg)}  /  {Tony(v.Zostava.Hmotnost)}";
            for (int i = 0; i < 4; i++) { var typ = Naklad4(i); tVeci[i].R.gameObject.SetActive(typ != null); if (typ == null) continue; bool ide = n.Zmesti(typ); var c = ide ? Biela : new Color(Biela.r, Biela.g, Biela.b, .3f); ((RawImage)tVeci[i].Znak).texture = Obr("vec_" + typ.Id); tVeci[i].Znak.color = nazvy[i].color = vahy[i].color = c; nazvy[i].text = typ.Nazov; vahy[i].text = Tony(n.Vaha(typ)); for (int j = 0; j < 3; j++) { zaberie[i, j].gameObject.SetActive(j < typ.Miest); zaberie[i, j].color = c; } }
        }
        /// Sklad, v ktorom auto práve stojí, alebo nič.
        public void PriSklade(Stavby.Sklad s) { if (s == sklad) return; sklad = s; if (s == null) Naklad(false); else if (Naklada) UkazVeci(); }

        void UkazNaklad(Vstup s, float dt)
        {
            bool lano = v.Auto.Lano != null; navijat.gameObject.SetActive(lano); imNavijat.color = s.Navijaj ? Zvyraz : Panel; Stav(tNavijak, lano); tNaklad.R.gameObject.SetActive(sklad != null); tNaklad.Znak.color = Stoji ? Biela : new Color(Biela.r, Biela.g, Biela.b, .45f);
            if (s.Navijaj && lano && !v.Auto.Lano.Taha) Nejde(tMotor); // bez motora navijak nepôjde
            var n = v.Zostava.Naklad; int m = n.Miest, pl = n.Obsadene; for (int i = 0; i < Najviac; i++) { pipy[i].gameObject.SetActive(i < m); pipy[i].color = i < pl ? Zvyraz : new Color(Biela.r, Biela.g, Biela.b, .3f); }
            for (int i = 0; i < Najviac; i++) Stav(tKorby[i], KorbaPodla(i) == v.Zostava.KorbaId, Color.clear);
            foreach (var t in tlacidla) if (t.Nejde > 0) { t.Nejde -= dt; if (t.Pozadie) t.Pozadie.color = new Color(.78f, .16f, .10f, .95f); }
        }
    }
}
