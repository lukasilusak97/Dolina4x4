using System;
using Dolina.Vozidla;
using UnityEngine;

namespace Dolina
{
    /// Jazda herným ovládačom. Rozloženie je opísané v menu Nastavenia, Ovládač.
    public partial class Ovladanie
    {
        static readonly float[] Priblizenia = { 1, 1.6f, .65f }; int blizko;
        /// Panel, v ktorom sa práve vyberá.
        RectTransform Panely => naklad.gameObject.activeSelf ? naklad : garaz.gameObject.activeInHierarchy ? garaz : null;

        /// Tlačidlá a pohľad. smie: false hneď po prepnutí z menu, aby to isté stlačenie neplatilo dvakrát.
        void TlacidlaOvladaca(float dt, bool smie)
        {
            var g = Ovladac.G; bool dotyk = !Ovladac.Hra; foreach (var r in new[] { volant, plyn, brzda }) if (r.gameObject.activeSelf != dotyk) r.gameObject.SetActive(dotyk); if (g == null) { ZabudniVyber(); return; }
            var o = Ovladac.Pohlad; if (o != default) Otoc?.Invoke(o * (dt * 400)); if (!smie) { Vyberaj(Panely, false); return; }
            if (g.startButton.wasPressedThisFrame) { if (Naklada) Naklad(false); garaz.gameObject.SetActive(false); Menu?.Invoke(); return; }
            var panel = Panely; if (panel != null)
            {
                if (g.buttonEast.wasPressedThisFrame || g.selectButton.wasPressedThisFrame) { if (Naklada) Naklad(false); else garaz.gameObject.SetActive(false); ZabudniVyber(); } else Vyberaj(panel, true); return;
            }
            ZabudniVyber(); if (g.selectButton.wasPressedThisFrame) { garaz.gameObject.SetActive(true); return; }
            if (g.buttonSouth.wasPressedThisFrame && v.Auto.Lano == null && sklad != null) { OtvorNaklad(); return; } if (g.buttonEast.wasPressedThisFrame && tVratit.R.gameObject.activeSelf) Vratit?.Invoke();
            if (g.buttonWest.wasPressedThisFrame) tNavijak.Stlac(); if (g.buttonNorth.wasPressedThisFrame) tSvetla.Stlac(); if (g.leftStickButton.wasPressedThisFrame) tMotor.Stlac();
            if (g.rightStickButton.wasPressedThisFrame) { int n = (blizko + 1) % Priblizenia.Length; Priblizenie?.Invoke(Priblizenia[n] / Priblizenia[blizko]); blizko = n; }
            int st = (int)v.Prevodovka.Volba + (g.rightShoulder.wasPressedThisFrame ? 1 : 0) - (g.leftShoulder.wasPressedThisFrame ? 1 : 0); if (st != (int)v.Prevodovka.Volba && st >= 0 && st < 5) Zarad((Volic)st, 0);
            var s = Ovladac.Smer; if (s.y > 0) tPohon.Stlac(); else if (s.y < 0) tUzav.Stlac(); else if (s.x != 0 && v.Prevodovka.Volba == Volic.L) Zarad(Volic.L, Math.Clamp(v.Low + s.x, -1, 1));
        }
    }
}
