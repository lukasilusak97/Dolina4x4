using System;
using System.Collections.Generic;
using Dolina.Svet;
using Dolina.Vozidla;
using UnityEngine;
using UnityEngine.UI;

namespace Dolina
{
    /// Svetlá, stierače, pohľad z kabíny, nafta a mapa doliny.
    public partial class Ovladanie
    {
        static readonly (string ikona, Svetlo s)[] Druhy = { ("stretavacie", Svetlo.Stretavacie), ("dialkove", Svetlo.Dialkove), ("rampa", Svetlo.Rampa), ("majak", Svetlo.Majak), ("vystrazne", Svetlo.Vystrazne) }; static readonly Color Malo = new Color32(232, 62, 34, 255);
        RectTransform svetla, mapa, obrazMapy, hladina, ja; Text litre; Image imHladina; RawImage znakNafty; readonly RawImage[] kontrolky = new RawImage[3]; readonly Tlacidlo[] tDruhy = new Tlacidlo[5]; readonly Tlacidlo tStierace, tPohlad, tMapa, tVystup; Tlacidlo tOdtah; readonly List<RectTransform> ostatni = new(); readonly List<(Text t, Mapa.Miesto m)> popisy = new(); bool priPumpe; float blika;
        public Action Pohlad, Odtiahni; public Func<bool> Vnutri; /* v kabíne */ public Action<bool> MapaOtvorena; public bool OtvorenaMapa => mapa.gameObject.activeSelf;

        void PostavPristroje()
        {
            svetla = Kus("svetlá panel", riadi, Vector2.one, -16, -74, 5 * 60 + 8, 60, Panel, 20); for (int i = 0; i < 5; i++) { var (ikona, s) = Druhy[i]; var r = Kus(ikona, svetla, new Vector2(0, .5f), 6 + i * 60, 0, 56, 50, Color.clear, 15); var t = tDruhy[i] = new Tlacidlo { R = r, Pozadie = r.GetComponent<Image>(), Znak = Ikona(r, ikona, 32, Biela), Okraj = 0, Stlac = () => v.Svetla ^= s }; tlacidla.Add(t); }
            { var r = Novy("nafta", jazda, 0, 1, 86, -76, 150, 18); znakNafty = Ikona(r, "pumpa", 18, Biela); znakNafty.name = "znak nafty"; Kam(znakNafty.rectTransform, 0, 0); var p = Kus("nádrž", r, new Vector2(0, .5f), 24, 0, 70, 8, Slaba, 4); hladina = Kus("hladina", p, new Vector2(0, .5f), 0, 0, 70, 8, Biela, 4); imHladina = hladina.GetComponent<Image>(); litre = Pis(Novy("litre", r, 0, .5f, 101, 0, 50, 18), "", 14, TextAnchor.MiddleLeft); }
            for (int i = 0; i < 3; i++) { var k = Novy("kontrolka", jazda, 0, 1, 86 + i * 30, -98, 24, 24); kontrolky[i] = Ikona(k, new[] { "olej", "teplota", "bateria" }[i], 24, Malo); }
            { var r = Kus("odtiahnuť", riadi, new Vector2(.5f, .5f), 0, 40, 76, 76, Zvyraz, 38); tOdtah = new Tlacidlo { R = r, Znak = Ikona(r, "pumpa", 42, Biela), Stlac = () => Odtiahni?.Invoke() }; tOdtah.Znak.name = "znak odtiahnutia"; tlacidla.Add(tOdtah); }
            mapa = Kus("mapa doliny", plocha, new Vector2(.5f, .5f), 0, 0, 380, 380, Tmava, 20); obrazMapy = Novy("obraz mapy", mapa, .5f, .5f, 0, 0, 360, 360); var o = obrazMapy.gameObject.AddComponent<RawImage>(); o.texture = Resources.Load<Texture2D>("mapa-zhora"); o.raycastTarget = false;
            ja = Ikona(obrazMapy, "sipka", 24, Zvyraz).rectTransform; Prepni(null); mapa.gameObject.SetActive(false); tOdtah.R.gameObject.SetActive(false);
        }
        /// Názvy miest na mape; benzínka má aj svoj znak.
        public void Miesta(Mapa m) { foreach (var q in m.miesta) { bool nafta = q.id == "pump"; if (nafta) { var z = Kus("znak", obrazMapy, new Vector2(.5f, .5f), 0, 0, 22, 22, Zvyraz, 7); Ikona(z, "pumpa", 17, Biela).name = "znak benzínky"; NaMape(z, q.x, q.z); } var t = Pis(Novy("miesto na mape", obrazMapy, .5f, .5f, 0, 0, 10, 16), q.nazov, 12, TextAnchor.MiddleCenter); t.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .9f); popisy.Add((t, q)); } ja.SetAsLastSibling(); }
        void NaMape(RectTransform r, double x, double z, float hore = 0) { r.anchorMin = r.anchorMax = new Vector2(Mathf.Clamp01((float)(x + 1024) / 2048), Mathf.Clamp01((float)(1024 - z) / 2048)); r.anchoredPosition = new Vector2(0, hore); }
        public void Mapa(bool a) { if (OtvorenaMapa == a) return; if (a) { Prepni(null); foreach (var (t, q) in popisy) NaMape(t.rectTransform, q.x, q.z, q.id == "pump" ? 19 : 14); } mapa.gameObject.SetActive(a); }
        /// kde: vlastné auto a kam smeruje, druhi: ostatní hráči
        public void UkazMapu(double x, double z, double yaw, IEnumerable<(double x, double z, Color c)> druhi)
        {
            float w = ((RectTransform)platno.transform).rect.height - 20; if (mapa.sizeDelta.y != w) { mapa.sizeDelta = new Vector2(w, w); obrazMapy.sizeDelta = new Vector2(w - 16, w - 16); }
            NaMape(ja, x, z); ja.localRotation = Quaternion.Euler(0, 0, (float)yaw * Mathf.Rad2Deg - 90); int n = 0; foreach (var d in druhi) { if (n == ostatni.Count) ostatni.Add(Kus("hráč na mape", obrazMapy, new Vector2(.5f, .5f), 0, 0, 14, 14, d.c, 7)); var r = ostatni[n++]; r.gameObject.SetActive(true); r.GetComponent<Image>().color = d.c; NaMape(r, d.x, d.z); } for (; n < ostatni.Count; n++) ostatni[n].gameObject.SetActive(false);
        }
        /// Otvorí panel pod horným radom; otvorený panel alebo nič ho zavrie.
        void Prepni(RectTransform p) => svetla.gameObject.SetActive(p == svetla && !svetla.gameObject.activeSelf);
        /// Vystupuje sa len z auta, ktoré stojí.
        public bool SmieVystupit => Math.Abs(v.Auto.Rychlost) < 1.2; public void NejdeVystupit() => Nejde(tVystup);
        void DalsieStierace() => v.Stierace = (v.Stierace + 1) % 3;
        /// Ovládačom: nič, stretávacie, stretávacie s diaľkovými.
        void DalsieSvetla() { const Svetlo S = Svetlo.Stretavacie, D = Svetlo.Dialkove; var t = v.Svetla & (S | D); v.Svetla = v.Svetla & ~(S | D) | (t == 0 ? S : t == S ? S | D : 0); }

        public void PriPumpe(bool a) => priPumpe = a;
        void UkazPristroje(float dt)
        {
            double plna = v.Zostava.Typ.Nadrz; bool dnu = Vnutri?.Invoke() == true; var gn = znakNafty.transform.parent.gameObject; if (gn.activeSelf == dnu) gn.SetActive(!dnu); // v kabíne to ukazuje palubná doska
           
            float k = Mathf.Clamp01((float)(v.Palivo / plna)); bool malo = k < .15f; blika = Mathf.Repeat(blika + dt, 1); var c = malo ? Malo : Biela; hladina.sizeDelta = new Vector2(Mathf.Max(8, 70 * k), 8); imHladina.color = c; imHladina.enabled = k > .01f; znakNafty.color = malo && blika > .5f ? Slaba : c; litre.color = c; litre.text = Mathf.CeilToInt((float)v.Palivo) + " l";
            for (int i = 0; i < 5; i++) Stav(tDruhy[i], (v.Svetla & Druhy[i].s) != 0, Color.clear); Stav(tStierace, v.Stierace > 0); tStierace.Znak.color = v.Stierace == 1 ? new Color(Biela.r, Biela.g, Biela.b, .7f) : Biela; Stav(tPohlad, Vnutri?.Invoke() == true); tVystup.Znak.color = SmieVystupit ? Biela : new Color(Biela.r, Biela.g, Biela.b, .45f);
            var se = v.Servis; for (int i = 0; i < 3; i++) kontrolky[i].enabled = !dnu && (i == 0 ? se.KontrolkaOleja : i == 1 ? se.KontrolkaTeploty && (se.Teplota < .8 || Mathf.Repeat(Time.unscaledTime, 1) < .5f) : se.KontrolkaBaterie);
            bool nejde = v.BezNafty || !se.Nastartuje && v.Motor.Stav == StavMotora.Zhasnuty; tOdtah.R.gameObject.SetActive((v.BezNafty || se.Stoji) && !priPumpe && Stoji && !tVratit.R.gameObject.activeSelf); if (nejde) tMotor.Znak.color = new Color(Biela.r, Biela.g, Biela.b, .45f); else tMotor.Znak.color = Biela; foreach (var t in new[] { tMotor }) if (t.Nejde > 0) t.Pozadie.color = new Color(.78f, .16f, .10f, .95f);
        }
    }
}
