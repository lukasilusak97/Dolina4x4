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
        const string Kluc = "dolina-hranie"; static Touchscreen displej; static Hra hra; static int snimka, chyb, posledna; static float yaw0; static double x0, z0; static float cas; static readonly Dictionary<int, Vector2> dole = new();
        public static void Spusti() { EditorUtility.audioMasterMute = true; PlayerPrefs.DeleteAll(); SessionState.SetBool(Kluc, true); EditorSceneManager.OpenScene("Assets/Dolina/Hra.unity"); EditorApplication.EnterPlaymode(); }
        [InitializeOnLoadMethod] static void Pripoj() { if (!SessionState.GetBool(Kluc, false)) return; Application.logMessageReceived += (s, z, t) => { if (t is LogType.Exception or LogType.Error) { chyb++; Debug.Log("SKUSKA chyba: " + s + " " + z); } }; EditorApplication.update += Krok; }
        static void Prst(int id, string meno, Vector2 posun, UnityEngine.InputSystem.TouchPhase f)
        {
            Vector2 p; if (f == UnityEngine.InputSystem.TouchPhase.Began) { var o = GameObject.Find(meno); if (!o) { chyb++; Debug.Log("SKUSKA chýba " + meno); return; } var r = (RectTransform)o.transform; p = r.TransformPoint(r.rect.center); dole[id] = p; } else p = dole[id] + posun;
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
                case 10: v.Auto.Poloha(v.Auto.Ram, out var p, out _); x0 = p.x; z0 = p.z; Prst(1, "plyn", default, B); cas = Time.realtimeSinceStartup; break;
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
                case 1010: Debug.Log($"SKUSKA hranie hotové, chýb {chyb}"); EditorUtility.audioMasterMute = false; SessionState.SetBool(Kluc, false); PlayerPrefs.DeleteAll(); EditorApplication.Exit(chyb == 0 ? 0 : 1); break;
            }
        }
    }
}