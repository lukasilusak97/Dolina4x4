using System;
using System.Collections.Generic;
using System.Linq;
using Dolina.Svet;
using Dolina.Vozidla;
using Unity.Mathematics;

namespace Dolina.Siet
{
    /// Spája sieť s jazdou: cudzie autá, dotyk, laná medzi autami a koľaje. Nič nekreslí, preto sa dá skúšať aj bez obrazu.
    public class Spolocna : IDisposable
    {
        public readonly Relacia Siet; public readonly SortedDictionary<int, Duch> Duchovia = new(); public readonly Doplnky Moje = new(); public Kotva Kotva; public Action<Duch> Zanikol; readonly Krajina svet; readonly Func<Vodic> ja; double cas;
        public Spolocna(Relacia s, Krajina svet, Func<Vodic> ja)
        {
            Siet = s; this.svet = svet; this.ja = ja; s.Prisiel = Prisiel; s.Odisiel = h => Zrus(h.Miesto); s.Poloha = (h, b) => { if (Duchovia.TryGetValue(h.Miesto, out var d)) d.Prijmi(b, cas); }; s.Kde = () => { var a = ja().Auto; var p = a.VoSvete(a.Ram.P); return (p.x, p.z); };
            svet.Kolaje.Prislo = (x, z) => { Zabudni(ja().Auto, x, z); foreach (var d in Duchovia.Values) Zabudni(d.Vodic.Auto, x, z); };
        }
        /// Výšky zeme si auto pamätá, po cudzej koľaji ich musí načítať znova.
        static void Zabudni(Auto a, int x, int z) { if (x == int.MinValue) a.Zem.Zabudni(); else a.Zem.Zabudni(x + .5, z + .5); }
        void Prisiel(Hrac h) { Duchovia.TryGetValue(h.Miesto, out var d); if (d != null && d.Hrac == h && Hrac.Text(d.Vodic.Zostava) == h.Zostava) return; var z = Hrac.Postav(h.Zostava); if (z == null) return; Zrus(h.Miesto); Duchovia[h.Miesto] = new Duch(h, z, svet); }
        void Zrus(int m) { if (!Duchovia.Remove(m, out var d)) return; var a = ja()?.Auto; if (a?.Lano?.Hrac == m) a.Lano = null; Zanikol?.Invoke(d); }
        public void Dispose() { Siet.Dispose(); foreach (var m in Duchovia.Keys.ToArray()) Zrus(m); var a = ja()?.Auto; if (a == null) return; a.Druhi.Clear(); a.LanaDruhych.Clear(); }

        /// Pred krokom fyziky: prijme správy a povie autu, kde sú ostatní a kto ho ťahá.
        public void Krok(double cas)
        {
            this.cas = cas; var v = ja(); var a = v.Auto; Siet.NovaZostava(Hrac.Text(v.Zostava)); Siet.Krok(cas, () => Stav.Zbal(ja(), Moje, cas, Kotva)); v = ja(); a = v.Auto; a.Druhi.Clear(); a.LanaDruhych.Clear(); if (!Siet.Bezi) return;
            foreach (var d in Duchovia.Values)
            {
                if (!d.Krok(cas)) continue; a.Druhi.Add(d.Druhy); var l = d.Teraz.Lano; if (l == null || l.Hrac != Siet.Ja) continue; var t = d.Taha; t.At = a.Hak(l.Kon); t.Kotva = d.Hak(l.Vpredu); t.Rych = d.Druhy.Rych; t.Kg = d.Druhy.Kg; t.Dlzka = l.Dlzka; a.LanaDruhych.Add(t);
            }
            var c = a.Lano; if (c == null || c.Hrac < 0) return; if (!Duchovia.TryGetValue(c.Hrac, out var k) || !k.Vidno) { a.Lano = null; return; } c.Kotva = k.Hak(c.Kon); c.Rych = k.Druhy.Rych; c.Kg = k.Druhy.Kg;
        }
        public IEnumerable<Navijak.Hak> Haky() { foreach (var d in Duchovia.Values) if (d.Vidno) for (int i = 0; i < 2; i++) yield return new Navijak.Hak { Hrac = d.Hrac.Miesto, Bod = d.Hak(i == 0), Kon = i == 0 }; }
        public Lano Zahakuj(Navijak.Hak h, bool vpredu) { var a = ja().Auto; var l = a.Zahakuj(h.Bod, vpredu); l.Hrac = h.Hrac; l.Kon = h.Kon; var d = Duchovia[h.Hrac]; l.Kg = d.Druhy.Kg; l.Rych = d.Druhy.Rych; return l; }

        /// Miesto na ceste blízko bodu, kde okolo nikto nestojí.
        public static bool Volne(Krajina svet, double x, double z, IEnumerable<double3> auta, out double nx, out double nz, out double yaw)
        {
            double naj = 1e18; nx = x; nz = z; yaw = 0; var ine = auta.ToArray(); foreach (var c in svet.Mapa.cesty) for (int i = 0; i + 5 < c.p.Length; i += 3)
            {
                double px = c.p[i], pz = c.p[i + 1], d = (px - x) * (px - x) + (pz - z) * (pz - z); if (d >= naj || ine.Any(q => (q.x - px) * (q.x - px) + (q.z - pz) * (q.z - pz) < 13 * 13)) continue; naj = d; nx = px; nz = pz; yaw = Math.Atan2(-(c.p[i + 4] - pz), c.p[i + 3] - px);
            }
            return naj < 1e18;
        }
    }
}
