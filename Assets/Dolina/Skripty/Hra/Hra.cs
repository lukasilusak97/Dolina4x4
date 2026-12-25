using System;
using System.Linq;
using Dolina.Kreslenie;
using Dolina.Siet;
using Dolina.Svet;
using Dolina.Vozidla;
using Dolina.Zvuk;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dolina
{
    /// Spojí svet, vozidlá, hráča, kameru a ovládanie. Celá hra začína tu.
    /// Ďalšie časti: Hra.Hrac.cs (chôdza, nastupovanie, tankovanie), Hra.Garaz.cs (výmena častí), Hra.Vykon.cs (skúška výkonu), Hra.Servis.cs (obchod a servis), Hra.Obraz.cs (kreslenie), Hra.Ulozenie.cs.
    public partial class Hra : MonoBehaviour
    {
        public Krajina Svet; public Park Park; public Vykreslenie Obraz; public Camera Kamera; public readonly Sledovacia Sledovacia = new(); public Ovladanie Ovladanie; public Menu Menu; public bool VMenu => Menu != null && Menu.Zobrazene; public Vstup? Umely; public Pohyb? UmelyPohyb; // Umely: namiesto prstov pri skúške
        public Stroj Auto { get; private set; } public Vodic Vodic => Auto?.Vodic; // vozidlo, v ktorom hráč sedí alebo sedel naposledy
        public Ozvucenie Zvuk; public Spolu Spolu; public KresliLano KresliLano { get; private set; } Repro repro; public string StavZvuku => Ovladanie.Ticho ? "vypnutý" : Zvuk == null || repro.Bezi && Zvuk.Nahravky.Pocut ? "zapnutý" : repro.Bezi ? "chýbajú nahrávky" : "zariadenie ho nepúšťa"; bool pamataj;

        void Start()
        {
            Application.targetFrameRate = 60; Screen.sleepTimeout = SleepTimeout.NeverSleep; Priprav(); Obrazok(PlayerPrefs.GetInt("obraz", 0)); DoMenu();
        }
        /// skuska: bez zvuku, ukladania a ovládania; to pridá Zapoj
        public void Priprav(bool skuska = false)
        {
            Svet = Krajina.Nacitaj(); Obraz = new Vykreslenie(Zdroje.Nacitaj(), Svet); Kamera = new GameObject("Kamera").AddComponent<Camera>(); Kamera.nearClipPlane = .25f; Kamera.farClipPlane = 3600; Kamera.fieldOfView = 52; Kamera.allowHDR = false; Kamera.clearFlags = CameraClearFlags.SolidColor; Kamera.backgroundColor = new Color(.6f, .6f, .58f); KresliLano = new KresliLano(Obraz.Zdroje); Chodec = new Chodec(Svet); pamataj = !skuska;
            if (!skuska) { Zvuk = new Ozvucenie(AudioSettings.outputSampleRate); Kamera.gameObject.AddComponent<AudioListener>(); repro = Repro.Novy(Kamera.transform, Zvuk.Miesac); }
            Preved(); Park = new Park(Svet, Enumerable.Range(0, Stroj.Vozidla.Length).Select(i => Ulozena(i) ?? Stroj.Zaciatocna(i)).ToArray()); if (skuska) return; Zapoj(null); Ticho(PlayerPrefs.GetInt("ticho", 0) == 1); Rozostav();
        }
        public void Zapoj(Camera c)
        {
            Menu = new Menu(c) { Hraj = DoHry, Nova = NovaJazda, Zvuk = PrepniZvuk, Obraz = () => { Obrazok((obrazok + 1) % 3); PlayerPrefs.SetInt("obraz", obrazok); PlayerPrefs.Save(); }, Koniec = Skonci, Vykon = ZacniSkusku }; Menu.Zobraz(false); Menu.Spolu = Spolu = new Spolu(this);
            Ovladanie = new Ovladanie(c) { Menu = DoMenu, Vratit = Vratit, Otoc = d => Sledovacia.Otoc(d.x, -d.y), Rozhliad = d => Chodec.Otoc(d.x, d.y), Priblizenie = k => Sledovacia.Priblizenie(k), Pohlad = () => Sledovacia.Vnutri = !Sledovacia.Vnutri, Vnutri = () => Sledovacia.Vnutri, Vystup = () => Vystup(), DalsiaCast = DalsiaCast, KupCast = KupCast, Odtiahni = NaBenzinku, Poloz = Poloz, Odmena = Svet.Stavby.Odmena, Zarobil = Zarob, Navijak = Zahakuj, ZmenaNakladu = () => { Naloz(); Zvuk?.Dosadni(.45); }, NakladOtvoreny = a => { if (a) Sledovacia.NaKorbu(); }, Svet = Kamera }; Ovladanie.Miesta(Svet.Mapa); if (!pamataj) Rozostav();
        }
        void PrepniZvuk() { Ticho(!Ovladanie.Ticho); PlayerPrefs.SetInt("ticho", Ovladanie.Ticho ? 1 : 0); PlayerPrefs.Save(); }

        // ---- menu a hra ----
        /// Hra sa zastaví a uloží, všetko ostane stáť tam, kde je.
        public void DoMenu() { Ovladanie.Naklad(false); Ovladanie.Cast(null); Ovladanie.Mapa(false); Ovladanie.Zobraz(false); Menu.Zobraz(true); Ticho(Ovladanie.Ticho); Uloz(); Sledovacia.Menu(true); }
        public void DoHry() { rozohrana = true; Menu.Zobraz(false); Ovladanie.Zobraz(true); Ticho(Ovladanie.Ticho); Sledovacia.Menu(false); }
        void Skonci() { Spolu.Odid(); Uloz(); Application.Quit(); }
        void Spat() { if (Skusa) SkonciSkusku(); else if (!VMenu) { if (Ovladanie.OtvorenaMapa) Ovladanie.Mapa(false); else if (Ovladanie.Naklada) Ovladanie.Naklad(false); else if (Ovladanie.Vymiena) DalsiaCast(0); else DoMenu(); } else if (!Menu.Spat()) Skonci(); }
        void Ticho(bool t) { Ovladanie.Ticho = t; if (Zvuk != null) Zvuk.Miesac.Hlasitost = t || VMenu ? 0 : 1; }

        // ---- vozidlo ----
        /// Auto, ktoré sa samo nepohne, odtiahne k voľnému stojanu; vedľa je obchod.
        void NaBenzinku()
        {
            var b = Svet.Stavby.benzinka; var p = Svet.Stavby.pumpy[0]; double c = Math.Cos(b.ry), s = Math.Sin(b.ry); foreach (double w in new[] { -2.95, 2.95 }) { double x = p.x + s * w, z = p.z + c * w; if (Park.Stroje.Any(d => d != Auto && d.Vidno && Math.Abs(d.Druhy.P.x - x) + Math.Abs(d.Druhy.P.z - z) < 9)) continue; Presun(x, z, b.ry); return; }
        }
        void Presun(double x, double z, double yaw) { Auto.Postav(x, z, yaw); Sledovacia.Nove(Vodic); Obraz.Presun(); }
        public void Naloz() { Auto.Naloz(); kresli[Auto.Id].Naloz(); Uloz(); }
        /// Zahákuje lano tam, kam sa pozerá kamera, alebo ho uvoľní. Vráti false, keď nie je o čo.
        public bool Zahakuj() { if (!Vediem || Vodic.Zostava.Lano == 0) return false; var a = Vodic.Auto; if (a.Lano != null) { a.Lano = null; return true; } if (Park.Zahakuj(Auto, Sledovacia.Smer)) return true; if (!Navijak.Najdi(a, Svet.Stromy, Sledovacia.Smer, Vodic.Zostava.Lano, out Auto.Kotva)) return false; a.Zahakuj(Auto.Kotva.Bod, Auto.Kotva.Vpredu); return true; }
        /// Prevrátené auto postaví na najbližšie voľné miesto na ceste, v smere, ktorým išlo.
        void Vratit() { Auto.Kde(out var x, out _, out var z, out var smer); if (!Spolocna.Volne(Svet, x, z, Park.Stroje.Where(d => d != Auto && d.Vidno).Select(d => d.Druhy.P), out var nx, out var nz, out var yaw)) return; if (Math.Cos(yaw - smer) < 0) yaw += Math.PI; Presun(nx, nz, yaw); }

        void Update() => Krok(Mathf.Min(Time.deltaTime, .1f));
        public void Krok(float dt)
        {
            if (Vodic == null) return; Ovladac.Krok(dt, VMenu || Ovladanie.Naklada); if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true && Ovladac.G?.buttonEast.isPressed != true) Spat(); // na Androide je to tlačidlo Späť; niektoré ovládače ho posielajú spolu s B
            if (VMenu) Menu.Citaj(); Spolu.Krok(dt); // v spoločnej hre svet beží, aj keď je hráč v menu
            if (VMenu) { if (Spolu.Bezi) Hybaj(dt, default, default); else PrePristroje(); Kresli(dt); Menu.Ukaz(rozohrana, StavZvuku, Obrazky[obrazok], Vysledok); }
            else { if (Skusa) { Vstup w = Riadi(dt); Krok(dt, w); Ovladanie.Ukaz(w, dt); Meraj(); if (!Application.isEditor) Plynulost(Time.unscaledDeltaTime); return; } Vstup v = default; Pohyb p = default; if (Sedim == null) p = Umely != null ? default : Ovladanie.CitajPeso(dt); else v = Ovladanie.Citaj(dt); v = Umely ?? v; p = UmelyPohyb ?? p; if (VMenu) { v = default; p = default; } Krok(dt, v, p); Ovladanie.Ukaz(v, dt); }
            if (!Application.isEditor) Plynulost(Time.unscaledDeltaTime);
        }
        public void Krok(float dt, Vstup v, Pohyb p = default) { Hybaj(dt, v, p); Kresli(dt); PreOvladanie(); }
        /// Jeden krok sveta: vozidlá, hráč a nafta.
        void Hybaj(float dt, Vstup v, Pohyb p)
        {
            PrePristroje(); var f = Kde; Svet.Kolaje.Stred(f.x, f.z); Park.Krok(dt, Vediem ? Auto : null, v); Chod(dt, p); PrePristroje(); Garaz(dt); Servisuj(dt);
        }

        // ---- plynulosť: na pomalšom zariadení klesne rozlíšenie obrazu, nie tlačidiel ----
        float cas, merane; int snimok; int obrazok; static readonly string[] Obrazky = { "automatický", "ostrý", "úsporný" }; void Obrazok(int i) { obrazok = i; if (!Application.isEditor) Rozlisenie(i == 1 ? 1 : i == 2 ? .6f : Mathf.Min(1, 1200f / Screen.height)); }
        static void Rozlisenie(float s) { if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a) a.renderScale = s; }
        void Plynulost(float dt)
        {
            if (obrazok != 0 || (cas += dt) < 4) return; merane += dt; if (++snimok < 90) return; float p = merane / snimok; merane = 0; snimok = 0; if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a && p > 1 / 45f && a.renderScale > .55f) a.renderScale = Mathf.Max(.55f, a.renderScale * .88f);
        }
#if UNITY_STANDALONE && !UNITY_EDITOR
        /// Skúška zostavenej hry: Dolina.exe -snimka subor.png ju odfotí a skončí.
        System.Collections.IEnumerator Snimka(string kam) { for (int i = 0; i < 120; i++) yield return null; ScreenCapture.CaptureScreenshot(kam); for (int i = 0; i < 30; i++) yield return null; Application.Quit(); }
        void OnEnable() { SkuskaSpolu.Skus(gameObject); SkuskaZvuku.Skus(gameObject); SkuskaOvladaca.Skus(gameObject); var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-snimka"); if (i > 0) StartCoroutine(Snimka(a[i + 1])); }
#endif
        void OnApplicationPause(bool p) { if (p) { if (Skusa) SkonciSkusku(); Uloz(); } }
        void OnApplicationQuit() => Uloz();
        void OnDestroy() { Spolu?.Odid(); Spolu?.Hladaj(false); Park?.Dispose(); }
    }
}
