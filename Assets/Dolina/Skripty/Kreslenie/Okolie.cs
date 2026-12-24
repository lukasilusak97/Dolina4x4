using System;
using System.Collections.Generic;
using Dolina.Svet;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dolina.Kreslenie
{
    /// Nehybné veci: obloha, kopce za okrajom mapy, hladiny, drôty a stavby.
    public static class Okolie
    {
        public static Model Postav(Zdroje z, Krajina svet, Transform r) { Obloha(z, r); Kopce(z, svet, r); Hladiny(z, svet.Mapa, r); Draty(z, svet.Stavby, r); return Stavby(z, r); }
        static Mesh Siet(string meno, List<Vector3> p, List<int> ix, MeshTopology t = MeshTopology.Triangles) { var m = new Mesh { name = meno, indexFormat = IndexFormat.UInt32 }; m.SetVertices(p); m.SetIndices(ix, t, 0); return m; }

        static void Obloha(Zdroje z, Transform r)
        {
            var p = new List<Vector3>(); for (int i = 0; i < 8; i++) p.Add(new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i >> 2) * 2 - 1)); var m = Siet("obloha", p, new List<int> { 0, 1, 2, 1, 3, 2, 4, 6, 5, 5, 6, 7, 0, 2, 4, 2, 6, 4, 1, 5, 3, 3, 5, 7, 0, 4, 1, 1, 4, 5, 2, 3, 6, 3, 7, 6 }); m.bounds = new Bounds(Vector3.zero, Vector3.one * 8000); Priroda.Stoji("obloha", m, new Material(z.Obloha), r);
        }
        static void Kopce(Zdroje z, Krajina svet, Transform r)
        {
            const int RG = 12, n = 256; var P = new List<Vector3>(); var C = new List<Color>(); var I = new List<int>();
            for (int q = 0; q < RG; q++) for (int i = 0; i < n; i++)
            {
                double t = i % 64 / 64.0 * 2048 - 1024, x, y; switch (i / 64) { case 0: x = t; y = -1024; break; case 1: x = 1024; y = t; break; case 2: x = -t; y = 1024; break; default: x = -1024; y = -t; break; }
                double k = 1 + Math.Pow(q / (RG - 1.0), 1.6) * 1.6, X = x * k, Z = y * k, w = Math.Min(1, q / 3.0), big = Sum.V(X / 170 + 9, Z / 170 + 3), sm = Sum.V(X / 60, Z / 60), h = svet.Teren.V(x, y); P.Add(Prevod.P(X, q > 0 ? h * (1 - w) + w * (45 + q * 6 + big * 190 * Math.Min(1, q / 5.0) + sm * 40) : h - .3, Z));
                float s = (float)sm; C.Add(Color.Lerp(new Color(.030f + .03f * s, .040f + .03f * s, .022f), new Color(.15f, .13f, .07f), Mathf.Clamp((float)(big * .5 + sm * .5 - .55) * 4, 0, .7f)));
            }
            for (int q = 0; q < RG - 1; q++) for (int i = 0; i < n; i++) { int a = q * n + i, b = q * n + (i + 1) % n; I.AddRange(new[] { a, a + n, b, b, a + n, b + n }); } var m = Siet("kopce", P, I); m.SetColors(C); m.RecalculateNormals(); m.RecalculateBounds(); Priroda.Stoji("kopce", m, new Material(z.Horizont), r);
        }
        static void Hladiny(Zdroje z, Mapa mapa, Transform r)
        {
            const int X = 6; var P = new List<Vector3>(); var F = new List<Vector3>(); var I = new List<int>(); int Pridaj(double x, double y, double q, double fx, double fz, double d) { P.Add(Prevod.P(x, y, q)); F.Add(new Vector3((float)fx, (float)fz, (float)d)); return P.Count - 1; }
            foreach (var rk in mapa.rieky)
            {
                var p = rk.p; int n = p.Length / 4; for (int i = 0; i < n; i++)
                {
                    int a = Math.Max(0, i - 1) * 4, b = Math.Min(n - 1, i + 1) * 4, c = i * 4; double tx = p[b] - p[a], tz = p[b + 1] - p[a + 1], l = Math.Sqrt(tx * tx + tz * tz), w = p[c + 3], W = w + 1.2; tx /= l; tz /= l;
                    for (int k = 0; k <= X; k++) { double s = (double)k / X * 2 - 1; int e = Pridaj(p[c] - tz * s * W, p[c + 2], p[c + 1] + tx * s * W, tx * 1.2, tz * 1.2, 1 - s * W / w * (s * W / w)), u = X + 1; if (i > 0 && k > 0) I.AddRange(new[] { e - u - 1, e - 1, e - u, e - u, e - 1, e }); }
                }
            }
            { var L = mapa.jazero; int m = L.Length / 2; double cx = 0, cz = 0; for (int i = 0; i < m; i++) { cx += L[i * 2] / m; cz += L[i * 2 + 1] / m; } int o = Pridaj(cx, mapa.hladina, cz, .15, .1, 6), b = P.Count; foreach (var k in new[] { .82, 1 }) for (int i = 0; i < m; i++) Pridaj(cx + (L[i * 2] - cx) * k, mapa.hladina, cz + (L[i * 2 + 1] - cz) * k, .15, .1, k < 1 ? 3 : 0); for (int i = 0; i < m; i++) { int j = (i + 1) % m; I.AddRange(new[] { o, b + j, b + i, b + i, b + j, b + m + i, b + j, b + m + j, b + m + i }); } }
            var s2 = Siet("hladiny", P, I); s2.SetUVs(0, F); s2.RecalculateBounds(); Priroda.Stoji("hladiny", s2, new Material(z.Voda), r);
        }
        static void Draty(Zdroje z, Stavby s, Transform r)
        {
            var P = new List<Vector3>(); var I = new List<int>(); var C = new List<Color>(); var N = new List<Vector3>(); for (int i = 0; i < s.draty.Length; i += 3) { I.Add(P.Count); P.Add(Prevod.P(s.draty[i], s.draty[i + 1], s.draty[i + 2])); C.Add(new Color(.006f, .006f, .004f)); N.Add(Vector3.up); }
            var m = Siet("drôty", P, I, MeshTopology.Lines); m.SetColors(C); m.SetNormals(N); m.RecalculateBounds(); Priroda.Stoji("drôty", m, new Material(z.Horizont), r);
        }
        static Model Stavby(Zdroje z, Transform r)
        {
            var o = UnityEngine.Object.Instantiate(z.Model("stavby"), r); var maty = new Dictionary<string, Material>();
            foreach (var s in o.Siete) { if (!maty.TryGetValue(s.Obr, out var m)) maty[s.Obr] = m = KresliAuto.Telo(z, s.Obr, s.Priehladne); s.Kresli.sharedMaterial = m; s.Kresli.shadowCastingMode = s.Priehladne ? ShadowCastingMode.Off : ShadowCastingMode.On; } return o;
        }
    }
}