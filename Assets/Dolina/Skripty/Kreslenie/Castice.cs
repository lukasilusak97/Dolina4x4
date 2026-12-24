using System;
using System.Runtime.InteropServices;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dolina.Kreslenie
{
    /// Častice celého sveta v jednej sieti. Do siete sa zapíše len vznik častice, let počíta shader, preto aj stovky kvapiek nestoja procesor nič.
    public class Castice
    {
        public enum Druh { Hrudka, Kvapka, Hmla, Prach, Dym }
        [StructLayout(LayoutKind.Sequential)] struct Vrchol { public Vector3 P, V; public Color32 F; public Vector4 D; }
        const int N = 1400; static readonly MeshUpdateFlags Bez = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
        readonly Vrchol[] v = new Vrchol[N * 4]; readonly Mesh m = new() { name = "častice" }; readonly RenderParams rp; readonly SubMeshDescriptor[] casti = new SubMeshDescriptor[2]; readonly System.Random nah = new(3); int dalsi, novych; float cas, koniec = -1;
        public Castice(Zdroje z)
        {
            m.MarkDynamic(); m.SetVertexBufferParams(N * 4, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4));
            var ix = new ushort[N * 6]; for (int i = 0; i < N; i++) { int a = i * 4, k = i * 6; ix[k] = ix[k + 3] = (ushort)a; ix[k + 1] = (ushort)(a + 1); ix[k + 2] = ix[k + 4] = (ushort)(a + 2); ix[k + 5] = (ushort)(a + 3); } m.SetIndexBufferParams(ix.Length, IndexFormat.UInt16); m.SetIndexBufferData(ix, 0, 0, ix.Length, Bez);
            for (int i = 0; i < v.Length; i++) v[i].D = new Vector4(-99, 1, 0, i & 3); m.SetVertexBufferData(v, 0, 0, v.Length, 0, Bez); rp = new RenderParams(new Material(z.Castice)) { shadowCastingMode = ShadowCastingMode.Off, worldBounds = new Bounds(Vector3.zero, Vector3.one * 5000) };
        }
        /// náhodné číslo od a do b
        public double U(double a, double b) => a + (b - a) * nah.NextDouble();
        /// celý počet, ktorého priemer je k
        public int Kolko(double k) { int n = (int)k; return n + (nah.NextDouble() < k - n ? 1 : 0); }
        public void Pridaj(Druh druh, double3 p, double3 rych, double velkost, double zivot, Color farba)
        {
            var q = new Vrchol { P = Prevod.Web(p), V = Prevod.Web(rych), F = farba.gamma, D = new Vector4(cas, (float)zivot, (float)velkost, (int)druh * 4) }; for (int i = 0; i < 4; i++) { v[dalsi * 4 + i] = q; q.D.w += 1; } dalsi = (dalsi + 1) % N; novych = Math.Min(N, novych + 1); koniec = Mathf.Max(koniec, cas + (float)zivot);
        }
        /// cas: ten istý, ktorý majú shadery v _Cas pri vykreslení tejto snímky
        public void Zacni(float cas) => this.cas = cas;
        public void Kresli()
        {
            if (Vykreslenie.Naprazdno || cas > koniec) return; if (novych > 0) { int od = dalsi - novych; if (od < 0) { m.SetVertexBufferData(v, (od + N) * 4, (od + N) * 4, -od * 4, 0, Bez); od = 0; } if (dalsi > od) m.SetVertexBufferData(v, od * 4, od * 4, (dalsi - od) * 4, 0, Bez); novych = 0; }
            casti[0] = new SubMeshDescriptor(dalsi * 6, (N - dalsi) * 6); casti[1] = new SubMeshDescriptor(0, dalsi * 6); m.SetSubMeshes(casti, Bez & ~MeshUpdateFlags.DontNotifyMeshUsers); // bez oznámenia by zostavená hra o druhej časti nevedela
            Graphics.RenderMesh(rp, m, 0, Matrix4x4.identity); if (dalsi > 0) Graphics.RenderMesh(rp, m, 1, Matrix4x4.identity); // staršie sa kreslia skôr
        }
    }
}
