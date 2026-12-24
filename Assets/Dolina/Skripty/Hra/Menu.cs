using System;
using System.Collections.Generic;
using Dolina.Vozidla;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dolina
{
    /// Hlavné menu. Za ním stojí vybrané vozidlo v doline a kamera okolo neho pomaly krúži.
    public class Menu : Obrazovka
    {
        const float Sirka = 300, Riadok = 48, Krok = 55;
        readonly Dictionary<string, RectTransform> strany = new(); readonly Dictionary<string, Tlacidlo> auta = new(); readonly Tlacidlo[] korby = new Tlacidlo[5]; readonly HashSet<int> zname = new(); readonly RectTransform stlpec, vozidla; readonly Text tZvuk, tObraz, tHraj; readonly Func<Zostava> zostava; string strana = "hlavne";
        public Action Hraj, Nova, Zvuk, Obraz, Koniec; public Action<string> Vymen, Korba;

        public Menu(Func<Zostava> zostava, Camera kamera = null) : base("Hlavné menu", kamera)
        {
            this.zostava = zostava; stlpec = Kus("menu panel", plocha, new Vector2(0, .5f), 16, 0, Sirka + 32, 364, Panel, 26); Pis(Novy("názov hry", stlpec, 0, 1, 22, -12, Sirka, 48), "Dolina 4×4", 36, TextAnchor.MiddleLeft);
            Strana("hlavne"); tHraj = Riadky("hlavne", 0, "menu hrať", "Hrať", () => Hraj?.Invoke(), true); Riadky("hlavne", 1, "menu nová", "Nová jazda", () => Nova?.Invoke()); Riadky("hlavne", 2, "menu vozidlo", "Vozidlo", () => Otvor("vozidlo")); Riadky("hlavne", 3, "menu nastavenia", "Nastavenia", () => Otvor("nastavenia")); Riadky("hlavne", 4, "menu koniec", "Ukončiť", () => Koniec?.Invoke());
            Strana("nastavenia"); tZvuk = Riadky("nastavenia", 0, "menu zvuk", "", () => Zvuk?.Invoke()); tObraz = Riadky("nastavenia", 1, "menu obraz", "", () => Obraz?.Invoke()); Riadky("nastavenia", 4, "menu späť", "Späť", () => Otvor("hlavne"), true);
            vozidla = Strana("vozidlo"); float s = (Sirka - 8) / 2;
            for (int i = 0; i < Katalog.Vozidla.Length; i++) { string id = Katalog.Vozidla[i].Id; auta[id] = Tlac(Kus("menu " + id, vozidla, new Vector2(0, 1), i % 2 * (s + 8), -i / 2 * 80, s, 72, Slaba, 16), "obrys_" + id, 88, () => { if (this.zostava().Podvozok.Id != id) Vymen?.Invoke(id); }); }
            for (int i = 0; i < korby.Length; i++) { int n = i; korby[i] = Tlac(Kus("menu korba" + i, vozidla, new Vector2(0, 1), i * 61, -162, 56, 50, Slaba, 12), "korba_4x4_bez", 46, () => { string id = this.zostava().KorbaPodla(n); if (id != null && id != this.zostava().KorbaId) Korba?.Invoke(id); }); }
            Riadky("vozidlo", 4, "menu hotovo", "Hotovo", () => Otvor("hlavne"), true); Otvor("hlavne");
        }
        RectTransform Strana(string meno) { var r = Novy("strana " + meno, stlpec, 0, 1, 16, -72, Sirka, 280); return strany[meno] = r; }
        Text Riadky(string kde, int i, string meno, string text, Action a, bool hlavne = false) { var r = Kus(meno, strany[kde], new Vector2(0, 1), 0, -i * Krok, Sirka, Riadok, hlavne ? Zvyraz : Slaba, 16); tlacidla.Add(new Tlacidlo { R = r, Okraj = 2, Stlac = a }); return Pis(Novy("text", r, 0, .5f, 18, 0, Sirka - 36, Riadok), text, 20, TextAnchor.MiddleLeft); }
        Tlacidlo Tlac(RectTransform r, string ikona, float w, Action a) { var t = new Tlacidlo { R = r, Pozadie = r.GetComponent<Image>(), Znak = Ikona(r, ikona, w, Biela), Okraj = 1, Stlac = a }; tlacidla.Add(t); return t; }
        public void Otvor(string meno) { strana = meno; foreach (var s in strany) s.Value.gameObject.SetActive(s.Key == meno); }
        public override void Zobraz(bool a) { base.Zobraz(a); if (a) Otvor("hlavne"); }
        /// Tlačidlo Späť na telefóne. Na hlavnej strane vráti false.
        public bool Spat() { if (strana == "hlavne") return false; Otvor("hlavne"); return true; }
        /// Šírka panela v podiele obrazu, auto sa ukáže vo voľnej časti.
        public float Zakryte => Zobrazene ? (Sirka + 48) / SirkaPlatna : 0;

        public void Citaj()
        {
            prsty.Citaj(); foreach (var p in prsty.Vsetky) { bool novy = !zname.Contains(p.Id) || p.Novy; zname.Add(p.Id); if (novy && !zabudni) Tukni(p.P); } zname.RemoveWhere(i => !prsty.Vsetky.Exists(p => p.Id == i)); zabudni = false;
        }
        public void Ukaz(bool rozohrana, bool ticho, string obraz)
        {
            Okraje(); tHraj.text = rozohrana ? "Pokračovať" : "Hrať"; tZvuk.text = ticho ? "Zvuk: vypnutý" : "Zvuk: zapnutý"; tObraz.text = "Obraz: " + obraz; var z = zostava(); foreach (var a in auta) Stav(a.Value, a.Key == z.Podvozok.Id, Slaba);
            for (int i = 0; i < korby.Length; i++) { string id = z.KorbaPodla(i); korby[i].R.gameObject.SetActive(id != null); if (id == null) continue; ((RawImage)korby[i].Znak).texture = Obr($"korba_{z.Podvozok.Id}_{id}"); Stav(korby[i], id == z.KorbaId, Slaba); }
        }
    }
}