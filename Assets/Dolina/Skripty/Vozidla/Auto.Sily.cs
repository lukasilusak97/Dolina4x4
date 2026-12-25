using System;
using Dolina.Svet;
using Unity.Mathematics;

namespace Dolina.Vozidla
{
    /// Lano navijaka. Kotva je vo svete, At na ráme.
    /// Hrac: číslo hráča, o ktorého auto je zachytené (Kon: vpredu alebo vzadu), inak -1; Rych a Kg sú rýchlosť a hmotnosť toho auta.
    public class Lano { public double3 Kotva, At, Rych; public double Dlzka, Sila, Najviac, Napnute, Kg; public bool Taha, Vpredu, Kon; public int Stroj = -1; /* číslo vozidla, o ktoré je zaháknuté */ }

    public partial class Auto
    {
        readonly int[] naDoraze;
        void Pruzenie()
        {
            var r = Ram; var x = V.Rot(r.Q, new double3(1, 0, 0)); for (int a = 0; a < n; a++)
            {
                var A = Telesa[1 + a]; bool pr = D.Osi[a].Predna; double sw = (pr ? 1500 : 900) * tq * U.Stabilizator;
                foreach (var s in pruziny[a]) { var p = r.Bod(s.B); var q = A.Bod(s.A); var d = p - q; double L = math.length(d), c = s.L - L, F = Math.Max(0, F0 + spK * c + (pr ? nq[a] : 0) + (c > 0 || pr ? nh[a] * c : 0)); if (c > spHore) F += spDoraz * (c - spHore); var u = d * (F / L); r.Tlac(u, p); A.Tlac(-u, q); }
                for (int i = 0; i < 2; i++)
                {
                    var s = tlmice[a][i]; var p = r.Bod(s.B); var q = A.Bod(s.A); var d = p - q; double L = math.length(d); var u = d / L; double v = math.dot(r.RychBodu(p) - A.RychBodu(q), u), F = -cs * ntl[a] * v; int kde = L > s.L + spDolu ? 1 : L < s.L - spHore ? -1 : 0, si = a * 2 + i;
                    if (kde != 0 && naDoraze[si] == 0) Zv.Doraz[si] = Math.Max(Zv.Doraz[si], Math.Abs(v)); naDoraze[si] = kde; Zv.Pruzenie[a] = Math.Max(Zv.Pruzenie[a], Math.Abs(v)); if (L > s.L + spDolu) F -= spDoraz * (L - s.L - spDolu); r.Tlac(u * F, p); A.Tlac(u * -F, q);
                }
                double naklon = math.dot(math.cross(V.Rot(r.Q, new double3(0, 0, 1)), V.Rot(A.Q, new double3(0, 0, 1))), x); r.Krut(x * (sw * naklon)); A.Krut(x * (-sw * naklon)); // stabilizátor
            }
        }

        /// smery kolesa: Z os otáčania, X dopredu, Y hore
        static void Smery(double4 q, out double3 X, out double3 Y, out double3 Z) { Z = V.Rot(q, new double3(0, 0, 1)); Y = V.Norm(new double3(-Z.y * Z.x, 1 - Z.y * Z.y, -Z.y * Z.z)); X = math.cross(Y, Z); }
        /// Výšky zeme pod behúňom (3 x 25 bodov) pre deformáciu nakreslenej pneumatiky; c je stred kolesa vo svete.
        public void Odtlacok(double3 c, double4 q, float[] von)
        {
            if (Daleko) { Array.Fill(von, -999f); return; }
            Smery(q, out var X, out var Y, out var Z); c -= new double3(Zem.Ox, 0, Zem.Oz);
            for (int j = 0; j < 3; j++) for (int i = 0; i < Pneumatika.NX; i++) { var p = c + X * (Pneumatika.Dx[i] * kw) + Z * ((j - 1) * Pneumatika.DZ * kw) - Y * (Pneumatika.Dole[i] * kw); von[j * Pneumatika.NX + i] = (float)Zem.V(p.x, p.z, out _, out _); }
        }

        void Guma(int i, double dt)
        {
            var ty = Pod[i]; var b = Telesa[hub0 + i]; Plava(b, ty); var C = b.P; Smery(b.Q, out var X, out var Y, out var Z); double P = 0, nx = 0, nz = 0; double3 c = 0;
            for (int j = 0; j < 3; j++)
            {
                var stred = C + Z * ((j - 1) * Pneumatika.DZ * kw); for (int q = 0; q < Pneumatika.NX; q++)
                { var o = stred + X * (Pneumatika.Dx[q] * kw) - Y * (Pneumatika.Dole[q] * kw); double g = Zem.V(o.x, o.z, out double gx, out double gz), p = g - o.y; if (p > 0) { P += p; nx -= p * gx; nz -= p * gz; c.x += p * o.x; c.y += p * g; c.z += p * o.z; } }
            }
            ref var st = ref behun[i]; if (P < 1e-6) { st = 0; Zataz[i] *= .8; Preklz[i] = 0; return; }
            if (ty.Blato > 0) { double q = .82 * ty.Blato; nx += (-ty.Gx * P - nx) * q; nz += (-ty.Gz * P - nz) * q; } // stena koľaje v blate povolí; jej odpor je už vo valivom odpore, kopec ostáva
            var sm = new double3(nx / P, 1, nz / P); var N1 = V.Norm(sm); var toC = c / P - C; double dist = math.length(toC), sad = Math.Max(0, RR - dist); var arm = toC * ((RR - sad / 3) / dist); // účinný polomer odvaľovania
            var R = b.RychSkut + math.cross(b.WSkut, arm); double N = Math.Max(0, kn * P * math.length(sm) - Pneumatika.Tlmenie * f * tau / k * math.dot(R, N1) * Math.Min(1, P / (.15 * k))); Zataz[i] += (N - Zataz[i]) * .1;
            // trenie: poddajný behúň, ktorý drží, kým sila neprekročí hranicu prilnavosti
            var t1 = V.Norm(X - N1 * math.dot(X, N1)); var t2 = math.cross(t1, N1); double su = math.dot(R, t1), sv = math.dot(R, t2), w = math.dot(b.W, Z), wr = Math.Abs(w) * RR, sy = V.Clamp((Math.Sqrt(su * su + sv * sv) / Math.Max(wr, .5) - .15) / .35, 0, 1);
            double lim = (ty.T.Vrchol + (ty.T.Smyk - ty.T.Vrchol) * sy) * N, kt = Math.Max(30000 * f / k, Math.Min(260000 * f / k, lim / ty.T.K)), ct = Pneumatika.Ct * f * tau / k; // šmyková deformácia pôdy K podľa Janosiho
            st.x += su * dt; st.y = (st.y + sv * dt) / (1 + wr * dt / (.35 * k)); double f1 = -kt * st.x - ct * su, f2 = -kt * st.y - ct * sv, ff = Math.Sqrt(f1 * f1 + f2 * f2); if (ff > lim) { double q = lim / (ff == 0 ? 1 : ff); f1 *= q; f2 *= q; st.x = -f1 / kt; st.y = -f2 / kt; }
            Preklz[i] = su; b.Tlac(N1 * N + t1 * f1 + t2 * f2, C + arm);
            if (ty.Makke) { double v = math.dot(b.Rych, t1); b.Tlac(t1 * (-Math.Sign(v) * Math.Min(ty.T.Odpor * N, Math.Abs(v) * 90 * f / dt)), b.C); } // zaborené koleso tlačí pôdu pred sebou, to uberá zo záberu
            else b.Krut(Z * (-Math.Sign(w) * Math.Min(ty.T.Odpor * N * RR, Math.Abs(w) * .25 * IW / dt)));
        }
        void Plava(Teleso b, PodKolesom ty)
        { // pneumatika je plná vzduchu a nadnáša
            if (!(ty.Ponor > .02)) return; double vx = b.Rych.x - ty.PrudX, vz = b.Rych.z - ty.PrudZ, v = Math.Sqrt(vx * vx + vz * vz), q = ty.Ponor * (60 + 135 * v) * k * k;
            b.Tlac(new double3(-vx * q, 1000 * G * .115 * k * k * k * ty.Ponor - b.Rych.y * 160 * k * k * ty.Ponor, -vz * q), b.C); b.Krut(b.W * (-2.5 * ty.Ponor * k * k * k * k));
        }

        void Dotyk(double dt)
        { // povrch pod každým kolesom, vyjazdené koľaje a voda
            var te = Svet.Teren; for (int i = 0; i < nw; i++)
            {
                var b = Telesa[hub0 + i]; var t = Pod[i]; double x = b.P.x + Zem.Ox, z = b.P.z + Zem.Oz; te.Zisti(x, z, out t.Povrch); var s = t.Povrch; bool most = false; foreach (var d in Svet.Stavby.mosty) if (d.Nad(x, z)) most = true;
                double m = most ? 0 : V.Clamp((s.Blato - .2) / .5, 0, 1); t.T = Pneumatika.Zmes(most || s.Skala > .5 ? Pneumatika.Skala : Pneumatika.Hlina, Pneumatika.Blato, m); t.Makke = m > .4; t.Blato = m; { double u = U.Drzi(s, most || s.Skala > .5, m, t.Ponor > .02); t.T.Vrchol *= u; t.T.Smyk *= u; t.T.Odpor *= U.Odpor + (U.OdporBlata - U.Odpor) * m; }
                // Koleso sa zabára podľa zaťaženia, preklzom sa zahrabáva až na pevné dno. Odpor rastie s hĺbkou koľaje a s rýchlosťou.
                double v = Math.Sqrt(b.Rych.x * b.Rych.x + b.Rych.z * b.Rych.z), sl = Math.Abs(Preklz[i]), Dm = most ? 0 : Teren.HlbkaBlata(x, z, s.Blato), ma = Math.Max(0, -Svet.Kolaje.V(x, z)), q = V.Clamp(Zataz[i] / N0 * tlakVBlate, 0, 1.6);
                double sadla = Dm * (.30 + .26 * q) + .012, hrabe = Math.Min(Dm + .012, Math.Max(ma, sadla) + sl * dt * .035 * m), hl = Math.Max(sadla, hrabe); t.Kolaj = Math.Min(ma, hl); t.Hlbka = Dm; t.Gx = (te.V(x + .6, z) - te.V(x - .6, z)) / 1.2; t.Gz = (te.V(x, z + .6) - te.V(x, z - .6)) / 1.2;
                t.T.Odpor += m * 1.05 * Math.Pow(V.Clamp(t.Kolaj / (2 * RR), 0, 1), .7) + m * v * (.006 + .03 * t.Kolaj); t.T.Vrchol *= 1 - .22 * m * V.Clamp(t.Kolaj / .3, 0, 1);
                if (!most && Zataz[i] > .14 * N0 && (v > .1 || sl > .15)) { var a = V.Rot(b.Q, new double3(0, 0, 1)); double l = Math.Sqrt(a.x * a.x + a.z * a.z); if (l == 0) l = 1; Svet.Kolaje.Odtlac(x, z, a.z / l, -a.x / l, hl, V.Clamp((v * .9 + sl * .5) * dt * 6, 0, .6), .10 + .26 * m, k); Zem.Zabudni(x, z); }
                t.Hladina = Svet.Voda.V(x, z); t.Ponor = V.Clamp((t.Hladina - b.P.y + RR) / (2 * RR), 0, 1); Svet.Voda.Prud(x, z, out t.PrudX, out t.PrudZ);
            }
            foreach (var e in pod) { var b = Telesa[e.B]; double x = b.P.x + Zem.Ox, z = b.P.z + Zem.Oz; te.Zisti(x, z, out var s); e.Hlbka = Teren.HlbkaBlata(x, z, s.Blato); e.Zem = e.Hlbka > .02 ? Svet.Zem(x, z) : -99; e.Hladina = Svet.Voda.V(x, z); Svet.Voda.Prud(x, z, out e.Px, out e.Pz); }
        }
        /// Skriňa nápravy a rám, ktoré sa dotknú blata, ho hrnú pred sebou a čiastočne na ňom ležia; voda auto nadnáša, brzdí a prúd ho tlačí.
        void BlatoAVoda()
        {
            Ponorene = 0; double dlhy = rozvor / (2.6 * k); foreach (var e in pod)
            {
                var b = Telesa[e.B]; bool r = e.B == 0; double dole = b.P.y + (r ? .52 : -.13) * k + (r ? zdvih : 0), w = (r ? .7 * dlhy : .55) * k, d = V.Clamp(e.Zem - dole, 0, Math.Min(.35 * k, e.Hlbka + .03));
                if (d > 0 && e.Hlbka > .02) { double v = Math.Sqrt(b.Rych.x * b.Rych.x + b.Rych.z * b.Rych.z), F = w * d * (8500 + 6000 * v), q = F * Math.Min(1, v / .12) / Math.Max(v, .12); Ponorene = Math.Max(Ponorene, d); b.Tlac(new double3(-b.Rych.x * q, w * .40 * 24000 * k * Math.Min(1, d / (.16 * k)) - b.Rych.y * 900 * f, -b.Rych.z * q), b.C); }
                double im = e.Hladina - dole; if (im <= 0) continue; double kk = k * k * (r ? dlhy : 1), a = (r ? 1.1 * Math.Min(im / k, .35) : .2) * kk, vx = b.Rych.x - e.Px, vz = b.Rych.z - e.Pz, vv = Math.Sqrt(vx * vx + vz * vz);
                b.Tlac(new double3(-vx * vv * 500 * a, 1000 * G * kk * k * (r ? .10 * Math.Min(1, im / (.3 * k)) : .018 * Math.Min(1, im / (.28 * k))) - b.Rych.y * 300 * a, -vz * vv * 500 * a), b.C);
            }
        }

        // ---------- navijak: lano len ťahá, bubon ho skracuje, kým stačí jeho sila ----------
        public Lano Lano; public double DlzkaLana => Lano == null ? 0 : math.length(VoSvete(Ram.Bod(Lano.At)) - Lano.Kotva);
        public Lano Zahakuj(double3 kotva, bool vpredu) { var c = new Lano { Kotva = kotva, Vpredu = vpredu, At = Hak(vpredu) }; c.Dlzka = math.length(VoSvete(Ram.Bod(c.At)) - kotva) + .15; return Lano = c; }
        void Navijak()
        {
            foreach (var l0 in LanaDruhych) Kineticke(l0); var c = Lano; if (c == null) return;
            if (c.Stroj >= 0) { if (c.Taha && c.Sila < c.Najviac * .97 && c.Dlzka > 3) c.Dlzka = Math.Max(3, c.Dlzka - (c.Sila > 0 ? 1 : 3) * .8 * U.RychlostLana * Krok); Kineticke(c); if (c.Napnute > Pruznost * 1.3) c.Dlzka += c.Napnute - Pruznost * 1.3; return; }
            var a = Ram.Bod(c.At); var d = c.Kotva - VoSvete(a); double l = math.length(d), max = MB * G * 1.4 * U.SilaLana; var u = d / l; double v = -math.dot(Ram.RychBodu(a), u); if (c.Taha && c.Sila < max * .97 && c.Dlzka > 3) c.Dlzka = Math.Max(3, c.Dlzka - (c.Sila > 0 ? 1 : 3) * .8 * U.RychlostLana * Krok);
            double e = l - c.Dlzka; c.Sila = e > 0 ? V.Clamp(max * e / (.22 * k) + v * MB * 3, 0, max) : 0; if (e > .3 * k) c.Dlzka = l - .3 * k; if (c.Sila > 0) Ram.Tlac(u * c.Sila, a);
        }
    }
}
