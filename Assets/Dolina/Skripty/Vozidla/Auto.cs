using System;
using System.Collections.Generic;
using Box3D;
using Dolina.Svet;
using Unity.Mathematics;

namespace Dolina.Vozidla
{
    /// Jedno tuhé teleso: poloha P, natočenie Q, rýchlosti, ťažisko C a sily nazbierané na najbližší krok. P0 a Q0 sú z predošlého kroku.
    public class Teleso
    {
        public Body Id; public double Kg; public double3 Com, P, P0, Rych, W, C, F, T, RychSkut, WSkut; public double4 Q, Q0;
        public double3 Bod(double3 l) => P + V.Rot(Q, l);
        public double3 RychBodu(double3 p) => Rych + math.cross(W, p - C);
        public void Tlac(double3 f, double3 kde) { F += f; T += math.cross(kde - C, f); }
        public void Krut(double3 t) => T += t;
    }

    /// Čo má auto robiť v najbližšom kroku. Uhly čapov dávajú tyče riadenia (Riadenie.cs), nie korekcia smeru.
    public class Povely { public double[] Capy; public double Rychlost, Tah = 1; public bool Dobieha, Neutral, Brzda, Vsetky, Redukcia, UzavPred, UzavZad; }

    /// Kváder kabíny, korby alebo nákladu: metre od prvej nápravy, W a WHore sú polovice šírky.
    public struct Kvader { public double X0, X1, Y0, Y1, W, WHore, Kg; }

    /// Údaje pre zvuk. Fyzika ich len zapisuje, sama ich nikdy nečíta.
    public class PreZvuk { public double Cas, Motor; public readonly List<(double rychlost, int auto, int kam)> Narazy = new(); public double[] Doraz, Pruzenie; public PreZvuk(int osi) { Doraz = new double[osi * 2]; Pruzenie = new double[osi]; } }

    /// Fyzika auta na Box3D pre ľubovoľný počet náprav. Rám, nápravy, riadiace čapy a kolesá sú tuhé telesá, ramená a Panhardove tyče kĺby s pevnou dĺžkou.
    /// Pružiny, tlmiče, pohon a mäkké pneumatiky pôsobia silami (Auto.Sily.cs, Auto.Hnanie.cs). Osi: x dopredu, y hore, z doprava. Jednotky SI.
    public partial class Auto : IDisposable
    {
        public const double Krok = 1.0 / 240; const double G = Podvozok.G;
        public readonly Podvozok D; public readonly Krajina Svet; public readonly ZemAuta Zem; public readonly Teleso[] Telesa; public readonly PodKolesom[] Pod; public PreZvuk Zv;
        public readonly double[] Natoc, Natoc0, Otacky, Zataz, Preklz; // kolesá: uhol, uhol v predošlom kroku, rad/s, N, m/s
        public double Rychlost, OtackyMotora, Kardan, Kardan0, Drzi, Tah, Medzi, NakladKg, Ponorene; // Medzi: podiel medzi predošlým a posledným krokom
        readonly int n, nw, nk, kn0, hub0; readonly double k, f, tq, tau, N0, MB, F0, spK, spDoraz, spHore, spDolu, cs, IW, RR, kw, zdvih, kn, sadne, tlakVBlate, rozvor; readonly double3[] doma; readonly IReadOnlyList<Kvader> kabina; readonly Uprava U; /* namontované časti */
        readonly Tyc[] ramena; readonly Tyc[][] pruziny, tlmice; readonly RevoluteJoint[] kCapy, kNaboje; readonly double[] uhol, skrut, uzav, brzd; readonly double2[] behun;
        World svet; HeightField pole; Body zem; double yaw0, zvysok; readonly List<Body> prekazky = new(); double2 stredZeme, stredPrek; readonly PodTelom[] pod;
        class PodTelom { public int B; public double Hlbka, Zem = -99, Hladina = -99, Px, Pz; }

        public Auto(Podvozok d, Krajina krajina, IReadOnlyList<Kvader> kabina = null, Uprava uprava = null)
        {
            D = d; U = uprava ?? Uprava.Ziadna; Svet = krajina; this.kabina = kabina ?? Array.Empty<Kvader>(); k = d.K; f = d.F; tq = f * k; tau = Math.Sqrt(k); N0 = d.N0; MB = d.Ram; n = d.N; nw = d.Kolies; nk = d.Capov; kn0 = 1 + n; hub0 = 1 + n + nk; kw = k * U.Pneu; RR = Podvozok.R0 * kw; zdvih = U.Zdvih * k; Zem = new ZemAuta(krajina, k);
            F0 = MB * G / nw; spK = 25000 * f / k * U.Pruzina; spDoraz = 160000 * f / k; spHore = .075 * k * U.Prepruzenie; spDolu = .135 * k * U.Prepruzenie; cs = 2500 * f * tau / k; IW = 2.9 / 38 * d.HmKolesa * k * k; kn = Pneumatika.Tuhost * f / k; sadne = Pneumatika.Sadne * kw; tlakVBlate = Math.Sqrt(f / (k * k)); rozvor = (d.Predok + d.Zadok) * k;
            Telesa = new Teleso[1 + n + nk + nw]; doma = new double3[Telesa.Length]; for (int a = 0; a < n; a++) { doma[1 + a] = new double3(d.Osi[a].X, Podvozok.R0, 0) * k; for (int s = 0; s < 2; s++) doma[hub0 + a * 2 + s] = new double3(d.Osi[a].X, Podvozok.R0, Str(s) * d.Rozchod) * k; }
            for (int i = 0; i < nk; i++) doma[kn0 + i] = new double3(d.Osi[d.Riadene[i >> 1]].X, Podvozok.R0, Str(i) * d.Cap) * k;
            Tyc M(Tyc t) => new() { Os = t.Os, A = t.A * k, B = t.B * k, L = t.L * k }; var r = new List<Tyc>(); foreach (var t in d.Ramena()) r.Add(M(t)); ramena = r.ToArray();
            pruziny = new Tyc[n][]; tlmice = new Tyc[n][]; for (int a = 0; a < n; a++) { pruziny[a] = new[] { M(d.Pruzina(a, -1)), M(d.Pruzina(a, 1)) }; tlmice[a] = new[] { M(d.Tlmic(a, -1)), M(d.Tlmic(a, 1)) }; }
            kCapy = new RevoluteJoint[nk]; kNaboje = new RevoluteJoint[nw]; Natoc = new double[nw]; Natoc0 = new double[nw]; Otacky = new double[nw]; Zataz = new double[nw]; Preklz = new double[nw]; uhol = new double[nw]; brzd = new double[nw]; behun = new double2[nw]; skrut = new double[n]; uzav = new double[n];
            Pod = new PodKolesom[nw]; pod = new PodTelom[n + 1]; for (int a = 0; a <= n; a++) pod[a] = new PodTelom { B = a < n ? 1 + a : 0 }; nq = new double[n]; nh = new double[n]; ntl = new double[n]; Array.Fill(ntl, 1); naDoraze = new int[n * 2]; Zv = new PreZvuk(n); PrepocitajObrys();
        }
        static int Str(int i) => (i & 1) != 0 ? 1 : -1;
        /// číslo riadiaceho čapu, na ktorom je koleso, alebo -1
        public int CapKolesa(int w) { int q = Array.IndexOf(D.Riadene, w >> 1); return q < 0 ? -1 : q * 2 + (w & 1); }
        int Nosic(int w) { int q = CapKolesa(w); return q >= 0 ? kn0 + q : 1 + (w >> 1); } // na čom je koleso uložené
        public Teleso Ram => Telesa[0]; public Teleso TelOs(int a) => Telesa[1 + a]; public Teleso TelCap(int q) => Telesa[kn0 + q]; public Teleso TelKoleso(int w) => Telesa[hub0 + w];
        public double3 VoSvete(double3 p) => p + new double3(Zem.Ox, 0, Zem.Oz);
        /// O koľko je kabína, korba a rám vyššie než na sériovom pružení (m).
        public double Zdvih => zdvih; public double Polomer => RR;
        /// Poloha medzi krokmi vo svete, aby bol pohyb plynulý pri každom počte snímok.
        public void Poloha(Teleso b, out double3 p, out double4 q) { p = VoSvete(b.P0 + (b.P - b.P0) * Medzi); q = V.Zmes(b.Q0, b.Q, Medzi); }

        // ---------- telesá a kĺby ----------
        static float3 Fl(double3 v) => (float3)v;
        static double4 YQ(double yaw) => new(0, Math.Sin(yaw / 2), 0, Math.Cos(yaw / 2));
        /// Kváder od a po c; s wDole a wHore je hore iná polovica šírky ako dole.
        static Shape Kocka(Body b, in ShapeDef sd, double3 a, double3 c, double wDole = 0, double wHore = 0)
        {
            Span<float3> p = stackalloc float3[8]; for (int i = 0; i < 8; i++) { bool h = (i & 2) != 0, v = (i & 1) != 0; double w = h ? wHore : wDole, z = w > 0 ? (v ? w : -w) : v ? c.z : a.z; p[i] = new float3((float)((i & 4) != 0 ? c.x : a.x), (float)(h ? c.y : a.y), (float)z); }
            var t = Hull.Create(p); var s = b.CreateHullShape(sd, t); t.Destroy(); return s;
        }
        void NoveTeleso(int i, double3 p, double m, double3 I, double3 com)
        {
            var d = BodyDef.Default; d.Type = BodyType.Dynamic; d.Position = Fl(p); d.Rotation = V.Q(YQ(yaw0)); d.EnableSleep = false; d.AllowFastRotation = true; var id = svet.CreateBody(d); double s = I.x + I.y + I.z;
            double H(double j) => Math.Sqrt(Math.Max(1e-4, 1.5 / m * (s - 2 * j))); var h = new double3(H(I.x), H(I.y), H(I.z)); // kváder s danou zotrvačnosťou
            var sd = ShapeDef.Default; sd.Density = (float)(m / (8 * h.x * h.y * h.z)); sd.Filter = new CollisionFilter { CategoryBits = 2, MaskBits = 0, GroupIndex = -1 }; Kocka(id, sd, com - h, com + h);
            Telesa[i] = new Teleso { Id = id, Kg = m, Com = com, P = p, P0 = p, Q = YQ(yaw0), Q0 = YQ(yaw0), C = p + com };
        }
        ShapeDef Pevne(int i, double mu) { var sd = ShapeDef.Default; sd.Density = 0; sd.UpdateBodyMass = false; sd.BaseMaterial.Friction = (float)mu; sd.Filter = new CollisionFilter { CategoryBits = 2, MaskBits = 1, GroupIndex = -1 }; sd.EnableHitEvents = true; sd.BaseMaterial.UserMaterialId = i == 0 ? 11u : i <= n ? 12u : 13u; return sd; } // 11 rám, 12 náprava, 13 koleso
        static ShapeDef Tvrde(double mu, int zvuk) { var sd = ShapeDef.Default; sd.BaseMaterial.Friction = (float)mu; sd.BaseMaterial.UserMaterialId = (ulong)zvuk; sd.Filter = new CollisionFilter { CategoryBits = 1, MaskBits = 2, GroupIndex = 0 }; return sd; } // 1 zem, 2 drevo, 3 kameň, 4 stavba
        Body Stoji(double3 p, double ry = 0) { var d = BodyDef.Default; d.Position = Fl(p); d.Rotation = V.Q(YQ(ry)); return svet.CreateBody(d); }
        void Kapsula(int i, double3 a, double3 b, double r) => Telesa[i].Id.CreateCapsuleShape(Pevne(i, .5), new Capsule { Center1 = Fl(a * k), Center2 = Fl(b * k), Radius = (float)(r * k) });
        void Spoj(ref JointDefBase d, int a, int b, double3 pa, double3 pb, double4 q) { d.BodyIdA = Telesa[a].Id.Id; d.BodyIdB = Telesa[b].Id.Id; d.LocalFrameA = new B3Transform { Position = Fl(pa), Rotation = V.Q(q) }; d.LocalFrameB = new B3Transform { Position = Fl(pb), Rotation = V.Q(q) }; }
        static RevoluteJointDef Lozisko() { var d = RevoluteJointDef.Default; d.Base.ConstraintHertz = 240; d.Base.ConstraintDampingRatio = 5; return d; } // tuhé ložiská a čapy, inak sa koleso pod záťažou v náboji vykláňa a kýva

        /// Postaví auto na zem v bode sveta. yaw je otočenie okolo zvislej osi, smer jazdy je (cos yaw, -sin yaw).
        public void Postav(double x, double z, double yaw)
        {
            Dispose(); Zem.Ox = x; Zem.Oz = z; Lano = null; Druhi.Clear(); LanaDruhych.Clear(); yaw0 = yaw; Zem.Zabudni(); Svet.Kolaje.Stred(x, z); stredZeme = stredPrek = 1e9; uloha = -1;
            var wd = WorldDef.Default; wd.Gravity = new float3(0, (float)-G, 0); svet = World.Create(wd); double cy = Math.Cos(yaw), sy = Math.Sin(yaw); double3 Oto(double3 p) => new(p.x * cy + p.z * sy, p.y, -p.x * sy + p.z * cy);
            double y0 = -999; for (int i = 0; i < nw; i++) { var w = Oto(doma[hub0 + i]); for (double a = -.3; a < .31; a += .1) for (double c = -.3; c < .31; c += .1) y0 = Math.Max(y0, Zem.V(w.x + a * k, w.z + c * k, out _, out _) - sadne + RR - Podvozok.R0 * k); }
            double3 Kde(int i) => Oto(doma[i]) + new double3(0, y0, 0);
            { double a = .3 * k * k, b = .1090 * rozvor * rozvor; NoveTeleso(0, Kde(0), MB, new double3(a, a + b, a / 1.91 + b) * MB, new double3(D.Tazisko * k, .70 * k + zdvih * .2, 0)); } // oceľové držiaky a nápravy ostávajú dole, ťažisko stúpne menej než rám
            double kk = k * k, ma = D.HmNapravy / 90 * kk, mk = D.HmCapu / 14 * kk; for (int a = 0; a < n; a++) NoveTeleso(1 + a, Kde(1 + a), D.HmNapravy, new double3(15, 15, 1.6) * ma, 0);
            for (int i = 0; i < nk; i++) NoveTeleso(kn0 + i, Kde(kn0 + i), D.HmCapu, new double3(.22, .22, .25) * mk, 0); for (int i = 0; i < nw; i++) NoveTeleso(hub0 + i, Kde(hub0 + i), D.HmKolesa, new double3(.6035, .6035, 1) * IW, 0);
            // dotyk pevných častí s terénom
            var path = D.Pozdlznik(); double zs = D.Zs; for (int s = -1; s < 2; s += 2) for (int i = 1; i < path.Count; i++) Kapsula(0, new(path[i - 1].x, path[i - 1].y + U.Zdvih, s * zs), new(path[i].x, path[i].y + U.Zdvih, s * zs), .05);
            foreach (var a in D.Osi) for (int s = -1; s < 2; s += 2) Kapsula(0, new(a.X - a.Sx * .68, .425, s * zs), new(a.X - a.Sx * .68, .6, s * zs), .042); // držiaky spodných ramien
            foreach (var bx in new[] { D.Predok + .65, -D.Zadok - .65 }) Kapsula(0, new(bx, .81 + U.Zdvih, -.6), new(bx, .81 + U.Zdvih, .6), .06); Kapsula(0, new(.6, .64, 0), new(-.1, .60, -.05), .11);
            for (int a = 0; a < n; a++) { Kapsula(1 + a, new(0, 0, -D.Cap + .08), new(0, 0, D.Cap - .08), .045); Telesa[1 + a].Id.CreateSphereShape(Pevne(1 + a, .5), new Sphere { Center = new float3(0, 0, (float)((D.Osi[a].Predna ? D.Dz : 0) * k)), Radius = (float)(.14 * k) }); }
            { // ráfik: keď sa pneumatika úplne stlačí
                const int m = 20; double r = (Podvozok.R0 - .11) * k; Span<float3> p = stackalloc float3[m * 2]; for (int j = 0; j < 2; j++) for (int q = 0; q < m; q++) p[j * m + q] = new float3((float)(Math.Cos((double)q / m * 2 * Math.PI) * r), (float)(Math.Sin((double)q / m * 2 * Math.PI) * r), (float)((j == 0 ? -.13 : .13) * k));
                var h = Hull.Create(p); for (int i = 0; i < nw; i++) Telesa[hub0 + i].Id.CreateHullShape(Pevne(hub0 + i, .6), h); h.Destroy();
            }
            foreach (var h in kabina) Kocka(Ram.Id, Pevne(0, .35), new(D.Predok * k + h.X0, h.Y0 + zdvih, 0), new(D.Predok * k + h.X1, h.Y1 + zdvih, 0), h.W, h.WHore); // kabína naráža do stromov, skál a zeme; hmotnosť nepridáva, tá je už v podvozku
            nakladTvary.Clear(); PrepocitajNaklad();
            foreach (var l in ramena) { var d = DistanceJointDef.Default; Spoj(ref d.Base, 0, l.Os + 1, l.B, l.A, V.Bez); d.Length = (float)l.L; d.Base.ConstraintHertz = 45; d.Base.ConstraintDampingRatio = 1; svet.CreateDistanceJoint(d); } // mierne poddajné silentbloky
            for (int i = 0; i < nk; i++)
            { // riadiace čapy: os kĺbu je z
                var a = Podvozok.OsCapu(Str(i)); var t = V.Norm(math.cross(new double3(0, 0, 1), a)); double g = Math.Acos(V.Clamp(a.z, -1, 1)) / 2; var q = new double4(t * Math.Sin(g), Math.Cos(g));
                var d = Lozisko(); Spoj(ref d.Base, 1 + D.Riadene[i >> 1], kn0 + i, new double3(0, 0, Str(i) * D.Cap * k), 0, q); d.EnableLimit = true; kCapy[i] = svet.CreateRevoluteJoint(d);
            }
            for (int i = 0; i < nw; i++) { var d = Lozisko(); Spoj(ref d.Base, Nosic(i), hub0 + i, new double3(0, 0, Str(i) * (CapKolesa(i) >= 0 ? D.Rozchod - D.Cap : D.Rozchod) * k), 0, V.Bez); kNaboje[i] = svet.CreateRevoluteJoint(d); }
            for (int i = 0; i < nw; i++) Pod[i] = new PodKolesom(); Array.Fill(Zataz, N0); foreach (var a in new[] { uhol, skrut, uzav, brzd, Otacky, Natoc, Preklz }) Array.Clear(a, 0, a.Length); Array.Clear(behun, 0, nw); integ = OtackyMotora = Kardan = Drzi = zvysok = 0;
            Citaj(); Zapamataj(); Skutocne(); PevnaZem(0); Prekazky(true);
        }
        public void Dispose() { if (svet.Id.IsNull) return; cudzie.Clear(); svet.Destroy(); if (pole.IsCreated) pole.Destroy(); pole = default; prekazky.Clear(); }

        // ---------- okolie: pevná zem, prekážky, posun počiatku ----------
        // Okno 40 x 40 m pre rám, nápravy a ráfiky. Nové sa počíta po riadkoch počas 0,35 s jazdy, naraz by to na tablete zastavilo obraz. Bez dt (štart, presun) sa dopočíta hneď.
        const int GN = 161; const double GC = .25; int uloha = -1; double2 ulohaStred; readonly float[] vysky = new float[GN * GN];
        void PevnaZem(double dt)
        {
            var p = Ram.P; var st = new double2(Math.Floor(p.x / 4 + .5) * 4 + Zem.Ox, Math.Floor(p.z / 4 + .5) * 4 + Zem.Oz); double dx = Math.Max(Math.Abs(st.x - stredZeme.x), Math.Abs(st.y - stredZeme.y)); if (uloha < 0) { if (dx < 8) return; uloha = 0; ulohaStred = st; }
            if (dx > 100) { uloha = 0; ulohaStred = st; } int po = dt <= 0 || dx >= 12 ? GN : Math.Min(GN, uloha + (int)Math.Ceiling(GN * dt / .35));
            for (; uloha < po; uloha++) for (int i = 0; i < GN; i++)
            { // v blate rám a skrine náprav pôdu odhrnú, preto je pevná zem nižšie
                double x = ulohaStred.x - 20 + i * GC, z = ulohaStred.y - 20 + uloha * GC, y = Svet.Zem(x, z, out var s) - .03; y -= Math.Max(.26 * V.Clamp((s.Blato - .2) * 2, 0, 1), Teren.HlbkaBlata(x, z, s.Blato)); foreach (var d in Svet.Stavby.mosty) if (d.Nad(x, z)) y = Math.Max(y, d.y - .02); vysky[uloha * GN + i] = (float)y;
            }
            if (uloha < GN) return; if (pole.IsCreated) { zem.Destroy(); pole.Destroy(); } float lo = float.MaxValue, hi = float.MinValue; foreach (var y in vysky) { lo = Math.Min(lo, y); hi = Math.Max(hi, y); }
            pole = HeightField.Create(vysky, GN, GN, new float3((float)GC, 1, (float)GC), lo - .1f, hi + .1f); stredZeme = ulohaStred; zem = Stoji(ZemPoloha()); zem.CreateHeightFieldShape(Tvrde(.6, 1), pole); uloha = -1;
        }
        double3 ZemPoloha() => new(stredZeme.x - 20 - Zem.Ox, 0, stredZeme.y - 20 - Zem.Oz);
        void Prekazky(bool hned = false)
        {
            double x = Ram.P.x + Zem.Ox, z = Ram.P.z + Zem.Oz; if (!hned && math.length(new double2(x, z) - stredPrek) < 6) return; stredPrek = new(x, z); foreach (var b in prekazky) b.Destroy(); prekazky.Clear();
            Svet.Prekazky(x, z, 20, o => { var b = Stoji(new(o.X - Zem.Ox, o.Y, o.Z - Zem.Oz)); if (o.Kapsula) b.CreateCapsuleShape(Tvrde(o.Trenie, o.Zvuk), new Capsule { Center1 = 0, Center2 = new float3(0, 2.5f, 0), Radius = (float)o.Polomer }); else b.CreateSphereShape(Tvrde(o.Trenie, o.Zvuk), new Sphere { Center = 0, Radius = (float)o.Polomer }); prekazky.Add(b); });
            foreach (var s in Svet.Stavby.pevne) { double dx = s.p[0] - x, dz = s.p[2] - z; if (dx * dx + dz * dz >= 34 * 34) continue; var b = Stoji(new(s.p[0] - Zem.Ox, s.p[1], s.p[2] - Zem.Oz), s.ry); var h = new double3(s.h[0], s.h[1], s.h[2]); Kocka(b, Tvrde(.5, s.zvuk == 0 ? 4 : s.zvuk), -h, h); prekazky.Add(b); }
        }
        void PosunPociatok()
        { // počiatok fyziky ide s autom, aby čísla ostali malé a presné
            var p = Ram.P; if (p.x * p.x + p.z * p.z < 64 * 64) return; var d = new double3(-Math.Floor(p.x / 32 + .5) * 32, 0, -Math.Floor(p.z / 32 + .5) * 32); Zem.Ox -= d.x; Zem.Oz -= d.z;
            foreach (var b in Telesa) { b.P += d; b.P0 += d; b.C += d; b.Id.SetTransform((B3Pos)Fl(b.P), V.Q(b.Q)); } if (pole.IsCreated) zem.SetTransform((B3Pos)Fl(ZemPoloha()), quaternion.identity); stredPrek = 1e9; BezCudzich();
        }

        // ---------- náklad ----------
        // Pri zaťažení zaberú prídavné perá, ktorých tuhosť rastie s nákladom. Riadené nápravy majú predpätie podľa nákladu a držia výšku: keby sadli o 4 cm, tiahlo riadenia by proti Panhardovej tyči natočilo kolesá a auto by samo zatáčalo.
        IReadOnlyList<Kvader> naklad = Array.Empty<Kvader>(); readonly List<Shape> nakladTvary = new(); readonly double[] nq, nh, ntl; // podiel nákladu na pružinu, prídavná tuhosť, násobok tlmenia
        public void Naloz(IReadOnlyList<Kvader> telesa) { naklad = telesa; PrepocitajObrys(); if (svet.Id.IsNull) return; PrepocitajNaklad(); Citaj(); Zapamataj(); Skutocne(); }
        void PrepocitajNaklad()
        {
            var b = Ram; if (naklad.Count == 0 && nakladTvary.Count == 0) return; foreach (var s in nakladTvary) s.Destroy(false); nakladTvary.Clear(); double M = 0, mx = 0, F = D.Predok * k;
            foreach (var t in naklad) { var sd = Pevne(0, .45); sd.Density = (float)(t.Kg / ((t.X1 - t.X0) * (t.Y1 - t.Y0) * 2 * t.W)); nakladTvary.Add(Kocka(b.Id, sd, new(F + t.X0, t.Y0 + zdvih, -t.W), new(F + t.X1, t.Y1 + zdvih, t.W))); M += t.Kg; mx += t.Kg * (F + (t.X0 + t.X1) / 2); }
            b.Id.ApplyMassFromShapes(); b.Com = b.Id.GetLocalCenterOfMass(); b.Kg = b.Id.GetMass(); NakladKg = M; double pr = 0, za = 0; int np = 0, nz = 0; foreach (var a in D.Osi) if (a.Predna) { pr += a.X * k; np++; } else { za += a.X * k; nz++; } pr /= np; za /= nz;
            double q = M > 0 ? V.Clamp((mx / M - pr) / (za - pr), 0, 1.3) : 0; // aká časť nákladu leží na zadných nápravách
            for (int i = 0; i < n; i++) { bool p = D.Osi[i].Predna; nq[i] = M * G * (p ? (1 - q) / np : q / nz) / 2; nh[i] = Math.Max(Math.Max(0, nq[i]), p ? .35 * M * G / np / 2 : 0) / (.0375 * k) * U.Pera; ntl[i] = 1 + .7 * (Math.Sqrt((spK + nh[i]) * (F0 + Math.Max(0, nq[i])) / (spK * F0)) - 1); }
        }

        // ---------- krok ----------
        void Citaj() { foreach (var b in Telesa) { b.Id.GetTransform(out var t); b.P = (float3)t.Position; b.Q = V.Q(t.Rotation); b.Rych = b.Id.LinearVelocity; b.W = b.Id.AngularVelocity; b.C = b.P + V.Rot(b.Q, b.Com); b.F = b.T = 0; } }
        void Zapamataj() { foreach (var b in Telesa) { b.P0 = b.P; b.Q0 = b.Q; } Array.Copy(Natoc, Natoc0, nw); Kardan0 = Kardan; }
        void Skutocne()
        { // skutočný pohyb kolesa z rozdielu polôh; rýchlosť z riešiča má pod záťažou malú stálu odchýlku a pneumatika by podľa nej pomaly liezla
            for (int i = hub0; i < hub0 + nw; i++) { var b = Telesa[i]; b.RychSkut = (b.P - b.P0) / Krok; b.WSkut = V.Nas(b.Q, V.Inv(b.Q0)).xyz * ((math.dot(b.Q, b.Q0) < 0 ? -2 : 2) / Krok); }
        }
        /// Pevný krok 240 Hz, zvyšok sa doplní interpoláciou.
        public int Posun(double dt, Povely c)
        {
            zvysok += Math.Min(dt, .1); int spolu = (int)Math.Floor(zvysok / Krok + 1e-6); if (spolu > 0 && Druhi.Count + cudzie.Count > 0) Jadra(spolu * Krok);
            while (zvysok >= Krok - 1e-9)
            {
                Zapamataj(); zvysok -= Krok; for (int i = 0; i < nk; i++) { double a = -c.Capy[i]; kCapy[i].SetLimits((float)(a - .0002), (float)(a + .0002)); } // tyče riadenia držia čap v danom uhle
                Pruzenie(); Hnanie(c, Krok); for (int i = 0; i < nw; i++) Guma(i, Krok); Navijak(); BlatoAVoda(); Naraznik(); foreach (var b in Telesa) { b.Id.ApplyForceToCenter(Fl(b.F), true); b.Id.ApplyTorque(Fl(b.T), true); }
                svet.Step((float)Krok, 4); foreach (var h in svet.GetContactEvents().Hit) { if (Zv.Narazy.Count >= 24) break; int a = (int)h.UserMaterialIdA, b = (int)h.UserMaterialIdB; Zv.Narazy.Add((h.ApproachSpeed, Math.Max(a, b), Math.Min(a, b))); }
                Zv.Cas += Krok; Citaj(); Skutocne(); for (int i = 0; i < nw; i++) { double a = kNaboje[i].GetAngle(); Natoc[i] -= V.Wrap(a - uhol[i]); uhol[i] = a; }
            }
            if (spolu > 0) { Dotyk(spolu * Krok); PosunPociatok(); PevnaZem(spolu * Krok); Prekazky(); }
            Rychlost = math.dot(Ram.Rych, V.Rot(Ram.Q, new double3(1, 0, 0))); Medzi = V.Clamp(zvysok / Krok, 0, 1); return spolu;
        }
        public PreZvuk VezmiZvuk() { var z = Zv; Zv = new PreZvuk(n); return z; }
        /// 1 stojí na kolesách, -1 leží na streche
        public double Vzpriamene => V.Rot(Ram.Q, new double3(0, 1, 0)).y;
    }
}
