using System;

namespace Dolina.Vozidla
{
    /// Čo práve drží hráč.
    public struct Vstup { public double Volant; public bool Plyn, Brzda, Navijaj; public double SilaPlynu, SilaBrzdy; } // sila pedálu od 0 do 1, 0 je neuvedená a znamená plnú

    /// Jazda jedného auta: z ovládania hráča, motora a prevodovky spraví povely pre fyziku. Nič nekreslí, preto sa dá skúšať aj bez obrazu.
    public class Vodic : IDisposable
    {
        public readonly Zostava Zostava; public readonly Auto Auto; public readonly Riadenie Riadenie; public readonly Prevodovka Prevodovka = new(); public readonly Klucik Motor = new(); public readonly Servis Servis = new();
        public Svetlo Svetla; public int Stierace; /* 0 vypnuté, 1 s prestávkou, 2 rýchlo */ public double Palivo; /* litre */ public bool Vsetky, Uzavierky, Plyn, Brzdi; public int Low; public double Volant, Rychlost; // Low: stupeň redukcie -1, 0, 1; Rychlost: čo chce plyn
        readonly Povely p = new(); bool plynPredtym, brzdaPredtym; double prevrateny;
        public bool Jazdi => Motor.Stav == StavMotora.Bezi; public double Prevrateny => prevrateny;
        public bool HnaneVsetky => Vsetky || Zostava.Typ.Awd == Vybava.Stale;

        public Vodic(Zostava z, Svet.Krajina svet) { Zostava = z; Auto = new Auto(z.Podvozok, svet, z.Kabina, z.Uprava); Riadenie = new Riadenie(z.Podvozok); p.Capy = Riadenie.Ciel; Palivo = z.Nadrz; }
        /// Uzávierky držia v redukcii; s prevodovkou bez redukcie v každom stupni, ale len pri pomalej jazde.
        public bool SmieUzavriet => Prevodovka.Pomaly || !Zostava.Redukcia && Math.Abs(Auto.Rychlost) < 4.5;
        /// O koľko metrov je hladina nad miestom, odkiaľ motor berie vzduch; záporné číslo je rezerva.
        public double Zaplavenie { get { double h = -99; foreach (var t in Auto.Pod) if (t != null) h = Math.Max(h, t.Hladina); return h - (Auto.VoSvete(Auto.Ram.P).y + Zostava.Nasavanie); } }
        double podVodou;
        public bool BezNafty => Palivo <= 0;
        /// Plná sériová nádrž vydrží asi 40 minút jazdy pod záťažou, na voľnobeh niekoľko hodín. Skutočná spotreba by sa v hre neprejavila.
        const double Vydrz = 40 * 60, Volnobeh = .10;
        void Spaluj(double dt, bool plyn) { if (Motor.Stav == StavMotora.Zhasnuty) return; Palivo = Math.Max(0, Palivo - dt * Zostava.Typ.Nadrz / Vydrz * Zostava.Motor.Spotreba * (Volnobeh + (plyn ? .35 + .55 * V.Clamp(Math.Abs(Auto.Tah), 0, 1) : 0))); if (BezNafty) Motor.Zhasni(); }
        public bool VedieKolaje = true; /* okno so stopami ide s týmto autom */ public double VRychlosti = 10; // m/s, pri ktorých sa kolesá natočia na polovicu
        /// Bez nafty, s vybitou batériou alebo prehriaty motor nenaštartuje.
        public bool Nastartuj() { if (BezNafty || !Servis.Nastartuje || Zaplavenie > 0) return false; if (Motor.Stav == StavMotora.Zhasnuty) Servis.Startujem(); Motor.Nastartuj(Zostava.Motor); return true; }
        /// Opotrebenie beží aj na stojacom aute: svetlá vybíjajú batériu a horúci motor chladne.
        public void Opotrebuj(double dt, bool plyn = false)
        {
            int svieti = 0; for (int i = 0; i < 5; i++) if (((int)Svetla >> i & 1) != 0) svieti++; double prach = 0; if (Motor.Stav == StavMotora.Bezi) { foreach (var t in Auto.Pod) prach = Math.Max(prach, t.Blato); prach *= Math.Min(1, Math.Abs(Auto.Rychlost) / 5); }
            if (Servis[Diel.Nabitie] <= 0) { Svetla = 0; Stierace = 0; } if (!Servis.Krok(dt, Motor.Stav == StavMotora.Bezi, plyn ? V.Clamp(Math.Abs(Auto.Tah), 0, 1) : 0, prach, svieti, Stierace)) Motor.Zhasni();
        }
        public void Dispose() => Auto.Dispose();
        public void Postav(double x, double z, double yaw)
        {
            Riadenie.Vynuluj(); Rychlost = Volant = prevrateny = 0; Auto.Postav(x, z, yaw); Auto.Naloz(Zostava.Telesa); p.Rychlost = 0; p.Dobieha = true; p.Neutral = p.Brzda = false; p.Tah = 1;
            for (int i = 0; i < 30; i++) Auto.Posun(1 / 60.0, p); Riadenie.Krok(.016, 0, Auto);
        }

        /// Po zmene korby alebo nákladu dá fyzike nové telesá a hmotnosť.
        public void Naloz() => Auto.Naloz(Zostava.Telesa);

        public void Krok(double dt, Vstup v)
        {
            Plyn = v.Plyn; Volant += (v.Volant - Volant) * Math.Min(1, dt * 7); bool ide = Motor.Krok(dt), g = ide && v.Plyn, b = Brzdi = v.Brzda; double r = Auto.Rychlost; var t = Zostava.Typ; var G = Prevodovka.Volba; if (v.Plyn && !plynPredtym || b && !brzdaPredtym && G == Volic.A && Math.Abs(r) < .3 && Auto.Lano == null && !Auto.Tahane) Nastartuj(); plynPredtym = v.Plyn; brzdaPredtym = b; // nové stlačenie plynu naštartuje, v A aj brzda na stojacom aute, lebo sa ňou cúva; ťah príde, až keď motor beží
            podVodou = Zaplavenie > 0 ? podVodou + dt : 0; if (podVodou > .8 && Motor.Stav != StavMotora.Zhasnuty) Motor.Zhasni(); // motor nasal vodu
            Spaluj(dt, g || b && Rychlost < -.1); Opotrebuj(dt, g); Prevodovka.Krok(dt, t, Zostava.Motor.Sila, Vsetky && t.Awd == Vybava.Volba, Low, Auto.OtackyMotora * Auto.Polomer, r, Auto.Tah, g, Zostava.Podvozok.Nakladiak ? .5 : .35); double top = Prevodovka.Max, sp = v.SilaPlynu > 0 ? v.SilaPlynu : 1, sb = v.SilaBrzdy > 0 ? v.SilaBrzdy : 1, brz = 9 * sb * dt * Servis.Brzdy; // čiastočný plyn drží pomalšiu jazdu, ťah auta neuberá
            double Vzad(double s) => Math.Max(s < 1 ? Math.Min(-Prevodovka.Spiatocka * s, Rychlost + 1.5 * dt) : -Prevodovka.Spiatocka, Rychlost - 2.4 * dt);
            if (G == Volic.N) Rychlost = r; // motor je odpojený, brzda ide priamo na kolesá
            else if (G == Volic.R && g) Rychlost = Rychlost > 0 ? Math.Max(0, Rychlost - 9 * dt) : Vzad(sp);
            else if ((G != Volic.A || !ide) && b) Rychlost = Rychlost > 0 ? Math.Max(0, Math.Min(Rychlost, Math.Max(r, 0) + 1) - brz) : Math.Min(0, Math.Max(Rychlost, Math.Min(r, 0) - 1) + brz); // v R, L a H brzda len brzdí
            else if (g) Rychlost = Rychlost < 0 ? Math.Min(0, Rychlost + 9 * dt) : Math.Min(Math.Min(sp < 1 ? Math.Max(top * sp, Rychlost - 1.5 * dt) : top, Rychlost + (G == Volic.L ? 2.2 : t.Zrychlenie * Zostava.Motor.Sila) * dt), Math.Max(r, 0) + 4.5);
            else if (b) Rychlost = Rychlost > .3 ? Math.Max(0, Math.Min(Rychlost, Math.Max(r, 0) + 1) - brz) : Vzad(sb); // v A sa po zastavení brzdou cúva
            else Rychlost = Math.Abs(r) < .15 || Auto.Drzi > 0 ? 0 : r;
            bool dobieha = !g && !b, navija = v.Navijaj && Auto.Lano != null && (ide || t.SamostatnyNavijak); if (Auto.Lano != null) Auto.Lano.Taha = navija;
            if (navija && ide && dobieha && G != Volic.N) { Rychlost = Auto.Lano.Vpredu ? .7 : -.7; dobieha = false; } // pri navíjaní sa kolesá pomaly točia spolu s autom
            if (dobieha && !navija && Auto.Tahane && Math.Abs(Rychlost) < .05) Rychlost = .05; // ťahané auto sa voľne kotúľa
            if (Rychlost > top && G != Volic.N) Rychlost -= 5 * dt;
            p.Rychlost = Rychlost; p.Tah = Prevodovka.Tah * Servis.Tah * Zostava.Motor.Sila; p.Dobieha = dobieha; p.Neutral = Prevodovka.Neutral; p.Brzda = b; p.Vsetky = HnaneVsetky; p.Redukcia = Prevodovka.Pomaly;
            p.UzavZad = Uzavierky && Zostava.UzavZad && SmieUzavriet; p.UzavPred = p.UzavZad && Zostava.UzavPred && HnaneVsetky;
            if (VedieKolaje) Auto.Svet.Kolaje.Stred(Auto.Ram.P.x + Auto.Zem.Ox, Auto.Ram.P.z + Auto.Zem.Oz); Auto.Posun(dt, p); if (Auto.Lano != null && Auto.DlzkaLana > Zostava.Lano * Navijak.Pretrhne) Auto.Lano = null; Riadenie.Krok(dt, Volant * (.35 + .65 * Math.Abs(Volant)) / (1 + r / VRychlosti * (r / VRychlosti)), Auto); // jemný stred volantu a o niečo menšie natočenie v rýchlosti
            prevrateny = Auto.Vzpriamene < .35 ? prevrateny + dt : 0;
        }
    }
}
