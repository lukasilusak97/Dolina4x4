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
        class H { public string Meno; public Krajina Svet; public Park Park; public int Auto; public readonly Clovek Ja = new(); public Spolocna S; public Vstup Vstup; public Stroj M => Park.Stroje[Auto]; public Vodic V => M.Vodic; public double3 P => V.Auto.VoSvete(V.Auto.Ram.P); }
        static readonly List<H> hry = new(); static double cas = 100; static int zle; static readonly IPAddress Tu = IPAddress.Loopback;
        static void Over(string co, bool ok) { if (!ok) zle++; Debug.Log($"SKUSKA {(ok ? "ok" : "ZLE")}: {co}"); }
        static H Nova(string meno, int auto, double x, double z, double yaw) { var h = new H { Meno = meno, Svet = Krajina.Nacitaj(), Auto = auto }; h.Park = new Park(h.Svet, new Zostava("4x4"), new Zostava("6x6"), Stroj.Zaciatocna(2), Stroj.Zaciatocna(3)); foreach (var s in h.Park.Stroje) h.Park.NaZaciatok(s); h.M.Postav(x, z, yaw); h.M.Sedi[0] = 0; h.Ja.P = h.P; hry.Add(h); return h; }
        static void Chod(double s) { for (double t = 0; t < s; t += 1 / 60.0) { cas += 1 / 60.0; foreach (var h in hry) { h.S?.Krok(cas, 1 / 60.0); var p = h.P; h.Svet.Kolaje.Stred(p.x, p.z); bool vediem = h.M.Moje && h.M.Sedi[0] == (h.S?.Ja ?? 0); h.Park.Krok(1 / 60.0, vediem ? h.M : null, h.Vstup); } if (hry.Count(h => h.S != null) > 1) Thread.Sleep(1); } }
        static void Pripoj(H h) { h.S = new Spolocna(new Relacia(h.Meno, h.Svet.Kolaje, new IPEndPoint(Tu, Adresy.Port), cas), h.Park, h.Ja); }
        /// Koľko štvorcov s koľajami majú dve hry spolu a koľko z nich sa líši.
        static (int spolu, int ine) Porovnaj(H a, H b) { var k = new HashSet<int>(a.Svet.Kolaje.Vsetky()); k.UnionWith(b.Svet.Kolaje.Vsetky()); sbyte[] p = new sbyte[64], q = new sbyte[64]; int ine = 0; foreach (var c in k) { a.Svet.Kolaje.Citaj(c, p); b.Svet.Kolaje.Citaj(c, q); if (!p.AsSpan().SequenceEqual(q)) ine++; } return (k.Count, ine); }

        public static void Spusti()
        {
            try { Beh(); } catch (Exception e) { zle++; Debug.LogException(e); }
            foreach (var h in hry) { h.S?.Dispose(); h.Park.Dispose(); } Debug.Log($"SKUSKA spolu hotové, chýb {zle}"); EditorApplication.Exit(zle == 0 ? 0 : 1);
        }
        static void Beh()
        {
            // úsek cesty, kde je najviac blata
            var s0 = Krajina.Nacitaj(); double bx = 0, bz = 0, by = 0, naj = -1; foreach (var c in s0.Mapa.cesty) for (int i = 0; i + 95 < c.p.Length; i += 3) { double m = 0; for (int j = 0; j < 90; j += 9) { s0.Teren.Zisti(c.p[i + j], c.p[i + j + 1], out var p); m += p.Blato; } if (m > naj) { naj = m; bx = c.p[i]; bz = c.p[i + 1]; by = Math.Atan2(-(c.p[i + 4] - bz), c.p[i + 3] - bx); } }
            Debug.Log($"SKUSKA blato {naj:0.0} v bode {bx:0} {bz:0}"); var A = Nova("Adam", 0, bx, bz, by); A.S = new Spolocna(new Relacia(A.Meno, A.Svet.Kolaje, Tu), A.Park, A.Ja); A.V.Vsetky = true; A.Vstup.Plyn = true; Chod(9); A.Vstup = default; Chod(3); Debug.Log($"SKUSKA prešiel {math.length(A.P - new double3(bx, A.P.y, bz)):0} m");
            int sam = A.Svet.Kolaje.Vsetky().Count; Over($"hostiteľ sám vyjazdil {sam} štvorcov", sam > 20);
            using (var h = new Hladanie(Tu)) { for (int i = 0; i < 60 && h.Hry.Count == 0; i++) { cas += .02; h.Krok(cas); A.S.Krok(cas, .02); Thread.Sleep(2); } Over("hra sa našla: " + (h.Hry.Count > 0 ? $"{h.Hry[0].Meno}, hráčov {h.Hry[0].Hracov}, {h.Hry[0].Kde}" : "nič"), h.Hry.Count == 1 && h.Hry[0].Meno == "Adam" && h.Hry[0].Hracov == 1 && h.Hry[0].Verzia == Relacia.Verzia); }
            // nováčik
            var B = Nova("Barbora", 1, -600, 600, 0); B.Vstup.Plyn = true; Chod(3); B.Vstup = default; Pripoj(B); Chod(2); Over("nováčik vidí autá hostiteľa na ich mieste a nesedí v žiadnom", !B.Park.Stroje[0].Moje && !B.Park.Stroje[1].Moje && B.M.Sedi[0] < 0 && math.length(B.P - A.Park.Stroje[1].Druhy.P) < .1 && B.Park.Stroje[0].Sedi[0] == 0); B.S.Chcem(1, 0); Chod(1); Over("sadla si za volant nákladiaka a počíta ho ona", B.M.Moje && B.M.Sedi[0] == 1 && !A.Park.Stroje[1].Moje && A.Park.Stroje[1].Sedi[0] == 1); B.V.Zostava.Naklad.Pridaj(Naklad.Typy[0]); B.M.Naloz(); Chod(1); Over($"pripojená, miesto {B.S.Siet.Ja}, vidia sa", B.S.Siet.Ja == 1 && A.S.Ludia.Count == 1 && B.S.Ludia.Count == 1 && B.S.Siet.Hraci[0].Meno == "Adam");
            Over("náklad druhého je vidno", A.Park.Stroje[1].Vodic.Zostava.Naklad.Veci.Count == 1); var r = Porovnaj(A, B); Over($"nováčik dostal koľaje: {r.spolu} štvorcov, iných {r.ine}", r.spolu >= sam && r.ine == 0);
            var pa = A.P; bool volne = Spolocna.Volne(B.Svet, pa.x, pa.z, new[] { B.Park.Stroje[0].Druhy.P }, out var nx, out var nz, out var ny); B.M.Postav(nx, nz, ny); Chod(2); Over($"nákladiak sa postavil {math.length(B.P - A.P):0.0} m od hostiteľa", volne && math.length(B.P - A.P) is > 11 and < 40);
            double chyba = Math.Max(math.length(A.Park.Stroje[1].Druhy.P - B.P), math.length(B.Park.Stroje[0].Druhy.P - A.P)); Over($"stojace autá sú u oboch na tom istom mieste, rozdiel {chyba * 100:0.0} cm", chyba < .05); var koleso = B.V.Auto.VoSvete(B.V.Auto.TelKoleso(5).P); Over("koleso druhého auta sedí", math.length(A.Park.Stroje[1].Vodic.Auto.TelKoleso(5).P - koleso) < .05);
            // obaja jazdia tým istým blatom
            var f = new double3(Math.Cos(by), 0, -Math.Sin(by)); A.M.Postav(bx, bz, by); B.M.Postav(bx - f.x * 16, bz - f.z * 16, by); Chod(1); A.Vstup.Plyn = B.Vstup.Plyn = true; double najv = 0; for (int i = 0; i < 40; i++) { Chod(.25); najv = Math.Max(najv, math.length(A.Park.Stroje[1].Druhy.P - B.P)); } A.Vstup = B.Vstup = default; Chod(4);
            r = Porovnaj(A, B); Over($"spoločné koľaje: {r.spolu} štvorcov, iných {r.ine}; obraz druhého auta mešká najviac {najv:0.0} m", r.spolu > sam && r.ine == 0 && najv < 4);
            // náraz: B stojí na neutráli, A doň zozadu narazí
            var (rx, rz, ryaw) = Rovina(s0); f = new double3(Math.Cos(ryaw), 0, -Math.Sin(ryaw)); B.M.Postav(rx, rz, ryaw); A.M.Postav(rx - f.x * 16, rz - f.z * 16, ryaw); B.V.Prevodovka.Zarad(Volic.N); Chod(1.5); var b0 = B.P; A.Vstup.Plyn = true; double vb = 0, va = 0, blizko = 1e9;
            for (int i = 0; i < 100; i++) { Chod(.05); va = Math.Max(va, A.V.Auto.Rychlost); vb = Math.Max(vb, Math.Abs(B.V.Auto.Rychlost)); blizko = Math.Min(blizko, math.length(A.P - B.P)); } A.Vstup = default; Chod(1); double posun = math.dot(B.P - b0, f);
            Over($"náraz {va * 3.6:0} km/h posunul druhé auto o {posun:0.0} m, najrýchlejšie {vb * 3.6:0} km/h, najbližšie {blizko:0.0} m", posun > .3 && posun < 40 && vb < va * 1.3 && blizko > 3 && A.V.Auto.Vzpriamene > .8 && B.V.Auto.Vzpriamene > .8);
            // ťahanie: A je pred B, lano ide zozadu A na predok B
            B.M.Postav(rx, rz, ryaw); A.M.Postav(rx + f.x * 14, rz + f.z * 14, ryaw); B.V.Prevodovka.Zarad(Volic.A); Chod(1.5); bool nasiel = Navijak.NajdiAuto(A.V.Auto, A.Park.Haky(A.M), ryaw + Math.PI, 30, out var hak, out bool vpredu); Over($"navijak našiel predok druhého auta, {nasiel} {hak.Kon} {vpredu}, vzdialenosť {math.length(A.P - B.P):0.0}, vidno {A.Park.Stroje[1].Vidno}, zmeny {A.Park.Stroje[1].Druhy.P - B.P}", nasiel && hak.Stroj == 1 && hak.Kon && !vpredu); if (!nasiel) return; A.Park.Zahakuj(A.M, ryaw + Math.PI);
            b0 = B.P; double sila = 0, rozostup = 0, predtym = 0, trh = 0; A.Vstup.Plyn = true; for (int i = 0; i < 160; i++) { Chod(.05); foreach (var l in B.V.Auto.LanaDruhych) sila = Math.Max(sila, l.Sila); trh = Math.Max(trh, Math.Abs(B.V.Auto.Rychlost - predtym) / .05); predtym = B.V.Auto.Rychlost; rozostup = Math.Max(rozostup, math.length(A.P - B.P)); }
            A.Vstup = default; posun = math.length(B.P - b0); Over($"ťahané auto prešlo {posun:0.0} m, sila {sila / 9810:0.0} t, najväčšie zrýchlenie {trh:0.0} m/s2, rozostup do {rozostup:0.0} m", posun > 1.5 && trh < 25 && rozostup < 25); Chod(1); A.V.Auto.Lano = null; Chod(.5); Over("lano uvoľnené aj u druhého", B.V.Auto.LanaDruhych.Count == 0);
            // väčšie auto ťahá menšie
            A.M.Postav(rx, rz, ryaw); B.M.Postav(rx + f.x * 14, rz + f.z * 14, ryaw); Chod(1.5); if (Navijak.NajdiAuto(B.V.Auto, B.Park.Haky(B.M), ryaw + Math.PI, 30, out hak, out vpredu)) B.Park.Zahakuj(B.M, ryaw + Math.PI); b0 = A.P; trh = predtym = 0; B.Vstup.Plyn = true; for (int i = 0; i < 160; i++) { Chod(.05); trh = Math.Max(trh, Math.Abs(A.V.Auto.Rychlost - predtym) / .05); predtym = A.V.Auto.Rychlost; } B.Vstup = default; posun = math.length(A.P - b0); Over($"nákladiak potiahol terénne auto o {posun:0.0} m, najväčšie zrýchlenie {trh:0.0} m/s2", posun > 10 && trh < 40); B.V.Auto.Lano = null; Chod(.5);
            // navíjanie k druhému autu
            B.M.Postav(rx, rz, ryaw); A.M.Postav(rx + f.x * 18, rz + f.z * 18, ryaw); A.V.Motor.Nastartuj(A.V.Zostava.Motor); Chod(3); if (Navijak.NajdiAuto(A.V.Auto, A.Park.Haky(A.M), ryaw + Math.PI, 30, out hak, out vpredu)) A.Park.Zahakuj(A.M, ryaw + Math.PI); double l0 = A.V.Auto.DlzkaLana; A.Vstup.Navijaj = true; Chod(6); A.Vstup = default; Over($"navijak skrátil lano z {l0:0.0} na {A.V.Auto.DlzkaLana:0.0} m", l0 > 0 && A.V.Auto.DlzkaLana < l0 - 1.5); A.V.Auto.Lano = null;
            // auto sa postaví rovno na druhé: majú sa pokojne roztlačiť, nie vystreliť
            B.M.Postav(rx, rz, ryaw); A.M.Postav(rx + 1, rz + 1, ryaw + .4); double naj2 = 0; for (int i = 0; i < 80; i++) { Chod(.05); naj2 = Math.Max(naj2, Math.Max(math.length(A.V.Auto.Ram.Rych), math.length(B.V.Auto.Ram.Rych))); } Over($"prekryté autá sa roztlačili na {math.length(A.P - B.P):0.0} m, najrýchlejšie {naj2:0.0} m/s, vzpriamené {A.V.Auto.Vzpriamene:0.00} {B.V.Auto.Vzpriamene:0.00}", naj2 < 8 && A.V.Auto.Vzpriamene > .7 && B.V.Auto.Vzpriamene > .7);
            // zmena vozidla
            B.M.Prestavaj(new Zostava("6x6").S(Cast.Pruzenie, 2).S(Cast.Pneu, 2).S(Cast.Motor, 1)); Chod(1); Over("druhý vidí nové časti", A.Park.Stroje[1].Vodic.Zostava[Cast.Pneu] == 2 && A.Park.Stroje[1].Vodic.Zostava[Cast.Motor] == 1 && A.Park.Stroje[1].Vidno); chyba = math.length(A.Park.Stroje[1].Vodic.Auto.TelKoleso(5).P - B.V.Auto.VoSvete(B.V.Auto.TelKoleso(5).P)); Over($"zvýšené auto stojí u oboch rovnako, {chyba * 100:0.0} cm", chyba < .06);
            { var t = A.Park.Tovary; t.Peniaze = 9000; B.S.Chcem(3, 0); Chod(.5); Over("do auta na predaj si hosť nesadne", B.Park.Stroje[3].Sedi[0] < 0 && B.Park.Stroje.Length == 4); B.S.Ziadaj(Ukon.KupAuto, 3, default, 0); B.S.Ziadaj(Ukon.KupCast, Tovary.Kod(0, Cast.Motor, 1), default, 0); Chod(.7); Over($"hosť kúpil auto aj motor, u oboch rovnako, peniaze {t.Peniaze}", t.MaAuto(3) && B.Park.Tovary.MaAuto(3) && B.Park.Tovary.MaCast(0, Cast.Motor, 1) && t.Peniaze == 9000 - 4800 - 780 && B.Park.Tovary.Peniaze == t.Peniaze); }
            // spolujazdec: obsadený volant nedostane, sedadlo vedľa áno; auto ďalej počíta vodič
            A.S.Chcem(1, 0); Chod(.5); Over("obsadené miesto vodiča druhý nedostane", B.M.Sedi[0] == 1 && A.Park.Stroje[1].Sedi[0] == 1 && A.M.Sedi[0] == 0); A.S.Chcem(1, 1); Chod(.5); Over($"nafta spolujazdca a vodiča: {A.Park.Stroje[1].Palivo:0.0} {B.V.Palivo:0.0} l", Math.Abs(A.Park.Stroje[1].Palivo - B.V.Palivo) < .1); Over("sadol si k nej ako spolujazdec", B.M.Sedi[0] == 1 && B.M.Sedi[1] == 0 && A.M.Sedi[0] < 0 && B.M.Moje);
            // obchod a servis: o veciach rozhoduje hostiteľ, stav auta posiela ten, kto ho počíta
            A.Ja.P = A.P; B.Ja.P = B.P; int pen = A.Park.Tovary.Peniaze; B.S.Ziadaj(Ukon.Kup, 0, default, 0); Chod(.5); var vb0 = B.Park.Tovary.VRuke(1); Over($"druhý kúpil olej, vidia ho obaja, peniaze {A.Park.Tovary.Peniaze}", vb0 != null && A.Park.Tovary.VRuke(1)?.Id == vb0.Id && A.Park.Tovary.Peniaze == pen - 45 && B.Park.Tovary.Peniaze == pen - 45);
            A.S.Ziadaj(Ukon.Vezmi, vb0.Id, default, 0); Chod(.3); Over("z cudzej ruky sa vec vziať nedá", A.Park.Tovary.VRuke(0) == null); B.S.Ziadaj(Ukon.Obsah, vb0.Id, default, .4); B.S.Ziadaj(Ukon.DoAuta, vb0.Id, default, 1); Chod(.5); Over("načatú nádobu dal do auta", A.Park.Tovary.Vo(1).Count() == 1 && B.Park.Tovary.Vo(1).Count() == 1 && Math.Abs(A.Park.Tovary.Vo(1).First().Obsah - .4) < .01); A.S.Ziadaj(Ukon.Vezmi, vb0.Id, default, 0); Chod(.5); Over("prvý si ju z auta vzal", B.Park.Tovary.VRuke(0)?.Id == vb0.Id);
            B.V.Servis[Diel.Olej] = .33; B.V.Servis.Teplota = .7; Chod(.5); Over($"stav auta vidí aj druhý, olej {A.Park.Stroje[1].Vodic.Servis[Diel.Olej]:0.00}", Math.Abs(A.Park.Stroje[1].Vodic.Servis[Diel.Olej] - B.V.Servis[Diel.Olej]) < .02 && Math.Abs(A.Park.Stroje[1].Vodic.Servis.Teplota - B.V.Servis.Teplota) < .05); var rt = new System.Random(5); var zoz = A.Park.Tovary.Zbal(); var cvic = new Tovary(); for (int i = 0; i < 3000; i++) { var d = (byte[])zoz.Clone(); d[rt.Next(d.Length)] = (byte)rt.Next(256); cvic.Rozbal(d); cvic.Rozbal(d[..rt.Next(d.Length)]); var u = Tovary.Ziadost((Ukon)rt.Next(10), rt.Next(460), default, rt.Next(-3, 9)); u[rt.Next(u.Length)] = (byte)rt.Next(256); cvic.Prijmi(rt.Next(4), u, default); } Over("poškodený zoznam vecí nič nezhodí", cvic.Veci.Count <= Tovary.Najviac);
            // garáž: auto vojde, rampa ho zdvihne; časť potom vymení druhý hráč
            var g = B.Svet.Stavby.garaz; g.Von(12, .5, out var gx, out var gz); B.M.Postav(gx, gz, g.ry + Math.PI + .06); B.M.Nabite = true; Chod(1); B.Vstup.Plyn = true; int kr = 0; for (; kr < 200 && B.M.Faza == Faza.Volne; kr++) Chod(.05); double vjazd = B.V.Auto.Rychlost; B.Vstup = default; Over($"rampa prevzala auto po {kr * .05:0.0} s pri {vjazd * 3.6:0} km/h", B.M.Faza == Faza.Prisun);
            Chod(2.6); B.S.Chcem(1, 3); A.S.Chcem(1, 3); Chod(3); var ps = A.Park.Stroje[1]; g.Dnu(B.M.Stred.x, B.M.Stred.z, out var lx, out var lz); Over($"auto stojí na rampe v strede, {lx:0.00} {lz:0.00}, výška {B.M.Zdvih:0.00}; druhý to vidí, {ps.Faza} {ps.Zdvih:0.00}", B.M.Faza == Faza.Hore && Math.Abs(lx - Rampa.Stredom) < .05 && Math.Abs(lz) < .05 && ps.Faza == Faza.Hore && Math.Abs(ps.Zdvih - Rampa.Vyska) < .02 && math.length(ps.Druhy.P - B.P) < .05);
            var c0 = new Chodec(B.Svet); var von = B.Park.Vystup(B.M, -1, .5, c0); c0.Postav(von.x, von.z, 0, von.y + .3); Over($"vedľa zdvihnutého auta je miesto pre človeka", c0.Volne(von.x, von.z, von.y, B.Park.Steny())); int naraz = 0; for (int i = 0; i < 8; i++) { c0.Postav(von.x, von.z, i * Math.PI / 4, von.y + .3); for (int j = 0; j < 180; j++) c0.Krok(1 / 60.0, new double2(0, 1), false, B.Park.Steny()); g.Dnu(c0.P.x, c0.P.z, out var cx, out var cz); if (Math.Abs(cz) < .8 && Math.Abs(cx) < 2) naraz++; } Over("cez zdvihnuté auto sa prejsť nedá", naraz == 0);
            A.S.Chcem(1, Spolocna.Beriem); Chod(.5); Over($"prevzaté auto má svoj servis, olej {ps.Vodic.Servis[Diel.Olej]:0.00}", ps.Vodic.Servis[Diel.Olej] < .4); Over("druhý hráč prevzal auto na rampe", ps.Moje && !B.M.Moje && ps.Faza == Faza.Hore && Math.Abs(ps.Zdvih - Rampa.Vyska) < .02); ps.Prestavaj(new Zostava("6x6", korba: "klanice")); Chod(1); Over($"výmenu na rampe vidia obaja, výška {B.M.Zdvih:0.00}", B.V.Zostava.Podvozok.Id == "6x6" && B.V.Servis[Diel.Olej] < .4 && B.V.Zostava.KorbaId == "klanice" && B.M.Faza == Faza.Hore && math.length(ps.Druhy.P - B.P) < .05);
            B.S.Chcem(1, 0); Chod(3); Over($"vodič nastúpil a rampa auto spustila, vzpriamené {B.V.Auto.Vzpriamene:0.00}", B.M.Moje && B.M.Faza == Faza.Volne && B.M.Zdvih == 0 && B.V.Auto.Vzpriamene > .97); B.V.Prevodovka.Zarad(Volic.R); B.Vstup.Plyn = true; Chod(7); B.Vstup = default; g.Dnu(B.M.Stred.x, B.M.Stred.z, out lx, out lz); Over($"z garáže vycúval, {lx:0.0} {lz:0.0}", lx > 8); B.V.Prevodovka.Zarad(Volic.A);
            // tretí, štvrtý a piaty
            var ini = new List<Relacia>(); foreach (var m in new[] { "Cyril", "Dana", "Emil" }) { var c = new Relacia(m, new Kolaje(), new IPEndPoint(Tu, Adresy.Port), cas); ini.Add(c); for (int i = 0; i < 40; i++) { cas += .02; foreach (var q in ini) q.Krok(cas, () => Array.Empty<(Sprava, byte[])>()); foreach (var h in hry) h.S.Krok(cas, .02); Thread.Sleep(1); } }
            Over($"štyria hráči, piaty nie: {ini[2].Preco}", A.S.Siet.Hraci.Count == 3 && B.S.Siet.Hraci.Count == 3 && ini[0].Ja == 2 && ini[1].Ja == 3 && ini[0].Hraci.Count == 3 && !ini[2].Bezi && ini[2].Preco.Contains("plná")); ini[0].Dispose(); ini[1].Dispose(); Chod(.5); Over("dvaja odišli, dvaja ostali", A.S.Siet.Hraci.Count == 1 && B.S.Siet.Hraci.Count == 1);
            // poškodené údaje nesmú hru zhodiť
            using (var zly = new System.Net.Sockets.TcpClient()) { zly.Connect(Tu, Adresy.Port); var smeti = new byte[4000]; new System.Random(1).NextBytes(smeti); zly.GetStream().Write(smeti, 0, smeti.Length); Chod(.3); }
            var rnd = new System.Random(2); var dobry = Stav.Zbal(B.V, new Doplnky(), cas, default); for (int i = 0; i < 3000; i++) { var d = (byte[])dobry.Clone(); for (int j = 0; j < 6; j++) d[rnd.Next(d.Length)] = (byte)rnd.Next(256); Stav.Rozbal(d, B.V.Auto.D); Stav.Rozbal(d[..rnd.Next(d.Length)], B.V.Auto.D); } Chod(.5); Over($"poškodené správy hru nezhodili, poloha má {dobry.Length} bajtov", A.S.Siet.Bezi && A.S.Siet.Hraci.Count == 1);
            // hostiteľ odíde
            A.S.Dispose(); A.S = null; for (int i = 0; i < 30; i++) { Chod(.02); Thread.Sleep(2); } Over("po odchode hostiteľa: " + B.S.Siet.Preco, !B.S.Siet.Bezi); B.S.Dispose(); B.S = null; Chod(.5); Over("každý má ďalej obe autá", B.Park.Stroje.All(q => q.Moje) && B.M.Sedi[0] == 0);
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
