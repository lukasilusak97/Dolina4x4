using System;
using Dolina.Svet;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dolina.Kreslenie
{
    /// Tráva a spadnuté lístie v bunkách 10 m okolo oka. Pri jazde sa za snímku naseje najviac jedna bunka.
    public class Porast
    {
        const int N = 7, Trsov = 336, Listia = 20; const float C = 10; public const float Od = 19, Do = 29;
        struct Vrchol { public Vector3 P; public Color32 F; public Vector2 Uv; public Vector3 T; }
        class Bunka { public int I = int.MinValue, J; public Mesh Trava, Listie; public MeshRenderer A, B; }
        readonly Krajina svet; readonly Bunka[] bunky = new Bunka[N * N]; readonly Vrchol[] v = new Vrchol[Trsov * 8];
        static readonly VertexAttributeDescriptor[] Popis = { new(VertexAttribute.Position), new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new(VertexAttribute.TexCoord1) };

        public Porast(Zdroje z, Krajina svet, Transform rodic)
        {
            this.svet = svet; Material M(string obr, bool listie) { var m = new Material(z.Trava); m.SetTexture("_Obr", z.Obrazok(obr)); m.SetFloat("_Od", Od); m.SetFloat("_Do", Do); if (listie) m.EnableKeyword("_LISTIE"); return m; } Material a = M("trava", false), b = M("listie", true);
            Mesh Nova(int kusov) { var m = new Mesh { name = "porast" }; m.MarkDynamic(); m.SetVertexBufferParams(kusov * 4, Popis); m.SetIndexBufferParams(kusov * 6, IndexFormat.UInt16); var ix = new ushort[kusov * 6]; for (int i = 0; i < kusov; i++) { int q = i * 4; ix[i * 6] = (ushort)q; ix[i * 6 + 1] = ix[i * 6 + 3] = (ushort)(q + 1); ix[i * 6 + 2] = ix[i * 6 + 5] = (ushort)(q + 2); ix[i * 6 + 4] = (ushort)(q + 3); } m.SetIndexBufferData(ix, 0, 0, ix.Length); return m; }
            for (int i = 0; i < bunky.Length; i++) { var o = bunky[i] = new Bunka { Trava = Nova(Trsov * 2), Listie = Nova(Listia) }; o.A = Priroda.Stoji("trava", o.Trava, a, rodic); o.B = Priroda.Stoji("lístie", o.Listie, b, rodic); }
        }
        public void Kresli(Pohlad o, bool vsetko)
        {
            int a = (int)Math.Floor(o.X / C) - N / 2, b = (int)Math.Floor(o.Z / C) - N / 2; Bunka naj = null; int ni = 0, nj = 0; double nd = 1e9;
            for (int j = b; j < b + N; j++) for (int i = a; i < a + N; i++) { var c = bunky[((j % N + N) % N) * N + (i % N + N) % N]; if (c.I == i && c.J == j) continue; if (vsetko) { Zasej(c, i, j); continue; } double dx = (i + .5) * C - o.X, dz = (j + .5) * C - o.Z, d = dx * dx + dz * dz; if (d < nd) { nd = d; naj = c; ni = i; nj = j; } }
            if (naj != null) Zasej(naj, ni, nj);
        }
        static uint a0; static double R() => (a0 = (uint)(a0 * 48271UL % 2147483647)) / 2147483647.0;
        static byte B(double x) => (byte)(Math.Min(1, Math.Max(0, x)) * 255 + .5);

        void Zasej(Bunka c, int ci, int cj)
        {
            c.I = ci; c.J = cj; a0 = (uint)(ci * 73856093 ^ cj * 19349663) % 2147483647; if (a0 == 0) a0 = 1; R(); int n = 0; float lo = 1e9f, hi = -1e9f;
            for (int i = 0; i < Trsov; i++)
            {
                double x = (ci + R()) * C, z = (cj + R()) * C, u = R(), vel = R(), w = R(), ot = R() * 6.28, q2 = R(), q3 = R(); svet.Teren.Zisti(x, z, out var s); double hum = s.Blato > .3 && s.Cesta < .15 ? Math.Max(0, 1 - Teren.Mokro(x, z) * 1.6) * .75 : 0, os = Math.Abs(s.Os); bool rut = os < 1.35 && os > .38;
                double dn = (1 - s.Cesta * (rut ? 1 : .97)) * (1 - s.Skala) * (1 - .72 * s.Les) * (1 - .92 * Math.Min(1, s.Blato * 1.3)) + hum; if (u >= dn || svet.Stavby.NaDlazbe(x, z)) continue; double h = svet.Teren.V(x, z); if (h <= svet.Voda.V(x, z) + .1) continue; // medzi koľajami trsy ostávajú
                bool velky = s.Cesta < .2 && w > .86; float k = (float)((.30 + .40 * vel) * (velky ? 1.9 : 1) * (1 - .55 * s.Cesta)), stl = velky ? 2 + Mathf.Floor((float)q2 * 2) : Mathf.Floor((float)q2 * 2), t = (float)Math.Min(1, s.Les * .8 + q3 * .55), ca = Mathf.Cos((float)ot) * .75f * k, sa = Mathf.Sin((float)ot) * .75f * k;
                var P = Prevod.P(x, h + Teren.Detail(x, z, s) + svet.Kolaje.V(x, z) - .03, z); lo = Mathf.Min(lo, P.y); hi = Mathf.Max(hi, P.y + 1); var F = new Color32(B((.66 + (.36 - .66) * t) / 2), B((.61 + (.45 - .61) * t) / 2), B((.52 + (.29 - .52) * t) / 2), B(s.Slnko));
                for (int e = 0; e < 2; e++) { float dx = e == 0 ? ca : -sa, dz = e == 0 ? sa : ca; for (int q = 0; q < 4; q++) { int l = q & 1, y = q >> 1; float sg = l * 2 - 1; v[n++] = new Vrchol { P = P, F = F, Uv = new Vector2((stl + l) / 4, y), T = new Vector3(dx * sg, y * .9f * k, -dz * sg) }; } }
            }
            Posli(c.Trava, c.A, n, ci, cj, lo, hi); n = 0; lo = 1e9f; hi = -1e9f;
            for (int i = 0; i < Listia; i++)
            {
                double x = (ci + R()) * C, z = (cj + R()) * C, u = R(), vel = R(), w = R(), ry = R() * 6.28; svet.Teren.Zisti(x, z, out var s); double p = Math.Min(1, s.Les * 1.5 + .06) * (1 - .45 * s.Cesta) * (1 - s.Blato) * (1 - s.Skala); if (u >= p || svet.Stavby.NaDlazbe(x, z) || svet.Teren.V(x, z) <= svet.Voda.V(x, z) + .1) continue; const double e = .4;
                var N1 = new Vector3(-(float)(svet.Zem(x + e, z) - svet.Zem(x - e, z)), 2 * (float)e, (float)(svet.Zem(x, z + e) - svet.Zem(x, z - e))).normalized; var Q = Quaternion.FromToRotation(Vector3.up, N1) * Prevod.Y(ry); float k = (float)(.8 + .8 * vel) / 2; var P = Prevod.P(x, svet.Zem(x, z) + .025, z); lo = Mathf.Min(lo, P.y - 1); hi = Mathf.Max(hi, P.y + 1); double t = .35 + .65 * w;
                var F = new Color32(B((.80 + .65 * t) / 2), B((.95 + .01 * t) / 2), B((.72 - .20 * t) / 2), B(s.Slnko)); for (int q = 0; q < 4; q++) { int l = q & 1, y = q >> 1; v[n++] = new Vrchol { P = P, F = F, Uv = new Vector2(l, y), T = Q * new Vector3((l * 2 - 1) * k, 0, (y * 2 - 1) * k) }; }
            }
            Posli(c.Listie, c.B, n, ci, cj, lo, hi);
        }
        void Posli(Mesh m, MeshRenderer r, int n, int ci, int cj, float lo, float hi)
        {
            r.enabled = n > 0; if (n == 0) return; const MeshUpdateFlags F = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices; m.SetVertexBufferData(v, 0, 0, n, 0, F); var b = new Bounds(new Vector3((ci + .5f) * C, (lo + hi) / 2, -(cj + .5f) * C), new Vector3(C + 2, hi - lo, C + 2)); m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, n / 4 * 6) { bounds = b, vertexCount = n }, F); m.bounds = b;
        }
    }
}