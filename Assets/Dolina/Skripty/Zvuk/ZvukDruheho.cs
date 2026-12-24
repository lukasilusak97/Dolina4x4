using System;
using Dolina.Vozidla;

namespace Dolina.Zvuk
{
    /// Zvuk auta iného hráča: otáčky a záťaž motora prídu zo siete, zvuk kolies sa počíta z toho, po čom ide.
    public class ZvukDruheho
    {
        public readonly Miesac Miesac; readonly Okolie okolie; readonly Vodic v; readonly PreZvuk nic; readonly double dlzka, max;
        public ZvukDruheho(Ozvucenie hlavne, Vodic v) { this.v = v; var z = v.Zostava; Miesac = new Miesac(hlavne.Fs) { Vzdialenost = 0 }; okolie = new Okolie(hlavne.Nahravky, Miesac, z); nic = new PreZvuk(z.Podvozok.N); max = z.Motor.Max; dlzka = Ozvucenie.Dlzka(z); Miesac.Vymen(hlavne.Nahravky.Motor(z.Motor.Id), z.Motor.Volnobeh, okolie.Slucky); }
        /// d: vzdialenosť kamery, otacky: podiel najvyšších
        public void Krok(double dt, double d, double otacky, double zataz, bool ticho)
        {
            Miesac.Vypnuty = d > 300; Miesac.Hlasitost = ticho ? 0 : .8f; Miesac.Otacky = (float)(otacky * max); Miesac.Zataz = (float)zataz; if (d < 100) okolie.Krok(dt, v.Auto, nic, v.Brzdi); Ozvucenie.Zdialky(Miesac, dlzka, d);
        }
    }
}
