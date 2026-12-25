using System;
using System.Collections.Generic;
using System.Globalization;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dolina.Kreslenie
{
    /// Svetlá jedného auta: ako žiaria sklá, žiara okolo nich a kužele na okolí. Kde svetlá sú, vie model (uzly lampa_druh_polomer_číslo).
    /// Druhy svetiel v modeli: 1 stretávacie, 2 diaľkové, 3 zadné, 4 spiatočka, 5 smerovky, 6 a 7 vnútro svetlometov, 8 maják, 9 rampa, 10 vnútro rampy.
    public class SvetlaAuta : IDisposable
    {
        class Lampa { public int Druh; public double3 P; public double R; }
        const int Najviac = 24; const double Otacky = 6.6; // maják, rad/s
        readonly List<Lampa> lampy = new(); readonly Vector4[] lp = new Vector4[Najviac], ls = new Vector4[Najviac], lf = new Vector4[Najviac]; public readonly Vector4[] Sklo = new Vector4[32]; readonly bool zvlastDialkove; double cas; readonly Material mat; readonly MaterialPropertyBlock blok = new(); static Mesh stvorce;
        static readonly int LP = Shader.PropertyToID("_LampP"), LS = Shader.PropertyToID("_LampS"), LF = Shader.PropertyToID("_LampF");
        static readonly Color Teple = new(1, .84f, .58f), Biele = new(1, .93f, .80f), Studene = new(.93f, .97f, 1), Cervene = new(1, .03f, .01f), Oranzove = new(1, .36f, .02f);

        public SvetlaAuta(Zdroje z, Model m)
        {
            foreach (var u in m.Uzly) { if (!u.name.StartsWith("lampa_") || lampy.Count == Najviac || !u.parent.gameObject.activeSelf) continue; // svetlo na časti, ktorá nie je namontovaná
                var c = u.name.Split('_'); var p = u.localPosition; lampy.Add(new Lampa { Druh = int.Parse(c[1]), R = int.Parse(c[2], CultureInfo.InvariantCulture) / 1000.0, P = new(p.x, p.y, -p.z) }); }
            zvlastDialkove = lampy.Exists(l => l.Druh == 2); mat = new Material(z.Ziara); if (stvorce) return; var v = new List<Vector3>(); var ix = new List<int>(); for (int i = 0; i < Najviac; i++) { int a = v.Count; v.Add(new(-1, -1, i)); v.Add(new(1, -1, i)); v.Add(new(1, 1, i)); v.Add(new(-1, 1, i)); ix.AddRange(new[] { a, a + 1, a + 2, a, a + 2, a + 3 }); } stvorce = new Mesh { name = "žiara" }; stvorce.SetVertices(v); stvorce.SetTriangles(ix, 0);
        }
        public void Dispose() { if (Application.isPlaying) UnityEngine.Object.Destroy(mat); else UnityEngine.Object.DestroyImmediate(mat); }

        /// r: osvetľovať okolie, null pri vzdialenom aute; oko: kamera vo webe
        public void Kresli(double dt, Svetlo s, bool brzdi, bool cuva, double3 p, double4 q, double3 oko, Reflektory r)
        {
            cas = (cas + dt) % (2 * Math.PI / Otacky * 1000); bool st = (s & Svetlo.Stretavacie) != 0, di = (s & Svetlo.Dialkove) != 0, ra = (s & Svetlo.Rampa) != 0, ma = (s & Svetlo.Majak) != 0, obrys = st || di; float bl = (s & Svetlo.Vystrazne) != 0 ? Mathf.Clamp01((float)(math.abs(cas * 1.45 % 1 - .5) - .24) * 14) : 0; // žiarovka smerovky nabieha a zhasína mäkko
            double u = cas * Otacky; var os = V.Rot(q, new double3(Math.Cos(u), 0, Math.Sin(u))); double3 vpred = V.Rot(q, new double3(1, 0, 0)), nadol = V.Rot(q, new double3(.9994, -.035, 0)), naZem = V.Rot(q, new double3(.985, -.17, 0));
            Vector4 G(Color c, float k) => new(c.r * k, c.g * k, c.b * k); float zad = brzdi ? 1.7f : obrys ? .6f : 0;
            Sklo[1] = G(Teple, (st ? 9 : 0) + (di && !zvlastDialkove ? 9 : 0)); Sklo[2] = G(Biele, di ? 13 : 0); Sklo[3] = G(Cervene, zad); Sklo[4] = G(Biele, cuva ? 2.4f : 0); Sklo[5] = G(Oranzove, bl * 2.6f); Sklo[6] = G(Teple, st || di && !zvlastDialkove ? .75f : 0); Sklo[7] = G(Biele, di ? .9f : 0); Sklo[9] = G(Studene, ra ? 11 : 0); Sklo[10] = G(Studene, ra ? .7f : 0);
            var koOku = oko - p; koOku.y = 0; double zablesk = Math.Pow(Math.Abs(math.dot(V.Norm(koOku), os)), 14); Sklo[8] = G(Oranzove, ma ? .22f + 3.4f * (float)zablesk : 0); // šošovka zasvieti naplno, keď zrkadlo mieri na nás

            Array.Clear(lf, 0, Najviac); bool nieco = false; double3 sl = 0, sd = 0, sr = 0, sz = 0, sc = 0, sm = 0; int nl = 0, nd = 0, nr = 0, nz = 0, nc = 0, nm = 0;
            for (int i = 0; i < lampy.Count; i++)
            {
                var l = lampy[i]; var w = p + V.Rot(q, l.P); Color c = Biele; float k = 0; double3 smer = vpred; float uz = 3;
                switch (l.Druh)
                {
                    case 1: sl += w; nl++; c = Teple; k = st ? .85f : 0; if (di && !zvlastDialkove) k = 1.7f; uz = 5; break;
                    case 2: sd += w; nd++; k = di ? 1.7f : 0; uz = 7; break;
                    case 3: sz += w; nz++; c = Cervene; k = brzdi ? .8f : obrys ? .3f : 0; smer = -vpred; uz = 1.5f; break;
                    case 4: sc += w; nc++; k = cuva ? .5f : 0; smer = -vpred; break;
                    case 5: c = Oranzove; k = bl * .8f; smer = l.P.x > 0 ? vpred : -vpred; uz = 1; break;
                    case 8: sm += w; nm++; c = Oranzove; k = ma ? .12f + 1.5f * (float)zablesk : 0; uz = 0; break;
                    case 9: sr += w; nr++; c = Studene; k = ra ? .9f : 0; uz = 2.5f; break;
                }
                if (k <= 0) continue; nieco = true; lp[i] = Prevod.Web(w, Math.Min(l.R, .12)); ls[i] = Prevod.Web(smer, uz); lf[i] = G(c, k);
            }
            if (nieco && !Vykreslenie.Naprazdno) { blok.SetVectorArray(LP, lp); blok.SetVectorArray(LS, ls); blok.SetVectorArray(LF, lf); Graphics.RenderMesh(new RenderParams(mat) { matProps = blok, worldBounds = new Bounds(Prevod.P(p), Vector3.one * 24), shadowCastingMode = ShadowCastingMode.Off }, stvorce, 0, Matrix4x4.identity); }
            if (r == null) return; if (nd == 0) { sd = sl; nd = nl; }
            if (st && nl > 0) { var o = V.Rot(q, new double3(0, 0, .55)); sl /= nl; r.Pridaj(Reflektory.Druh.Stretavacie, sl - o, 55, nadol, Teple, 75); r.Pridaj(Reflektory.Druh.Stretavacie, sl + o, 55, nadol, Teple, 75); }
            if (di && nd > 0) r.Pridaj(Reflektory.Druh.Dialkove, sd / nd, 150, vpred, Biele, 700); if (ra && nr > 0) r.Pridaj(Reflektory.Druh.Rampa, sr / nr, 45, naZem, Studene, 130); if (ma && nm > 0) r.Pridaj(Reflektory.Druh.Majak, sm / nm + new double3(0, .1, 0), 32, os, Oranzove, 42);
            if (zad > 0 && nz > 0) r.Pridaj(Reflektory.Druh.Zadne, sz / nz - vpred * .1, 9, -vpred, Cervene, brzdi ? 5 : 1.6f); if (cuva && nc > 0) r.Pridaj(Reflektory.Druh.Zadne, sc / nc - vpred * .1, 16, -vpred, Biele, 9);
        }
    }
}
