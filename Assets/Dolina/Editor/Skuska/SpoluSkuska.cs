using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using Dolina.Siet;
using Dolina.Svet;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Dolina.Editor
{
    /// Spoločná hra bez obrazu: viac hier v jednom procese spojených cez skutočné sokety na 127.0.0.1.
    /// pwsh nastroje/unity.ps1 Dolina.Editor.SpoluSkuska.Spusti
    public static class SpoluSkuska
    {
        class H { public string Meno; public Krajina Svet; public Vodic V; public Spolocna S; public Vstup Vstup; public double3 P => V.Auto.VoSvete(V.Auto.Ram.P); }
        static readonly List<H> hry = new(); static double cas = 100; static int zle; static readonly IPAddress Tu = IPAddress.Loopback;
        static void Over(string co, bool ok) { if (!ok) zle++; Debug.Log($"SKUSKA {(ok ? "ok" : "ZLE")}: {co}"); }
        static H Nova(string meno, string auto, double x, double z, double yaw) { var h = new H { Meno = meno, Svet = Krajina.Nacitaj() }; h.V = new Vodic(new Zostava(auto), h.Svet); h.V.Postav(x, z, yaw); hry.Add(h); return h; }
        static void Chod(double s) { for (double t = 0; t < s; t += 1 / 60.0) { cas += 1 / 60.0; foreach (var h in hry) { h.S?.Krok(cas); h.V.Krok(1 / 60.0, h.Vstup); } if (hry.Count(h => h.S != null) > 1) Thread.Sleep(1); } }
        static void Pripoj(H h) { h.S = new Spolocna(new Relacia(h.Meno, Hrac.Text(h.V.Zostava), h.Svet.Kolaje, new IPEndPoint(Tu, Adresy.Port), cas), h.Svet, () => h.V); }
        /// Koľko štvorcov s koľajami majú dve hry spolu a koľko z nich sa líši.
        static (int spolu, int ine) Porovnaj(H a, H b) { var k = new HashSet<int>(a.Svet.Kolaje.Vsetky()); k.UnionWith(b.Svet.Kolaje.Vsetky()); sbyte[] p = new sbyte[64], q = new sbyte[64]; int ine = 0; foreach (var c in k) { a.Svet.Kolaje.Citaj(c, p); b.Svet.Kolaje.Citaj(c, q); if (!p.AsSpan().SequenceEqual(q)) ine++; } return (k.Count, ine); }

        public static void Spusti()
        {
            try { Beh(); } catch (Exception e) { zle++; Debug.LogException(e); }
            foreach (var h in hry) { h.S?.Dispose(); h.V.Dispose(); } Debug.Log($"SKUSKA spolu hotové, chýb {zle}"); EditorApplication.Exit(zle == 0 ? 0 : 1);
        }
        static void Beh()
        {
            // úsek cesty, kde je najviac blata
            var s0 = Krajina.Nacitaj(); double bx = 0, bz = 0, by = 0, naj = -1; foreach (var c in s0.Mapa.cesty) for (int i = 0; i + 95 < c.p.Length; i += 3) { double m = 0; for (int j = 0; j < 90; j += 9) { s0.Teren.Zisti(c.p[i + j], c.p[i + j + 1], out var p); m += p.Blato; } if (m > naj) { naj = m; bx = c.p[i]; bz = c.p[i + 1]; by = Math.Atan2(-(c.p[i + 4] - bz), c.p[i + 3] - bx); } }
            Debug.Log($"SKUSKA blato {naj:0.0} v bode {bx:0} {bz:0}"); var A = Nova("Adam", "4x4", bx, bz, by); A.S = new Spolocna(new Relacia(A.Meno, Hrac.Text(A.V.Zostava), A.Svet.Kolaje, Tu), A.Svet, () => A.V); A.V.Vsetky = true; A.Vstup.Plyn = true; Chod(9); A.Vstup = default; Chod(3); Debug.Log($"SKUSKA prešiel {math.length(A.P - new double3(bx, A.P.y, bz)):0} m");
            int sam = A.Svet.Kolaje.Vsetky().Count; Over($"hostiteľ sám vyjazdil {sam} štvorcov", sam > 20);
            using (var h = new Hladanie(Tu)) { for (int i = 0; i < 60 && h.Hry.Count == 0; i++) { cas += .02; h.Krok(cas); A.S.Krok(cas); Thread.Sleep(2); } Over("hra sa našla: " + (h.Hry.Count > 0 ? $"{h.Hry[0].Meno}, hráčov {h.Hry[0].Hracov}, {h.Hry[0].Kde}" : "nič"), h.Hry.Count == 1 && h.Hry[0].Meno == "Adam" && h.Hry[0].Hracov == 1 && h.Hry[0].Verzia == Relacia.Verzia); }
            // nováčik
            var B = Nova("Barbora", "6x6", -600, 600, 0); B.V.Zostava.Naklad.Pridaj(Naklad.Typy[0]); B.V.Naloz(); B.Vstup.Plyn = true; Chod(3); B.Vstup = default; Pripoj(B); Chod(2); Over($"pripojená, miesto {B.S.Siet.Ja}, vidia sa", B.S.Siet.Ja == 1 && A.S.Duchovia.Count == 1 && B.S.Duchovia.Count == 1 && B.S.Duchovia[0].Hrac.Meno == "Adam");
            Over("náklad druhého je vidno", A.S.Duchovia[1].Vodic.Zostava.Naklad.Veci.Count == 1); var r = Porovnaj(A, B); Over($"nováčik dostal koľaje: {r.spolu} štvorcov, iných {r.ine}", r.spolu >= sam && r.ine == 0);
            var pa = A.P; bool volne = Spolocna.Volne(B.Svet, pa.x, pa.z, B.S.Duchovia.Values.Select(d => d.Druhy.P), out var nx, out var nz, out var ny); B.V.Postav(nx, nz, ny); Chod(2); Over($"nováčik začal {math.length(B.P - A.P):0.0} m od hostiteľa", volne && math.length(B.P - A.P) is > 11 and < 40);
            double chyba = Math.Max(math.length(A.S.Duchovia[1].Druhy.P - B.P), math.length(B.S.Duchovia[0].Druhy.P - A.P)); Over($"stojace autá sú u oboch na tom istom mieste, rozdiel {chyba * 100:0.0} cm", chyba < .05); var koleso = B.V.Auto.VoSvete(B.V.Auto.TelKoleso(5).P); Over("koleso druhého auta sedí", math.length(A.S.Duchovia[1].Vodic.Auto.TelKoleso(5).P - koleso) < .05);
            // obaja jazdia tým istým blatom
            var f = new double3(Math.Cos(by), 0, -Math.Sin(by)); A.V.Postav(bx, bz, by); B.V.Postav(bx - f.x * 16, bz - f.z * 16, by); Chod(1); A.Vstup.Plyn = B.Vstup.Plyn = true; double najv = 0; for (int i = 0; i < 40; i++) { Chod(.25); najv = Math.Max(najv, math.length(A.S.Duchovia[1].Druhy.P - B.P)); } A.Vstup = B.Vstup = default; Chod(4);
            r = Porovnaj(A, B); Over($"spoločné koľaje: {r.spolu} štvorcov, iných {r.ine}; obraz druhého auta mešká najviac {najv:0.0} m", r.spolu > sam && r.ine == 0 && najv < 4);
            // náraz: B stojí na neutráli, A doň zozadu narazí
            var (rx, rz, ryaw) = Rovina(s0); f = new double3(Math.Cos(ryaw), 0, -Math.Sin(ryaw)); B.V.Postav(rx, rz, ryaw); A.V.Postav(rx - f.x * 16, rz - f.z * 16, ryaw); B.V.Prevodovka.Zarad(Volic.N); Chod(1.5); var b0 = B.P; A.Vstup.Plyn = true; double vb = 0, va = 0, blizko = 1e9;
            for (int i = 0; i < 100; i++) { Chod(.05); va = Math.Max(va, A.V.Auto.Rychlost); vb = Math.Max(vb, Math.Abs(B.V.Auto.Rychlost)); blizko = Math.Min(blizko, math.length(A.P - B.P)); } A.Vstup = default; Chod(1); double posun = math.dot(B.P - b0, f);
            Over($"náraz {va * 3.6:0} km/h posunul druhé auto o {posun:0.0} m, najrýchlejšie {vb * 3.6:0} km/h, najbližšie {blizko:0.0} m", posun > .3 && posun < 40 && vb < va * 1.3 && blizko > 3 && A.V.Auto.Vzpriamene > .8 && B.V.Auto.Vzpriamene > .8);
            // ťahanie: A je pred B, lano ide zozadu A na predok B
            B.V.Postav(rx, rz, ryaw); A.V.Postav(rx + f.x * 14, rz + f.z * 14, ryaw); B.V.Prevodovka.Zarad(Volic.A); Chod(1.5); bool nasiel = Navijak.NajdiAuto(A.V.Auto, A.S.Haky(), ryaw + Math.PI, out var hak, out bool vpredu); Over($"navijak našiel predok druhého auta, {nasiel} {hak.Kon} {vpredu}, vzdialenosť {math.length(A.P - B.P):0.0}, vidno {A.S.Duchovia[1].Vidno}, zmeny {A.S.Duchovia[1].Druhy.P - B.P}", nasiel && hak.Hrac == 1 && hak.Kon && !vpredu); if (!nasiel) return; A.S.Zahakuj(hak, vpredu);
            b0 = B.P; double sila = 0, rozostup = 0, predtym = 0, trh = 0; A.Vstup.Plyn = true; for (int i = 0; i < 160; i++) { Chod(.05); foreach (var l in B.V.Auto.LanaDruhych) sila = Math.Max(sila, l.Sila); trh = Math.Max(trh, Math.Abs(B.V.Auto.Rychlost - predtym) / .05); predtym = B.V.Auto.Rychlost; rozostup = Math.Max(rozostup, math.length(A.P - B.P)); }
            A.Vstup = default; posun = math.length(B.P - b0); Over($"ťahané auto prešlo {posun:0.0} m, sila {sila / 9810:0.0} t, najväčšie zrýchlenie {trh:0.0} m/s2, rozostup do {rozostup:0.0} m", posun > 1.5 && trh < 25 && rozostup < 25); Chod(1); A.V.Auto.Lano = null; Chod(.5); Over("lano uvoľnené aj u druhého", B.V.Auto.LanaDruhych.Count == 0);
            // väčšie auto ťahá menšie
            A.V.Postav(rx, rz, ryaw); B.V.Postav(rx + f.x * 14, rz + f.z * 14, ryaw); Chod(1.5); if (Navijak.NajdiAuto(B.V.Auto, B.S.Haky(), ryaw + Math.PI, out hak, out vpredu)) B.S.Zahakuj(hak, vpredu); b0 = A.P; trh = predtym = 0; B.Vstup.Plyn = true; for (int i = 0; i < 160; i++) { Chod(.05); trh = Math.Max(trh, Math.Abs(A.V.Auto.Rychlost - predtym) / .05); predtym = A.V.Auto.Rychlost; } B.Vstup = default; posun = math.length(A.P - b0); Over($"nákladiak potiahol terénne auto o {posun:0.0} m, najväčšie zrýchlenie {trh:0.0} m/s2", posun > 10 && trh < 40); B.V.Auto.Lano = null; Chod(.5);
            // navíjanie k druhému autu
            B.V.Postav(rx, rz, ryaw); A.V.Postav(rx + f.x * 18, rz + f.z * 18, ryaw); A.V.Motor.Nastartuj(A.V.Zostava.Motor); Chod(3); if (Navijak.NajdiAuto(A.V.Auto, A.S.Haky(), ryaw + Math.PI, out hak, out vpredu)) A.S.Zahakuj(hak, vpredu); double l0 = A.V.Auto.DlzkaLana; A.Vstup.Navijaj = true; Chod(6); A.Vstup = default; Over($"navijak skrátil lano z {l0:0.0} na {A.V.Auto.DlzkaLana:0.0} m", l0 > 0 && A.V.Auto.DlzkaLana < l0 - 1.5); A.V.Auto.Lano = null;
            // auto sa postaví rovno na druhé: majú sa pokojne roztlačiť, nie vystreliť
            B.V.Postav(rx, rz, ryaw); A.V.Postav(rx + 1, rz + 1, ryaw + .4); double naj2 = 0; for (int i = 0; i < 80; i++) { Chod(.05); naj2 = Math.Max(naj2, Math.Max(math.length(A.V.Auto.Ram.Rych), math.length(B.V.Auto.Ram.Rych))); } Over($"prekryté autá sa roztlačili na {math.length(A.P - B.P):0.0} m, najrýchlejšie {naj2:0.0} m/s, vzpriamené {A.V.Auto.Vzpriamene:0.00} {B.V.Auto.Vzpriamene:0.00}", naj2 < 8 && A.V.Auto.Vzpriamene > .7 && B.V.Auto.Vzpriamene > .7);
            // zmena vozidla
            var st = B.P; B.V.Dispose(); B.V = new Vodic(new Zostava("8x8"), B.Svet); B.V.Postav(st.x, st.z, ryaw); Chod(1); Over("druhý vidí nové vozidlo", A.S.Duchovia[1].Vodic.Zostava.Podvozok.Id == "8x8" && A.S.Duchovia[1].Vidno);
            // tretí, štvrtý a piaty
            var ini = new List<Relacia>(); foreach (var m in new[] { "Cyril", "Dana", "Emil" }) { var c = new Relacia(m, "4x4|valnik|", new Kolaje(), new IPEndPoint(Tu, Adresy.Port), cas); ini.Add(c); for (int i = 0; i < 40; i++) { cas += .02; foreach (var q in ini) q.Krok(cas, () => null); foreach (var h in hry) h.S.Krok(cas); Thread.Sleep(1); } }
            Over($"štyria hráči, piaty nie: {ini[2].Preco}", A.S.Siet.Hraci.Count == 3 && B.S.Siet.Hraci.Count == 3 && ini[0].Ja == 2 && ini[1].Ja == 3 && ini[0].Hraci.Count == 3 && !ini[2].Bezi && ini[2].Preco.Contains("plná")); ini[0].Dispose(); ini[1].Dispose(); Chod(.5); Over("dvaja odišli, dvaja ostali", A.S.Siet.Hraci.Count == 1 && B.S.Siet.Hraci.Count == 1);
            // poškodené údaje nesmú hru zhodiť
            using (var zly = new System.Net.Sockets.TcpClient()) { zly.Connect(Tu, Adresy.Port); var smeti = new byte[4000]; new System.Random(1).NextBytes(smeti); zly.GetStream().Write(smeti, 0, smeti.Length); Chod(.3); }
            var rnd = new System.Random(2); var dobry = Stav.Zbal(B.V, new Doplnky(), cas, default); for (int i = 0; i < 3000; i++) { var d = (byte[])dobry.Clone(); for (int j = 0; j < 6; j++) d[rnd.Next(d.Length)] = (byte)rnd.Next(256); Stav.Rozbal(d, B.V.Auto.D); Stav.Rozbal(d[..rnd.Next(d.Length)], B.V.Auto.D); } Chod(.5); Over($"poškodené správy hru nezhodili, poloha má {dobry.Length} bajtov", A.S.Siet.Bezi && A.S.Siet.Hraci.Count == 1);
            // hostiteľ odíde
            A.S.Dispose(); A.S = null; for (int i = 0; i < 30; i++) { Chod(.02); Thread.Sleep(2); } Over("po odchode hostiteľa: " + B.S.Siet.Preco, !B.S.Siet.Bezi && B.V.Auto.Druhi.Count == 0);
        }
        /// Rovný a pevný úsek cesty.
        static (double, double, double) Rovina(Krajina s)
        {
            double naj = 1e9; (double, double, double) von = default; foreach (var c in s.Mapa.cesty) for (int i = 30; i + 95 < c.p.Length; i += 9)
            {
                double m = 0, y0 = s.Zem(c.p[i], c.p[i + 1]), yaw = Math.Atan2(-(c.p[i + 4] - c.p[i + 1]), c.p[i + 3] - c.p[i]); for (int j = -20; j <= 60; j += 5) { double x = c.p[i] + Math.Cos(yaw) * j, z = c.p[i + 1] - Math.Sin(yaw) * j; s.Teren.Zisti(x, z, out var p); m += p.Blato * 5 + Math.Abs(s.Zem(x, z) - y0) + (s.Voda.V(x, z) > s.Zem(x, z) ? 50 : 0); int n = 0; s.Prekazky(x, z, 3, o => n++); m += n * 20; }
                if (m < naj) { naj = m; von = (c.p[i], c.p[i + 1], yaw); }
            }
            return von;
        }
    }
}
