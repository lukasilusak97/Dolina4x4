using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Dolina.Vozidla
{
    /// Motor. Zvuk aj sila patria motoru, nie vozidlu; namontovať sa dá len do auta svojej triedy. Chyti a Ide: kedy pri štartovaní motor chytí a odkedy má auto ťah (s).
    public class TypMotora { public string Id, Nazov; public double Chyti, Ide, Volnobeh, Max, Turbo, Olej, Chladic, Sila = 1, Spotreba = 1; public bool Nakladny; public int Cena; } // Olej a Chladic: náplň v litroch, Sila: násobok ťahu a zrýchlenia

    /// Čo je okolo motora a na aute sa nemení: otáčky kardanu, stupne, výfuk, brzdy a pohon náprav.
    public enum Vybava { Nema, Volba, Stale }
    public class TypVozidla
    {
        public string Id, Nazov, Motor; public double Kardan, Drzi = .87, Radenie, Vyfuk; public double[] Stupne; public bool VzduchoveBrzdy, SamostatnyNavijak; public Vybava Awd; public int Cena; // Cena: za koľko sa kupuje celé auto
        public double V4H, V4L, Zrychlenie, Nadrz; // m/s, m/s2 a litre
    }

    /// Zoznamy motorov a vozidiel. Nový motor alebo vozidlo je jeden zápis.
    public static class Katalog
    {
        public static readonly TypMotora[] Motory =
        {
            new() { Id = "diesel-r4", Nazov = "Trojlitrový turbodiesel z dodávky", Chyti = 1.1, Ide = 1.6, Volnobeh = 830, Max = 2500, Turbo = .8, Olej = 8, Chladic = 10, Sila = 1.25, Spotreba = 1.15, Cena = 780 },
            new() { Id = "diesel-vozik", Nazov = "Štvorvalec z malého nákladiaka", Chyti = 1.1, Ide = 1.6, Volnobeh = 830, Max = 2700, Turbo = .8, Olej = 8, Chladic = 10 },
            new() { Id = "diesel-r6", Nazov = "Šesťvalec z ťahača", Chyti = 1.5, Ide = 2, Volnobeh = 610, Max = 1950, Turbo = 1.1, Olej = 16, Chladic = 20, Nakladny = true },
            new() { Id = "diesel-bus", Nazov = "Silný šesťvalec z autobusu", Chyti = 1.5, Ide = 2, Volnobeh = 690, Max = 1900, Turbo = 1, Olej = 16, Chladic = 20, Sila = 1.22, Spotreba = 1.12, Nakladny = true, Cena = 950 }
        };
        public static readonly TypVozidla[] Vozidla =
        {
            new() { Id = "4x4", Nazov = "4×4 terénne", Motor = "diesel-vozik", Kardan = 1200, Stupne = new[] { .5, 1 }, Radenie = .5, Vyfuk = 2.6, Awd = Vybava.Volba, V4H = 12.5, V4L = 4.2, Zrychlenie = 3.6, Nadrz = 70 },
            new() { Id = "6x6g", Nazov = "6×6 terénne", Motor = "diesel-vozik", Drzi = .78, Kardan = 1050, Stupne = new[] { .5, 1 }, Radenie = .55, Vyfuk = 2.8, Awd = Vybava.Stale, V4H = 12.5, V4L = 4.2, Zrychlenie = 3.6, Nadrz = 90, Cena = 2400 },
            new() { Id = "6x6", Nazov = "6×6 nákladiak", Motor = "diesel-r6", Kardan = 740, Stupne = new[] { .48, 1 }, Radenie = .7, Vyfuk = 1.9, VzduchoveBrzdy = true, Awd = Vybava.Volba, V4H = 11.5, V4L = 3.8, Zrychlenie = 2.4, Nadrz = 200 },
            new() { Id = "8x8", Nazov = "8×8 nákladiak", Motor = "diesel-r6", Drzi = .84, Kardan = 740, Stupne = new[] { .48, 1 }, Radenie = .8, Vyfuk = 1.9, VzduchoveBrzdy = true, Awd = Vybava.Stale, V4H = 11.5, V4L = 3.8, Zrychlenie = 2.4, Nadrz = 300, Cena = 4800 }
        };
        public static TypMotora Motor(string id) => Motory.First(m => m.Id == id);
        /// Motory, ktoré do auta patria; prvý je sériový.
        public static IEnumerable<TypMotora> MotoryPre(string vozidlo) { bool n = Podvozok.Podla(vozidlo).Nakladiak; return Motory.Where(m => m.Nakladny == n).OrderBy(m => m.Cena); }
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

    /// Z čoho je auto poskladané: stály podvozok s kabínou a časti, z ktorých sa každá mení zvlášť (Casti.cs).
    public class Zostava
    {
        public readonly Podvozok Podvozok; public readonly TypVozidla Typ; public readonly Rozmery Rozmery; public TypMotora Motor; public Rozmery.Korba Korba { get; private set; } public readonly Naklad Naklad; // Korba null: bez korby
        readonly int[] vybava;
        /// vybava: možnosti v poradí Prevodovka až Nadrz, bez nej je auto vybavené tak ako vo fyzikálnych skúškach
        public Zostava(string vozidlo, string motor = null, string korba = null, int[] vybava = null)
        {
            this.vybava = (int[])(vybava ?? Casti.Doterajsia).Clone();
            Podvozok = Podvozok.Podla(vozidlo); Typ = Katalog.Vozidlo(vozidlo); Rozmery = Rozmery.Nacitaj(vozidlo); Motor = Katalog.MotoryPre(vozidlo).FirstOrDefault(m => m.Id == motor) ?? Katalog.Motor(Typ.Motor);
            Naklad = new Naklad(this); NasadKorbu(korba);
        }
        /// Auto, ako vyzerá na začiatku novej hry alebo keď sa kupuje.
        public static Zostava Stara(string vozidlo) => new(vozidlo, vybava: Casti.Stara);
        public Zostava Kopia() { var z = new Zostava(Podvozok.Id, Motor.Id, KorbaId, vybava); z.Naklad.Uloz(Naklad.Veci); return z; }
        public IReadOnlyList<int> Moznosti => vybava;
        /// Ktorá možnosť je na danom mieste.
        public int this[Cast c] => c switch { Cast.Korba => Index(c, KorbaId), Cast.Motor => Index(c, Motor.Id), _ => vybava[(int)c - 2] };
        int Index(Cast c, string id) => Math.Max(0, Array.FindIndex(Casti.Pre(Podvozok.Id, c), m => m.Id == id));
        /// Tá istá zostava s jednou vymenenou časťou.
        public Zostava S(Cast c, int i) { var m = Casti.Pre(Podvozok.Id, c); if (i < 0 || i >= m.Length) return this; var v = (int[])vybava.Clone(); if (c > Cast.Motor) v[(int)c - 2] = i; var z = new Zostava(Podvozok.Id, c == Cast.Motor ? m[i].Id : Motor.Id, c == Cast.Korba ? m[i].Id : KorbaId, v); z.Naklad.Uloz(Naklad.Veci); return z; }
        /// Dá sa táto možnosť namontovať k ostatným častiam? Veľké kolesá by sa pod sériový rám nezmestili.
        public bool Sedi(Cast c, int i) => c == Cast.Pneu && i == 2 ? this[Cast.Pruzenie] > 0 : c != Cast.Pruzenie || i > 0 || this[Cast.Pneu] != 2;

        // ---- čo časti robia ----
        public double Nadrz => Typ.Nadrz * (this[Cast.Nadrz] == 1 ? 1.7 : 1);
        public bool Redukcia => this[Cast.Prevodovka] == 1; public bool UzavZad => this[Cast.Uzavierky] > 0; public bool UzavPred => this[Cast.Uzavierky] == 2; public bool Rampa => this[Cast.Predok] == 2;
        /// Ako ďaleko dočiahne lano, 0 bez navijaka.
        public double Lano => this[Cast.Navijak] switch { 0 => 0, 1 => 30, _ => 45 };
        /// Do akej výšky nad spodkom kolies smie siahať voda, kým ju motor nasaje.
        public double Nasavanie => (this[Cast.Snorchel] == 1 ? 1.78 : .98) * Podvozok.K + Uprava.Zdvih * Podvozok.K;
        Uprava uprava;
        public Uprava Uprava => uprava ??= Spocitaj();
        Uprava Spocitaj()
        {
            var u = new Uprava(); int p = this[Cast.Pruzenie]; if (p > 0) { u.Zdvih = Podvozok.Nakladiak ? .055 : .08; u.Prepruzenie = 1.18; u.Stabilizator = p == 1 ? 1.6 : 3; u.Pruzina = p == 1 ? 1 : 1.3; u.Pera = p == 1 ? 1 : 2.2; }
            switch (this[Cast.Pneu])
            {
                case 0: u.Cesta = 1.05; u.Hlina = .86; u.Skala = .92; u.Blato = .62; u.Mokro = .85; u.Odpor = .8; u.OdporBlata = 1.1; break;
                case 2: u.Pneu = 1.08; u.Cesta = .90; u.Hlina = .96; u.Skala = .92; u.Blato = 1.42; u.Odpor = 1.25; u.OdporBlata = .55; break;
                case 3: u.Cesta = .82; u.Hlina = 1; u.Skala = .86; u.Blato = 1.28; u.Mokro = 1.3; u.Odpor = 1.45; u.OdporBlata = .85; break;
            }
            if (this[Cast.Navijak] == 2) { u.SilaLana = 1.6; u.RychlostLana = 1.35; } return u;
        }
        public string KorbaId => Korba?.id ?? "bez";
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
