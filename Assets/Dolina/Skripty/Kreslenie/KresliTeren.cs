using System;
using System.Threading.Tasks;
using Dolina.Svet;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dolina.Kreslenie
{
    /// Terén ako štvorstrom: blízko oka malé štvorce s hustou sieťou, ďaleko veľké s riedkou. Výšky číta grafika z textúry, preto má celý svet jednu sieť.
    public class KresliTeren
    {
        const int Mriezka = 32, Najviac = 1000, Naraz = 250, Horna = 8; const float List = 8, Pol = 1024; // najmenší štvorec 8 m, najväčší 2048 m
        readonly Krajina svet; readonly Material mat; readonly Mesh siet; readonly Matrix4x4[] m = new Matrix4x4[Najviac]; readonly Texture2D kolaje; readonly Vector2[][] rozsah = new Vector2[Horna + 1][]; int n; Pohlad o; RenderParams rp;
        static readonly int STRED = Shader.PropertyToID("_KolajeStred"); public int Stvorcov => n;

        public KresliTeren(Zdroje z, Krajina svet)
        {
            this.svet = svet; mat = new Material(z.Teren) { enableInstancing = true }; siet = Siet(); rp = new RenderParams(mat) { receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off, worldBounds = new Bounds(Vector3.zero, Vector3.one * 8000) };
            var t = svet.Teren; const int S = Teren.S; Texture2D T(TextureFormat f, bool mipy, Array d) { var x = new Texture2D(S, S, f, mipy, true) { wrapMode = TextureWrapMode.Clamp, filterMode = mipy ? FilterMode.Trilinear : FilterMode.Point, anisoLevel = 1 }; if (d is ushort[] u) x.SetPixelData(u, 0); else x.SetPixelData((byte[])d, 0); x.Apply(mipy, true); return x; }
            Shader.SetGlobalTexture("_Vysky", T(TextureFormat.RG16, false, t.Vyska)); Shader.SetGlobalTexture("_Povrch", T(TextureFormat.RGBA32, true, t.Povrchy)); Shader.SetGlobalTexture("_Normaly", T(TextureFormat.RGBA32, true, Normaly(t))); Shader.SetGlobalFloat("_Y0", (float)t.Y0); Shader.SetGlobalTexture("_Mat", z.Povrchy);
            kolaje = new Texture2D(Kolaje.N, Kolaje.N, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }; Shader.SetGlobalTexture("_KolajeT", kolaje);
            int k = 256; var r = new Vector2[k * k]; Parallel.For(0, k, j => { for (int i = 0; i < k; i++) { int lo = 65535, hi = 0; for (int b = 0; b <= 8; b++) for (int a = 0; a <= 8; a++) { int h = t.Vyska[(j * 8 + b) * S + i * 8 + a]; lo = Math.Min(lo, h); hi = Math.Max(hi, h); } r[j * k + i] = new Vector2((float)t.Y0 + lo / 256f - 1, (float)t.Y0 + hi / 256f + 1); } }); rozsah[0] = r;
            for (int l = 1; l <= Horna; l++) { int w = k / 2; var q = new Vector2[w * w]; for (int j = 0; j < w; j++) for (int i = 0; i < w; i++) { Vector2 a = r[j * 2 * k + i * 2], b = r[j * 2 * k + i * 2 + 1], c = r[(j * 2 + 1) * k + i * 2], d = r[(j * 2 + 1) * k + i * 2 + 1]; q[j * w + i] = new Vector2(Mathf.Min(Mathf.Min(a.x, b.x), Mathf.Min(c.x, d.x)), Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y))); } rozsah[l] = r = q; k = w; }
        }
        static byte[] Normaly(Teren t)
        { // sklon x, z, slnko a les
            const int S = Teren.S; var o = new byte[S * S * 4]; Parallel.For(0, S, j =>
            {
                int a = Math.Max(0, j - 1) * S, b = Math.Min(S - 1, j + 1) * S; for (int i = 0; i < S; i++)
                {
                    int k = j * S + i, l = Math.Max(0, i - 1), p = Math.Min(S - 1, i + 1); float dx = (t.Vyska[j * S + p] - t.Vyska[j * S + l]) / 512f, dz = (t.Vyska[b + i] - t.Vyska[a + i]) / 512f, d = 1 / Mathf.Sqrt(dx * dx + dz * dz + 1);
                    o[k * 4] = (byte)((.5f - dx * d * .5f) * 255 + .5f); o[k * 4 + 1] = (byte)((.5f - dz * d * .5f) * 255 + .5f); o[k * 4 + 2] = t.Slnko[k]; o[k * 4 + 3] = t.Les[k];
                }
            }); return o;
        }
        static Mesh Siet()
        { // po okraji visí sukňa (y = 1), ktorá zakryje škáry medzi štvorcami
            const int G = Mriezka, W = G + 1; var v = new Vector3[W * W + 8 * W]; var ix = new System.Collections.Generic.List<int>(); for (int j = 0; j < W; j++) for (int i = 0; i < W; i++) v[j * W + i] = new Vector3(i, 0, j);
            for (int j = 0; j < G; j++) for (int i = 0; i < G; i++) { int a = j * W + i; if (((i + j) & 1) == 0) ix.AddRange(new[] { a, a + 1, a + W, a + 1, a + W + 1, a + W }); else ix.AddRange(new[] { a, a + 1, a + W + 1, a, a + W + 1, a + W }); }
            int k = W * W; for (int s = 0; s < 4; s++) { for (int i = 0; i < W; i++) { var p = s switch { 0 => new Vector3(i, 0, 0), 1 => new Vector3(i, 0, G), 2 => new Vector3(0, 0, i), _ => new Vector3(G, 0, i) }; v[k + i * 2] = p; v[k + i * 2 + 1] = p + Vector3.up; if (i > 0) { int a = k + i * 2; ix.AddRange(new[] { a - 2, a, a - 1, a, a + 1, a - 1, a - 2, a - 1, a, a, a - 1, a + 1 }); } } k += W * 2; }
            var m = new Mesh { name = "teren" }; m.SetVertices(v); m.SetTriangles(ix, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 8000); m.UploadMeshData(true); return m;
        }
        static float Dosah(int l) => l >= Horna - 1 ? 1e9f : 20 * Kvalita.Jemnost * (1 << l);
        void Vyber(int l, int i, int j)
        {
            float s = List * (1 << l), x = i * s - Pol, z = j * s - Pol; var r = rozsah[l][j * (256 >> l) + i]; if (!o.Vidno(new Vector3(x, r.x, -z - s), new Vector3(x + s, r.y, -z))) return;
            float dx = Mathf.Max(0, Mathf.Max(x - (float)o.X, (float)o.X - x - s)), dz = Mathf.Max(0, Mathf.Max(z - (float)o.Z, (float)o.Z - z - s)); if (l > 0 && dx * dx + dz * dz + o.NadZemou * o.NadZemou < Dosah(l - 1) * Dosah(l - 1)) { for (int q = 0; q < 4; q++) Vyber(l - 1, i * 2 + (q & 1), j * 2 + (q >> 1)); return; }
            if (n >= Najviac) return; var t = Matrix4x4.identity; t.m00 = t.m22 = s; t.m03 = x; t.m23 = -z; m[n++] = t;
        }
        public void Kresli(Pohlad oko)
        {
            o = oko; n = 0; Vyber(Horna, 0, 0); var k = svet.Kolaje; if (k.Zmena) { k.Zmena = false; kolaje.SetPixelData(k.Obraz, 0); kolaje.Apply(false, false); } Shader.SetGlobalVector(STRED, new Vector4((float)k.X, (float)k.Z, 0, Kvalita.Jemnost));
            for (int i = 0; i < n; i += Naraz) Graphics.RenderMeshInstanced(rp, siet, 0, m, Math.Min(Naraz, n - i), i);
        }
    }
}