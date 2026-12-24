using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Dolina.Editor
{
    /// Spustí naozajstnú hru a hrá ju umelými prstami: pwsh nastroje/unity.ps1 Dolina.Editor.Hranie.Spusti -Grafika -Bez -Okno
    public static class Hranie
    {
        const string Kluc = "dolina-hranie"; static Touchscreen displej; static Hra hra; static int snimka, chyb, posledna; static float yaw0; static double x0, z0, lano0; static float cas; static readonly Dictionary<int, Vector2> dole = new();
        public static void Spusti() { EditorUtility.audioMasterMute = true; PlayerPrefs.DeleteAll(); SessionState.SetBool(Kluc, true); EditorSceneManager.OpenScene("Assets/Dolina/Hra.unity"); EditorApplication.EnterPlaymode(); }
        [InitializeOnLoadMethod] static void Pripoj() { if (!SessionState.GetBool(Kluc, false)) return; Application.logMessageReceived += (s, z, t) => { if (t is LogType.Exception or LogType.Error) { chyb++; Debug.Log("SKUSKA chyba: " + s + " " + z); } }; EditorApplication.update += Krok; }
        static void Prst(int id, string meno, Vector2 posun, UnityEngine.InputSystem.TouchPhase f)
        {
            Vector2 p; if (f == UnityEngine.InputSystem.TouchPhase.Began) { var r = Array.Find(UnityEngine.Object.FindObjectsByType<RectTransform>(), q => q.name == meno); if (!r) { chyb++; Debug.Log("SKUSKA chýba " + meno); return; } p = r.TransformPoint(r.rect.center); dole[id] = p; } else p = dole[id] + posun;
            InputSystem.QueueStateEvent(displej, new TouchState { touchId = id, position = p, phase = f });
        }
        static void Tuk(string meno) { Prst(9, meno, default, UnityEngine.InputSystem.TouchPhase.Began); koniec = snimka + 3; } static int koniec = -1;
        static void Over(string co, bool ok) { if (!ok) chyb++; Debug.Log($"SKUSKA {(ok ? "ok" : "ZLE")}: {co}"); }
        static void Odfot(string meno) { var k = hra.Kamera; var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); k.targetTexture = rt; k.Render(); k.targetTexture = null; RenderTexture.active = rt; var o = new Texture2D(1280, 720, TextureFormat.RGB24, false); o.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); System.IO.Directory.CreateDirectory("Build/snimky"); System.IO.File.WriteAllBytes("Build/snimky/" + meno + ".jpg", o.EncodeToJPG(88)); RenderTexture.active = null; }
        static void Krok()
        {
            if (!EditorApplication.isPlaying) return; EditorApplication.QueuePlayerLoopUpdate(); if (Time.frameCount < 5 || Time.frameCount == posledna) return; posledna = Time.frameCount; // počítajú sa snímky hry, nie kroky editora
            if (!hra) { hra = UnityEngine.Object.FindAnyObjectByType<Hra>(); if (hra?.Vodic == null) return;  displej = InputSystem.AddDevice<Touchscreen>();
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; Time.captureDeltaTime = 1 / 60f; Debug.Log($"SKUSKA hra beží, obraz {Screen.width} x {Screen.height}"); }
            if (snimka is 0 or 2 or 8) Odfot("hra" + snimka); int s = snimka++; var v = hra.Vodic; const UnityEngine.InputSystem.TouchPhase B = UnityEngine.InputSystem.TouchPhase.Began, M = UnityEngine.InputSystem.TouchPhase.Moved, E = UnityEngine.InputSystem.TouchPhase.Ended; if (s == koniec) Prst(9, null, default, E); double yaw = Sledovacia.Yaw(v.Auto);
            switch (s)
            {
                case 3: Over("hra začína v menu a zvuk mlčí", hra.VMenu && hra.Zvuk.Miesac.Hlasitost == 0); Tuk("menu hrať"); break;
                case 10: Over("z menu do hry", !hra.VMenu && hra.Ovladanie.Zobrazene); v.Auto.Poloha(v.Auto.Ram, out var p, out _); x0 = p.x; z0 = p.z; Prst(1, "plyn", default, B); cas = Time.realtimeSinceStartup; break;
                case 250: Over($"plyn naštartoval a rozbehol auto, {v.Auto.Rychlost * 3.6:0} km/h", v.Jazdi && v.Auto.Rychlost > 3); yaw0 = (float)yaw; Debug.Log($"SKUSKA snímka trvá {(Time.realtimeSinceStartup - cas) / 240 * 1000:0.0} ms"); Prst(2, "volant", default, B); break;
                case 252: Prst(2, null, new Vector2(80, 0), M); break;
                case 330: Over($"zvuk sa mieša, prechodov {hra.Zvuk.Miesac.Prechodov}, otáčky {hra.Zvuk.Otacky:0}", hra.Zvuk.Miesac.Prechodov > 4 && hra.Zvuk.Otacky > 1000); break; case 340: Over($"volant doprava otočil auto o {(yaw0 - yaw) * 57.3:0} stupňov doprava", yaw0 - yaw > .2); Prst(2, null, new Vector2(80, 0), E); Prst(1, null, default, E); Prst(3, "brzda", default, B); break;
                case 520: Over($"brzda zastavila, potom cúva {v.Auto.Rychlost * 3.6:0.0} km/h", v.Auto.Rychlost < .5); Prst(3, null, default, E); Tuk("L"); break;
                case 530: Over("stupeň L", v.Prevodovka.Volba == Vozidla.Volic.L); Tuk("L2"); break;
                case 540: Over("L+", v.Low == 1); Tuk("uzavierka"); break; case 545: Tuk("zvuk"); break;
                case 550: Over("uzávierky", v.Uzavierky); Over("vypnutie zvuku", hra.Ovladanie.Ticho && hra.Zvuk.Miesac.Hlasitost == 0); Tuk("pohon2_0"); break;
                case 560: Over("pohon všetkých kolies", v.Vsetky); Tuk("nakladiak"); break;
                case 570: Tuk("8x8"); break;
                case 640: Over("výmena vozidla na " + v.Zostava.Podvozok.Id, v.Zostava.Podvozok.Id == "8x8"); hra.NoveAuto("8x8", x0, z0, yaw0); Tuk("motor"); break;
                case 780: Over("motor beží po stlačení", v.Jazdi); Prst(4, "plyn", default, B); break;
                case 1000: Over($"8x8 ide {v.Auto.Rychlost * 3.6:0} km/h", v.Auto.Rychlost > 2); Prst(4, null, default, E); Odfot("hranie"); break;
                case 1010: hra.NoveAuto("6x6", x0, z0, yaw0); Tuk("nakladiak"); break;
                case 1020: Tuk("korba2"); break;
                case 1030: Over("plošina na 6x6", v.Zostava.KorbaId == "plosina" && v.Zostava.Naklad.Miest == 4); Tuk("nalozit"); break;
                case 1060: Over("panel s nákladom", hra.Ovladanie.Naklada); Tuk("vec3"); break; case 1070: Tuk("vec0"); break; case 1080: Tuk("vec1"); break;
                case 1100: Over($"naložený kontajner a diely, sud sa nezmestil, náklad {v.Zostava.Naklad.Kg} kg, fyzika {v.Auto.NakladKg} kg", v.Zostava.Naklad.Veci.Count == 2 && v.Zostava.Naklad.Kg == 6700 && Math.Abs(v.Auto.NakladKg - 7700) < 1); Odfot("hranie-naklad"); Tuk("vyložiť0"); break;
                case 1110: Over("vyložený kontajner", v.Zostava.Naklad.Veci.Count == 1 && v.Zostava.Naklad.Veci[0].Id == "diely"); Tuk("vec3"); break; case 1120: Tuk("zavrieť"); break;
                case 1130: Over("panel zavretý", !hra.Ovladanie.Naklada); Prst(5, "plyn", default, B); break;
                case 1420: Over($"naložený 6x6 ide {v.Auto.Rychlost * 3.6:0} km/h, stojí rovno {v.Auto.Vzpriamene:0.00}", v.Auto.Rychlost > 2 && v.Auto.Vzpriamene > .9); Prst(5, null, default, E); hra.NoveAuto("6x6", x0, z0, yaw0); Over("náklad si vozidlo pamätá", hra.Vodic.Zostava.Naklad.Veci.Count == 2 && hra.Vodic.Zostava.KorbaId == "plosina"); hra.NoveAuto("4x4", x0, z0, yaw0); break;
                case 1430: for (int i = 0; i < 24; i++) { hra.Sledovacia.Bok = i * Math.PI / 12; if (Vozidla.Navijak.Najdi(v.Auto, hra.Svet.Stromy, hra.Sledovacia.Smer, out var kk)) { Debug.Log($"SKUSKA kotva {kk.Bod}, vpredu {kk.Vpredu}"); break; } } Tuk("navijak"); break;
                case 1440: Over("lano zachytené", v.Auto.Lano != null); lano0 = v.Auto.DlzkaLana; Prst(6, "navíjať", default, B); break;
                case 1480: Over("bez motora navijak neťahá", !v.Auto.Lano.Taha && Math.Abs(v.Auto.DlzkaLana - lano0) < .1); Tuk("motor"); break;
                case 1700: Odfot("hranie-navijak"); break;
                case 1800: Over($"navijak pritiahol auto o {lano0 - v.Auto.DlzkaLana:0.0} m, ťahá {v.Auto.Lano?.Sila / 9810:0.0} t", v.Auto.Lano != null && lano0 - v.Auto.DlzkaLana > 1.5); Prst(6, null, default, E); Tuk("navijak"); break;
                case 1810: Over("lano uvoľnené", v.Auto.Lano == null); break;
                case 1820: v.Auto.Poloha(v.Auto.Ram, out var m0, out _); x0 = m0.x; Tuk("menu"); break;
                case 1840: v.Auto.Poloha(v.Auto.Ram, out var m1, out _); Over("návrat do menu, auto stojí na mieste", hra.VMenu && Math.Abs(m1.x - x0) < .5 && hra.Zvuk.Miesac.Hlasitost == 0); Tuk("menu vozidlo"); break;
                case 1850: Tuk("menu 6x6g"); break; case 1870: Tuk("menu korba1"); break;
                case 1880: Over("v menu vybraté 6x6g s valníkom", v.Zostava.Podvozok.Id == "6x6g" && v.Zostava.KorbaId == "valnik"); Odfot("hranie-menu"); Tuk("menu hotovo"); break;
                case 1890: Tuk("menu nastavenia"); break; case 1900: Tuk("menu zvuk"); break; case 1910: Over("zvuk prepnutý v nastaveniach", !hra.Ovladanie.Ticho); Tuk("menu späť"); break;
                case 1915: Tuk("menu spolu"); break; case 1918: Over("strana Hrať spolu hľadá hry", hra.Spolu.Hry.Count == 0 && !hra.Spolu.Bezi); Odfot("hranie-spolu"); Tuk("menu spolu späť"); break;
                case 1922: Tuk("menu nová"); break;
                case 1940: v.Auto.Poloha(v.Auto.Ram, out var m2, out _); Over("nová jazda začala na odpočívadle", !hra.VMenu && Math.Abs(m2.x + 670.8) < 1 && hra.Zvuk.Miesac.Hlasitost == 1); Prst(7, "plyn", default, B); break;
                case 2150: Over($"6x6g ide {v.Auto.Rychlost * 3.6:0} km/h", v.Auto.Rychlost > 2); Prst(7, null, default, E); break;
                case 2160: Debug.Log($"SKUSKA hranie hotové, chýb {chyb}"); EditorUtility.audioMasterMute = false; SessionState.SetBool(Kluc, false); PlayerPrefs.DeleteAll(); EditorApplication.Exit(chyb == 0 ? 0 : 1); break;
            }
        }
    }
}