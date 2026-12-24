using System;
using System.Globalization;
using System.Linq;

namespace Dolina.Vozidla
{
    /// Čo sa na aute míňa a opotrebúva. Všetko je podiel od 0 (prázdne, zničené) do 1 (plné, nové).
    public enum Diel : byte { Olej, CistotaOleja, Chladiaca, Ostrekovac, Brzdova, Filter, Bateria, Nabitie }

    /// Stav jedného auta: kvapaliny, batéria, vzduchový filter a teplota motora. Zdravé auto jazdí presne tak, ako keby servis nebol; až zanedbané ťahá, brzdí alebo štartuje horšie.
    public class Servis
    {
        public const int Dielov = 8; const double Hodina = 3600, Start = .05, Malo = .12; /* bez tohto nabitia štartér motor nepretočí */ public const double Prehriaty = 1, Teply = .5, Chladny = .8; // teplota: 0 studený, .5 bežná, 1 motor zhasne
        public readonly double[] H = Enumerable.Repeat(1.0, Dielov).ToArray(); public double Teplota; public bool Vypusta; // Vypusta: vyteká starý olej
        public double this[Diel d] { get => H[(int)d]; set => H[(int)d] = V.Clamp(value, 0, 1); }

        /// Staré vozidlá v novej hre: dá sa jazdiť, ale servis budú čoskoro potrebovať.
        public static Servis Stary(int i) { var s = new Servis(); double[] h = i == 0 ? new[] { .55, .40, .55, .35, .60, .50, .60, .55 } : new[] { .48, .50, .60, .30, .55, .45, .50, .50 }; h.CopyTo(s.H, 0); return s; }
        public void Prevezmi(Servis s) { s.H.CopyTo(H, 0); Teplota = s.Teplota; Vypusta = false; }

        public bool Nastartuje => this[Diel.Nabitie] >= Malo && this[Diel.Bateria] > .03 && Teplota < Chladny; public bool JePrehriaty => Teplota >= Prehriaty; // po prehriatí musí motor najprv vychladnúť
        /// Bez pomoci sa ďalej nepohne: batéria neštartuje alebo motor nemá olej či vodu.
        public bool Stoji => this[Diel.Nabitie] < Malo || this[Diel.Bateria] <= .03 || this[Diel.Olej] < .04 || this[Diel.Chladiaca] < .04;
        static double Pod(double h, double hranica, double strata) => h >= hranica ? 1 : 1 - strata * (1 - h / hranica);
        /// Násobok ťahu motora a účinku bŕzd.
        public double Tah => Pod(this[Diel.Olej], .2, .45) * Pod(this[Diel.CistotaOleja], .15, .25) * Pod(this[Diel.Filter], .3, .35) * (Teplota > .9 ? .7 : 1); public double Brzdy => Pod(this[Diel.Brzdova], .25, .55);
        /// Kontrolky na prístrojovke.
        public bool KontrolkaOleja => this[Diel.Olej] < .2 || this[Diel.CistotaOleja] < .1; public bool KontrolkaTeploty => Teplota > .8 || this[Diel.Chladiaca] < .2; public bool KontrolkaBaterie => this[Diel.Nabitie] < .25 || this[Diel.Bateria] < .15;

        public void Startujem() => this[Diel.Nabitie] -= Start;
        /// zataz: ťah motora 0 až 1, prach: ako veľmi sa práši alebo strieka blato, svieti: počet zapnutých svetiel, stierace: 0 až 2. Vráti false, keď sa motor prehrial a zhasol.
        public bool Krok(double dt, bool bezi, double zataz, double prach, int svieti, int stierace)
        {
            void Ubud(Diel d, double hodin, double k = 1) => this[d] -= dt * k / (hodin * Hodina);
            if (Vypusta) { this[Diel.Olej] -= dt / 5; if (this[Diel.Olej] <= 0) { Vypusta = false; this[Diel.CistotaOleja] = 1; } }
            if (stierace > 0 && this[Diel.Ostrekovac] > 0) Ubud(Diel.Ostrekovac, stierace == 1 ? .30 : .14);
            double odber = svieti * .35 + (stierace > 0 ? .2 : 0); if (!bezi) { if (odber > 0) Ubud(Diel.Nabitie, .5, odber); Teplota += (0 - Teplota) * Math.Min(1, dt / 70); return true; }
            double k = .45 + .9 * zataz; Ubud(Diel.Olej, 4, k * (this[Diel.CistotaOleja] < .15 ? 2 : 1)); Ubud(Diel.CistotaOleja, 3, k); Ubud(Diel.Chladiaca, 4.5, k * (Teplota > .8 ? 6 : 1)); Ubud(Diel.Brzdova, 7); Ubud(Diel.Filter, 4, .4 + 2.2 * prach); Ubud(Diel.Bateria, 9);
            this[Diel.Nabitie] = Math.Min(Math.Min(1, .1 + this[Diel.Bateria] * 1.5), this[Diel.Nabitie] + dt / 240);
            double chlad = 1 - Math.Min(1, this[Diel.Chladiaca] / .3), trenie = 1 - Math.Min(1, this[Diel.Olej] / .2), ciel = Teply + (.6 + .5 * zataz) * (chlad + trenie * .6); Teplota += (ciel - Teplota) * Math.Min(1, dt / 45); return Teplota < Prehriaty;
        }
        /// Doleje podiel nádržky. Nový olej sa zmieša so starým.
        public void Dolej(Diel d, double o) { if (d == Diel.Olej && o > 0) { double l = this[d], n = Math.Min(1, l + o); this[Diel.CistotaOleja] = (l * this[Diel.CistotaOleja] + (n - l)) / Math.Max(n, 1e-6); } this[d] += o; }

        // ---- uloženie a sieť ----
        public string Text() => string.Join(";", H.Select(h => h.ToString("0.####", CultureInfo.InvariantCulture)));
        /// Neúplný alebo pokazený zápis znamená null.
        public static Servis Zo(string t) { var p = (t ?? "").Split(';'); if (p.Length != Dielov) return null; var s = new Servis(); for (int i = 0; i < Dielov; i++) { if (!double.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double h) || !(h >= 0 && h <= 1)) return null; s.H[i] = h; } return s; }
        public const int Bajtov = Dielov * 2 + 2;
        public void Zbal(Span<byte> b) { for (int i = 0; i < Dielov; i++) BitConverter.TryWriteBytes(b[(i * 2)..], (ushort)Math.Round(H[i] * 65535)); BitConverter.TryWriteBytes(b[(Dielov * 2)..], (ushort)Math.Round(V.Clamp(Teplota, 0, 2) * 30000)); }
        public void Rozbal(ReadOnlySpan<byte> b) { for (int i = 0; i < Dielov; i++) H[i] = BitConverter.ToUInt16(b[(i * 2)..]) / 65535.0; Teplota = BitConverter.ToUInt16(b[(Dielov * 2)..]) / 30000.0; }
    }
}
