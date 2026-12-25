using System;
using Dolina.Vozidla;
using UnityEngine;

namespace Dolina
{
    /// Jazda herným ovládačom. Rozloženie je opísané v menu Nastavenia, Ovládač.
    public partial class Ovladanie
    {
        static readonly float[] Priblizenia = { 1, 1.6f, .65f }; int blizko; const float Podrz = .35f; float drziY = -1, drziView = -1;
        /// Panel, v ktorom sa práve vyberá.
        RectTransform Panely => naklad.gameObject.activeSelf ? naklad : svetla.gameObject.activeInHierarchy ? svetla : null;

        /// Vráti true, keď sa tlačidlo práve podržalo; kratko: pustené skôr.
        static bool Podrzane(UnityEngine.InputSystem.Controls.ButtonControl b, ref float t, float dt, out bool kratko) { kratko = false; if (b.wasPressedThisFrame) t = 0; if (t < 0) return false; if (!b.isPressed) { kratko = true; t = -1; return false; } if ((t += dt) < Podrz) return false; t = -1; return true; }

        /// Tri vzdialenosti a kabína.
        void DalsiPohlad() { if (Vnutri?.Invoke() == true) Pohlad?.Invoke(); else if (blizko == Priblizenia.Length - 1) { Priblizenie?.Invoke(1 / Priblizenia[blizko]); blizko = 0; Pohlad?.Invoke(); } else { Priblizenie?.Invoke(Priblizenia[blizko + 1] / Priblizenia[blizko]); blizko++; } }
        /// Tlačidlá a pohľad. smie: false hneď po prepnutí z menu, aby to isté stlačenie neplatilo dvakrát.
        void TlacidlaOvladaca(float dt, bool smie)
        {
            var g = Ovladac.G; bool dotyk = !Ovladac.Hra; foreach (var r in new[] { volant, plyn, brzda }) if (r.gameObject.activeSelf != dotyk) r.gameObject.SetActive(dotyk); if (g == null) { ZabudniVyber(); return; }
            var o = Ovladac.Pohlad; if (o != default) Otoc?.Invoke(o * (dt * 400)); if (!smie) { Vyberaj(Panely, false); return; }
            if (g.startButton.wasPressedThisFrame) { if (Naklada) Naklad(false); Prepni(null); Mapa(false); Menu?.Invoke(); return; }
            if (OtvorenaMapa) { if (g.buttonEast.wasPressedThisFrame || g.buttonSouth.wasPressedThisFrame || g.selectButton.wasPressedThisFrame) Mapa(false); drziView = -1; return; }
            var panel = Panely; if (panel != null)
            {
                if (g.buttonEast.wasPressedThisFrame || g.selectButton.wasPressedThisFrame) { if (Naklada) Naklad(false); else Prepni(null); ZabudniVyber(); } else Vyberaj(panel, true); drziY = drziView = -1; return;
            }
            ZabudniVyber(); if (Podrzane(g.selectButton, ref drziView, dt, out bool kratko)) { Mapa(true); return; } if (kratko) { Vystup?.Invoke(); return; } if (g.rightStickButton.wasPressedThisFrame) DalsiPohlad(); if (Rezim != Rezim.Vodic) { drziY = -1; return; } if (Podrzane(g.buttonNorth, ref drziY, dt, out kratko)) { Prepni(svetla); return; } if (kratko) DalsieSvetla();
            if (g.buttonSouth.wasPressedThisFrame && v.Auto.Lano == null && sklad != null) { OtvorNaklad(); return; } if (g.buttonEast.wasPressedThisFrame) { if (tVratit.R.gameObject.activeSelf) Vratit?.Invoke(); else if (tOdtah.R.gameObject.activeSelf) Odtiahni?.Invoke(); else DalsieStierace(); }
            if (g.buttonWest.wasPressedThisFrame) tNavijak.Stlac(); if (g.leftStickButton.wasPressedThisFrame) tMotor.Stlac();
            int o1 = (g.rightShoulder.wasPressedThisFrame ? 1 : 0) - (g.leftShoulder.wasPressedThisFrame ? 1 : 0), st = (int)v.Prevodovka.Volba + o1; if (st == (int)Volic.L && !v.Zostava.Redukcia) st += o1; if (st != (int)v.Prevodovka.Volba && st >= 0 && st < 5) Zarad((Volic)st, 0);
            var s = Ovladac.Smer; if (s.y > 0) tPohon.Stlac(); else if (s.y < 0) tUzav.Stlac(); else if (s.x != 0 && v.Prevodovka.Volba == Volic.L) Zarad(Volic.L, Math.Clamp(v.Low + s.x, -1, 1));
        }
    }
}
