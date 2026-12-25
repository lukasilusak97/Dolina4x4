using System;
using System.Linq;
using Dolina.Svet;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Dolina.Editor
{
    /// Čo ktorá časť robí s jazdou: rýchlosť a odbočenie na rovine, dráha v blate, náklon v zákrute, svetlá výška.
    /// pwsh nastroje/unity.ps1 Dolina.Editor.SkuskaCasti.Spusti
    public static class SkuskaCasti
    {
        static int zle; static void Over(string co, bool ok) { if (!ok) zle++; Debug.Log($"SKUSKA {(ok ? "ok" : "ZLE")}: {co}"); }
        struct Vysledok { public double Rychlost, Bokom, Blato, Naklon, Vyska, Nafta; }
        static Vysledok Skus(Zostava z, Krajina k, (double x, double z, double yaw) r, (double x, double z, double yaw) b)
        {
            var o = new Vysledok(); k.Kolaje.Vycisti(); using (var v = new Vodic(z.Kopia(), k))
            {
                v.Naloz(); v.Postav(r.x, r.z, r.yaw); v.Motor.Stav = StavMotora.Bezi; for (int i = 0; i < 60; i++) v.Krok(1 / 60.0, default); var p0 = v.Auto.VoSvete(v.Auto.Ram.P); o.Vyska = p0.y + v.Auto.Zdvih - k.Zem(p0.x, p0.z); double n0 = v.Palivo; var f = V.Rot(v.Auto.Ram.Q, new double3(1, 0, 0)); f.y = 0; f = V.Norm(f);
                for (int i = 0; i < 300; i++) v.Krok(1 / 60.0, new Vstup { Plyn = true, SilaPlynu = 1 }); var d = v.Auto.VoSvete(v.Auto.Ram.P) - p0; o.Rychlost = v.Auto.Rychlost * 3.6; o.Bokom = math.length(math.cross(f, new double3(d.x, 0, d.z))) / math.length(d.xz); o.Nafta = n0 - v.Palivo; o.Naklon = 1; for (int i = 0; i < 150; i++) { v.Krok(1 / 60.0, new Vstup { Plyn = true, SilaPlynu = 1, Volant = 1 }); o.Naklon = Math.Min(o.Naklon, v.Auto.Vzpriamene); }
            }
            k.Kolaje.Vycisti(); using (var v = new Vodic(z.Kopia(), k)) { v.Naloz(); v.Postav(b.x, b.z, b.yaw); v.Motor.Stav = StavMotora.Bezi; v.Vsetky = true; for (int i = 0; i < 60; i++) v.Krok(1 / 60.0, default); var p0 = v.Auto.VoSvete(v.Auto.Ram.P); for (int i = 0; i < 600; i++) v.Krok(1 / 60.0, new Vstup { Plyn = true, SilaPlynu = 1 }); o.Blato = math.length(v.Auto.VoSvete(v.Auto.Ram.P) - p0); }
            return o;
        }
        public static void Spusti()
        {
            try
            {
                var k = Krajina.Nacitaj(); var (rx, rz) = Skuska.Rovina(k); var r = (rx - 35, rz - 20, 0.0); double bx = 0, bz = 0, by = 0, naj = -1; foreach (var c in k.Mapa.cesty) for (int i = 0; i + 95 < c.p.Length; i += 3) { double m = 0; for (int j = 0; j < 90; j += 9) { k.Teren.Zisti(c.p[i + j], c.p[i + j + 1], out var p); m += p.Blato; } if (m > naj) { naj = m; bx = c.p[i]; bz = c.p[i + 1]; by = Math.Atan2(-(c.p[i + 4] - bz), c.p[i + 3] - bx); } }
                foreach (var t in Katalog.Vozidla)
                {
                    var z0 = new Zostava(t.Id).S(Cast.Pruzenie, 1); void Pis(string co, Vysledok o) => Debug.Log($"SKUSKA {t.Id} {co}: {o.Rychlost:0} km/h, bokom {o.Bokom * 100:0.0} %, blato {o.Blato:0} m, náklon {Math.Acos(Math.Min(1, o.Naklon)) * 57.3:0.0}°, výška {o.Vyska:0.00} m, nafta {o.Nafta:0.000} l"); var zaklad = Skus(new Zostava(t.Id), k, r, (bx, bz, by)); Pis("doterajšia výbava", zaklad); var st = Skus(Zostava.Stara(t.Id), k, r, (bx, bz, by)); Pis("staré auto", st); Over(t.Id + ": cestné pneumatiky majú v blate menej", st.Blato < zaklad.Blato);
                    foreach (var c in new[] { Cast.Pneu, Cast.Pruzenie, Cast.Motor }) for (int i = 0; i < Casti.Pre(t.Id, c).Length; i++) { var z = (c == Cast.Pneu ? z0 : new Zostava(t.Id)).S(c, i); var o = Skus(z, k, r, (bx, bz, by)); Pis(Casti.Pre(t.Id, c)[i].Nazov, o); Over($"{t.Id} {Casti.Pre(t.Id, c)[i].Id}: ide rovno", o.Bokom < Math.Max(.03, zaklad.Bokom * 1.6) && o.Rychlost > 15); }
                    { var plne = new Zostava(t.Id, korba: t.Id[0] == '4' ? null : "valnik"); foreach (var q in Naklad.Typy) plne.Naklad.Pridaj(q); foreach (int i in new[] { 0, 1, 2 }) { var o = Skus(plne.S(Cast.Pruzenie, i), k, r, (bx, bz, by)); Pis("naložené, " + Casti.Pre(t.Id, Cast.Pruzenie)[i].Nazov, o); } }
                }
            }
            catch (Exception e) { zle++; Debug.LogException(e); }
            Debug.Log($"SKUSKA časti hotové, chýb {zle}"); EditorApplication.Exit(zle == 0 ? 0 : 1);
        }
    }
}
