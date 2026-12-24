using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dolina.Kreslenie
{
    /// Stierače jedného auta. Lišta chodí sem a tam a za sebou necháva čistejšie sklo; blato na zotretej ploche sa preto počíta zvlášť.
    public class Stierace
    {
        const double Dole = .02, Hore = 1.88; static readonly double[] Prechod = { .85, .85, .5 }, Pauza = { 0, 1.6, 0 }; // s
        readonly Vector4[] p = new Vector4[3]; readonly int n; readonly Vector4 x, y; double t = 0, stoji, pred, po, blato; int smer = 1; public double Uhol { get; private set; } = Dole; public bool Ide => t > 0;
        static readonly int P = Shader.PropertyToID("_StierP"), X = Shader.PropertyToID("_StierX"), Y = Shader.PropertyToID("_StierY"), U = Shader.PropertyToID("_StierU"), N = Shader.PropertyToID("_StierN");
        public Stierace(Model m) { foreach (var s in m.Siete) { var u = s.Kresli.transform.parent; if (!u || !u.name.StartsWith("stierac") || n == 3) continue; Vector4 q = u.localPosition; q.w = s.Tvar.bounds.max.x; p[n++] = q; x = u.localRotation * Vector3.right; y = u.localRotation * Vector3.up; } }
        /// rezim: 0 vypnuté, 1 s prestávkou, 2 rýchlo; vrstva: blato na karosérii pri skle; voda: v ostrekovači ešte niečo je, bez nej sa blato len rozmaže
        public void Krok(double dt, int rezim, double vrstva, bool voda = true)
        {
            double ostane = voda ? .22 : .78;
            double d = vrstva - blato; blato = vrstva; if (d > 0) { pred = Math.Min(vrstva, pred + d); po = Math.Min(vrstva, po + d); } else { pred = Math.Min(pred, vrstva); po = Math.Min(po, vrstva); }
            if (t <= 0) { stoji += dt; if (rezim == 0 || stoji < Pauza[rezim]) return; t = 1e-6; smer = 1; po = pred * ostane; }
            t += dt / Prechod[rezim]; if (t >= 1) { pred = po; if (smer > 0) { smer = -1; t = 1e-6; po = pred * ostane; } else { t = 0; stoji = 0; smer = 1; Uhol = Dole; return; } }
            double e = (1 - Math.Cos(Math.PI * t)) / 2; Uhol = smer > 0 ? Dole + (Hore - Dole) * e : Hore - (Hore - Dole) * e;
        }
        public void Nastav(Material m) { double k = Math.Max(blato, .001); m.SetVectorArray(P, p); m.SetVector(X, x); m.SetVector(Y, y); m.SetVector(U, new Vector4((float)Uhol, smer, (float)(pred / k), (float)((t > 0 ? po : pred) / k))); m.SetFloat(N, n); }
    }
}
