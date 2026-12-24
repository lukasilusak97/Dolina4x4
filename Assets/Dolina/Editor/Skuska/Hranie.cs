using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using GB = UnityEngine.InputSystem.LowLevel.GamepadButton;

namespace Dolina.Editor
{
    /// Spustí naozajstnú hru a hrá ju umelými prstami: pwsh nastroje/unity.ps1 Dolina.Editor.Hranie.Spusti -Grafika -Bez -Okno
    public static class Hranie
    {
        const string Kluc = "dolina-hranie"; static Touchscreen displej; static Hra hra; static int snimka, chyb, posledna; static float yaw0; static double x0, z0, lano0, x1, bok0; static float cas; static readonly Dictionary<int, Vector2> dole = new();
        public static void Spusti() { EditorUtility.audioMasterMute = true; PlayerPrefs.DeleteAll(); SessionState.SetBool(Kluc, true); EditorSceneManager.OpenScene("Assets/Dolina/Hra.unity"); EditorApplication.EnterPlaymode(); }
        [InitializeOnLoadMethod] static void Pripoj() { if (!SessionState.GetBool(Kluc, false)) return; Application.logMessageReceived += (s, z, t) => { if (t is LogType.Exception or LogType.Error) { chyb++; Debug.Log("SKUSKA chyba: " + s + " " + z); } }; EditorApplication.update += Krok; }
        static void Prst(int id, string meno, Vector2 posun, UnityEngine.InputSystem.TouchPhase f)
        {
            Vector2 p; if (f == UnityEngine.InputSystem.TouchPhase.Began) { var r = Array.Find(UnityEngine.Object.FindObjectsByType<RectTransform>(), q => q.name == meno); if (!r) { chyb++; Debug.Log("SKUSKA chýba " + meno); return; } p = r.TransformPoint(r.rect.center); dole[id] = p; } else p = dole[id] + posun;
            InputSystem.QueueStateEvent(displej, new TouchState { touchId = id, position = p, phase = f });
        }
        static void Tuk(string meno) { Prst(9, meno, default, UnityEngine.InputSystem.TouchPhase.Began); koniec = snimka + 3; } static int koniec = -1;
        static Gamepad ovladac; static bool uvolni; static void Pad(GamepadState s) => InputSystem.QueueStateEvent(ovladac, s);
        /// Krátko stlačí tlačidlo ovládača.
        static void Stlac(GB b) { Pad(new GamepadState().WithButton(b)); uvolni = true; }
        static void Over(string co, bool ok) { if (!ok) chyb++; Debug.Log($"SKUSKA {(ok ? "ok" : "ZLE")}: {co}"); }
        static void Odfot(string meno) { var k = hra.Kamera; var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); k.targetTexture = rt; k.Render(); k.targetTexture = null; RenderTexture.active = rt; var o = new Texture2D(1280, 720, TextureFormat.RGB24, false); o.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); System.IO.Directory.CreateDirectory("Build/snimky"); System.IO.File.WriteAllBytes("Build/snimky/" + meno + ".jpg", o.EncodeToJPG(88)); RenderTexture.active = null; }
        static void Krok()
        {
            if (!EditorApplication.isPlaying) return; EditorApplication.QueuePlayerLoopUpdate(); if (Time.frameCount < 5 || Time.frameCount == posledna) return; posledna = Time.frameCount; // počítajú sa snímky hry, nie kroky editora
            if (!hra) { hra = UnityEngine.Object.FindAnyObjectByType<Hra>(); if (hra?.Vodic == null) return;  displej = InputSystem.AddDevice<Touchscreen>();
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView; InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; Time.captureDeltaTime = 1 / 60f; Debug.Log($"SKUSKA hra beží, obraz {Screen.width} x {Screen.height}"); }
            if (snimka is 0 or 2 or 8) Odfot("hra" + snimka); int s = snimka++; var v = hra.Vodic; const UnityEngine.InputSystem.TouchPhase B = UnityEngine.InputSystem.TouchPhase.Began, M = UnityEngine.InputSystem.TouchPhase.Moved, E = UnityEngine.InputSystem.TouchPhase.Ended; if (s == koniec) Prst(9, null, default, E); double yaw = Sledovacia.Yaw(v.Auto);
            if (uvolni) { uvolni = false; Pad(default); }
            switch (s)
            {
                case 3: Over("hra začína v menu a zvuk mlčí", hra.VMenu && hra.Zvuk.Miesac.Hlasitost == 0); Tuk("menu hrať"); break;
                case 10: Over("z menu do hry", !hra.VMenu && hra.Ovladanie.Zobrazene); v.Auto.Poloha(v.Auto.Ram, out var p, out _); x0 = p.x; z0 = p.z; Prst(1, "plyn", default, B); cas = Time.realtimeSinceStartup; break;
                case 250: Over($"plyn naštartoval a rozbehol auto, {v.Auto.Rychlost * 3.6:0} km/h", v.Jazdi && v.Auto.Rychlost > 3); yaw0 = (float)yaw; Debug.Log($"SKUSKA snímka trvá {(Time.realtimeSinceStartup - cas) / 240 * 1000:0.0} ms"); Prst(2, "volant", default, B); break;
                case 252: Prst(2, null, new Vector2(80, 0), M); break;
                case 330: Over($"zvuk sa mieša, prechodov {hra.Zvuk.Miesac.Prechodov}, otáčky {hra.Zvuk.Otacky:0}", hra.Zvuk.Miesac.Prechodov > 4 && hra.Zvuk.Otacky > 1000); break; case 340: Over($"volant doprava otočil auto o {(yaw0 - yaw) * 57.3:0} stupňov doprava", yaw0 - yaw > .2); Prst(2, null, new Vector2(80, 0), E); Prst(1, null, default, E); Prst(3, "brzda", default, B); break;
                case 520: Over($"brzda zastavila, potom cúva {v.Auto.Rychlost * 3.6:0.0} km/h", v.Auto.Rychlost < .5); Prst(3, null, default, E); Tuk("L"); break;
                case 530: Over("stupeň L", v.Prevodovka.Volba == Vozidla.Volic.L); Tuk("L2"); break;
                case 540: Over("L+", v.Low == 1); Tuk("uzavierka"); break; case 545: Tuk("svetla"); break; case 547: Tuk("majak"); break;
                case 550: Over("uzávierky", v.Uzavierky); Over("zapnutý len maják", v.Svetla == Vozidla.Svetlo.Majak); Tuk("pohon2_0"); break;
                case 560: Over("pohon všetkých kolies", v.Vsetky); Tuk("stierace"); break; case 563: Over("stierače", v.Stierace == 1); Tuk("pohlad"); break; case 566: Over("pohľad z kabíny", hra.Sledovacia.Vnutri); Odfot("hranie-kabina"); Tuk("mapa"); break; case 569: Over("mapa", hra.Ovladanie.OtvorenaMapa); Odfot("hranie-mapa"); Tuk("mapa doliny"); break; case 572: Over("mapa zavretá", !hra.Ovladanie.OtvorenaMapa); Tuk("pohlad"); break; case 575: Tuk("nakladiak"); break;
                case 580: Tuk("8x8"); break;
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
                case 1890: Tuk("menu nastavenia"); break; case 1900: Tuk("menu zvuk"); break; case 1905: Over("zvuk vypnutý v nastaveniach", hra.Ovladanie.Ticho); Tuk("menu zvuk"); break; case 1910: Over("zvuk znova zapnutý", !hra.Ovladanie.Ticho); Tuk("menu späť"); break;
                case 1915: Tuk("menu spolu"); break; case 1918: Over("strana Hrať spolu hľadá hry", hra.Spolu.Hry.Count == 0 && !hra.Spolu.Bezi); Odfot("hranie-spolu"); Tuk("menu spolu späť"); break;
                case 1922: Tuk("menu nová"); break;
                case 1940: v.Auto.Poloha(v.Auto.Ram, out var m2, out _); Over("nová jazda začala na odpočívadle", !hra.VMenu && Math.Abs(m2.x + 670.8) < 1 && hra.Zvuk.Miesac.Hlasitost == 1); Prst(7, "plyn", default, B); break;
                case 2150: Over($"6x6g ide {v.Auto.Rychlost * 3.6:0} km/h", v.Auto.Rychlost > 2); Prst(7, null, default, E); v.Palivo = .01; break;
                case 2154: Prst(7, "plyn", default, B); break; case 2160: Prst(7, null, default, E); v.Palivo = 0; break;
                case 2166: Over("bez nafty motor zhasol a nenaštartuje", v.Motor.Stav == Vozidla.StavMotora.Zhasnuty && !v.Nastartuj()); break;
                // to isté ovládačom
                case 2170: ovladac = InputSystem.AddDevice<Gamepad>(); hra.NoveAuto("4x4", x0 = -670.8, z0 = 654.4, -.626f); break;
                case 2175: Pad(new GamepadState { rightTrigger = 1 }); break;
                case 2400: x1 = v.Auto.Rychlost; Over($"plný plyn ovládačom {x1 * 3.6:0} km/h, tlačidlá na dotyk sú skryté", x1 > 4 && !Array.Exists(UnityEngine.Object.FindObjectsByType<RectTransform>(), q => q.name == "volant")); yaw0 = (float)yaw; Pad(new GamepadState { rightTrigger = .3f, leftStick = new Vector2(1, 0) }); break;
                case 2560: Over($"páčka otočila auto o {(yaw0 - yaw) * 57.3:0} stupňov doprava, s ľahkým plynom ide {v.Auto.Rychlost * 3.6:0} km/h", yaw0 - yaw > .2 && v.Auto.Rychlost < x1 && v.Auto.Rychlost > .5); Pad(new GamepadState { leftTrigger = 1 }); break;
                case 2760: Over($"spúšť LT zastavila a cúva {v.Auto.Rychlost * 3.6:0.0} km/h", v.Auto.Rychlost < -.3); bok0 = hra.Sledovacia.Bok; Pad(new GamepadState { rightStick = new Vector2(1, 0) }); break;
                case 2790: Over($"pravá páčka otočila pohľad o {(bok0 - hra.Sledovacia.Bok) * 57.3:0} stupňov", bok0 - hra.Sledovacia.Bok > .3); Pad(default); break;
                case 2795: Stlac(GB.LeftShoulder); break; case 2800: Stlac(GB.LeftShoulder); break; case 2805: Over("LB dvakrát zaradí L", v.Prevodovka.Volba == Vozidla.Volic.L); Stlac(GB.DpadRight); break; case 2810: Over("krížik vpravo L+", v.Low == 1); Stlac(GB.DpadDown); break; case 2815: Over("krížik dole uzávierky", v.Uzavierky); Stlac(GB.DpadUp); break; case 2820: Over("krížik hore pohon všetkých", v.Vsetky); Stlac(GB.North); break; case 2825: Over("Y svetlá", v.Svetla == Vozidla.Svetlo.Stretavacie); Stlac(GB.Select); break;
                case 2830: Over("výber vozidla ovládačom, vybrané " + hra.Ovladanie.Vybrane, hra.Ovladanie.Vybrane == "4x4"); Stlac(GB.DpadRight); break; case 2835: Stlac(GB.South); break;
                case 2840: Over("vybraté vozidlo " + v.Zostava.Podvozok.Id, v.Zostava.Podvozok.Id == "6x6g" && !hra.Ovladanie.Naklada); Stlac(GB.South); break;
                case 2845: Over("A v sklade otvorí náklad", hra.Ovladanie.Naklada); Stlac(GB.DpadDown); break; case 2850: Debug.Log("SKUSKA vybrané " + hra.Ovladanie.Vybrane); Stlac(GB.East); break;
                case 2855: Over("B zavrie náklad", !hra.Ovladanie.Naklada && !hra.VMenu); Stlac(GB.Start); break;
                case 2860: Over("Start otvorí menu, vybrané " + hra.Menu.Vybrane, hra.VMenu && hra.Menu.Vybrane == "menu hrať"); Stlac(GB.DpadDown); break; case 2865: Stlac(GB.DpadDown); break; case 2870: Stlac(GB.DpadDown); break; case 2875: Stlac(GB.DpadDown); break;
                case 2880: Over("krížik v menu, vybrané " + hra.Menu.Vybrane, hra.Menu.Vybrane == "menu nastavenia"); Stlac(GB.South); break; case 2885: Stlac(GB.DpadDown); break; case 2890: Stlac(GB.DpadDown); break; case 2895: Stlac(GB.South); break; case 2900: Over("opis ovládača", hra.Menu.Vybrane == "menu ovládač späť"); Stlac(GB.East); break; case 2905: Over("B o stranu späť", hra.Menu.Vybrane == "menu zvuk"); Stlac(GB.East); break; case 2910: Stlac(GB.East); break;
                case 2915: Over("B na hlavnej strane hru neukončí", hra.VMenu && hra.Menu.Vybrane == "menu hrať"); Stlac(GB.South); break;
                case 2920: Over("A pokračuje v jazde a nič navyše nestlačí", !hra.VMenu && !hra.Ovladanie.Naklada); Tuk("menu"); break;
                case 2925: Over("po dotyku sa vrátia tlačidlá", hra.VMenu && !Ovladac.Hra); Tuk("menu hrať"); break;
                // benzínka: odtiahnutie a tankovanie
                case 2935: v.Palivo = 0; break; case 3050: Over("stojí bez nafty", v.BezNafty && Math.Abs(v.Auto.Rychlost) < .6); Tuk("odtiahnuť"); break;
                case 3110: { v.Auto.Poloha(v.Auto.Ram, out var b0, out _); Over($"odtiahnuté k stojanu, stojí rovno {v.Auto.Vzpriamene:0.00}", hra.Svet.Stavby.PriPumpe(b0.x, b0.z) != null && v.Auto.Vzpriamene > .97); Odfot("hranie-benzinka"); Tuk("pumpa"); break; }
                case 3120: InputSystem.RemoveDevice(ovladac); break; case 3300: Over($"tankuje sa, {v.Palivo:0} l", v.Palivo > 20 && v.Palivo < v.Zostava.Typ.Nadrz); break; case 3700: Over("plná nádrž", v.Palivo == v.Zostava.Typ.Nadrz); Prst(8, "plyn", default, B); break; case 3950: Over($"z benzínky odišiel, {v.Auto.Rychlost * 3.6:0} km/h, nafta {v.Palivo:0.00}", v.Auto.Rychlost > 2 && v.Palivo < v.Zostava.Typ.Nadrz); Prst(8, null, default, E); break;
                case 3960: Debug.Log($"SKUSKA hranie hotové, chýb {chyb}"); EditorUtility.audioMasterMute = false; SessionState.SetBool(Kluc, false); PlayerPrefs.DeleteAll(); EditorApplication.Exit(chyb == 0 ? 0 : 1); break;
            }
        }
    }
}