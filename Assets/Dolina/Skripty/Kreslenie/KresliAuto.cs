using System;
using System.Collections.Generic;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dolina.Kreslenie
{
    /// Nakreslí jedno auto podľa fyziky. Každé rameno, tlmič, kĺb a tyč je na skutočnom mieste, nič sa neanimuje naslepo.
    public class KresliAuto : IDisposable
    {
        const double Prevod1 = 37.0 / 9, Priebezna = .12; const int Zavitov = 64, Hran = 5; // Prevod1: rozvodovka nápravy, Priebezna: výška hriadeľa cez skriňu
        readonly Vodic v; readonly Auto auto; readonly Podvozok D; readonly double K; readonly Model model; readonly Dictionary<string, Transform> uzly = new(); readonly Dictionary<Transform, Quaternion> pokoj = new(); readonly List<Material> maty = new(); public readonly Spina Spina;
        readonly MeshRenderer[] pneu; readonly MaterialPropertyBlock blok = new(); readonly float[] odtlacok = new float[75]; readonly double[] vnut, stabilUhol; readonly Mesh zavit; readonly MaterialPropertyBlock[] pruziny; RenderParams rpPruz; readonly Material mPruz; readonly Vector4[] pruz = new Vector4[4]; static readonly Vector4[] SkloStaleho = Stale();
        static readonly int ZEM = Shader.PropertyToID("_Zem"), KP = Shader.PropertyToID("_KolP"), KX = Shader.PropertyToID("_KolX"), KY = Shader.PropertyToID("_KolY"), KZ = Shader.PropertyToID("_KolZ"), PRUZ = Shader.PropertyToID("_Pruz"), ZIARA = Shader.PropertyToID("_Ziara"), VNUTRI = Shader.PropertyToID("_Vnutri"), KAB = Shader.PropertyToID("_Kab"), KABA = Shader.PropertyToID("_KabA"), KABB = Shader.PropertyToID("_KabB"), KABS = Shader.PropertyToID("_KabS"), STARY = Shader.PropertyToID("_Stary");
        readonly Vykreslenie obraz; public readonly SvetlaAuta Svetla; public readonly Stierace Stierace; readonly Stopa stopa; readonly Material sklo; public readonly double3 Oko; // Oko: hlava vodiča v súradniciach rámu
        /// Pre dym: podiel najvyšších otáčok a záťaž motora od 0 do 1. Hybe: false, keď hra stojí a kolesá nemajú čo striekať. Zdnu: kamera je v kabíne.
        public double Otacky, Zataz; public bool Hybe = true, Zdnu;
        /// Obsadene: niekto sedí v kabíne, prístroje majú prúd aj pri zhasnutom motore.
        public readonly Pristroje Pristroje; public bool Obsadene; readonly List<MeshRenderer> kabina = new(), drobnosti = new(); const double Kabinu = 45, Drobnosti = 9; // z akej diaľky ešte vidno vnútro a ručičky
        const float Lahky = 13; bool daleko; readonly List<(MeshFilter, Mesh, Mesh)> siete = new(); // od tejto vzdialenosti sa kreslia siete s menej trojuholníkmi
        static void Vidno(List<MeshRenderer> l, bool a) { if (l.Count > 0 && l[0].enabled != a) foreach (var r in l) r.enabled = a; }
        // Vnútro kabíny ostáva bez blata: škatuľa podľa okien v súradniciach rámu a rovina čelného skla.
        readonly Vector4 kabA, kabB, kabS; readonly Vector4[] kab = new Vector4[3];
        (Vector4, Vector4, Vector4) Kabina()
        {
            var a = Vector3.one * 99; var b = -a; foreach (var s in model.Siete) { if (s.Typ != "sklo") continue; var p = s.Tvar.vertices; var c = s.Tvar.colors; for (int i = 0; i < p.Length; i++) if (c[i].g < .45f) { a = Vector3.Min(a, p[i]); b = Vector3.Max(b, p[i]); } } // svetlé sklá patria svetlometom
            var st = model.Uzol("stierac0"); var n = st.localRotation * Vector3.back; return (new Vector4(a.x + .03f, a.y - .65f * (float)K, a.z + .02f), new Vector4(st.localPosition.x + .03f, b.y + .02f, b.z - .02f), new Vector4(n.x, n.y, n.z, -Vector3.Dot(n, st.localPosition) + .02f));
        }
        static Vector4[] Stale() { var v = new Vector4[32]; v[11] = new Vector4(1, .88f, .66f) * 1.6f; v[12] = new Vector4(1, .74f, .42f) * .22f; return v; } // svetlá budov: lampy a okná

        /// Materiál pre auto alebo stavbu; obr je meno obrázka alebo nič.
        public static Material Telo(Zdroje z, string obr = "", bool vyrez = false) { var m = new Material(z.Telo); m.SetTexture("_Laky", z.Laky); m.SetTexture("_LakyN", z.LakyN); if (!string.IsNullOrEmpty(obr)) { m.EnableKeyword("_OBR"); m.SetTexture("_Obr", z.Obrazok(obr)); if (vyrez) m.EnableKeyword("_VYREZ"); } m.SetVectorArray("_Ziara", SkloStaleho); return m; }

        public KresliAuto(Vykreslenie o, Vodic vodic)
        {
            obraz = o; var z = o.Zdroje; var rodic = o.Koren;
            v = vodic; auto = v.Auto; D = auto.D; K = D.K; Spina = new Spina(D); model = UnityEngine.Object.Instantiate(z.Model(D.Id), rodic); foreach (var u in model.Uzly) { uzly[u.name] = u; pokoj[u] = u.localRotation; }
            var podla = new Dictionary<string, Material>(); pneu = new MeshRenderer[D.Kolies]; sklo = new Material(z.Sklo); maty.Add(sklo);
            mat = (typ, obr, vyrez) => { if (typ == "sklo") return sklo; string k = typ == "pneu" ? "pneu" : obr; if (podla.TryGetValue(k, out var m)) return m; podla[k] = m = Telo(z, typ == "pneu" ? "" : obr, vyrez); m.EnableKeyword("_BLATO"); m.SetFloat(STARY, typ == "pneu" ? 0 : D.Nakladiak ? 7.3f : 1); if (typ == "pneu") m.EnableKeyword("_PNEU"); maty.Add(m); return m; };
            foreach (var u in model.Uzly) if (u.name.StartsWith("cast_")) u.gameObject.SetActive(Namontovane(u.name)); foreach (var s in model.Siete)
            {
                if (s.Meno.StartsWith("cast_")) { bool je = Namontovane(s.Meno); s.Kresli.gameObject.SetActive(je); if (!je) continue; }
                if (s.Lahky != null) siete.Add((s.Kresli.GetComponent<MeshFilter>(), s.Tvar, s.Lahky)); s.Kresli.sharedMaterial = mat(s.Typ, s.Obr, s.Priehladne); s.Kresli.shadowCastingMode = s.Drobne || s.Typ == "sklo" ? ShadowCastingMode.Off : ShadowCastingMode.On;
                if (s.Typ == "pneu") { string n = s.Kresli.transform.parent.name; pneu[(n[6] - '0') * 2 + n[7] - '0'] = s.Kresli; }
            }
            mPruz = Telo(z); mPruz.EnableKeyword("_BLATO"); mPruz.EnableKeyword("_PRUZINA"); mPruz.SetColor("_Farba", PruzinaFarby[v.Zostava[Cast.Pruzenie]]); maty.Add(mPruz); zavit = Zavit(); pruziny = new MaterialPropertyBlock[D.Kolies]; for (int i = 0; i < pruziny.Length; i++) pruziny[i] = new(); rpPruz = new RenderParams(mPruz) { receiveShadows = true, shadowCastingMode = ShadowCastingMode.On };
            vnut = new double[D.Kolies]; stabilUhol = new double[D.Kolies]; balenia = z.Model("naklad"); Naloz(); Svetla = new SvetlaAuta(z, model); foreach (var s in model.Siete) if (s.Meno == "kabina") (s.Kresli.transform.parent.name == "ram" ? kabina : drobnosti).Add(s.Kresli); Pristroje = new Pristroje(v, uzly.ContainsKey, Otoc); Stierace = new Stierace(model); stopa = new Stopa(v, o.Castice, o.Vlnky, model.Uzol("vyfuk")); (kabA, kabB, kabS) = Kabina(); var hlava = model.Uzol("oko").localPosition; Oko = new(hlava.x, hlava.y + auto.Zdvih, -hlava.z);
        }
        static readonly Color[] PruzinaFarby = { new(.722f, .227f, .110f), new(.07f, .22f, .62f), new(.85f, .55f, .05f) };
        /// Časť v modeli sa volá cast_<miesto>_<možnosti>, napríklad cast_predok_12 je na aute pri možnosti 1 aj 2.
        bool Namontovane(string meno) { var p = meno.Split('_'); return Enum.TryParse(p[1], true, out Cast c) && p[2].IndexOf((char)('0' + v.Zostava[c])) >= 0; }
        readonly Func<string, string, bool, Material> mat; readonly Model balenia; readonly List<GameObject> naklad = new();
        /// Ukáže korbu a náklad podľa zostavy. Každý druh materiálu má jednu sieť, ktorú zdieľajú všetky kusy.
        public void Naloz()
        {
            foreach (var s in model.Siete) if (s.Meno.StartsWith("korba_")) s.Kresli.gameObject.SetActive(s.Meno == "korba_" + v.Zostava.KorbaId); foreach (var o in naklad) Znic(o); naklad.Clear();
            foreach (var u in v.Zostava.Naklad.Rozloz()) foreach (var s in balenia.Siete)
            {
                if (s.Meno != u.Typ.Id) continue; var o = new GameObject("náklad " + s.Meno); naklad.Add(o); o.transform.SetParent(uzly["ram"], false); o.transform.localPosition = Prevod.P(u.X + D.Predok * K, u.Y + .004, 0); o.transform.localScale = Vector3.one * (float)u.Mierka;
                o.AddComponent<MeshFilter>().sharedMesh = s.Tvar; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat(s.Typ, s.Obr, s.Priehladne); r.shadowCastingMode = s.Priehladne ? ShadowCastingMode.Off : ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }
        public static void Znic(UnityEngine.Object o) { if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o); }
        public Transform Uzol(string meno) => uzly[meno];
        public void Ukaz(bool a) { if (model.gameObject.activeSelf != a) model.gameObject.SetActive(a); }
        public void Dispose() { Znic(model.gameObject); foreach (var m in maty) Znic(m); Znic(zavit); Svetla.Dispose(); }
        static Mesh Zavit()
        {
            var p = new List<Vector3>(); var ix = new List<int>(); for (int i = 0; i <= Zavitov; i++) for (int j = 0; j < Hran; j++) p.Add(new Vector3((float)i / Zavitov, (float)j / Hran, 0)); for (int i = 0; i < Zavitov; i++) for (int j = 0; j < Hran; j++) { int a = i * Hran + j, b = i * Hran + (j + 1) % Hran; ix.AddRange(new[] { a, b, a + Hran, b, b + Hran, a + Hran }); }
            var m = new Mesh { name = "závit" }; m.SetVertices(p); m.SetNormals(p); m.SetTriangles(ix, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 2); return m;
        }

        // ---- uzly ----
        void Daj(string meno, double3 p, double4 q) { if (uzly.TryGetValue(meno, out var t)) t.SetPositionAndRotation(Prevod.P(p), Prevod.Q(q)); }
        void Otoc(string meno, Quaternion q) { if (uzly.TryGetValue(meno, out var t)) t.localRotation = pokoj[t] * q; }
        void Natoc(string meno, double4 q) { if (uzly.TryGetValue(meno, out var t)) t.localRotation = Prevod.Q(q); }
        /// tyč z bodu p smerom dir, hore smeruje k hore
        void Mier(string meno, double3 p, double3 dir, double3 hore) { var x = V.Norm(dir); var z = V.Norm(math.cross(x, hore)); Daj(meno, p, Prevod.Baza(x, math.cross(z, x), z)); }
        static readonly double3 X = new(1, 0, 0), Y = new(0, 1, 0), Z = new(0, 0, 1);

        double kapota; public bool Kapota; // otvorená
        public void Kresli(double dt)
        {
            Spina.Krok(dt, auto); auto.Poloha(auto.Ram, out var rp0, out var rq); double3 rx = V.Rot(rq, X), ry = V.Rot(rq, Y), rp = rp0 + ry * auto.Zdvih; double3 R(double3 b) => rp + V.Rot(rq, b * K); Daj("ram", rp, rq); var rd = v.Riadenie; // rp0: ramená držia na závesoch pod zdvihnutým rámom
            for (int a = 0; a < D.N; a++) { auto.Poloha(auto.TelOs(a), out var p, out var q); Daj("os" + a, p, q); }
            for (int q = 0; q < D.Capov; q++) { auto.Poloha(auto.TelCap(q), out var p, out var o); Daj("cap" + D.Riadene[q >> 1] + (q & 1), p, o); }
            Otoc("stlpik", Prevod.X(rd.Volant * 15)); Otoc("volant", Prevod.Y(-rd.Volant * 15)); double kard = auto.Kardan0 + (auto.Kardan - auto.Kardan0) * auto.Medzi; Otoc("zotrvacnik", Prevod.X(kard)); Otoc("hriadel", Prevod.X(kard));

            for (int q = 0; q < rd.Osi.Length; q++)
            { // tyče riadenia
                var o = rd.Osi[q]; auto.Poloha(auto.TelOs(o.A), out var ap, out var aq); double3 A(double3 b) => ap + V.Rot(aq, b * K); Otoc("paka" + q, Prevod.Y(o.Uhol)); var pe = R(Riadenie.KoniecRamena(o)); var kr = A(rd.NaCape(1, rd.Skut[q * 2 + 1], Riadenie.TahadloK)); Mier("tahadlo" + q, pe, kr - pe, Y);
                double3 tl = A(rd.NaCape(0, rd.Skut[q * 2], Riadenie.SpojK(-1))), tr = A(rd.NaCape(1, rd.Skut[q * 2 + 1], Riadenie.SpojK(1))); Mier("spojovacka" + q, tl, tr - tl, Y); double3 d0 = A(new(.19, .097, -.03)), d1 = tl + (tr - tl) * .8 + V.Rot(aq, Y) * (.038 * K); Mier("tlmicRD" + q, d0, d1 - d0, Y); Mier("tlmicRH" + q, d1, d0 - d1, Y);
                if (q > 0) { var p0 = R(Riadenie.BodPaky(rd.Osi[0], rd.Osi[0].Uhol)); Mier("relay", p0, R(Riadenie.BodPaky(o, o.Uhol)) - p0, Y); }
            }
            int c = 0; foreach (var t in D.Ramena()) { auto.Poloha(auto.TelOs(t.Os), out var ap, out var aq); var b = rp0 + V.Rot(rq, t.B * K); Mier("rameno" + t.Os + c, b, ap + V.Rot(aq, t.A * K) - b, ry); c = (c + 1) % 5; }

            for (int a = 0; a < D.N; a++)
            {
                var n = D.Osi[a]; auto.Poloha(auto.TelOs(a), out var ap, out var aq); double3 A(double3 b) => ap + V.Rot(aq, b * K); var hore = V.Rot(aq, Y);
                for (int i = 0; i < 2; i++)
                {
                    int s = i * 2 - 1, w = a * 2 + i; var tl = D.Tlmic(a, s); double3 p = R(tl.B), q = A(tl.A); Mier("tlmicH" + a + i, p, q - p, rx); Mier("tlmicD" + a + i, q, p - q, rx);
                    var pr = D.Pruzina(a, s); double3 pt = R(pr.B), pb = A(pr.A); pruz[0] = Prevod.Web(pt, K); pruz[1] = Prevod.Web(ry); pruz[2] = Prevod.Web(pb); pruz[3] = Prevod.Web(hore); pruziny[w].SetVectorArray(PRUZ, pruz); rpPruz.matProps = pruziny[w]; rpPruz.worldBounds = new Bounds(Prevod.P((pt + pb) / 2), Vector3.one * (float)K); if (!Vykreslenie.Naprazdno) Graphics.RenderMesh(rpPruz, zavit, 0, Matrix4x4.identity);
                    // koleso
                    auto.Poloha(auto.TelKoleso(w), out var wp, out var wq); Daj("koleso" + a + i, wp, wq); double3 kz = V.Rot(wq, Z), ky = V.Norm(Y - kz * kz.y), kx = math.cross(ky, kz); auto.Odtlacok(wp, wq, odtlacok); blok.SetFloatArray(ZEM, odtlacok); blok.SetVector(KP, Prevod.Web(wp, auto.Polomer / Podvozok.R0)); blok.SetVector(KX, Prevod.Web(kx)); blok.SetVector(KY, Prevod.Web(ky)); blok.SetVector(KZ, Prevod.Web(kz)); pneu[w]?.SetPropertyBlock(blok);
                    double th = auto.Natoc0[w] + (auto.Natoc[w] - auto.Natoc0[w]) * auto.Medzi;
                    if (n.Riadenie > 0) { var kb = V.Rot(V.Inv(aq), V.Rot(wq, X)); var ka = V.Norm(math.cross(Z, kb)); Natoc("kriz" + a + i, Prevod.Baza(math.cross(ka, kb), ka, kb)); vnut[w] = th + V.Wrap(math.atan2(ka.x, ka.y) - th); } else vnut[w] = th; // kríž je kolmý na oba hriadele
                    Otoc("polos" + a + i, Prevod.Z(-vnut[w]));
                }
                double thp = (vnut[a * 2] + vnut[a * 2 + 1]) / 2 * Prevod1; Otoc("pastorok" + a, Prevod.X(n.Dalej ? -thp : thp)); Otoc("priebezny" + a, Prevod.X(thp));
                // kardan: uhly vychádzajú z čapov krížov, takže nerovnomernosť kĺbu je skutočná
                int od = n.Dalej ? -1 : a > 0 && D.Osi[a - 1].Dalej && D.Osi[a - 1].Sx == n.Sx ? a - 1 : a + 1 < D.N && D.Osi[a + 1].Dalej && D.Osi[a + 1].Sx == n.Sx ? a + 1 : -1; double3 op = rp; var oq = rq; if (od >= 0) auto.Poloha(auto.TelOs(od), out op, out oq); double zd = n.Sx > 0 ? D.Dz : 0;
                double3 pa = op + V.Rot(oq, (od >= 0 ? new double3(n.Sx * .17, Priebezna, zd) : n.Sx > 0 ? new double3(.24, .56, -.2) : new double3(-.26, .64, 0)) * K), pc = A(new(-n.Sx * .30, n.Dalej ? Priebezna : 0, zd)), dk = V.Norm(pc - pa);
                double3 y2 = V.Rot(aq, new double3(0, Math.Cos(thp), Math.Sin(thp))), y1 = V.Norm(math.cross(dk, y2)), y0 = V.Norm(math.cross(y1, V.Rot(oq, X))); Daj("kardanK" + a + 1, pc, Prevod.Baza(math.cross(y1, y2), y1, y2)); Daj("kardanK" + a + 0, pa, Prevod.Baza(math.cross(y0, y1), y0, y1)); Mier("kardanR" + a + 0, pa, dk, y1); Mier("kardanR" + a + 1, pc, dk, y1);
                var lo = V.Rot(V.Inv(oq), y0); Natoc(od >= 0 ? "vystup" + od : n.Sx > 0 ? "vystupP" : "vystupZ", Prevod.Baza(X, lo, math.cross(X, lo)));
                if (a < v.Zostava.Rozmery.stabil.Length)
                { // stabilizátor
                    var t = v.Zostava.Rozmery.stabil[a]; double sum = 0, zs = D.Zs + .085; for (int i = 0; i < 2; i++)
                    {
                        int s = i * 2 - 1; var q = A(new(n.Sx * .06, .03, s * (zs + .015))); double3 Kon(double u) => R(new(t.x - n.Sx * t.AL * Math.Cos(u), t.y - n.Sx * t.AL * Math.Sin(u), s * zs)); double u = stabilUhol[a * 2 + i] = Riadenie.Koren(e => math.length(Kon(e) - q) / K - t.SL, stabilUhol[a * 2 + i]); sum += u / 2; Otoc("stabilR" + a + i, Prevod.Z(u)); var p = Kon(u); Mier("stabilT" + a + i, p, q - p, X);
                    }
                    Otoc("stabil" + a, Prevod.Z(sum));
                }
            }
            var k = obraz.Pohlad; double3 kam = new(k.X, k.Y, k.Z); double d = math.length(kam - rp); Svetla.Kresli(dt, v.Svetla, v.Brzdi, v.Prevodovka.Volba == Volic.R, rp, rq, kam, d < 70 ? obraz.Reflektory : null);
            if (d > Lahky + 1 != daleko && (d > Lahky + 1 || d < Lahky)) { daleko = !daleko; foreach (var (f, blizko, lahky) in siete) f.sharedMesh = daleko ? lahky : blizko; }
            Vidno(kabina, d < Kabinu); Vidno(drobnosti, d < Drobnosti); if (d < Kabinu) Pristroje.Krok(dt, Otacky, Obsadene || Zdnu, Svetla.Sklo);
            Stierace.Krok(dt, v.Stierace, Spina.Pri(1.55 * Math.Max(1, K)), v.Servis[Diel.Ostrekovac] > 0); kapota += ((Kapota ? 1 : 0) - kapota) * Math.Min(1, dt * 6); Otoc("kapota", Prevod.Z(kapota * (D.Nakladiak ? 2.6 : .98))); for (int i = 0; i < 3; i++) Otoc("stierac" + i, Prevod.Z(Stierace.Uhol)); Stierace.Nastav(sklo); sklo.SetFloat(VNUTRI, Zdnu ? 1 : 0); if (Hybe && d < 90 && v.Servis.Teplota > .85) stopa.Para(dt, uzly["kapota"].TransformPoint(new Vector3(D.Nakladiak ? .1f : .8f, 0, 0)), v.Servis.Teplota); if (Hybe && d < 90) stopa.Krok(dt, Otacky, Zataz);
            { var w = model.Uzol("ram").worldToLocalMatrix; for (int i = 0; i < 3; i++) kab[i] = w.GetRow(i); }
            float okraj = Zdnu ? .06f : 0; Vector4 k0 = kabA - new Vector4(okraj, 0, okraj, 0), k1 = kabB + new Vector4(0, 0, okraj, 0), k2 = kabS + new Vector4(0, 0, 0, Zdnu ? 0 : .08f); // zvonka nesmie očistiť rám okna
            foreach (var m in maty) { Spina.Nastav(m, (float)rp.y); m.SetVectorArray(KAB, kab); m.SetVector(KABA, k0); m.SetVector(KABB, k1); m.SetVector(KABS, k2); m.SetVectorArray(ZIARA, Svetla.Sklo); }
        }
    }
}