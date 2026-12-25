using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dolina
{
    /// Miesto vo svete, s ktorým sa dá niečo urobiť: dvere, hrdlo nádrže, pištoľ, časť auta na rampe. Text je len číslo pod značkou.
    public struct Bod { public Vector3 P; public string Ikona, Text; public Action Stlac; public bool Zle; } // Stlac null: značka len ukazuje stav, Zle: číslo je červené
    /// Ako chce hráč ísť: x doprava, y dopredu.
    public struct Pohyb { public double2 Chod; public bool Bezi; }
    public enum Rezim { Vodic, Spolujazdec, Peso }

    /// Chodenie pešo: páčka, značky na veciach a výmena častí auta.
    public partial class Ovladanie
    {
        class Znacka { public Tlacidlo T; public Text Popis; public Bod Bod; }
        RectTransform peso, paka, gombikPaky, znacky, vymena; Tlacidlo tDalsia, tPredosla, tPoloz; Text peniaze; public Action Poloz; Text nazovCasti, cenaCasti, meranie; Tlacidlo tKup; public Action KupCast; RawImage obrazCasti; readonly List<Znacka> body = new(); Znacka mierena; Vector2 pakaOd, pakaV; bool behat; int prstPaky = int.MinValue; const float R = 62;
        public Rezim Rezim { get; private set; } = Rezim.Vodic; public Action<Vector2> Rozhliad; public Action<int> DalsiaCast; public bool Vymiena => vymena.gameObject.activeSelf; public Action Vystup;

        void PostavPeso()
        {
            peso = Cela("peso", plocha); znacky = Cela("značky", peso); var ld = Vector2.zero; paka = Kus("páčka", peso, ld, 30, 26, 150, 150, Panel, 75); gombikPaky = Kus("gombík páčky", paka, new Vector2(.5f, .5f), 0, 0, 64, 64, Biela, 32);
            void Hore(string ikona, Vector2 roh, float x, Action a) { var r = Kus(ikona, peso, roh, x, -14, 52, 52, Panel, 16); tlacidla.Add(new Tlacidlo { R = r, Znak = Ikona(r, ikona, 28, Biela), Stlac = a, Okraj = 4 }); } Hore("menu", new Vector2(0, 1), 16, () => Menu?.Invoke()); Hore("mapa", Vector2.one, -16, () => Mapa(true)); peniaze = Pis(Novy("peniaze", peso, 0, 1, 84, -28, 160, 26), "", 20, TextAnchor.MiddleLeft); peniaze.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .9f); { var r = Kus("položiť", peso, new Vector2(1, 0), -18, 18, 76, 76, Panel, 20); tPoloz = new Tlacidlo { R = r, Znak = Ikona(r, "polozit", 40, Biela), Okraj = 6, Stlac = () => Poloz?.Invoke() }; tlacidla.Add(tPoloz); r.gameObject.SetActive(false); }
            vymena = Kus("výmena", peso, new Vector2(.5f, 0), 0, 18, 470, 84, Panel, 24); Tlacidlo Sip(string meno, float x, int o) { var r = Kus(meno, vymena, new Vector2(x, .5f), x == 0 ? 8 : -8, 0, 68, 68, Slaba, 18); var t = new Tlacidlo { R = r, Znak = Ikona(r, meno, 34, Biela), Okraj = 6, Stlac = () => DalsiaCast?.Invoke(o) }; tlacidla.Add(t); return t; } tPredosla = Sip("vlavo", 0, -1); tDalsia = Sip("vpravo", 1, 1);
            var i = Novy("časť", vymena, 0, .5f, 84, 0, 62, 62); obrazCasti = i.gameObject.AddComponent<RawImage>(); obrazCasti.raycastTarget = false; nazovCasti = Pis(Novy("názov časti", vymena, 0, .5f, 154, 12, 164, 40), "", 16, TextAnchor.MiddleLeft); cenaCasti = Pis(Novy("cena časti", vymena, 0, .5f, 154, -22, 164, 22), "", 15, TextAnchor.MiddleLeft); { var r = Kus("kúpiť časť", vymena, new Vector2(1, .5f), -84, 0, 62, 62, Zvyraz, 18); tKup = new Tlacidlo { R = r, Znak = Ikona(r, "kupit", 36, Biela), Okraj = 4, Stlac = () => KupCast?.Invoke() }; tlacidla.Add(tKup); } meranie = Pis(Novy("meranie", plocha, .5f, 1, 0, -16, 300, 30), "", 20, TextAnchor.UpperCenter); meranie.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .9f); meranie.gameObject.SetActive(false); nazovCasti.horizontalOverflow = HorizontalWrapMode.Wrap; vymena.gameObject.SetActive(false); peso.gameObject.SetActive(false);
        }
        public void Nastav(Rezim r) { Rezim = r; if (r != Rezim.Vodic) Naklad(false); if (r != Rezim.Peso) Cast(null); Prepni(null); Rozloz(); Zabudni(); }
        /// Ktorá časť obrazovky je vidno.
        void Rozloz() { peso.gameObject.SetActive(Rezim == Rezim.Peso); jazda.gameObject.SetActive(Rezim != Rezim.Peso && !naklad.gameObject.activeSelf); riadi.gameObject.SetActive(Rezim == Rezim.Vodic); }
        /// Ukáže výber časti auta; null ho skryje. cena: suma alebo dôvod, prečo sa nedá namontovať
        public void Cast(string ikona, string nazov = "", string cena = "", bool zle = false, bool kup = false) { vymena.gameObject.SetActive(ikona != null); if (ikona == null) return; obrazCasti.texture = Obr(ikona); nazovCasti.text = nazov; nazovCasti.rectTransform.anchoredPosition = new Vector2(154, cena == "" ? 0 : 12); nazovCasti.rectTransform.sizeDelta = cenaCasti.rectTransform.sizeDelta = new Vector2(kup ? 164 : 232, 40); cenaCasti.text = cena; cenaCasti.color = zle ? Cervena : Biela; tKup.R.gameObject.SetActive(kup); }
        /// Pri skúške výkonu nie sú na obrazovke tlačidlá, len čas a snímky; null ich vráti.
        public void Meranie(string s) { bool a = s != null; if (meranie.gameObject.activeSelf != a) { meranie.gameObject.SetActive(a); jazda.gameObject.SetActive(!a && Rezim != Rezim.Peso); } if (a) meranie.text = s; }
        public bool Tuknute() { prsty.Citaj(); bool t = zabudni; zabudni = false; if (t) return false; foreach (var p in prsty.Vsetky) if (p.Novy) return true; return Keyboard.current?.enterKey.wasPressedThisFrame == true || Ovladac.G?.buttonEast.wasPressedThisFrame == true; }

        string KamPeso(Vector2 p) { if (OtvorenaMapa) { Mapa(false); return "nič"; } if (Tukni(p) || V(vymena, p, 0)) return "tlačidlo"; return p.x < Screen.width * .42f && p.y < Screen.height * .7f ? "paka" : "kamera"; }
        public Pohyb CitajPeso(float dt)
        {
            prsty.Citaj(); var zive = new HashSet<int>(); if (zabudni) { drzi.Clear(); foreach (var p in prsty.Vsetky) drzi[p.Id] = "nič"; prstPaky = int.MinValue; } bool smie = !zabudni; zabudni = false; float k = mierka.scaleFactor; Vector2 v = default; bool bezi = false;
            foreach (var p in prsty.Vsetky)
            {
                zive.Add(p.Id); if (p.Novy || !drzi.ContainsKey(p.Id)) { drzi[p.Id] = KamPeso(p.P); if (drzi[p.Id] == "paka") { prstPaky = p.Id; pakaOd = p.P; } }
                if (drzi[p.Id] == "kamera") Rozhliad?.Invoke(p.D / k * .0052f); else if (p.Id == prstPaky && drzi[p.Id] == "paka") { v = (p.P - pakaOd) / (R * k); bezi = v.magnitude > 1.5f; v = Vector2.ClampMagnitude(v, 1); if (v.magnitude < .12f) v = default; }
            }
            foreach (var id in new List<int>(drzi.Keys)) if (!zive.Contains(id)) drzi.Remove(id); if (!zive.Contains(prstPaky)) prstPaky = int.MinValue;
            var kb = Keyboard.current; if (kb != null) { var w = new Vector2((kb.dKey.isPressed ? 1 : 0) - (kb.aKey.isPressed ? 1 : 0), (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1 : 0) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1 : 0)); if (w != default) { v = w.normalized; bezi = kb.leftShiftKey.isPressed; } if (kb.eKey.wasPressedThisFrame) if (Vymiena && tKup.R.gameObject.activeSelf) KupCast?.Invoke(); else mierena?.Bod.Stlac?.Invoke(); if (kb.qKey.wasPressedThisFrame) Poloz?.Invoke(); if (Vymiena && kb.leftArrowKey.wasPressedThisFrame) DalsiaCast?.Invoke(-1); if (Vymiena && kb.rightArrowKey.wasPressedThisFrame) DalsiaCast?.Invoke(1); }
            var g = Ovladac.G; bool dotyk = !Ovladac.Hra; if (paka.gameObject.activeSelf != dotyk) paka.gameObject.SetActive(dotyk); ZabudniVyber(); if (g != null && !dotyk)
            {
                var s = g.leftStick.ReadValue(); float m = Mathf.InverseLerp(.15f, .95f, s.magnitude); if (m > 0) v = s.normalized * m; if (g.leftStickButton.wasPressedThisFrame) behat = !behat; if (m < .3f) behat = false; bezi |= behat; var o = Ovladac.Pohlad; if (o != default) Rozhliad?.Invoke(new Vector2(o.x * 2.7f, o.y * 1.9f) * dt);
                if (smie)
                {
                    if (OtvorenaMapa) { if (g.buttonEast.wasPressedThisFrame || g.buttonSouth.wasPressedThisFrame || g.selectButton.wasPressedThisFrame) Mapa(false); } else if (g.startButton.wasPressedThisFrame) Menu?.Invoke(); else if (g.selectButton.wasPressedThisFrame) Mapa(true);
                    else if (Vymiena && Ovladac.Smer.x != 0) DalsiaCast?.Invoke(Ovladac.Smer.x); else if (Vymiena && g.buttonEast.wasPressedThisFrame) DalsiaCast?.Invoke(0); else if (g.buttonEast.wasPressedThisFrame) Poloz?.Invoke(); else if (g.buttonSouth.wasPressedThisFrame) if (Vymiena && tKup.R.gameObject.activeSelf) KupCast?.Invoke(); else mierena?.Bod.Stlac?.Invoke();
                }
            }
            pakaV = v; return OtvorenaMapa ? default : new Pohyb { Chod = new double2(v.x, v.y), Bezi = bezi };
        }
        /// Značky vo svete; čo je tesne mimo obrazu, má značku na jeho kraji. Tá, ktorá je najbližšie k stredu obrazu, svieti a zapne ju A alebo E.
        public void UkazPeso(List<Bod> kde)
        {
            Okraje(); gombikPaky.anchoredPosition = pakaV * 44; mierena = null; float naj = 1e9f; int n = 0; var c = ((RectTransform)znacky).rect; if (Svet) foreach (var b in kde)
            {
                var p = Svet.WorldToViewportPoint(b.P); if (p.z < .1f || Vector3.Angle(Svet.transform.forward, b.P - Svet.transform.position) > 55) continue; p.x = Mathf.Clamp(p.x, .05f, .95f); p.y = Mathf.Clamp(p.y, .1f, .9f); if (n == body.Count) Pridaj(); var z = body[n++]; z.Bod = b; z.T.R.gameObject.SetActive(true); z.T.R.name = "bod " + b.Ikona; ((RawImage)z.T.Znak).texture = Obr(b.Ikona); z.Popis.text = b.Text ?? ""; z.Popis.color = b.Zle ? Cervena : Biela; z.T.Znak.color = b.Stlac != null ? Biela : new Color(Biela.r, Biela.g, Biela.b, .5f);
                var sa = (Vector2)platno.transform.InverseTransformPoint(znacky.position); var cele = ((RectTransform)platno.transform).rect; z.T.R.localPosition = new Vector2((p.x - .5f) * cele.width, (p.y - .5f) * cele.height) - sa; float d = new Vector2((p.x - .5f) * c.width, (p.y - .5f) * c.height).magnitude; if (b.Stlac != null && d < naj) { naj = d; mierena = z; }
            }
            for (int i = 0; i < n; i++) body[i].T.Pozadie.color = body[i] == mierena ? Zvyraz : Panel; for (; n < body.Count; n++) body[n].T.R.gameObject.SetActive(false);
        }
        static readonly Color Cervena = new Color32(255, 120, 80, 255);
        /// Peniaze a tlačidlo, ktorým sa vec z ruky položí na zem.
        public void UkazRuku(bool drzi, int kolko) { if (tPoloz.R.gameObject.activeSelf != drzi) tPoloz.R.gameObject.SetActive(drzi); peniaze.text = kolko + " €"; peniaze.color = kolko < 0 ? Cervena : Biela; }
        void Pridaj() { var r = Kus("bod", znacky, new Vector2(.5f, .5f), 0, 0, 58, 58, Panel, 29); var z = new Znacka(); z.T = new Tlacidlo { R = r, Pozadie = r.GetComponent<Image>(), Znak = Ikona(r, "menu", 34, Biela), Okraj = 8, Stlac = () => z.Bod.Stlac?.Invoke() }; z.Popis = Pis(Novy("popis bodu", r, .5f, 0, 0, -24, 80, 22), "", 16, TextAnchor.MiddleCenter); z.Popis.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .9f); body.Add(z); tlacidla.Add(z.T); }
    }
}
