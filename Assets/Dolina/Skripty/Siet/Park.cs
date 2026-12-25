using System;
using System.Collections.Generic;
using System.Linq;
using Dolina.Svet;
using Dolina.Vozidla;
using Unity.Mathematics;

namespace Dolina.Siet
{
    /// Všetky vozidlá v doline: starý pickup, starý nákladiak a dve autá na predaj. Počíta tie, ktoré patria tejto hre, vybavuje dotyk, laná medzi nimi a rampu. Nič nekreslí.
    public class Park : IDisposable
    {
        public const int Pickup = 0, Nakladiak = 1; readonly Krajina svet; public readonly Stroj[] Stroje; public readonly Rampa Rampa; public readonly Tovary Tovary = new(); const double Zaspi = 1.5;
        public Park(Krajina svet, params Zostava[] z) { this.svet = svet; Stroje = z.Select((q, i) => new Stroj(i, q, svet)).ToArray(); Rampa = new Rampa(svet.Stavby); svet.Kolaje.Prislo = (x, y) => { foreach (var s in Stroje) if (x == int.MinValue) s.Vodic.Auto.Zem.Zabudni(); else s.Vodic.Auto.Zem.Zabudni(x + .5, y + .5); }; } // výšky zeme si auto pamätá, po cudzej koľaji ich musí načítať znova
        public void Dispose() { foreach (var s in Stroje) s.Dispose(); }
        /// Kde sa na začiatku stojí pred garážou, v osiach garáže. Autá sú otočené k ceste.
        static readonly (double x, double z, double yaw)[] Zaciatky = { (13, -2.5, -Math.PI * .47), (18.5, -4, -Math.PI * .5), (24.5, -5.5, -Math.PI * .5), (30.5, -7, -Math.PI * .5) }; public static readonly (double x, double z) Pred = (18, 7.5);
        public void NaZaciatok(Stroj s) { var (x, z, yaw) = Zaciatky[s.Id]; svet.Stavby.garaz.Von(x, z, out var a, out var b); s.Postav(a, b, svet.Stavby.garaz.ry + yaw); s.Nabite = true; }

        /// Spí auto, ktoré stojí samo a nič sa pri ňom nehýbe.
        bool Spi(Stroj s, double dt)
        {
            var r = s.Vodic.Auto.Ram; bool ticho = math.length(r.Rych) < .05 && math.length(r.W) < .05 && s.Vodic.Auto.LanaDruhych.Count == 0; if (ticho) foreach (var o in Stroje) if (o != s && o.Vidno && math.length(o.Druhy.P - s.Druhy.P) < 16 && math.length(o.Druhy.Rych) > .15) ticho = false;
            s.Pokoj = ticho ? s.Pokoj + dt : 0; return s.Pokoj > Zaspi;
        }
        /// riadeny: v čom sedíme za volantom, alebo nič
        public void Krok(double dt, Stroj riadeny, Vstup v)
        {
            foreach (var s in Stroje) s.Vlastne = Tovary.MaAuto(s.Id);
            foreach (var s in Stroje) if (s.Moje)
            {
                var a = s.Vodic.Auto; a.Druhi.Clear(); a.LanaDruhych.Clear(); foreach (var o in Stroje)
                {
                    if (o == s || !o.Vidno) continue; a.Druhi.Add(o.Druhy); var l = o.Lano; if (l == null || l.Stroj != s.Id) continue; var t = o.Taha; t.At = a.Hak(l.Kon); t.Kotva = Hak(o, l.Vpredu); t.Rych = o.Druhy.Rych; t.Kg = o.Druhy.Kg; t.Dlzka = l.Dlzka; a.LanaDruhych.Add(t);
                }
                var c = a.Lano; if (c != null && c.Stroj >= 0) { var k = Stroje[c.Stroj]; if (!k.Vidno) a.Lano = null; else { c.Kotva = Hak(k, c.Kon); c.Rych = k.Druhy.Rych; c.Kg = k.Druhy.Kg; } }
            }
            foreach (var s in Stroje) if (s.Moje)
            {
                bool ja = s == riadeny; if (s.Sedi[0] >= 0 || s.Faza == Faza.Prisun) s.Kapota = false; if (s.Faza == Faza.Volne && (ja || !Spi(s, dt))) { if (ja) s.Pokoj = 0; s.Vodic.Krok(dt, ja ? v : default); } else { s.Vodic.Motor.Krok(dt); s.Vodic.Opotrebuj(dt); }
                Rampa.Krok(dt, s, Array.TrueForAll(Stroje, o => o == s || o.Faza == Faza.Volne && !Rampa.Dnu(o.Stred))); s.Obnov();
            }
        }
        public static double3 Hak(Stroj s, bool vpredu) { var a = s.Vodic.Auto; return a.VoSvete(a.Ram.Bod(a.Hak(vpredu))); }
        public IEnumerable<Navijak.Hak> Haky(Stroj okrem) { foreach (var s in Stroje) if (s != okrem && s.Pouzitelne && s.Faza == Faza.Volne) for (int i = 0; i < 2; i++) yield return new Navijak.Hak { Stroj = s.Id, Bod = Hak(s, i == 0), Kon = i == 0 }; }
        /// Zahákuje lano auta o iné auto v smere pohľadu.
        public bool Zahakuj(Stroj s, double smer) { var a = s.Vodic.Auto; if (!Navijak.NajdiAuto(a, Haky(s), smer, s.Vodic.Zostava.Lano, out var h, out bool vpredu)) return false; var l = a.Zahakuj(h.Bod, vpredu); l.Stroj = h.Stroj; l.Kon = h.Kon; var d = Stroje[h.Stroj].Druhy; l.Kg = d.Kg; l.Rych = d.Rych; return true; }

        // ---- človek pri autách ----
        readonly List<Stena> steny = new();
        /// Autá a zdvihnutá rampa ako prekážky pre chodca.
        public List<Stena> Steny()
        {
            steny.Clear(); foreach (var s in Stroje) { if (!s.Vidno) continue; var o = s.Druhy.Obrys; var x = V.Rot(s.Druhy.Q, new double3(1, 0, 0)); double yaw = Math.Atan2(-x.z, x.x), y = Math.Abs(V.Rot(s.Druhy.Q, new double3(0, 1, 0)).y), m = (o.X0 + o.X1) / 2, l = Math.Sqrt(x.x * x.x + x.z * x.z); steny.Add(new Stena { P = s.Druhy.P + x * m, Yaw = yaw, X = (o.X1 - o.X0) / 2 * Math.Max(.4, l), Z = o.W + (1 - y) * .5, Y0 = s.Druhy.P.y - .2, Y1 = s.Druhy.P.y + o.Y1 }); Rampa.Steny(s.Zdvih, steny); } return steny;
        }
        /// Miesto dverí na zemi vedľa auta: strana -1 vľavo (vodič), 1 vpravo.
        public static double3 PriDverach(Stroj s, int strana, double okoX, double odstup = .5) { s.Kde(out var x, out var y, out var z, out var yaw); double w = strana * (s.Druhy.Obrys.W + odstup), c = Math.Cos(yaw), n = Math.Sin(yaw); return new(x + c * okoX + n * w, y - s.Zdvih, z - n * okoX + c * w); }
        /// Voľné miesto, kam sa dá vystúpiť.
        public double3 Vystup(Stroj s, int strana, double okoX, Chodec c)
        {
            var st = Steny(); var o = s.Druhy.Obrys; double3 prve = PriDverach(s, strana, okoX); foreach (double od in new[] { 1, .5, 1.8 }) foreach (var (q, x) in new[] { (strana, okoX), (-strana, okoX), (strana, o.X0 + .5), (-strana, o.X0 + .5), (strana, o.X1), (-strana, o.X1) }) { var p = PriDverach(s, q, x, od); if (c.Volne(p.x, p.z, p.y, st)) return p; } return prve;
        }
    }
}
