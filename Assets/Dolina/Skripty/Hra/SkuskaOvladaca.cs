#if UNITY_STANDALONE && !UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Dolina
{
    /// Odfotí zostavenú hru hranú umelým ovládačom. Spúšťa ju nastroje/ovladac.ps1: Dolina.exe -ovladac priečinok
    public class SkuskaOvladaca : MonoBehaviour
    {
        string kam; Gamepad g; public static void Skus(GameObject o) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-ovladac"); if (i > 0) o.AddComponent<SkuskaOvladaca>().kam = a[i + 1]; }
        IEnumerator Fot(string m) { yield return new WaitForSeconds(.3f); yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(kam, $"ovladac-{m}.png")); yield return null; yield return null; }
        IEnumerator Stlac(params GamepadButton[] b) { foreach (var q in b) { InputSystem.QueueStateEvent(g, new GamepadState().WithButton(q)); yield return null; yield return null; InputSystem.QueueStateEvent(g, default(GamepadState)); yield return null; yield return null; } }
        IEnumerator Start()
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; var h = GetComponent<Hra>(); while (h.Vodic == null) yield return null; g = InputSystem.AddDevice<Gamepad>(); g.MakeCurrent(); yield return new WaitForSeconds(1); const GamepadButton D = GamepadButton.DpadDown, A = GamepadButton.South;
            yield return Stlac(D); yield return Fot("menu"); yield return Stlac(D, D); yield return Stlac(A); yield return Fot("vozidla"); yield return Stlac(GamepadButton.East); yield return Stlac(D, D, D, D, A, D, D, A); yield return Fot("opis"); yield return Stlac(GamepadButton.East, GamepadButton.Start); yield return Fot("hra"); yield return Stlac(GamepadButton.Select); yield return Fot("garaz"); yield return Stlac(GamepadButton.East, A); yield return Fot("naklad"); Debug.Log($"SKUSKA ovládač hotový, menu {h.VMenu}, náklad {h.Ovladanie.Naklada}, vybrané {h.Ovladanie.Vybrane}"); Application.Quit();
        }
    }
}
#endif
