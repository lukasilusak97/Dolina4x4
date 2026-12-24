using UnityEngine;
using UnityEngine.InputSystem;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace Dolina
{
    /// Herný ovládač (Xbox a podobné). Raz za snímku zistí, či sa hrá ním alebo prstami, a z krížika či páčky spraví kroky výberu v menu.
    public static class Ovladac
    {
        const float Pokoj = .15f; static Vector2Int drzany; static float dalsi;
        public static Gamepad G => Gamepad.current;
        /// Naposledy sa hralo ovládačom, nie prstami.
        public static bool Hra { get; private set; }
        /// Krok výberu v tejto snímke. Pri držaní sa opakuje.
        public static Vector2Int Smer { get; private set; }

        /// pakou: vyberať sa dá aj ľavou páčkou, teda vtedy, keď sa ňou nejazdí
        public static void Krok(float dt, bool pakou)
        {
            Smer = default; var g = G; if (g == null) { Hra = false; drzany = default; return; }
            if (Zije(g)) Hra = true; else if (Dotyk() || Mouse.current?.leftButton.wasPressedThisFrame == true || Keyboard.current?.anyKey.wasPressedThisFrame == true) Hra = false;
            var d = g.dpad.ReadValue(); if (pakou && d.sqrMagnitude < .25f) d = g.leftStick.ReadValue(); var s = d.magnitude < .55f ? default : Mathf.Abs(d.x) > Mathf.Abs(d.y) ? new Vector2Int((int)Mathf.Sign(d.x), 0) : new Vector2Int(0, (int)Mathf.Sign(d.y));
            if (s == default) { drzany = s; return; } if (s != drzany) { drzany = s; dalsi = .4f; Smer = s; } else if ((dalsi -= dt) <= 0) { dalsi = .14f; Smer = s; }
        }
        static bool Dotyk() { foreach (var t in Touch.activeTouches) if (t.began) return true; return false; } // len nový dotyk; položený prst ovládač nevypne
        static bool Zije(Gamepad g)
        {
            if (g.leftStick.ReadValue().magnitude > .3f || g.rightStick.ReadValue().magnitude > .3f || g.leftTrigger.ReadValue() > .2f || g.rightTrigger.ReadValue() > .2f || g.dpad.ReadValue().sqrMagnitude > .25f) return true;
            return g.buttonSouth.isPressed || g.buttonEast.isPressed || g.buttonWest.isPressed || g.buttonNorth.isPressed || g.leftShoulder.isPressed || g.rightShoulder.isPressed || g.startButton.isPressed || g.selectButton.isPressed || g.leftStickButton.isPressed || g.rightStickButton.isPressed;
        }
        /// Volant: v strede jemný, na kraji plný.
        public static float Volant { get { if (G == null) return 0; float x = G.leftStick.ReadValue().x, a = Mathf.InverseLerp(Pokoj, .97f, Mathf.Abs(x)); return Mathf.Sign(x) * Mathf.Pow(a, 1.3f); } }
        public static Vector2 Pohlad { get { if (G == null) return default; var p = G.rightStick.ReadValue(); float a = Mathf.InverseLerp(Pokoj, 1, p.magnitude); return p.normalized * (a * a); } }
        /// Pedál od 0 do 1. Slabé stlačenie znamená pomalšiu jazdu, aj malý dotyk však už auto pohne.
        static float Pedal(float t) => t < .06f ? 0 : Mathf.Lerp(.12f, 1, Mathf.InverseLerp(.06f, .92f, t));
        public static float Plyn => G == null ? 0 : Pedal(G.rightTrigger.ReadValue());
        public static float Brzda => G == null ? 0 : Pedal(G.leftTrigger.ReadValue());
    }
}
