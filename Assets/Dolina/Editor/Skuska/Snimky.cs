using System;
using System.IO;
using Dolina.Vozidla;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dolina.Editor
{
    /// Odfotí hru bez okna: pwsh nastroje/unity.ps1 Dolina.Editor.Snimky.Odfot -Grafika. Obrázky sú v Build/snimky.
    public static class Snimky
    {
        const int W = 1600, H = 900;
        static void Uloz(Camera c, string meno)
        {
            var rt = c.targetTexture; c.Render(); RenderTexture.active = rt; var t = new Texture2D(W, H, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, W, H), 0, 0); t.Apply(); File.WriteAllBytes("Build/snimky/" + meno + ".jpg", t.EncodeToJPG(88)); RenderTexture.active = null; UnityEngine.Object.DestroyImmediate(t); Debug.Log("SKUSKA snímka " + meno);
        }
        public static void Odfot()
        {
            try
            {
                Directory.CreateDirectory("Build/snimky"); ShaderUtil.allowAsyncCompilation = false; EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); var h = new GameObject("Hra").AddComponent<Hra>(); var cas = System.Diagnostics.Stopwatch.StartNew(); h.Priprav("4x4", skuska: true); Debug.Log($"SKUSKA svet pripravený za {cas.ElapsedMilliseconds} ms");
                var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 }; h.Kamera.targetTexture = rt; h.Zapoj(h.Kamera);
                void Foto(string meno, string id, double x, double z, double yaw, double bok = .6, double sklon = .3, int krokov = 60, bool plyn = false, double dialka = 0)
                {
                    h.NoveAuto(id, x, z, yaw); if (plyn) h.Vodic.Motor.Stav = StavMotora.Bezi; h.Sledovacia.Bok = bok; h.Sledovacia.Sklon = sklon; if (dialka > 0) h.Sledovacia.Dialka = dialka; var v = new Vstup { Plyn = plyn }; for (int i = 0; i < krokov; i++) { h.Vodic.Krok(1 / 60.0, v); if (plyn) h.Sledovacia.Bok = bok; h.Sledovacia.Krok(1 / 60.0, h.Vodic, h.Svet, h.Kamera.transform); }
                    h.Obraz.Presun(); h.Ovladanie.Ukaz(v, 1); Canvas.ForceUpdateCanvases(); cas.Restart(); h.Krok(1 / 60f, v); Debug.Log($"SKUSKA {meno}: rýchlosť {h.Vodic.Auto.Rychlost:0.0} m/s, štvorcov terénu {h.Obraz.Teren.Stvorcov}, príprava snímky {cas.ElapsedMilliseconds} ms"); Uloz(h.Kamera, meno);
                }
                const double X = -670.8, Z = 654.4, Y = -.6260;
                Foto("prva", "4x4", X, Z, Y); Foto("start", "4x4", X, Z, Y); Foto("zblizka", "4x4", X, Z, Y, 1.5, .1, dialka: 4); Foto("jazda", "4x4", X, Z, Y, .3, .25, 300, true); Foto("6x6", "6x6", X, Z, Y, .8); Foto("8x8", "8x8", X, Z, Y, -.9); Foto("6x6g", "6x6g", X, Z, Y, 2.4);
                void Cesta(string meno, string nazov, double kde, string id = "4x4", double bok = .5, double sklon = .3, int krokov = 60, bool plyn = false, double dialka = 0) { var c = Array.Find(h.Svet.Mapa.cesty, q => q.nazov == nazov).p; int i = (int)(c.Length / 3 * kde) * 3; Foto(meno, id, c[i], c[i + 1], Math.Atan2(-(c[i + 4] - c[i + 1]), c[i + 3] - c[i]), bok, sklon, krokov, plyn, dialka); }
                Cesta("mociar", "Močiar", .5, krokov: 400, plyn: true); Cesta("mociar2", "Močiar", .35, "6x6", 1.1, .2, 300, true); Cesta("jazero", "Brehom jazera", .5, bok: 1.2, dialka: 12); Cesta("jazero2", "Brehom jazera", .5, bok: -1.4, dialka: 12); Cesta("kamene", "Kamenistá skratka", .5); Cesta("luka", "Lúčna cesta", .5, bok: 0, sklon: .15); Cesta("vyhlad", "K rozhľadni Stred", .85, sklon: .1, bok: 2);
                var sk = h.Svet.Stavby.sklady[0]; Foto("garaz", "4x4", sk.x + 9, sk.z, Y, 3.4, .3, dialka: 12);
                Foto("zhora", "4x4", X, Z, Y, .6, 1.1, dialka: 26); var m = h.Svet.Mapa; foreach (var c in m.cesty) Debug.Log($"SKUSKA cesta {c.nazov} {c.druh} {c.p.Length / 3}");
            }
            catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
            EditorApplication.Exit(0);
        }
    }
}