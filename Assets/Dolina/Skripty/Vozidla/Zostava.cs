using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Dolina.Vozidla
{
    /// Motor. Zvuk patrí motoru, nie vozidlu; do každého vozidla sa dá namontovať ktorýkoľvek. Chyti a Ide: kedy pri štartovaní motor chytí a odkedy má auto ťah (s).
    public class TypMotora { public string Id, Nazov; public double Chyti, Ide, Volnobeh, Max, Turbo, Olej, Chladic; } // Olej a Chladic: náplň v litroch

    /// Čo je okolo motora: otáčky kardanu, stupne, výfuk, brzdy, pohon náprav a uzávierky.
    public enum Vybava { Nema, Volba, Stale }
    public class TypVozidla
    {
        public string Id, Nazov, Motor; public double Kardan, Drzi = .87, Radenie, Vyfuk; public double[] Stupne; public bool VzduchoveBrzdy, SamostatnyNavijak; public Vybava Awd, Uzavierky = Vybava.Volba;
        public double V4H, V4L, Zrychlenie, Nadrz; // m/s, m/s2 a litre
    }

    /// Zoznamy motorov a vozidiel. Nový motor alebo vozidlo je jeden zápis.
    public static class Katalog
    {
        public static readonly TypMotora[] Motory =
        {
            new() { Id = "diesel-r4", Nazov = "Štvorvalec z dodávky", Chyti = 1.1, Ide = 1.6, Volnobeh = 830, Max = 2500, Turbo = .8, Olej = 8, Chladic = 10 },
            new() { Id = "diesel-vozik", Nazov = "Štvorvalec z malého nákladiaka", Chyti = 1.1, Ide = 1.6, Volnobeh = 830, Max = 2700, Turbo = .8, Olej = 8, Chladic = 10 },
            new() { Id = "diesel-r6", Nazov = "Šesťvalec z ťahača", Chyti = 1.5, Ide = 2, Volnobeh = 610, Max = 1950, Turbo = 1.1, Olej = 16, Chladic = 20 },
            new() { Id = "diesel-bus", Nazov = "Šesťvalec z autobusu", Chyti = 1.5, Ide = 2, Volnobeh = 690, Max = 1900, Turbo = 1, Olej = 16, Chladic = 20 }
        };
        public static readonly TypVozidla[] Vozidla =
        {
            new() { Id = "4x4", Nazov = "4×4 terénne", Motor = "diesel-vozik", Kardan = 1200, Stupne = new[] { .5, 1 }, Radenie = .5, Vyfuk = 2.6, Awd = Vybava.Volba, V4H = 12.5, V4L = 4.2, Zrychlenie = 3.6, Nadrz = 70 },
            new() { Id = "6x6g", Nazov = "6×6 terénne", Motor = "diesel-vozik", Drzi = .78, Kardan = 1050, Stupne = new[] { .5, 1 }, Radenie = .55, Vyfuk = 2.8, Awd = Vybava.Stale, V4H = 12.5, V4L = 4.2, Zrychlenie = 3.6, Nadrz = 90 },
            new() { Id = "6x6", Nazov = "6×6 nákladiak", Motor = "diesel-r6", Kardan = 740, Stupne = new[] { .48, 1 }, Radenie = .7, Vyfuk = 1.9, VzduchoveBrzdy = true, Awd = Vybava.Volba, V4H = 11.5, V4L = 3.8, Zrychlenie = 2.4, Nadrz = 200 },
            new() { Id = "8x8", Nazov = "8×8 nákladiak", Motor = "diesel-r6", Drzi = .84, Kardan = 740, Stupne = new[] { .48, 1 }, Radenie = .8, Vyfuk = 1.9, VzduchoveBrzdy = true, Awd = Vybava.Stale, V4H = 11.5, V4L = 3.8, Zrychlenie = 2.4, Nadrz = 300 }
        };
        public static TypMotora Motor(string id) => Motory.First(m => m.Id == id);
        public static TypVozidla Vozidlo(string id) => Vozidla.First(v => v.Id == id);
    }

    /// Rozmery z modelu: Resources/vozidla/<id>.json.
    [Serializable] public class Rozmery
    {
        public string id, farba; public Riadok[] trup; public Korba[] korby; public Stabil[] stabil;
        [Serializable] public class Riadok { public double[] h; }
        [Serializable] public class Korba { public string id, nazov; public int miest; public double kg; public Riadok[] telesa; }
        [Serializable] public class Stabil { public float x, y, SL, AL; }
        public static Rozmery Nacitaj(string id) => JsonUtility.FromJson<Rozmery>(Resources.Load<TextAsset>("vozidla/" + id).text);
    }

    /// Z čoho je auto poskladané: podvozok s výbavou, motor a korba. Každá časť sa dá vymeniť zvlášť.
    public class Zostava
    {
        public readonly Podvozok Podvozok; public readonly TypVozidla Typ; public readonly Rozmery Rozmery; public TypMotora Motor; public Rozmery.Korba Korba { get; private set; } public readonly Naklad Naklad; // Korba null: bez korby
        public Zostava(string vozidlo, string motor = null, string korba = null)
        {
            Podvozok = Podvozok.Podla(vozidlo); Typ = Katalog.Vozidlo(vozidlo); Rozmery = Rozmery.Nacitaj(vozidlo); Motor = Katalog.Motor(motor ?? Typ.Motor);
            Naklad = new Naklad(this); NasadKorbu(korba);
        }
        public string KorbaId => Korba?.id ?? "bez";
        /// Korby na výber v poradí, posledná možnosť je bez korby.
        public string KorbaPodla(int i) => i < Rozmery.korby.Length ? Rozmery.korby[i].id : i == Rozmery.korby.Length ? "bez" : null;
        /// Nasadí korbu a prenesie na ňu náklad, ktorý sa zmestí. Neznáma korba znamená základnú.
        public void NasadKorbu(string id) { Korba = id == "bez" ? null : Rozmery.korby.FirstOrDefault(k => k.id == id) ?? Rozmery.korby[0]; Naklad.Uloz(Naklad.Veci); }
        public List<Kvader> Kabina => Rozmery.trup.Select(t => new Kvader { X0 = t.h[0], X1 = t.h[1], Y0 = t.h[2], Y1 = t.h[3], W = t.h[4], WHore = t.h[5] }).ToList();
        public List<Kvader> Telesa => Korba == null ? new() : Korba.telesa.Select(t => new Kvader { X0 = t.h[0], X1 = t.h[1], Y0 = t.h[2], Y1 = t.h[3], W = t.h[4], WHore = t.h[4], Kg = t.h[5] }).Concat(Naklad.Telesa()).ToList();
        public double Hmotnost => Podvozok.Hmotnost + (Korba?.kg ?? 0) + Naklad.Kg;
        /// Podiely otáčok motora a kardanu na stupňoch, prispôsobené namontovanému motoru.
        /// Koľko litrov sa zmestí do nádržky tejto kvapaliny; 0 pri dieloch, ktoré sa menia celé.
        public double Litrov(Diel d) => d switch { Diel.Olej => Motor.Olej, Diel.Chladiaca => Motor.Chladic, Diel.Ostrekovac => Podvozok.Nakladiak ? 8 : 4, Diel.Brzdova => 1, _ => 0 };
        public double[] Prevody => Typ.Stupne.Select(s => Typ.Drzi * Motor.Max / (Typ.Kardan * s)).ToArray();
    }
}
