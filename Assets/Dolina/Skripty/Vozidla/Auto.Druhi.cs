using System;
using System.Collections.Generic;
using Box3D;
using Unity.Mathematics;

namespace Dolina.Vozidla
{
    /// Obrys auta pre dotyk s iným autom: metre od stredu rámu, W je polovica šírky.
    public struct Obrys { public double X0, X1, Y0, Y1, W; public bool Rovnaky(in Obrys o) => X0 == o.X0 && X1 == o.X1 && Y0 == o.Y0 && Y1 == o.Y1 && W == o.W; }

    /// Iné auto tak, ako ho vidí fyzika tohto auta. Poloha a rýchlosť sú vo svete.
    public class Druhy { public int Id; public double3 P, Rych; public double4 Q = V.Bez; public double Kg; public Obrys Obrys; internal bool Dotyka; internal long Kedy = -1000; internal int Razy; internal double Raz; internal double2 Kam; }

    /// Dotyk a laná medzi autami hráčov. Každý počíta len svoje auto, cudzie je poloha zo siete. Preto dotyk rieši pružný nárazník: silu z tej istej hĺbky
    /// počítajú obaja, takže sa autá dajú tlačiť. Vnútri je pevné jadro, ktorým sa prejsť nedá.
    public partial class Auto
    {
        const double Jadro = .35, Pruznost = 1.5; public readonly List<Druhy> Druhi = new(); public readonly List<Lano> LanaDruhych = new(); // laná, ktorými nás ťahajú iní
        public double Kg => D.Hmotnost + NakladKg; public Obrys Obrys { get; private set; } readonly Dictionary<int, (Body telo, Obrys obrys)> cudzie = new(); long kroky;
        /// Miesto na nárazníku, kam sa háči lano.
        public double3 Hak(bool vpredu) => new((vpredu ? D.Predok + .62 : -(D.Zadok + .62)) * k, .74 * k + zdvih, 0);
        void PrepocitajObrys()
        {
            double F = D.Predok * k, x0 = -(D.Zadok + .65) * k, x1 = (D.Predok + .65) * k, y1 = k; void Ber(IReadOnlyList<Kvader> t) { foreach (var h in t) { x0 = Math.Min(x0, F + h.X0); x1 = Math.Max(x1, F + h.X1); y1 = Math.Max(y1, h.Y1 + zdvih); } }
            Ber(kabina); Ber(naklad); Obrys = new Obrys { X0 = x0, X1 = x1, Y0 = .45 * k + zdvih, Y1 = y1, W = D.Rozchod * k + .146 * kw };
        }

        void BezCudzich() { foreach (var c in cudzie.Values) c.telo.Destroy(); cudzie.Clear(); }
        void Jadra(double dt)
        {
            var su = new HashSet<int>(); foreach (var d in Druhi)
            {
                var p = d.P - new double3(Zem.Ox, 0, Zem.Oz); double dx = p.x - Ram.P.x, dz = p.z - Ram.P.z; if (dx * dx + dz * dz > 900) continue; su.Add(d.Id); if (cudzie.TryGetValue(d.Id, out var c) && (!c.obrys.Rovnaky(d.Obrys) || math.length((double3)(float3)c.telo.Position - p) > 3)) { c.telo.Destroy(); cudzie.Remove(d.Id); c = default; }
                if (!cudzie.ContainsKey(d.Id) && Prienik(new Obdlznik(Ram.P, Ram.Q, Obrys), new Obdlznik(p, d.Q, d.Obrys), out _) > .1) continue; // auto sa zjavilo na našom: jadro príde, až keď ich nárazník roztlačí
                if (!cudzie.ContainsKey(d.Id)) { var bd = BodyDef.Default; bd.Type = BodyType.Kinematic; bd.Position = Fl(p); bd.Rotation = V.Q(d.Q); var o = d.Obrys; c = (svet.CreateBody(bd), o); Kocka(c.telo, Tvrde(.4, 4), new(o.X0 + Jadro, o.Y0, 0), new(o.X1 - Jadro, o.Y1 - .1, 0), o.W - Jadro, o.W - Jadro); cudzie[d.Id] = c; }
                c.telo.GetTransform(out var t); t.Position = (B3Pos)Fl(p); t.Rotation = V.Q(d.Q); c.telo.SetTargetTransform(t, (float)dt, true);
            }
            foreach (var id in new List<int>(cudzie.Keys)) if (!su.Contains(id)) { cudzie[id].telo.Destroy(); cudzie.Remove(id); }
        }

        struct Obdlznik
        { // pôdorys auta
            public double2 C, F, R; public double A, B;
            public Obdlznik(double3 p, double4 q, in Obrys o) { var x = V.Rot(q, new double3(1, 0, 0)); double l = Math.Sqrt(x.x * x.x + x.z * x.z); if (l == 0) l = 1; F = new double2(x.x, x.z) / l; R = new double2(-F.y, F.x); C = new double2(p.x, p.z) + new double2(x.x, x.z) * ((o.X0 + o.X1) / 2); A = (o.X1 - o.X0) / 2; B = o.W; }
            public double2 Roh(int i) => C + F * (A * ((i & 1) != 0 ? 1 : -1)) + R * (B * ((i & 2) != 0 ? 1 : -1));
            public bool Vnutri(double2 p) { p -= C; return Math.Abs(math.dot(p, F)) <= A + .02 && Math.Abs(math.dot(p, R)) <= B + .02; }
            public double Dosah(double2 u) => A * Math.Abs(math.dot(F, u)) + B * Math.Abs(math.dot(R, u));
        }
        /// Ako hlboko sa dva obdĺžniky prekrývajú a ktorým smerom sa majú odtlačiť.
        static double Prienik(in Obdlznik A, in Obdlznik C, out double2 n) { var od = A.C - C.C; double h = 1e9; n = 0; for (int i = 0; i < 4 && h > 0; i++) { var u = i == 0 ? A.F : i == 1 ? A.R : i == 2 ? C.F : C.R; double s = math.dot(od, u), e = A.Dosah(u) + C.Dosah(u) - Math.Abs(s); if (e < h) { h = e; n = s < 0 ? -u : u; } } return h; }
        void Naraznik()
        {
            kroky++; if (Druhi.Count == 0) return; var b = Ram; var A = new Obdlznik(b.P, b.Q, Obrys); foreach (var d in Druhi)
            {
                var p = d.P - new double3(Zem.Ox, 0, Zem.Oz); double px = p.x - b.P.x, pz = p.z - b.P.z; if (Math.Sqrt(px * px + pz * pz) > 14 * k + 8 || Math.Abs(p.y - b.P.y) > 1.6) { d.Dotyka = false; continue; }
                var C = new Obdlznik(p, d.Q, d.Obrys); double h = Prienik(A, C, out var n); if (h <= 0) { d.Dotyka = false; continue; }
                double2 c = 0; int m4 = 0; for (int i = 0; i < 4; i++) { var r = A.Roh(i); if (C.Vnutri(r)) { c += r; m4++; } r = C.Roh(i); if (A.Vnutri(r)) { c += r; m4++; } } c = m4 > 0 ? c / m4 : (A.C + C.C) / 2;
                bool jemne = !cudzie.ContainsKey(d.Id); /* zjavilo sa na našom: odtlačia sa bez prevrátenia */ var at = new double3(c.x, jemne ? b.C.y : b.P.y + .8 * k, c.y); var rv = b.RychBodu(at) - d.Rych; double M = Kg, m = Math.Min(M, d.Kg), spolu = M * d.Kg / (M + d.Kg), Kp = G * m / Jadro, vn = rv.x * n.x + rv.z * n.y, F = V.Clamp(Kp * Math.Min(h, .6) - vn * .9 * Math.Sqrt(Kp * spolu), 0, (jemne ? .9 : 4) * m * G);
                double tx = rv.x - n.x * vn, tz = rv.z - n.y * vn, tl = Math.Sqrt(tx * tx + tz * tz), t = .3 * F * Math.Min(1, tl / .3) / (tl == 0 ? 1 : tl);
                // Náraz: hybnosť si autá vymenia hneď pri prvom dotyku, každý hráč ju pripočíta svojmu autu. Bez toho by druhé auto pôsobilo ako múr.
                double vr = (d.Rych.x - b.Rych.x) * n.x + (d.Rych.z - b.Rych.z) * n.y; if (!d.Dotyka && vn < -.8) { Zv.Narazy.Add((-vn, 11, 4)); if (vr > 1 && d.Kedy < kroky - 200) { d.Kedy = kroky; d.Razy = 20; d.Raz = 1.1 * vr * spolu / (20 * Krok); d.Kam = n; } } d.Dotyka = true;
                if (d.Razy > 0) { d.Razy--; b.Tlac(new double3(d.Kam.x, 0, d.Kam.y) * d.Raz, new double3(c.x, b.C.y, c.y)); } b.Tlac(new double3(n.x * F - tx * t, 0, n.y * F - tz * t), at);
            }
        }
        /// Lano medzi dvomi autami je dlhšie a pružnejšie: druhé auto vidíme s oneskorením a tuhé lano by sa rozkmitalo. Obaja počítajú tú istú silu, každý na svojom aute.
        void Kineticke(Lano c)
        {
            double M = Math.Min(Kg, c.Kg), max = c.Najviac = 1.4 * M * G; var a = Ram.Bod(c.At); var d = c.Kotva - VoSvete(a); double l = math.length(d); if (l == 0) l = 1; var u = d / l; double v = math.dot(c.Rych - Ram.RychBodu(a), u), e = c.Napnute = l - c.Dlzka;
            c.Sila = e > 0 && e < 8 ? V.Clamp(max * Math.Min(1, e / Pruznost) + v * M * 1.6, 0, max) : 0; if (c.Sila > 0) Ram.Tlac(u * c.Sila, a);
        }
        /// Ťahá nás práve niekto? Potom auto bez pedálov nedrží brzda.
        public bool Tahane { get { foreach (var l in LanaDruhych) if (l.Sila > .015 * Kg * G) return true; return false; } }

        // ---------- auto iného hráča: rovnaké údaje pre kreslenie a zvuk, ale bez fyziky ----------
        public bool Daleko; // zďaleka sa pneumatika nestláča
        public void BezFyziky() { Zem.Ox = Zem.Oz = 0; Medzi = 1; for (int i = 0; i < Telesa.Length; i++) Telesa[i] = new Teleso { P = new double3(0, -50, 0), Q = V.Bez, P0 = new double3(0, -50, 0), Q0 = V.Bez }; for (int i = 0; i < nw; i++) Pod[i] = new PodKolesom(); }
        // ---------- auto na rampe: hýbe sa ním ako celkom, fyzika zatiaľ stojí ----------
        double3[] drzP; double4[] drzQ; double[] drzN;
        public bool Drzane => drzP != null;
        /// Zapamätá si, ako auto stojí. Potom sa dá premiestniť cez Drz a cez Pust sa vráti presne sem.
        public void Uchop() { drzP = Array.ConvertAll(Telesa, b => VoSvete(b.P)); drzQ = Array.ConvertAll(Telesa, b => b.Q); drzN = (double[])Natoc.Clone(); }
        /// p, q: kde má byť rám vo svete; kolesa: o koľko metrov sa odkotúľali
        public void Drz(double3 p, double4 q, double kolesa = 0)
        {
            var o = V.Inv(drzQ[0]); var t = V.Nas(q, o); double uhol = kolesa / RR, h = -uhol / 2; for (int i = 0; i < Telesa.Length; i++) { var b = Telesa[i]; b.P = b.P0 = p + V.Rot(t, drzP[i] - drzP[0]) - new double3(Zem.Ox, 0, Zem.Oz); b.Q = V.Nas(t, drzQ[i]); if (i >= hub0) b.Q = V.Nas(b.Q, new double4(0, 0, Math.Sin(h), Math.Cos(h))); b.Q0 = b.Q; b.C = b.P + V.Rot(b.Q, b.Com); b.Rych = b.W = 0; }
            for (int i = 0; i < nw; i++) Natoc[i] = Natoc0[i] = drzN[i] + uhol; Kardan0 = Kardan; Rychlost = OtackyMotora = 0; Array.Clear(Preklz, 0, nw);
        }
        public void Pust() { if (drzP == null) return; Array.Copy(drzN, Natoc, nw); drzP = null; drzQ = null; Citaj(); Zapamataj(); Skutocne(); }
        /// Koleso a čap sedia na svojej náprave, preto po sieti chodí len ich natočenie.
        public void Usad()
        {
            for (int i = 0; i < nk; i++) { var o = Telesa[1 + D.Riadene[i >> 1]]; TelCap(i).P = o.Bod(new double3(0, 0, Str(i) * D.Cap * k)); }
            for (int i = 0; i < nw; i++) { var o = Telesa[Nosic(i)]; var b = Telesa[hub0 + i]; b.P = o.Bod(new double3(0, 0, Str(i) * (CapKolesa(i) >= 0 ? D.Rozchod - D.Cap : D.Rozchod) * k)); b.Q = V.Nas(o.Q, new double4(0, 0, Math.Sin(-Natoc[i] / 2), Math.Cos(Natoc[i] / 2))); b.Rych = Ram.Rych; }
            foreach (var b in Telesa) { b.P0 = b.P; b.Q0 = b.Q; b.C = b.P; } Array.Copy(Natoc, Natoc0, nw); Kardan0 = Kardan;
        }
        /// Blato a voda pod kolesami pre zvuk a kreslenie.
        public void Povrch()
        {
            for (int i = 0; i < nw; i++) { var b = Telesa[hub0 + i]; var t = Pod[i]; double x = b.P.x, z = b.P.z; Svet.Teren.Zisti(x, z, out t.Povrch); t.Blato = V.Clamp((t.Povrch.Blato - .2) / .5, 0, 1); t.Kolaj = Math.Max(0, -Svet.Kolaje.V(x, z)); t.Hladina = Svet.Voda.V(x, z); t.Ponor = V.Clamp((t.Hladina - b.P.y + RR) / (2 * RR), 0, 1); }
        }
    }
}
