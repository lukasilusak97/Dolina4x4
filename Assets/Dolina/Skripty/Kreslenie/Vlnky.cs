using System;
using Unity.Mathematics;
using UnityEngine;

namespace Dolina.Kreslenie
{
    /// Vlny a pena za kolesami: malá simulácia hladiny v okne 25,6 m okolo auta, bod má 20 cm. Rovnaká ako vo webovej verzii.
    public class Vlnky
    {
        const int N = 128, M = N - 1; const double C = .2; const float Krok1 = 1 / 60f;
        readonly float[] h = new float[N * N], v = new float[N * N], pena = new float[N * N]; readonly ushort[] u = new ushort[N * N * 2]; readonly Texture2D t; int cx = 1 << 29, cz = 1 << 29; double x, z; float zije, zvysok;
        static readonly int RIP = Shader.PropertyToID("_Rip"), TEX = Shader.PropertyToID("_RipT");
        public Vlnky() { t = new Texture2D(N, N, TextureFormat.RGHalf, false, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear }; t.SetPixelData(u, 0); t.Apply(false); Shader.SetGlobalTexture(TEX, t); Shader.SetGlobalVector(RIP, Vector4.zero); }
        public float Vyska => zije > 0 ? Mathf.Max(h) : 0;
        public void Stred(double px, double pz)
        {
            int nx = (int)Math.Floor(px / C), nz = (int)Math.Floor(pz / C); x = px; z = pz; if (nx == cx && nz == cz) return;
            if (Math.Abs(nx - cx) >= N || Math.Abs(nz - cz) >= N) { Array.Clear(h, 0, N * N); Array.Clear(v, 0, N * N); Array.Clear(pena, 0, N * N); }
            else { for (int i = Math.Min(nx, cx); i < Math.Max(nx, cx); i++) for (int j = 0; j < N; j++) Zmaz(j * N + (i + 64 & M)); for (int j = Math.Min(nz, cz); j < Math.Max(nz, cz); j++) for (int i = 0; i < N; i++) Zmaz((j + 64 & M) * N + i); }
            cx = nx; cz = nz;
        }
        void Zmaz(int k) => h[k] = v[k] = pena[k] = 0;
        /// Zatlačí na hladinu: sila je zvislá rýchlosť v strede kruhu s polomerom r.
        public void Pridaj(double px, double pz, double r, double sila, double p)
        {
            if (Math.Max(Math.Abs(px - x), Math.Abs(pz - z)) > 12) return; zije = 5; for (int j = (int)Math.Floor((pz - r) / C); j <= (pz + r) / C; j++) for (int i = (int)Math.Floor((px - r) / C); i <= (px + r) / C; i++)
            { double ex = (i + .5) * C - px, ez = (j + .5) * C - pz, d = (ex * ex + ez * ez) / (r * r); if (d >= 1) continue; float w = (float)((1 - d) * (1 - d)); int k = (j & M) * N + (i & M); v[k] = Mathf.Clamp(v[k] + (float)sila * w, -2.2f, 2.2f); pena[k] = Mathf.Min(1, pena[k] + (float)p * w); }
        }
        public void Krok(float dt)
        {
            Shader.SetGlobalVector(RIP, new Vector4((float)x, (float)z, zije > 0 ? 1 : 0)); if (zije <= 0) return; zije -= dt; zvysok = Mathf.Min(zvysok + dt, .05f); const float k2 = (float)(2.3 / C * (2.3 / C) / 60); // vlny idú 2,3 m/s
            while (zvysok >= Krok1)
            {
                zvysok -= Krok1; for (int j = 0; j < N; j++) { int p = j * N, a = (j - 1 & M) * N, b = (j + 1 & M) * N; for (int i = 0; i < N; i++) { int q = p + i; float s = h[q]; v[q] = (v[q] + (h[a + i] + h[b + i] + h[p + (i - 1 & M)] + h[p + (i + 1 & M)] - 4 * s) * k2 - s * .035f) * .985f; } }
                for (int q = 0; q < N * N; q++) { h[q] = (h[q] + v[q] * Krok1) * .996f; pena[q] *= .987f; }
            }
            if (zije <= 0) { Array.Clear(h, 0, N * N); Array.Clear(v, 0, N * N); Array.Clear(pena, 0, N * N); } for (int q = 0; q < N * N; q++) { u[q * 2] = (ushort)math.f32tof16(h[q]); u[q * 2 + 1] = (ushort)math.f32tof16(pena[q]); } t.SetPixelData(u, 0); t.Apply(false);
        }
    }
}
