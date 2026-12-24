using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;

namespace Dolina
{
    /// Prsty na obrazovke; na počítači ich zastúpi myš.
    public class Prsty
    {
        public struct Prst { public int Id; public Vector2 P, D; public bool Novy; }
        public readonly List<Prst> Vsetky = new(); Vector2 mys;
        public Prsty() { if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable(); }
        public void Citaj()
        {
            Vsetky.Clear(); foreach (var t in UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches) if (t.isInProgress) Vsetky.Add(new Prst { Id = t.touchId, P = t.screenPosition, D = t.delta, Novy = t.began });
            var m = Mouse.current; if (m == null || Vsetky.Count > 0) return; var p = m.position.ReadValue(); if (m.leftButton.isPressed) Vsetky.Add(new Prst { Id = -1, P = p, D = p - mys, Novy = m.leftButton.wasPressedThisFrame }); mys = p;
        }
    }
}