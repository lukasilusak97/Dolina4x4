using System;
using System.Collections.Generic;
using Dolina.Vozidla;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dolina
{
    /// Hlavné menu. Za ním stojí posledné vozidlo v doline a kamera okolo neho pomaly krúži.
    public class Menu : Obrazovka
    {
        const float Sirka = 300, Riadok = 48, Krok = 55;
        readonly Dictionary<string, RectTransform> strany = new(); readonly HashSet<int> zname = new(); readonly RectTransform stlpec; readonly Text tZvuk, tObraz, tHraj; string strana = "hlavne";
        public Action Hraj, Nova, Zvuk, Obraz, Koniec, Vykon; public Spolu Spolu;
        readonly Text[] rHry = new Text[3]; readonly Image[] rBody = new Image[3]; readonly Action[] rStlac = new Action[3]; readonly Text tSprava, tSpolu, tJazdit, tVykon; readonly RectTransform nova;

        public Menu(Camera kamera = null) : base("Hlavné menu", kamera)
        {
            stlpec = Kus("menu panel", plocha, new Vector2(0, .5f), 16, 0, Sirka + 32, 364, Panel, 26); Pis(Novy("názov hry", stlpec, 0, 1, 22, -12, Sirka, 48), "Dolina 4×4", 36, TextAnchor.MiddleLeft);
            Strana("hlavne"); tHraj = Riadky("hlavne", 0, "menu hrať", "Hrať", () => Hraj?.Invoke(), true); nova = (RectTransform)Riadky("hlavne", 1, "menu nová", "Nová jazda", () => { if (Spolu == null || !Spolu.Bezi) Nova?.Invoke(); }).transform.parent; Riadky("hlavne", 2, "menu spolu", "Hrať spolu", () => Otvor("spolu")); Riadky("hlavne", 3, "menu nastavenia", "Nastavenia", () => Otvor("nastavenia")); Riadky("hlavne", 4, "menu koniec", "Ukončiť", () => Koniec?.Invoke());
            Strana("spolu"); tSprava = Pis(Novy("správa", strany["spolu"], 0, 1, 6, -4, Sirka - 12, 100), "", 17, TextAnchor.UpperLeft); tSprava.horizontalOverflow = HorizontalWrapMode.Wrap; tSprava.fontStyle = FontStyle.Normal;
            for (int i = 0; i < 3; i++) { int n = i; rHry[i] = Riadky("spolu", i, "menu hra" + i, "", () => rStlac[n]?.Invoke()); rHry[i].supportRichText = false; rBody[i] = Kus("bod", rHry[i].transform.parent, new Vector2(1, .5f), -16, 0, 14, 14, Biela, 7).GetComponent<Image>(); }
            tSpolu = Riadky("spolu", 3, "menu založiť", "", () => { if (Spolu.Bezi || Spolu.Pripaja) Spolu.Odid(); else Spolu.Zaloz(); }); tJazdit = Riadky("spolu", 4, "menu spolu späť", "", () => { if (Spolu.Bezi) Hraj?.Invoke(); else Otvor("hlavne"); }, true);
            Strana("nastavenia"); tZvuk = Riadky("nastavenia", 0, "menu zvuk", "", () => Zvuk?.Invoke()); tObraz = Riadky("nastavenia", 1, "menu obraz", "", () => Obraz?.Invoke()); Riadky("nastavenia", 2, "menu ovládač", "Ovládač Xbox", () => Otvor("ovladac")); Riadky("nastavenia", 3, "menu výkon", "Skúška výkonu", () => Otvor("vykon")); Riadky("nastavenia", 4, "menu späť", "Späť", () => Otvor("hlavne"), true);
            Strana("ovladac"); { var l = Popis(0, "RT\nLT\nľavá páčka\npravá páčka\nLB / RB\nA\nX\nY\nB\nkrížik\nView / Menu\nstlač páčku"); var p = Popis(104, "plyn\nbrzda, spiatočka\nvolant, chôdza\npohľad\nradenie R N L H A\nnavíjať, naložiť, pešo použiť\nzaháknuť, uvoľniť lano\nsvetlá, podržať výber svetiel\nstierače, späť, pešo položiť\n↑ pohon, ↓ uzávierka, ←→ L\nvystúpiť, podržať mapa / menu\nľavú motor (pešo beh), pravú pohľad"); p.fontStyle = FontStyle.Normal; } Riadky("ovladac", 4, "menu ovládač späť", "Späť", () => Otvor("nastavenia"), true);
            Strana("vykon"); tVykon = Pis(Novy("výsledok", strany["vykon"], 0, 1, 6, -2, Sirka - 12, 160), "", 14, TextAnchor.UpperLeft); tVykon.horizontalOverflow = HorizontalWrapMode.Wrap; tVykon.fontStyle = FontStyle.Normal; Riadky("vykon", 3, "menu spustiť skúšku", "Spustiť skúšku", () => { if (Spolu == null || !Spolu.Bezi) Vykon?.Invoke(); }); Riadky("vykon", 4, "menu výkon späť", "Späť", () => Otvor("nastavenia"), true);
            Otvor("hlavne");
        }
        RectTransform Strana(string meno) { var r = Novy("strana " + meno, stlpec, 0, 1, 16, -72, Sirka, 280); return strany[meno] = r; }
        Text Riadky(string kde, int i, string meno, string text, Action a, bool hlavne = false) { bool h = kde == "hlavne"; float v = h ? 41 : Riadok; var r = Kus(meno, strany[kde], new Vector2(0, 1), 0, -i * (h ? 47 : Krok), Sirka, v, hlavne ? Zvyraz : Slaba, 16); tlacidla.Add(new Tlacidlo { R = r, Okraj = 2, Stlac = a }); return Pis(Novy("text", r, 0, .5f, 18, 0, Sirka - 36, v), text, 20, TextAnchor.MiddleLeft); }
        Text Popis(float x, string text) { var t = Pis(Novy("popis", strany["ovladac"], 0, 1, 4 + x, 0, 200, 214), text, 13, TextAnchor.UpperLeft); t.lineSpacing = 1.05f; return t; }
        public void Otvor(string meno) { strana = meno; ZabudniVyber(); foreach (var s in strany) s.Value.gameObject.SetActive(s.Key == meno); }
        public override void Zobraz(bool a) { base.Zobraz(a); if (a) Otvor("hlavne"); else Spolu?.Hladaj(false); }
        /// Tlačidlo Späť na telefóne. Na hlavnej strane vráti false.
        public bool Spat() { if (strana == "hlavne") return false; Otvor(strana is "ovladac" or "vykon" ? "nastavenia" : "hlavne"); return true; }
        /// Šírka panela v podiele obrazu, auto sa ukáže vo voľnej časti.
        public float Zakryte => Zobrazene ? (Sirka + 48) / SirkaPlatna : 0;

        public void Citaj()
        {
            bool smie = !zabudni; var g = Ovladac.G; if (!Vyberaj(stlpec, smie) && smie && g != null) { if (g.buttonEast.wasPressedThisFrame) Spat(); else if (g.startButton.wasPressedThisFrame) { Hraj?.Invoke(); return; } } if (!Zobrazene) return;
            prsty.Citaj(); foreach (var p in prsty.Vsetky) { bool novy = !zname.Contains(p.Id) || p.Novy; zname.Add(p.Id); if (novy && !zabudni) Tukni(p.P); } zname.RemoveWhere(i => !prsty.Vsetky.Exists(p => p.Id == i)); zabudni = false;
        }
        /// Strana „Hrať spolu“: nájdené hry, alebo hráči, ktorí sú v hre.
        void UkazSpolu()
        {
            if (Spolu == null) return; Spolu.Hladaj(Zobrazene && strana == "spolu" && !Spolu.Bezi && !Spolu.Pripaja); if (strana != "spolu") return; var r = new List<(string, Color, Action)>();
            if (Spolu.Bezi) foreach (var d in Spolu.Hraci) { int m = d.Miesto; r.Add(("K hráčovi " + d.Meno, Spolu.Farby[m], () => Spolu.Ist(m))); }
            else if (!Spolu.Pripaja) foreach (var h in Spolu.Hry) { bool da = h.Verzia == Siet.Relacia.Verzia && h.Hracov < Siet.Relacia.Najviac; r.Add(($"{h.Meno}  {(h.Verzia == Siet.Relacia.Verzia ? $"{h.Hracov}/{Siet.Relacia.Najviac}" : "iná verzia")}", Color.clear, () => { if (da) Spolu.Pripoj(h.Kde); })); }
            for (int i = 0; i < 3; i++) { bool je = i < r.Count; rHry[i].transform.parent.gameObject.SetActive(je); rStlac[i] = je ? r[i].Item3 : null; if (!je) continue; rHry[i].text = r[i].Item1; rBody[i].color = r[i].Item2; }
            tSprava.text = r.Count > 0 ? "" : Spolu.Bezi ? "Hra beží. Ostatní nech sú na tej istej Wi-Fi a otvoria Hrať spolu, uvidia tam „" + Spolu.MojeMeno + "“." : Spolu.Pripaja ? "Pripájam sa…" : (Spolu.Sprava != "" ? Spolu.Sprava + "\n" : "") + "Hľadám hry v tejto Wi-Fi…"; tSpolu.text = Spolu.Bezi ? "Odísť zo spoločnej hry" : Spolu.Pripaja ? "Zrušiť" : "Založiť hru"; tJazdit.text = Spolu.Bezi ? "Hrať" : "Späť";
        }
        public void Ukaz(bool rozohrana, string zvuk, string obraz, string vykon)
        {
            Okraje(); UkazSpolu(); nova.GetComponent<CanvasRenderer>().SetAlpha(Spolu != null && Spolu.Bezi ? .35f : 1); tHraj.text = rozohrana ? "Pokračovať" : "Hrať"; tZvuk.text = "Zvuk: " + zvuk; tObraz.text = "Obraz: " + obraz; tVykon.text = vykon != "" ? vykon : "Auto bude 15 minút samo jazdiť po doline a hra odmeria, ako plynule beží. Ťuknutím sa dá skončiť skôr. Uložená hra sa nezmení. Výsledok ostane tu.";
        }
    }
}