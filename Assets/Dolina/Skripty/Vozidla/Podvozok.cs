using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Mathematics;

namespace Dolina.Vozidla
{
    /// Náprava. X: poloha v modelových jednotkách, Sx: 1 ramená smerujú dozadu, -1 dopredu, Riadenie: podiel natočenia prvej nápravy, Dalej: posiela pohon na susednú nápravu.
    public class Naprava { public double X, Riadenie; public int Sx; public bool Dalej; public bool Predna => Sx > 0; }

    /// Rameno, pružina alebo tlmič: B na ráme, A na náprave, L dĺžka v pokoji.
    public struct Tyc { public int Os; public double3 B, A; public double L; }

    /// Opis podvozka. Dĺžky sú v modelových jednotkách, 1 jednotka = K metrov; koleso má v modeli vždy polomer 0,42. Nový podvozok je jeden zápis v zozname Vsetky.
    public class Podvozok
    {
        public const double R0 = .42, G = 9.81, NRef = 4316.4; // NRef: zaťaženie kolesa 4x4, od neho sa odvíja mierka síl
        const double ArmLo = .415, ArmUp = .585, PanY = .215;

        public string Id, Nazov, Popis, Pneu; public double K = 1, Rozchod, Cap, Zs, Dz, PitY; // PitY: výška páky riadenia doladená tak, aby auto išlo rovno; je to geometria, nie korekcia
        public double Hmotnost, HmNapravy, HmCapu, HmKolesa; public Naprava[] Osi;

        public static readonly Podvozok[] Vsetky =
        {
            new Podvozok { Id = "4x4", Nazov = "4×4", Popis = "Terénne auto", K = 1, Rozchod = .80, Cap = .68, Zs = .42, Dz = -.2, Pneu = "33×11.5 R16 LT", PitY = .6565, Hmotnost = 1760, HmNapravy = 90, HmCapu = 14, HmKolesa = 38,
                Osi = new[] { new Naprava { X = 1.3, Sx = 1, Riadenie = 1 }, new Naprava { X = -1.3, Sx = -1 } } },
            new Podvozok { Id = "6x6g", Nazov = "6×6", Popis = "Terénne auto", K = 1.119, Rozchod = .797, Cap = .677, Zs = .42, Dz = -.2, Pneu = "37×12.5 R18", PitY = .6622, Hmotnost = 4000, HmNapravy = 160, HmCapu = 24, HmKolesa = 60,
                Osi = new[] { new Naprava { X = 1.428, Sx = 1, Riadenie = 1 }, new Naprava { X = -1.428, Sx = -1, Dalej = true }, new Naprava { X = -2.411, Sx = -1 } } },
            new Podvozok { Id = "6x6", Nazov = "6×6", Popis = "Nákladiak", K = 1.5, Rozchod = .70, Cap = .58, Zs = .32, Dz = -.12, Pneu = "14.00 R20", PitY = .6637, Hmotnost = 11000, HmNapravy = 560, HmCapu = 60, HmKolesa = 150,
                Osi = new[] { new Naprava { X = 1.3, Sx = 1, Riadenie = 1 }, new Naprava { X = -1.3, Sx = -1, Dalej = true }, new Naprava { X = -2.2333, Sx = -1 } } },
            new Podvozok { Id = "8x8", Nazov = "8×8", Popis = "Nákladiak", K = 1.5, Rozchod = .70, Cap = .58, Zs = .32, Dz = -.12, Pneu = "14.00 R20", PitY = .6590, Hmotnost = 12500, HmNapravy = 480, HmCapu = 60, HmKolesa = 150,
                Osi = new[] { new Naprava { X = 2.4, Sx = 1, Riadenie = 1 }, new Naprava { X = 1.2, Sx = 1, Riadenie = .705, Dalej = true }, new Naprava { X = -1.2, Sx = -1, Dalej = true }, new Naprava { X = -2.1333, Sx = -1 } } }
        };
        public static Podvozok Podla(string id) => Vsetky.First(p => p.Id == id);

        // ---- odvodené hodnoty ----
        int[] riadene; public int[] Riadene => riadene ??= Enumerable.Range(0, N).Where(i => Osi[i].Riadenie > 0).ToArray();
        public int N => Osi.Length; public int Kolies => 2 * N; public int Capov => Riadene.Length * 2;
        public double Ram => Hmotnost - (N * HmNapravy + Capov * HmCapu + Kolies * HmKolesa); public double N0 => Hmotnost * G / Kolies; public double F => N0 / NRef;
        public double Predok => Osi[0].X; public double Zadok => -Osi[N - 1].X; public double Stred => (Osi[0].X + Osi[N - 1].X) / 2; public double Tazisko => Osi.Sum(a => a.X) / N;
        public double Koleso => Math.Round(R0 * K, 2); public bool Nakladiak => K > 1.3;

        /// Stred pozdĺžnika rámu: medzi vnútornými nápravami klesne, nad nápravami ide hore.
        public List<double2> Pozdlznik()
        {
            double f = Predok, b = Zadok, hf = Osi.Where(a => a.Predna).Min(a => a.X), hr = -Osi.Where(a => !a.Predna).Max(a => a.X); var l = new List<double2> { new(f + .6, .80), new(f + .3, .84), new(f, .86) };
            if (f > hf + .1) { l.Add(new((f + hf) / 2, .86)); l.Add(new(hf, .86)); }
            l.AddRange(new double2[] { new(hf - .25, .85), new(hf - .5, .73), new(hf - .7, .665), new(.3, .66), new(-.3, .66), new(.7 - hr, .665), new(.5 - hr, .73), new(.25 - hr, .85), new(-hr, .86) });
            if (b > hr + .1) { l.Add(new(-(b + hr) / 2, .86)); l.Add(new(-b, .86)); }
            l.Add(new(-b - .3, .84)); l.Add(new(-b - .6, .82)); return l;
        }

        // ---- body zavesenia ----
        // Ramená ležia v pokoji vodorovne. Keby klesali k náprave, náklon rámu pri zábere by natáčal nápravy a auto by samo zatáčalo.
        Tyc T(int i, double3 b, double3 a) => new() { Os = i, B = b, A = a, L = math.length(new double3(b.x - a.x - Osi[i].X, b.y - a.y - R0, b.z - a.z)) };
        public Tyc Dolne(int i, int s) { var o = Osi[i]; return T(i, new(o.X - o.Sx * .68, ArmLo, s * Zs), new(-o.Sx * .085, ArmLo - R0, s * Zs)); }
        public Tyc Horne(int i, int s) { var o = Osi[i]; return T(i, new(o.X - o.Sx * .58, ArmUp, s * (Zs - .09)), new(-o.Sx * .02, ArmUp - R0, s * (Zs - .09))); }
        public Tyc Panhard(int i) { var o = Osi[i]; return T(i, new(o.X + o.Sx * .10, .665, -o.Sx * (Zs - .02)), new(o.Sx * .10, PanY, o.Sx * (Zs - .06))); }
        public Tyc Tlmic(int i, int s) { var o = Osi[i]; return T(i, new(o.X - o.Sx * .16, 1.0, s * (Zs + .09)), new(-o.Sx * .115, -.035, s * (Zs + .095))); }
        public Tyc Pruzina(int i, int s) => T(i, new(Osi[i].X, .775, s * Zs), new(0, .055, s * Zs));
        /// poradie ako uzly rameno{a}0 až 4 v modeli: dolné ľ., p., horné ľ., p., Panhardova tyč
        public IEnumerable<Tyc> Ramena() { for (int i = 0; i < N; i++) { yield return Dolne(i, -1); yield return Dolne(i, 1); yield return Horne(i, -1); yield return Horne(i, 1); yield return Panhard(i); } }
        /// os riadiaceho čapu, s = -1 vľavo, 1 vpravo
        public static double3 OsCapu(int s) => V.Norm(new double3(-.09, 1, -s * .13));
    }
}
