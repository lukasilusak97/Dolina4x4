using System;
using System.Collections.Generic;
using Dolina.Svet;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dolina.Kreslenie
{
    /// Les, kríky, balvany, kmene a skalné steny. Stromy blízko sú celé modely, ďalej ich strieda obdĺžnik s odfoteným modelom.
    public class Priroda
    {
        readonly Krajina svet; readonly Davka[] listy = new Davka[3], kmene = new Davka[3], skaly = new Davka[3]; readonly Davka kriky, balvany, hrube, lezia; double lx = 1e9, lz = 1e9; const float Zmiznutie = 8, Presnych = 26;
        [Serializable] class Bloky { public Blok[] bloky; [Serializable] public class Blok { public int vzor; public float svetlo; public float[] m; } }

        public Priroda(Zdroje z, Krajina svet, Transform rodic)
        {
            this.svet = svet; var M = z.Model("priroda"); Texture2D list = z.Obrazok("listy"), drevo = z.Obrazok("drevo");
            Material Mat(string slovo, Texture2D t, float vietor, float dosah, bool obojstranne = false) { var m = new Material(z.Priroda); if (slovo != null) m.EnableKeyword(slovo); if (t) m.SetTexture("_Obr", t); m.SetFloat("_Vietor", vietor); m.SetFloat("_Dosah", dosah); m.SetFloat("_Strany", obojstranne ? 0 : 2); return m; }
            Material mList = Mat("_LIST", list, 1, Kvalita.Stromy, true), mDrevo = Mat(null, drevo, 0, Kvalita.Stromy), mBalvan = Mat("_KAMEN", null, 0, Kvalita.Balvany), mStena = Mat("_STENA", null, 0, 1400); var mena = new[] { "smrek", "osika", "suchar" }; var kolko = new[] { 400, 240, 60 };
            for (int i = 0; i < 3; i++) { listy[i] = new Davka(M.Podla(mena[i] + "_listy"), mList, kolko[i]); kmene[i] = new Davka(M.Podla(mena[i] + "_kmen"), mDrevo, kolko[i]); }
            kriky = new Davka(M.Podla("krik"), Mat("_LIST", list, 2, Kvalita.Kriky, true), 560); balvany = new Davka(M.Podla("balvan"), mBalvan, 260); hrube = new Davka(M.Podla("balvan_hruby"), mBalvan, 900); lezia = new Davka(M.Podla("kmen_lezi"), Mat(null, drevo, 0, Kvalita.Kmene), 90);
            var ta = Resources.Load<TextAsset>("skaly"); var b = JsonUtility.FromJson<Bloky>(ta.text).bloky; Resources.UnloadAsset(ta); for (int i = 0; i < 3; i++) skaly[i] = new Davka(M.Podla("skala" + i), mStena, b.Length);
            foreach (var s in b) { var t = new Matrix4x4(); for (int c = 0; c < 4; c++) for (int r = 0; r < 4; r++) t[r, c] = s.m[c * 4 + r] * ((r == 2) != (c == 2) ? -1 : 1); skaly[s.vzor].Pridaj(t, s.svetlo, 0); }
            Vzdialene(z, rodic);
        }

        /// Vzdialený les: jedna sieť na štvorec 256 m, každý strom sú štyri vrcholy, ktoré k oku natočí shader.
        void Vzdialene(Zdroje z, Transform rodic)
        {
            var mat = new Material(z.Les); mat.SetTexture("_Obr", z.Obrazok("les")); Shader.SetGlobalFloat("_Blizko", Kvalita.Stromy); var S = svet.Stromy;
            for (int J = 0; J < 8; J++) for (int I = 0; I < 8; I++)
            {
                var P = new List<Vector3>(); var R = new List<Vector4>(); var Q = new List<Vector2>(); var ix = new List<int>(); Vector3 lo = Vector3.one * 1e9f, hi = -lo;
                for (int c = 0; c < 4; c++) { int d = (J * 2 + (c >> 1)) * 16 + I * 2 + (c & 1); for (int i = S.Od[d]; i < S.Od[d + 1]; i++) { if (S.Druh[i] > Rastlina.Suchar) continue; var p = Prevod.P(S.X[i], S.Y[i] - .15, S.Z[i]); int a = P.Count; lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p + Vector3.up * S.H[i]); for (int q = 0; q < 4; q++) { P.Add(p); R.Add(new Vector4(q & 1, q >> 1, S.H[i], (int)S.Druh[i])); Q.Add(new Vector2(S.R[i] / 6.29f, S.Svetlo[i])); } ix.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); } }
                if (P.Count == 0) continue; var m = new Mesh { name = "les", indexFormat = P.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(P); m.SetUVs(0, R); m.SetUVs(1, Q); m.SetTriangles(ix, 0, false); m.bounds = new Bounds((lo + hi) / 2, hi - lo + Vector3.one * 12); m.UploadMeshData(true); Stoji("les " + I + " " + J, m, mat, rodic);
            }
        }
        /// Nehybná vec v scéne, ktorá nevrhá tieň.
        public static MeshRenderer Stoji(string meno, Mesh m, Material mat, Transform rodic) { var g = new GameObject(meno); g.transform.SetParent(rodic, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return r; }

        void Rozloz(double x, double z)
        {
            if (Math.Abs(x - lx) < 3 && Math.Abs(z - lz) < 3) return; lx = x; lz = z; for (int i = 0; i < 3; i++) listy[i].N = kmene[i].N = 0; kriky.N = balvany.N = hrube.N = lezia.N = 0; var S = svet.Stromy;
            S.Okolo(x, z, Math.Max(Kvalita.Balvany, Kvalita.Kmene) + 8, (i, d) =>
            {
                float h = S.H[i], r = S.R[i], l = S.Svetlo[i], o = r * 5.3f / 6.29f % 1; switch (S.Druh[i])
                {
                    case Rastlina.Smrek: case Rastlina.Osika: case Rastlina.Suchar: { if (d > Kvalita.Stromy + 5) return; int k = (int)S.Druh[i]; if (k == 0) o *= .22f; var t = Matrix4x4.TRS(Prevod.P(S.X[i], S.Y[i] - .1, S.Z[i]), Prevod.Xyz(0, r, Math.Sin(r * 9) * .03), Vector3.one * h); listy[k].Pridaj(t, l, o); kmene[k].Pridaj(t, l, o); break; }
                    case Rastlina.Krik: if (d < Kvalita.Kriky + 5) kriky.Pridaj(Matrix4x4.TRS(Prevod.P(S.X[i], S.Y[i] - .1, S.Z[i]), Prevod.Y(r), Vector3.one * h), l, o); break;
                    case Rastlina.Kmen: { if (d > Kvalita.Kmene + 5) return; S.Lezi(svet.Teren, i, out double y, out double sk); lezia.Pridaj(Matrix4x4.TRS(Prevod.P(S.X[i], y, S.Z[i]), Prevod.Y(r) * Prevod.Z(sk), new Vector3(h / 6, h / 6 * 1.35f, h / 6 * 1.35f)), l, o); break; }
                    default: if (d > Kvalita.Balvany + 5) return; (d < Presnych && balvany.N < balvany.Kapacita ? balvany : hrube).Pridaj(Matrix4x4.TRS(Prevod.P(S.X[i], S.Y[i] + h * (S.Druh[i] == Rastlina.Balvan ? .08 : 0) - (S.Druh[i] == Rastlina.Balvan ? 0 : .1), S.Z[i]), S.Druh[i] == Rastlina.Balvan ? Prevod.Xyz(Math.Sin(r * 7) * .5, r, Math.Cos(r * 5) * .5) : Prevod.Y(r), S.Druh[i] == Rastlina.Balvan ? new Vector3(h * (.8f + .4f * Mathf.Sin(r)), h * (.7f + .25f * Mathf.Cos(r * 3)), h) : Vector3.one * h), l, o); break;
                }
            });
        }
        public void Kresli(Pohlad o)
        {
            Rozloz(o.X, o.Z); for (int i = 0; i < 3; i++) { listy[i].Kresli(o.Roviny, o.Oko, Kvalita.Stromy); kmene[i].Kresli(o.Roviny, o.Oko, Kvalita.Stromy); skaly[i].Kresli(o.Roviny, o.Oko, 1200); }
            kriky.Kresli(o.Roviny, o.Oko, Kvalita.Kriky); balvany.Kresli(o.Roviny, o.Oko, Kvalita.Balvany); hrube.Kresli(o.Roviny, o.Oko, Kvalita.Balvany); lezia.Kresli(o.Roviny, o.Oko, Kvalita.Kmene);
        }
    }
}