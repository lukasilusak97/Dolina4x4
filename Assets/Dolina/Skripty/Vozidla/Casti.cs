using System;
using System.Collections.Generic;
using System.Linq;

namespace Dolina.Vozidla
{
    /// Miesto na aute, kde sa dá niečo vymeniť. Rám, počet náprav a kabína sa nemenia nikdy.
    public enum Cast : byte { Korba, Motor, Prevodovka, Pruzenie, Uzavierky, Pneu, Navijak, Snorchel, Predok, Nadrz }

    /// Jedna možnosť na výber. Cena platí pre ľahké auto, na nákladiaku je dvojnásobná; 0 je sériová časť, ktorá k autu patrí.
    public class Moznost { public string Id, Nazov; public int Cena; }

    /// Čo namontované časti menia na fyzike. Jednotky a nuly sú sériové auto, na ktoré je fyzika doladená.
    public class Uprava
    {
        /// Zdvih: o koľko je rám vyššie nad nápravami (modelové jednotky). Držiaky ramien ostávajú dole, takže ramená ležia vodorovne ako predtým a auto ide rovno.
        public double Zdvih, Pneu = 1, Pruzina = 1, Prepruzenie = 1, Stabilizator = 1, Pera = 1; // Pneu: polomer kolesa, Pera: prídavná tuhosť pri náklade
        public double Cesta = 1, Hlina = 1, Skala = 1, Blato = 1, Mokro = 1, Odpor = 1, OdporBlata = 1; // prilnavosť a valivý odpor pneumatík
        public double SilaLana = 1, RychlostLana = 1;
        public static readonly Uprava Ziadna = new();
        public double Drzi(in Svet.Povrch p, bool pevne, double blato, bool mokro) { double z = pevne ? Skala : p.Cesta > .5 ? Cesta : Hlina; return (z + (Blato - z) * blato) * (mokro ? Mokro : 1); }
    }

    /// Zoznam častí, ktoré sa dajú na autá kúpiť a namontovať. Nová časť je jeden zápis a jej účinok v Uprava alebo v Zostava.
    public static class Casti
    {
        public const int Miest = 10, Najviac = 6; // Najviac: možností na jednom mieste
        static Moznost M(string id, string nazov, int cena) => new() { Id = id, Nazov = nazov, Cena = cena };
        static readonly Dictionary<Cast, Moznost[]> Spolocne = new()
        {
            [Cast.Prevodovka] = new[] { M("seriova", "Sériová prevodovka", 0), M("redukcia", "S pomalou redukciou", 420) },
            [Cast.Pruzenie] = new[] { M("seriove", "Sériové pruženie", 0), M("zvysene", "Zvýšené pruženie", 380), M("spevnene", "Zvýšené a spevnené", 560) },
            [Cast.Uzavierky] = new[] { M("ziadna", "Bez uzávierky", 0), M("zadna", "Zadná uzávierka", 340), M("obe", "Predná aj zadná uzávierka", 620) },
            [Cast.Pneu] = new[] { M("cestne", "Cestné pneumatiky", 0), M("terenne", "Terénne pneumatiky", 240), M("blato", "Veľké do blata", 460), M("retaze", "Terénne s reťazami", 330) },
            [Cast.Navijak] = new[] { M("ziadny", "Bez navijaka", 0), M("bezny", "Navijak s 30 m lanom", 0), M("silny", "Silný, 45 m lano", 440) },
            [Cast.Snorchel] = new[] { M("bez", "Bez šnorchla", 0), M("snorchel", "Šnorchel", 210) },
            [Cast.Predok] = new[] { M("seriovy", "Sériový nárazník", 0), M("terenny", "Terénny s reflektormi", 260), M("rampa", "Terénny a rampa na streche", 430) },
            [Cast.Nadrz] = new[] { M("seriova", "Sériová nádrž", 0), M("vacsia", "Prídavná nádrž", 230) }
        };
        static readonly Dictionary<string, Moznost[]> korby = new(), motory = new();
        /// Čo sa dá na toto miesto daného auta dať, v poradí na výber.
        public static Moznost[] Pre(string vozidlo, Cast c)
        {
            if (c == Cast.Motor) { if (!motory.TryGetValue(vozidlo, out var m)) motory[vozidlo] = m = Katalog.MotoryPre(vozidlo).Select(q => M(q.Id, q.Nazov, q.Cena)).ToArray(); return m; }
            if (c == Cast.Korba) { if (!korby.TryGetValue(vozidlo, out var k)) korby[vozidlo] = k = Rozmery.Nacitaj(vozidlo).korby.Select((q, i) => M(q.id, q.nazov, i == 0 ? 0 : 290)).Append(M("bez", "Bez korby", 0)).ToArray(); return k; }
            return Spolocne[c];
        }
        public static int Cena(string vozidlo, Cast c, int i) { var m = Pre(vozidlo, c); return i < 0 || i >= m.Length ? 0 : m[i].Cena * (Podvozok.Podla(vozidlo).Nakladiak ? 2 : 1); }

        // ---- výbava v poradí Prevodovka až Nadrz ----
        public const int Vymennych = Miest - 2;
        /// Staré auto na začiatku novej hry.
        public static readonly int[] Stara = { 0, 0, 0, 0, 1, 0, 0, 0 };
        /// S čím jazdili všetky autá, kým sa časti nedali vymieňať; dostanú ju autá zo starších uložených hier.
        public static readonly int[] Doterajsia = { 1, 0, 2, 1, 1, 1, 2, 0 };

        /// Vlastnené časti jedného auta: bit miesto * 6 + možnosť. Sériové časti patria k autu vždy.
        public static ulong Bit(Cast c, int i) => 1ul << (int)c * Najviac + i;
        public static bool Ma(ulong vlastni, string vozidlo, Cast c, int i) { var m = Pre(vozidlo, c); return i >= 0 && i < m.Length && (m[i].Cena == 0 || (vlastni & Bit(c, i)) != 0); }
        /// Všetko, čo je práve na aute.
        public static ulong Na(Zostava z) { ulong b = 0; for (int c = 0; c < Miest; c++) b |= Bit((Cast)c, z[(Cast)c]); return b; }
        /// Všetky korby a motory, ktoré sa kedysi dali vybrať zadarmo.
        public static ulong Zdarma(string vozidlo) { ulong b = 0; foreach (var c in new[] { Cast.Korba, Cast.Motor }) for (int i = 0; i < Pre(vozidlo, c).Length; i++) b |= Bit(c, i); return b; }
    }
}
