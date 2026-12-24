using UnityEngine;
using UnityEngine.Rendering;

namespace Dolina.Kreslenie
{
    /// Veľa kusov toho istého modelu v jednom kreslení. Kusy mimo obrazu sa vynechajú.
    public class Davka
    {
        const int Naraz = 250; static readonly int UDAJ = Shader.PropertyToID("_Udaj");
        readonly Mesh tvar; readonly Matrix4x4[] m; readonly Vector4[] udaj, gula; readonly Matrix4x4[] vidno; readonly Vector4[] uv = new Vector4[Naraz]; readonly MaterialPropertyBlock[] bloky; RenderParams rp; readonly Vector3 stred; readonly float polomer;
        public int N; public int Kapacita => m.Length;
        public Davka(Mesh tvar, Material mat, int kapacita)
        {
            this.tvar = tvar; m = new Matrix4x4[kapacita]; vidno = new Matrix4x4[Naraz]; udaj = new Vector4[kapacita]; gula = new Vector4[kapacita]; bloky = new MaterialPropertyBlock[(kapacita + Naraz - 1) / Naraz]; for (int i = 0; i < bloky.Length; i++) bloky[i] = new MaterialPropertyBlock();
            mat.enableInstancing = true; stred = tvar.bounds.center; polomer = tvar.bounds.extents.magnitude; rp = new RenderParams(mat) { receiveShadows = true, shadowCastingMode = ShadowCastingMode.Off, worldBounds = new Bounds(Vector3.zero, Vector3.one * 8000) };
        }
        /// svetlo: ako veľmi tam svieti slnko, odtien: 0 zelený, 1 jesenný
        public bool Pridaj(in Matrix4x4 t, float svetlo, float odtien)
        {
            if (N >= m.Length) return false; m[N] = t; udaj[N] = new Vector4(svetlo, odtien); Vector4 c = t.MultiplyPoint3x4(stred); float a = ((Vector3)t.GetColumn(0)).sqrMagnitude, b = ((Vector3)t.GetColumn(1)).sqrMagnitude, d = ((Vector3)t.GetColumn(2)).sqrMagnitude; c.w = polomer * Mathf.Sqrt(Mathf.Max(a, Mathf.Max(b, d))); gula[N++] = c; return true;
        }
        /// roviny: Pohlad.Roviny; dosah: ďalej od oka sa nekreslí
        public void Kresli(Vector4[] roviny, Vector3 oko, float dosah)
        {
            int n = 0, b = 0; for (int i = 0; i < N; i++)
            {
                var g = gula[i]; float dx = g.x - oko.x, dz = g.z - oko.z, r = dosah + g.w; bool von = dx * dx + dz * dz > r * r; for (int q = 0; q < roviny.Length && !von; q++) { var p = roviny[q]; von = p.x * g.x + p.y * g.y + p.z * g.z + p.w < -g.w; } if (von) continue;
                vidno[n] = m[i]; uv[n++] = udaj[i]; if (n == Naraz) { Posli(b++, n); n = 0; }
            }
            if (n > 0) Posli(b, n);
        }
        void Posli(int b, int n) { bloky[b].SetVectorArray(UDAJ, uv); rp.matProps = bloky[b]; Graphics.RenderMeshInstanced(rp, tvar, 0, vidno, n); }
    }
}