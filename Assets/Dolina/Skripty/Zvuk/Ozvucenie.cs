using System;
using Dolina.Vozidla;

namespace Dolina.Zvuk
{
    /// Spája jazdu so zvukom. Jazdu len číta. Zvuk patrí motoru, nie vozidlu.
    public class Ozvucenie
    {
        public readonly Miesac Miesac; public readonly int Fs; public Nahravky Nahravky => nahravky; readonly Nahravky nahravky = new(); Vodic v; Pohon pohon; Okolie okolie; double tah, dlzka; int nabeh = -1; StavMotora predtym; public double Otacky => pohon?.Pocut ?? 0; public double Zataz => pohon?.Zataz ?? 0;
        public Ozvucenie(int fs) => Miesac = new Miesac(Fs = fs);
        internal static double Dlzka(Zostava z) => (z.Podvozok.Predok + z.Podvozok.Zadok) * z.Podvozok.K * 1.45;
        /// Zďaleka je zvuk tichší a stráca výšky.
        internal static void Zdialky(Miesac m, double dlzka, double d) { double r = dlzka * 1.5 + 2; m.Vzdialenost = d < r ? 1 : (float)Math.Pow(r / d, 1.2); m.Dialka = (float)V.Clamp(20000 * (r * 2 / Math.Max(d, r * 2)), 900, 20000); }
        public void Auto(Vodic vodic)
        {
            Miesac.Vymen(null, 800, null); v = vodic; if (v == null) { pohon = null; return; } var z = v.Zostava; var m = nahravky.Motor(z.Motor.Id); pohon = new Pohon(z); okolie = new Okolie(nahravky, Miesac, z); tah = 0; nabeh = -1; predtym = StavMotora.Zhasnuty; dlzka = Dlzka(z); v.Auto.VezmiZvuk(); Miesac.Vymen(m, z.Motor.Volnobeh, okolie.Slucky);
        }
        public void Dosadni(double g) { if (v != null) okolie.Dosadni(g); }
        /// d: vzdialenosť kamery od auta; vnutri: v kabíne je zvuk tlmený
        public void Krok(double dt, double d, bool vnutri = false)
        {
            if (v == null) return; var a = v.Auto; var f = a.VezmiZvuk(); var m = v.Motor; var typ = v.Zostava.Motor; var p = v.Prevodovka;
            if (m.Stav == StavMotora.Zhasnuty) { if (predtym != StavMotora.Zhasnuty) { Miesac.Stis(nabeh); nabeh = -1; if (pohon.Bezi) { pohon.Stop(); Miesac.Zahraj(nahravky.Podla("stop-" + typ.Id), .9f); } } }
            else { if (m.Stav == StavMotora.Startuje && predtym == StavMotora.Zhasnuty) nabeh = Miesac.Zahraj(nahravky.Podla("start-" + typ.Id), .9f, 1, m.T); if (!pohon.Bezi && (m.Stav == StavMotora.Bezi || m.T >= typ.Chyti)) { pohon.Start(); Miesac.Stis(nabeh); nabeh = -1; } } // motor chytil: odtiaľ hrá nahrávka chodu a štartér doznie
            predtym = m.Stav; bool ide = v.Jazdi, cuva = ide && p.Volba == Volic.A && v.Brzdi && a.Rychlost < .3, plyn = ide && (v.Plyn || cuva);
            tah += (V.Clamp(f.Cas > 0 ? f.Motor / f.Cas : 0, 0, 1) - tah) * (1 - Math.Exp(-dt / .5)); // regulátor rýchlosti ťah stále mení, zvuk dostane jeho pokojný priemer
            double kol = Math.Abs(a.OtackyMotora) * v.Zostava.Podvozok.Koleso / (cuva ? Prevodovka.Spiatocka : p.Rozsah); pohon.Krok(dt, kol * v.Zostava.Typ.Kardan, plyn ? .6 + .4 * tah : 0, plyn, p.Neutral, p.Pomaly, p.Volba == Volic.A && !cuva ? p.Stupen : 9);
            Miesac.Otacky = (float)pohon.Pocut; Miesac.Zataz = (float)pohon.Zataz; okolie.Krok(dt, a, f, v.Brzdi);
            Zdialky(Miesac, dlzka, d); if (vnutri) { Miesac.Dialka = 2400; Miesac.Vzdialenost *= .8f; }
        }
    }
}