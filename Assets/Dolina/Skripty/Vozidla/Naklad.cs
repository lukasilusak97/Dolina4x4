using System;
using System.Collections.Generic;
using System.Linq;

namespace Dolina.Vozidla
{
    /// Materiál na korbu. Miest: koľko miest zaberie, Kg: hmotnosť na nákladiaku, V: výška, S: polovica šírky. Dlhy smie na klanicovú korbu, Klanice inam nesmie.
    public class TypNakladu { public string Id, Nazov; public int Miest; public double Kg, V, S; public bool Dlhy, Klanice; }

    /// Naložený kus a sklad, z ktorého je; podľa neho sa pri vyložení platí.
    public class Kus { public TypNakladu Typ; public string Odkial = ""; }

    /// Kus nákladu na svojom mieste. Rozmery sú v metroch od prvej nápravy: X je jeho predný okraj, Y podlaha korby.
    public struct Ulozene { public TypNakladu Typ; public double X, Y, Dlzka, Mierka, Kg; }

    /// Čo leží na korbe a či sa zmestí ďalšie. Terénne autá vozia menšie balenie toho istého materiálu.
    public class Naklad
    {
        const double Miesto = 1.25; // dĺžka jedného miesta na nákladiaku
        public static readonly TypNakladu[] Typy =
        {
            new() { Id = "tehly", Nazov = "Tehly", Miest = 1, Kg = 2400, V = 1.02, S = 1.04 }, new() { Id = "cement", Nazov = "Cement", Miest = 1, Kg = 2600, V = .92, S = 1.04 },
            new() { Id = "sudy", Nazov = "Sudy s olejom", Miest = 1, Kg = 1800, V = 1.04, S = 1.08 }, new() { Id = "diely", Nazov = "Náhradné diely", Miest = 1, Kg = 1200, V = 1.05, S = 1.04 },
            new() { Id = "dosky", Nazov = "Dosky", Miest = 2, Kg = 3000, V = 1.0, S = 1.02, Dlhy = true }, new() { Id = "nosniky", Nazov = "Oceľové nosníky", Miest = 2, Kg = 4800, V = .62, S = .98, Dlhy = true },
            new() { Id = "panely", Nazov = "Betónové panely", Miest = 2, Kg = 5200, V = .86, S = 1.05 }, new() { Id = "gulatina", Nazov = "Guľatina", Miest = 3, Kg = 7000, V = 1.3, S = .98, Dlhy = true, Klanice = true },
            new() { Id = "rury", Nazov = "Veľké rúry", Miest = 3, Kg = 5400, V = 1.24, S = .99, Dlhy = true }, new() { Id = "kontajner", Nazov = "Kontajner", Miest = 3, Kg = 5500, V = 1.75, S = 1.08 }
        };
        public static TypNakladu Typ(string id) => Typy.First(t => t.Id == id);

        readonly Zostava z; readonly double mierka, podiel; readonly List<Kus> veci = new(); public IReadOnlyList<Kus> Veci => veci;
        public Naklad(Zostava zostava) { z = zostava; bool n = z.Podvozok.Nakladiak; mierka = n ? 1 : .64; podiel = n ? 1 : .1; }
        public int Miest => z.Korba?.miest ?? 0; public int Obsadene => veci.Sum(v => v.Typ.Miest);
        public double Vaha(TypNakladu t) => Math.Round(t.Kg * podiel / 10) * 10; public double Kg => veci.Sum(v => Vaha(v.Typ));
        public bool Zmesti(TypNakladu t) => z.Korba != null && (z.Korba.id == "klanice" ? t.Dlhy : !t.Klanice) && Obsadene + t.Miest <= Miest;
        public bool Pridaj(TypNakladu t, string odkial = "") { if (!Zmesti(t)) return false; veci.Add(new Kus { Typ = t, Odkial = odkial }); return true; }
        public void Vyloz(int i) => veci.RemoveAt(i);
        public void Vyloz() => veci.Clear();
        /// Znova uloží zoznam; čo sa na korbu nezmestí, ostane na zemi.
        public void Uloz(IEnumerable<Kus> zoznam) { var l = zoznam.ToList(); veci.Clear(); foreach (var k in l) Pridaj(k.Typ, k.Odkial); }

        /// Veci ležia spredu tesne za sebou.
        public IEnumerable<Ulozene> Rozloz()
        {
            if (z.Korba == null) yield break; var podlaha = z.Korba.telesa[0].h; double x = podlaha[1] - (.05 * mierka + .02); foreach (var k in veci) { var t = k.Typ; double l = t.Miest * Miesto * mierka; yield return new Ulozene { Typ = t, X = x, Y = podlaha[3], Dlzka = l, Mierka = mierka, Kg = Vaha(t) }; x -= l; }
        }
        public IEnumerable<Kvader> Telesa() => Rozloz().Select(o => new Kvader { X0 = o.X - o.Dlzka + .02, X1 = o.X - .02, Y0 = o.Y, Y1 = o.Y + o.Typ.V * o.Mierka, W = o.Typ.S * o.Mierka, WHore = o.Typ.S * o.Mierka, Kg = o.Kg });
    }
}
