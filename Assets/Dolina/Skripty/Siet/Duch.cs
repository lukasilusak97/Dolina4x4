using System;
using System.Collections.Generic;
using Dolina.Vozidla;
using Unity.Mathematics;

namespace Dolina.Siet
{
    /// Auto, ktoré počíta iný hráč. Pre kreslenie a zvuk sa tvári ako skutočné, len polohy telies berie zo siete.
    public class Duch
    {
        public readonly Vodic Vodic; public Stav Teraz; public bool Vidno; readonly Auto a; readonly Podvozok D; readonly List<Stav> vz = new(); bool ma; double off, osc, hra = double.NaN, naposledy;
        readonly Stav zaciatok;
        /// zaciatok: kde stojí, kým nepríde prvá správa
        public Duch(int id, Zostava z, Svet.Krajina svet, Stav zaciatok = null) { Vodic = new Vodic(z, svet); a = Vodic.Auto; D = a.D; a.BezFyziky(); a.Naloz(z.Telesa); this.zaciatok = zaciatok; if (zaciatok != null) Krok(0); }

        public void Prijmi(byte[] b, double cas)
        {
            var s = Stav.Rozbal(b, D); if (s == null) return; double d = cas * 1000 - s.Cas; if (!ma || Math.Abs(d - off) > 4000) { ma = true; off = d; vz.Clear(); } else off = Math.Min(off + .5, d); osc = Math.Max(osc * .97, Math.Min(400, d - off)); // off: posun hodín, osc: o koľko správy meškajú
            if (vz.Count > 0) { var p = vz[^1]; if (s.Cas <= p.Cas) return; if (math.length(s.P.xz - p.P.xz) > 6 + 40 * (s.Cas - p.Cas) / 1000.0) vz.Clear(); } vz.Add(s); if (vz.Count > 24) vz.RemoveAt(0); // veľký skok je presun na iné miesto
        }
        /// Poloha sa ukazuje s malým oneskorením, aby bolo medzi čím prechádzať; keď údaje meškajú, chvíľu ide ďalej rovnakou rýchlosťou.
        public bool Krok(double cas)
        {
            if (vz.Count == 0 && zaciatok != null) { Ukaz(zaciatok, zaciatok, 0, 0, false); return Vidno = true; } Vidno = vz.Count > 0; if (!Vidno) return false; cas *= 1000; double ciel = cas - off - V.Clamp(70 + osc, 85, 380), ub = cas - naposledy; naposledy = cas; if (double.IsNaN(hra) || Math.Abs(ciel - hra) > 700 || vz.Count < 2) hra = ciel; else hra += ub * (1 + V.Clamp((ciel - hra) / 400, -.15, .15)); // čas sa dobieha pomaly, aby auto neposkakovalo
            while (vz.Count > 2 && vz[1].Cas <= hra) vz.RemoveAt(0); Stav p = vz[0], q = vz.Count > 1 ? vz[1] : p; double g = (double)q.Cas - p.Cas, w = g > 0 ? V.Clamp((hra - p.Cas) / g, 0, g < 300 ? 1 + 220 / g : 1) : 0; Ukaz(p, q, g, w, g > 0 && w < 1 + 200 / g && hra > p.Cas); return true;
        }
        void Ukaz(Stav p, Stav q, double g, double w, bool ide)
        {
            var s = w < .5 ? p : q; Teraz = s; var f = a.Ram; double M(double x, double y) => x + (y - x) * w;
            f.P = p.P + (q.P - p.P) * w; f.Rych = ide ? (q.P - p.P) / g * 1000 : 0; f.Q = V.Zmes(p.Q[0], q.Q[0], w); a.Rychlost = math.dot(f.Rych, V.Rot(f.Q, new double3(1, 0, 0)));
            for (int i = 0; i < D.N; i++) { var o = a.TelOs(i); o.P = f.P + V.Rot(f.Q, p.Osi[i] + (q.Osi[i] - p.Osi[i]) * w); o.Q = V.Zmes(p.Q[1 + i], q.Q[1 + i], w); } for (int i = 0; i < D.Capov; i++) a.TelCap(i).Q = V.Zmes(p.Q[1 + D.N + i], q.Q[1 + D.N + i], w);
            for (int i = 0; i < D.Kolies; i++) { a.Natoc[i] = M(p.Natoc[i], q.Natoc[i]); a.Preklz[i] = s.Preklz[i]; a.Zataz[i] = (s.NaZemi >> i & 1) != 0 ? D.N0 : 0; } a.Kardan = M(p.Kardan, q.Kardan); a.Usad();
            Vodic.Brzdi = s.Brzdi; Vodic.Svetla = s.Svetla; Vodic.Stierace = s.Stierace; var chce = s.Spiatocka ? Volic.R : Volic.A; if (Vodic.Prevodovka.Volba != chce) Vodic.Prevodovka.Zarad(chce); Vodic.Riadenie.Volant = s.Volant;
        }
    }
}
