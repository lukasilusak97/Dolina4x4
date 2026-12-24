using System;
using System.Linq;
using Dolina.Kreslenie;
using Dolina.Svet;
using Dolina.Vozidla;
using Dolina.Zvuk;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dolina
{
    /// Spojí svet, auto, kameru a ovládanie. Celá hra začína tu.
    public class Hra : MonoBehaviour
    {
        const double StartX = -670.8, StartZ = 654.4, StartYaw = -.6260; // odpočívadlo pri hlavnej ceste
        public Krajina Svet; public Vodic Vodic; public Vykreslenie Obraz; public Camera Kamera; public readonly Sledovacia Sledovacia = new(); public Ovladanie Ovladanie; public Menu Menu; public bool VMenu => Menu != null && Menu.Zobrazene; bool rozohrana; public Vstup? Umely; // Umely: namiesto prstov pri skúške 
        public Ozvucenie Zvuk; public Spolu Spolu; public Spina Spina => auto.Spina; public Kotva Kotva => kotva; public KresliLano KresliLano => lano; Repro repro; public string StavZvuku => Ovladanie.Ticho ? "vypnutý" : Zvuk == null || repro.Bezi && Zvuk.Nahravky.Pocut ? "zapnutý" : repro.Bezi ? "chýbajú nahrávky" : "zariadenie ho nepúšťa"; KresliAuto auto; KresliLano lano; Kotva kotva; bool pamataj; float posun;

        void Start()
        {
            Application.targetFrameRate = 60; Screen.sleepTimeout = SleepTimeout.NeverSleep; string id = PlayerPrefs.GetString("auto", "4x4"); if (Array.Find(Katalog.Vozidla, v => v.Id == id) == null) id = "4x4";
            Priprav(id, PlayerPrefs.GetFloat("x", (float)StartX), PlayerPrefs.GetFloat("z", (float)StartZ), PlayerPrefs.GetFloat("yaw", (float)StartYaw)); rozohrana = PlayerPrefs.HasKey("x"); Obrazok(PlayerPrefs.GetInt("obraz", 0)); DoMenu();
        }
        public void Priprav(string id, double x = StartX, double z = StartZ, double yaw = StartYaw, bool skuska = false)
        {
            Svet = Krajina.Nacitaj(); Obraz = new Vykreslenie(Zdroje.Nacitaj(), Svet); Kamera = new GameObject("Kamera").AddComponent<Camera>(); Kamera.nearClipPlane = .25f; Kamera.farClipPlane = 3600; Kamera.fieldOfView = 52; Kamera.allowHDR = false; Kamera.clearFlags = CameraClearFlags.SolidColor; Kamera.backgroundColor = new Color(.6f, .6f, .58f); lano = new KresliLano(Obraz.Zdroje); if (skuska) return; pamataj = true;
            Zvuk = new Ozvucenie(AudioSettings.outputSampleRate); Kamera.gameObject.AddComponent<AudioListener>(); repro = Repro.Novy(Kamera.transform, Zvuk.Miesac); Zapoj(null); Ticho(PlayerPrefs.GetInt("ticho", 0) == 1); NoveAuto(id, x, z, yaw);
        }
        public void Zapoj(Camera c)
        {
            Menu = new Menu(() => Vodic.Zostava, c) { Hraj = DoHry, Nova = NovaJazda, Zvuk = PrepniZvuk, Obraz = () => { Obrazok((obrazok + 1) % 3); PlayerPrefs.SetInt("obraz", obrazok); PlayerPrefs.Save(); }, Koniec = Skonci, Vymen = Vymen, Korba = NasadKorbu }; Menu.Zobraz(false); Menu.Spolu = Spolu = new Spolu(this);
            Ovladanie = new Ovladanie(c) { Menu = DoMenu, Vymen = Vymen, Vratit = Vratit, Otoc = d => Sledovacia.Otoc(d.x, -d.y), Priblizenie = k => Sledovacia.Priblizenie(k), Zvuk = PrepniZvuk, Navijak = Zahakuj, Korba = NasadKorbu, ZmenaNakladu = () => { Naloz(); Zvuk?.Dosadni(.45); }, NakladOtvoreny = a => { if (a) Sledovacia.NaKorbu(); }, Svet = Kamera };
        }
        void PrepniZvuk() { Ticho(!Ovladanie.Ticho); PlayerPrefs.SetInt("ticho", Ovladanie.Ticho ? 1 : 0); PlayerPrefs.Save(); }

        // ---- menu a jazda ----
        /// Hra sa zastaví a uloží, auto ostane stáť tam, kde je.
        public void DoMenu() { Ovladanie.Naklad(false); Ovladanie.Zobraz(false); Menu.Zobraz(true); Ticho(Ovladanie.Ticho); Uloz(); Sledovacia.Menu(true); }
        public void DoHry() { rozohrana = true; Menu.Zobraz(false); Ovladanie.Zobraz(true); Ticho(Ovladanie.Ticho); Sledovacia.Menu(false); }
        /// Čistá dolina bez koľají, auto je znova na začiatku a bez nákladu.
        void NovaJazda() { Svet.Kolaje.Vycisti(); Vodic.Zostava.Naklad.Vyloz(); Naloz(); NoveAuto(Vodic.Zostava.Podvozok.Id, StartX, StartZ, StartYaw); DoHry(); }
        void Skonci() { Spolu.Odid(); Uloz(); Application.Quit(); }
        void Spat() { if (!VMenu) { if (Ovladanie.Naklada) Ovladanie.Naklad(false); else DoMenu(); } else if (!Menu.Spat()) Skonci(); }
        void Ticho(bool t) { Ovladanie.Ticho = t; if (Zvuk != null) Zvuk.Miesac.Hlasitost = t || VMenu ? 0 : 1; }
        public void NoveAuto(string id, double x, double z, double yaw)
        {
            auto?.Dispose(); Vodic?.Dispose(); Vodic = new Vodic(Nalozene(id), Svet); Vodic.Postav(x, z, yaw); auto = new KresliAuto(Obraz.Zdroje, Vodic, Obraz.Koren); Sledovacia.Nove(Vodic); Ovladanie?.Auto(Vodic); Zvuk?.Auto(Vodic); Obraz.Presun();
        }
        /// Korba a náklad každého vozidla sa pamätajú zvlášť.
        Zostava Nalozene(string id) { var z = new Zostava(id, korba: pamataj ? PlayerPrefs.GetString("korba_" + id, null) : null); if (pamataj) z.Naklad.Uloz(PlayerPrefs.GetString("naklad_" + id, "").Split(',').Select(s => Array.Find(Naklad.Typy, t => t.Id == s)).Where(t => t != null)); return z; }
        public void Naloz() { Vodic.Naloz(); auto.Naloz(); if (!pamataj) return; var z = Vodic.Zostava; PlayerPrefs.SetString("korba_" + z.Podvozok.Id, z.KorbaId); PlayerPrefs.SetString("naklad_" + z.Podvozok.Id, string.Join(",", z.Naklad.Veci.Select(t => t.Id))); PlayerPrefs.Save(); }
        void NasadKorbu(string id) { Vodic.Zostava.NasadKorbu(id); Naloz(); Zvuk?.Dosadni(.3); }
        /// Zahákuje lano tam, kam sa pozerá kamera, alebo ho uvoľní. Vráti false, keď nie je o čo.
        public bool Zahakuj() { var a = Vodic.Auto; if (a.Lano != null) { a.Lano = null; return true; } if (Spolu != null && Spolu.Zahakuj()) return true; if (!Navijak.Najdi(a, Svet.Stromy, Sledovacia.Smer, out kotva)) return false; a.Zahakuj(kotva.Bod, kotva.Vpredu); return true; }
        public void Lano() => lano.Kresli(Vodic.Auto, kotva);
        void Kde(out double x, out double z, out double yaw) { Vodic.Auto.Poloha(Vodic.Auto.Ram, out var p, out _); x = p.x; z = p.z; yaw = Sledovacia.Yaw(Vodic.Auto); }
        void Vymen(string id) { Kde(out var x, out var z, out var yaw); NoveAuto(id, x, z, yaw); Uloz(); }
        /// Prevrátené auto postaví na najbližšie miesto na ceste, v smere, ktorým išlo.
        void Vratit() { Kde(out var x, out var z, out var yaw); NaCestu(x, z, yaw); }
        /// Postaví auto na najbližšie voľné miesto na ceste, od áut iných hráčov ďalej.
        public void NaCestu(double x, double z, double? smer) { if (!Siet.Spolocna.Volne(Svet, x, z, Spolu.Duchovia.Where(d => d.Vidno).Select(d => d.Druhy.P), out var nx, out var nz, out var yaw)) return; if (Math.Cos(yaw - (smer ?? Math.Atan2(-(z - nz), x - nx))) < 0) yaw += Math.PI; /* bez smeru sa otočí k zadanému bodu */ Vodic.Postav(nx, nz, yaw); Sledovacia.Nove(Vodic); Obraz.Presun(); }

        void Update() => Krok(Mathf.Min(Time.deltaTime, .1f));
        public void Krok(float dt)
        {
            if (Vodic == null) return; Ovladac.Krok(dt, VMenu || Ovladanie.Naklada); if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true && Ovladac.G?.buttonEast.isPressed != true) Spat(); // na Androide je to tlačidlo Späť; niektoré ovládače ho posielajú spolu s B
            if (VMenu) Menu.Citaj(); Spolu.Krok(); // v spoločnej hre svet beží, aj keď je hráč v menu
            if (VMenu) { if (Spolu.Bezi) Vodic.Krok(dt, default); Kresli(dt); Menu.Ukaz(rozohrana, StavZvuku, Obrazky[obrazok]); } else { var v = Umely ?? Ovladanie.Citaj(dt); if (VMenu) v = default; Krok(dt, v); Ovladanie.Ukaz(v, dt); }
            if (!Application.isEditor) Plynulost(Time.unscaledDeltaTime);
        }
        public void Krok(float dt, Vstup v) { Vodic.Krok(dt, v); Kresli(dt); Vodic.Auto.Poloha(Vodic.Auto.Ram, out var p, out _); Ovladanie?.PriSklade(Svet.Stavby.PriSklade(p.x, p.z)); Zvuk?.Krok(dt, Vector3.Distance(Kamera.transform.position, Prevod.P(p))); }
        void Kresli(float dt) { Sledovacia.Krok(dt, Vodic, Svet, Kamera.transform); Odsun(dt); auto.Svetla = Ovladanie != null && Ovladanie.Svetla; Obraz.Kresli(Kamera, dt); auto.Kresli(dt); Lano(); Spolu?.Kresli(dt); }

        /// Posunie obraz doľava, aby auto nebolo za panelom s nákladom.
        void Odsun(float dt) { float c = VMenu ? -Menu.Zakryte : Ovladanie?.Zakryte ?? 0; if (posun == 0 && c == 0) return; posun = Mathf.MoveTowards(posun, c, dt * 1.5f); Kamera.ResetProjectionMatrix(); if (posun == 0) return; var m = Kamera.projectionMatrix; m.m02 += posun; Kamera.projectionMatrix = m; }

        // ---- plynulosť: na pomalšom zariadení klesne rozlíšenie obrazu, nie tlačidiel ----
        float cas, merane; int snimok; int obrazok; static readonly string[] Obrazky = { "automatický", "ostrý", "úsporný" }; void Obrazok(int i) { obrazok = i; if (!Application.isEditor) Rozlisenie(i == 1 ? 1 : i == 2 ? .6f : Mathf.Min(1, 1200f / Screen.height)); }
        static void Rozlisenie(float s) { if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a) a.renderScale = s; }
        void Plynulost(float dt)
        {
            if (obrazok != 0 || (cas += dt) < 4) return; merane += dt; if (++snimok < 90) return; float p = merane / snimok; merane = 0; snimok = 0; if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset a && p > 1 / 45f && a.renderScale > .55f) a.renderScale = Mathf.Max(.55f, a.renderScale * .88f);
        }
        void Uloz() { if (Vodic == null || !pamataj) return; PlayerPrefs.SetString("auto", Vodic.Zostava.Podvozok.Id); if (!rozohrana) return; Kde(out var x, out var z, out var yaw); PlayerPrefs.SetFloat("x", (float)x); PlayerPrefs.SetFloat("z", (float)z); PlayerPrefs.SetFloat("yaw", (float)yaw); PlayerPrefs.Save(); }
#if UNITY_STANDALONE && !UNITY_EDITOR
        /// Skúška zostavenej hry: Dolina.exe -snimka subor.png ju odfotí a skončí.
        System.Collections.IEnumerator Snimka(string kam) { for (int i = 0; i < 120; i++) yield return null; ScreenCapture.CaptureScreenshot(kam); for (int i = 0; i < 30; i++) yield return null; Application.Quit(); }
        void OnEnable() { SkuskaSpolu.Skus(gameObject); SkuskaZvuku.Skus(gameObject); SkuskaOvladaca.Skus(gameObject); var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-snimka"); if (i > 0) StartCoroutine(Snimka(a[i + 1])); }
#endif
        void OnApplicationPause(bool p) { if (p) Uloz(); }
        void OnApplicationQuit() => Uloz();
        void OnDestroy() { Spolu?.Odid(); Spolu?.Hladaj(false); Vodic?.Dispose(); }
    }
}