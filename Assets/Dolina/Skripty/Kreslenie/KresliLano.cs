using System;
using System.Collections.Generic;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dolina.Kreslenie
{
    /// Lano navijaka od nárazníka po kotvu a popruh okolo kmeňa.
    public class KresliLano : IDisposable
    {
        const float Hrubka = .016f; readonly Mesh valec, kruh; readonly Material mLano, mPopruh;
        public KresliLano(Zdroje z) { valec = Rurka(2, 6, (i, a) => new Vector3(Mathf.Cos(a), Mathf.Sin(a), i - .5f), (i, a) => new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0)); kruh = Rurka(19, 6, (i, a) => Bod(i, .16f, a, 1), (i, a) => Bod(i, 1, a, 0)); mLano = KresliAuto.Telo(z); mLano.SetColor("_Farba", new Color32(141, 144, 148, 255)); mPopruh = KresliAuto.Telo(z); mPopruh.SetColor("_Farba", new Color32(216, 87, 31, 255)); }
        static Vector3 Bod(int i, float r, float a, float R) { float u = i / 18f * 2 * Mathf.PI; var von = new Vector3(Mathf.Cos(u), 0, Mathf.Sin(u)); return von * (R + r * Mathf.Cos(a)) + Vector3.up * (r * Mathf.Sin(a)); }
        static Mesh Rurka(int rad, int hran, Func<int, float, Vector3> bod, Func<int, float, Vector3> normala)
        {
            var p = new List<Vector3>(); var n = new List<Vector3>(); var ix = new List<int>(); for (int i = 0; i < rad; i++) for (int j = 0; j < hran; j++) { float a = j * 2 * Mathf.PI / hran; p.Add(bod(i, a)); n.Add(normala(i, a)); }
            for (int i = 0; i + 1 < rad; i++) for (int j = 0; j < hran; j++) { int a = i * hran + j, b = i * hran + (j + 1) % hran; foreach (var (x, y, z) in new[] { (a, b, a + hran), (b, b + hran, a + hran) }) { bool von = Vector3.Dot(Vector3.Cross(p[y] - p[x], p[z] - p[x]), n[x]) > 0; ix.Add(x); ix.Add(von ? y : z); ix.Add(von ? z : y); } }
            var m = new Mesh { name = "lano" }; m.SetVertices(p); m.SetNormals(n); var c = new Color32[p.Count]; Array.Fill(c, new Color32(255, 255, 255, 255)); m.SetColors(c); m.SetUVs(0, new Vector4[p.Count]); m.SetUVs(1, new Vector2[p.Count]); m.SetTriangles(ix, 0); m.RecalculateBounds(); return m;
        }
        public void Dispose() { foreach (var o in new UnityEngine.Object[] { valec, kruh, mLano, mPopruh }) if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }
        public void Kresli(Auto a, in Kotva kotva)
        {
            if (a.Lano == null) return; a.Poloha(a.Ram, out var p, out var q); bool auto = a.Lano.Stroj >= 0; Kresli(p + V.Rot(q, a.Lano.At), auto ? a.Lano.Kotva : kotva.Bod, a.D.K, auto ? 0 : kotva.Polomer, kotva.Vyska);
        }
        /// Rovný kus lana alebo hadice.
        public void Usecka(double3 odkial, double3 kam, double hrubka, Material m) { Vector3 od = Prevod.P(odkial), k = Prevod.P(kam), d = k - od; float l = d.magnitude, h = (float)hrubka; if (l > 1e-4f && !Vykreslenie.Naprazdno) Graphics.RenderMesh(new RenderParams(m) { receiveShadows = true, shadowCastingMode = ShadowCastingMode.On }, valec, 0, Matrix4x4.TRS((od + k) / 2, Quaternion.LookRotation(d), new Vector3(h, h, l * 1.02f))); }
        /// polomer 0: lano je zaháknuté o auto, bez popruhu
        public void Kresli(double3 odkial, double3 kam, double mierka, double polomer, double vyska)
        {
            Vector3 od = Prevod.P(odkial), k = Prevod.P(kam), d = k - od; float l = d.magnitude, h = Hrubka * (float)mierka, r = (float)polomer; if (l < .01f) return;
            Graphics.RenderMesh(new RenderParams(mLano) { receiveShadows = true, shadowCastingMode = ShadowCastingMode.On }, valec, 0, Matrix4x4.TRS((od + k) / 2, Quaternion.LookRotation(d), new Vector3(h, h, l)));
            if (r > 0) Graphics.RenderMesh(new RenderParams(mPopruh) { receiveShadows = true, shadowCastingMode = ShadowCastingMode.On }, kruh, 0, Matrix4x4.TRS(k, Quaternion.identity, new Vector3(r, (float)vyska, r)));
        }
    }
}
