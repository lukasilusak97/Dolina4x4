using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Dolina.Svet;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEditor;
using Debug = UnityEngine.Debug;
using JsonUtility = UnityEngine.JsonUtility;

namespace Dolina.Editor
{
    /// Porovná terén a fyziku s webovou verziou (jazdy.json z nastroje/prenos). Spustenie: -executeMethod Dolina.Editor.Skuska.Porovnaj
    public static class Skuska
    {
        [Serializable] class Data { public double[] body; public Jazda[] jazdy; }
        [Serializable] class Jazda { public string meno, id; public double[] start, z; public int sirka; public Usek[] kroky; }
        [Serializable] class Usek { public double cas, v, steer; public string tc; public int brzda; }

        [MenuItem("Dolina/Porovnať s webom")]
        public static void Porovnaj()
        {
            int zle = 0; try
            {
                var d = JsonUtility.FromJson<Data>(File.ReadAllText("Assets/Dolina/Editor/Skuska/jazdy.json")); var t = Stopwatch.StartNew(); var k = Krajina.Nacitaj(); Debug.Log($"SKUSKA svet načítaný za {t.ElapsedMilliseconds} ms"); zle += Body(d.body, k); foreach (var j in d.jazdy) zle += Prejdi(j, k);
            }
            catch (Exception e) { Debug.LogException(e); zle = 99; }
            Debug.Log($"SKUSKA koniec, zlých: {zle}"); if (UnityEngine.Application.isBatchMode) EditorApplication.Exit(zle > 0 ? 1 : 0);
        }
        /// Najrovnejšie miesto v doline; stromy z neho zmiznú.
        internal static (double x, double z) Rovina(Krajina k)
        {
            double nx = 0, nz = 0, rovno = 1e9; for (int i = -900; i < 900; i += 20) for (int j = -900; j < 900; j += 20) { if (k.Voda.V(i, j) > -90 || k.Stavby.sklady.Any(q => Math.Abs(q.x - i) + Math.Abs(q.z - j) < 220)) continue; double lo = 1e9, hi = -1e9, bl = 0; int strom = 0; for (int a = -40; a <= 40; a += 8) for (int b = -40; b <= 40; b += 8) { double y = k.Zem(i + a, j + b, out var p); lo = Math.Min(lo, y); hi = Math.Max(hi, y); bl += p.Blato; } k.Prekazky(i, j, 45, _ => strom++); double s = hi - lo + bl * .2 + strom * .5; if (s < rovno) { rovno = s; nx = i; nz = j; } }
            Array.Fill(k.Stromy.Druh, Rastlina.Krik); Debug.Log($"SKUSKA rovina {nx} {nz}, známka {rovno:0.0}"); return (nx, nz);
        }
        /// Ako auto zatáča: polomer a náklon pri plnom volante v rôznych rýchlostiach. -executeMethod Dolina.Editor.Skuska.Zatacanie
        public static void Zatacanie()
        {
            var k = Krajina.Nacitaj(); var (nx, nz) = Rovina(k); foreach (var id in Katalog.Vozidla.Select(q => q.Id)) foreach (bool plne in new[] { false, true }) foreach (double sila in new[] { .3, .6, 1 }) foreach (int smer in new[] { -1, 1 })
            {
                using var v = new Vodic(new Zostava(id, korba: id[0] == '4' ? null : "valnik"), k); if (plne) foreach (var t in Naklad.Typy) v.Zostava.Naklad.Pridaj(t); v.Naloz(); v.Postav(nx - 25, nz, 0); v.Motor.Stav = StavMotora.Bezi; for (int i = 0; i < 300; i++) v.Krok(1 / 60.0, new Vstup { Plyn = true, SilaPlynu = sila }); double v0 = v.Auto.Rychlost, uhol = 0, naj = 0, naklon = 1, pred = Yaw(v), draha = 0; for (int i = 0; i < 240; i++) { v.Krok(1 / 60.0, new Vstup { Plyn = true, SilaPlynu = sila, Volant = smer }); double y = Yaw(v); uhol += V.Wrap(y - pred); pred = y; draha += v.Auto.Rychlost / 60; naklon = Math.Min(naklon, v.Auto.Vzpriamene); foreach (var c in v.Riadenie.Skut) naj = Math.Max(naj, Math.Abs(c)); }
                Debug.Log($"SKUSKA {id} {(plne ? "naložené" : "prázdne")} {(smer > 0 ? "vpravo" : "vľavo")} z {v0 * 3.6:0} na {v.Auto.Rychlost * 3.6:0} km/h: za 4 s otočené {uhol * 57.3:0} stupňov, polomer {draha / Math.Max(.01, Math.Abs(uhol)):0.0} m, kolesá {naj * 57.3:0} stupňov, zvislosť {naklon:0.00}");
            }
        }
        static double Yaw(Vodic v) { v.Auto.Poloha(v.Auto.Ram, out _, out var q); var f = V.Rot(q, new double3(1, 0, 0)); return Math.Atan2(-f.z, f.x); }
        static int Body(double[] b, Krajina k)
        { // x, z, výška, zem, blato, cesta, skala, os, slnko, les, hĺbka blata, hladina
            var mena = new[] { "výška", "zem", "blato", "cesta", "skala", "os", "slnko", "les", "hĺbka", "hladina" }; var max = new double[10]; for (int i = 0; i < b.Length; i += 12)
            { double x = b[i], z = b[i + 1], y = k.Zem(x, z, out var p); var v = new[] { k.Teren.V(x, z), y, p.Blato, p.Cesta, p.Skala, p.Os, p.Slnko, p.Les, Teren.HlbkaBlata(x, z, p.Blato), k.Voda.V(x, z) }; for (int q = 0; q < 10; q++) max[q] = Math.Max(max[q], Math.Abs(v[q] - b[i + 2 + q])); }
            Debug.Log("SKUSKA body, najväčšie rozdiely: " + string.Join(", ", mena.Select((m, i) => $"{m} {max[i]:0.#####}"))); return max[0] > .01 || max[1] > .01 || max[9] > .01 ? 1 : 0;
        }
        static int Prejdi(Jazda j, Krajina svet)
        {
            svet.Kolaje.Vycisti(); var zo = new Zostava(j.id); using var a = new Auto(zo.Podvozok, svet, zo.Kabina); var r = new Riadenie(zo.Podvozok, 0); var p = new Povely { Capy = r.Ciel, Dobieha = true };
            a.Postav(j.start[0], j.start[1], j.start[2]); for (int i = 0; i < 30; i++) a.Posun(1 / 60.0, p); r.Krok(.016, 0, a);
            int t = 0, w = 0; double rych = 0, maxP = 0, maxY = 0, maxV = 0, maxN = 0, uhol = 0; var hod = Stopwatch.StartNew(); double3 kon = 0, web = 0; foreach (var u in j.kroky) for (int i = 0; i < u.cas * 60; i++)
            {
                rych = u.v != 0 ? Math.Min(u.v, rych + 3.6 / 60) : u.brzda != 0 ? Math.Max(0, rych - 9 / 60.0) : 0; p.Vsetky = u.tc[0] == '4'; p.Redukcia = p.UzavPred = p.UzavZad = u.tc[1] == 'L'; p.Dobieha = u.v == 0 && u.brzda == 0; p.Brzda = u.brzda != 0; p.Rychlost = rych; a.Posun(1 / 60.0, p); r.Krok(1 / 60.0, u.steer, a); if (++t % 15 != 0 || w + j.sirka > j.z.Length) continue;
                kon = a.VoSvete(a.Ram.P); web = new(j.z[w], j.z[w + 1], j.z[w + 2]); maxP = Math.Max(maxP, math.length(kon.xz - web.xz)); maxY = Math.Max(maxY, Math.Abs(kon.y - web.y)); maxV = Math.Max(maxV, Math.Abs(a.Rychlost - j.z[w + 7]));
                var q = new double4(j.z[w + 3], j.z[w + 4], j.z[w + 5], j.z[w + 6]); uhol = Math.Max(uhol, 2 * Math.Asin(Math.Min(1, math.length(V.Nas(a.Ram.Q, V.Inv(math.normalize(q))).xyz))) * 180 / Math.PI); for (int c = 0; c < a.Zataz.Length; c++) maxN = Math.Max(maxN, Math.Abs(a.Zataz[c] - j.z[w + 8 + c]) / zo.Podvozok.N0); w += j.sirka;
            }
            double draha = math.length(web.xz - new double2(j.start[0], j.start[1])); Debug.Log($"SKUSKA {j.meno}: poloha {maxP:0.0000} m z {draha:0.0} m, výška {maxY:0.0000} m, natočenie {uhol:0.000}°, rýchlosť {maxV:0.0000} m/s, záťaž {maxN * 100:0.0} %, výpočet {hod.ElapsedMilliseconds / (t / 60.0):0.0} ms na sekundu jazdy"); return !(maxP < .3 + draha * .01) ? 1 : 0;
        }
    }
}