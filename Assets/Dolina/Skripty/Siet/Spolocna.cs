using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Dolina.Vozidla;
using Dolina.Svet;
using Unity.Mathematics;

namespace Dolina.Siet
{
    /// Spája sieť s dolinou: kto v ktorom aute sedí, kto ho počíta, kde sú ostatní hráči. Nič nekreslí, preto sa dá skúšať aj bez obrazu.
    /// O miestach rozhoduje hostiteľ: hráč si miesto vypýta a platí až to, čo hostiteľ rozošle všetkým. Kto si sadne za volant, ten auto odvtedy počíta.
    public class Spolocna : IDisposable
    {
        public const int Vodic = 0, Spolujazdec = 1, Beriem = 2, Vystupujem = 3; // čo sa dá od hostiteľa žiadať; Beriem: chcem na aute meniť časti
        public readonly Relacia Siet; public readonly SortedDictionary<int, Clovek> Ludia = new(); readonly Park park; readonly Clovek ja; double cas; public Action Vstupil; readonly string[] poslane = new string[Stroj.Vozidla.Length]; int tovar = -1; const int Hlava = 7 + Servis.Bajtov; // Hlava: číslo auta, rampa a kapota, zdvih, nafta a servis pred polohou
       
        public Spolocna(Relacia s, Park park, Clovek ja)
        {
            Siet = s; this.park = park; this.ja = ja; s.Prisiel = h => { if (!Ludia.ContainsKey(h.Miesto)) Ludia[h.Miesto] = new Clovek(); }; s.Odisiel = Odisiel; s.Udaje = Prijmi; s.Smie = Smie; s.Novy = Privitaj; s.Kde = () => (ja.P.x, ja.P.z);
            if (s.Hostitel) foreach (var a in park.Stroje) a.Vlastnik = 0;
            s.Vnutri = () => { foreach (var a in park.Stroje) { a.Vlastnik = 0; a.Sedi[0] = a.Sedi[1] = -1; a.Odovzdaj(cas); } Vstupil?.Invoke(); }; // odteraz platia vozidlá hostiteľa
        }
        public int Ja => Siet.Ja;
        /// Po skončení spoločnej hry pokračuje každý sám: autá, ktoré počítali iní, prevezme.
        public void Dispose() { foreach (int m in Siet.Hraci.Keys) if (m != Ja) Pusti(m); Siet.Dispose(); Ludia.Clear(); foreach (var a in park.Stroje) { for (int i = 0; i < 2; i++) a.Sedi[i] = a.Sedi[i] >= 0 && a.Sedi[i] == Ja ? 0 : -1; if (a.Sedi[0] < 0 && a.Sedi[1] == 0) { a.Sedi[0] = 0; a.Sedi[1] = -1; } a.Vlastnik = 0; a.Prevezmi(); } }

        void Pusti(int m) { if (Siet.Hostitel) park.Tovary.Pusti(m, Ludia.TryGetValue(m, out var c) && c.Je ? c.P : ja.P); }
        void Odisiel(Hrac h) { Pusti(h.Miesto); Ludia.Remove(h.Miesto); if (!Siet.Hostitel) return; foreach (var a in park.Stroje) { for (int i = 0; i < 2; i++) if (a.Sedi[i] == h.Miesto) a.Sedi[i] = -1; if (a.Vlastnik == h.Miesto) a.Vlastnik = 0; } Rozposli(); }
        /// Nováčik dostane autá a miesta skôr než čokoľvek iné.
        IEnumerable<(Sprava, byte[])> Privitaj() { foreach (var a in park.Stroje) yield return (Sprava.Auto, Opis(a)); yield return (Sprava.Miesta, Tabulka()); yield return (Sprava.Tovar, park.Tovary.Zbal()); }
        static byte[] Opis(Stroj a) { using var m = new MemoryStream(); using var w = new BinaryWriter(m, Encoding.UTF8); w.Write((byte)a.Id); w.Write(Stroj.Text(a.Vodic.Zostava)); w.Write((float)a.Palivo); w.Flush(); return m.ToArray(); }
        byte[] Tabulka() { var b = new byte[park.Stroje.Length * 3]; foreach (var a in park.Stroje) { b[a.Id * 3] = (byte)a.Vlastnik; b[a.Id * 3 + 1] = (byte)(a.Sedi[0] + 1); b[a.Id * 3 + 2] = (byte)(a.Sedi[1] + 1); } return b; }
        void Rozposli() { Siet.Posli(Sprava.Miesta, Tabulka()); Vlastnictvo(); }
        void Vlastnictvo() { foreach (var a in park.Stroje) if (a.Vlastnik == Ja) a.Prevezmi(); else a.Odovzdaj(cas); }

        /// O aute smie hovoriť len ten, kto ho počíta. Pýta sa hostiteľ, skôr než správu podá ďalej.
        bool Smie(Hrac h, Sprava s, byte[] d) => s is not (Sprava.Stav or Sprava.Auto) || d.Length > 0 && d[0] < park.Stroje.Length && park.Stroje[d[0]].Vlastnik == h.Miesto;
        void Prijmi(Hrac h, Sprava druh, byte[] d)
        {
            switch (druh)
            {
                case Sprava.Clovek: if (Ludia.TryGetValue(h.Miesto, out var c)) c.Prijmi(d, cas); break;
                case Sprava.Stav: { if (d.Length <= Hlava || d[0] >= park.Stroje.Length) return; var a = park.Stroje[d[0]]; if (a.Moje || a.Vlastnik != h.Miesto) return; float palivo = BitConverter.ToSingle(d, 3); if (palivo >= 0 && palivo < 1000) a.Palivo = palivo; a.Faza = (Faza)Math.Min((byte)Faza.Dole, d[1] & 127); a.Kapota = d[1] > 127; a.Zdvih = Math.Min(d[2] / 200.0, 1); a.Vodic.Servis.Rozbal(d.AsSpan(7)); a.Duch.Prijmi(d.AsSpan(Hlava).ToArray(), cas); break; }
                case Sprava.Auto: Auto(d, h.Miesto); break;
                case Sprava.Tovar: if (!Siet.Hostitel && h.Miesto == 0) park.Tovary.Rozbal(d); break;
                case Sprava.Ukon: if (Siet.Hostitel) park.Tovary.Prijmi(h.Miesto, d, Ludia.TryGetValue(h.Miesto, out var kto) ? kto.P : default); break;
                case Sprava.Miesta: if (Siet.Hostitel || h.Miesto != 0 || d.Length != park.Stroje.Length * 3) return; foreach (var a in park.Stroje) { a.Vlastnik = d[a.Id * 3]; for (int i = 0; i < 2; i++) { int m = d[a.Id * 3 + 1 + i] - 1; a.Sedi[i] = m < Relacia.Najviac ? m : -1; } } Vlastnictvo(); break;
                case Sprava.Chcem: if (Siet.Hostitel && d.Length == 2 && d[0] < park.Stroje.Length) Vybav(h.Miesto, d[0], d[1]); break;
            }
        }
        void Auto(byte[] d, int od)
        {
            try { using var r = new BinaryReader(new MemoryStream(d), Encoding.UTF8); int i = r.ReadByte(); if (i >= park.Stroje.Length) return; var a = park.Stroje[i]; if (a.Moje) return; string t = r.ReadString(); float p = r.ReadSingle(); var z = Stroj.Zo(t); if (!a.Hodi(z)) return; if (p >= 0 && p < 1000) a.Palivo = p; if (Stroj.Text(a.Vodic.Zostava) != t) a.Prestavaj(z); }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { }
        }

        /// Vypýta si miesto, vystúpenie alebo auto na výmenu častí.
        public void Chcem(int auto, int co) { if (Siet.Hostitel) Vybav(Ja, auto, co); else Siet.Posli(Sprava.Chcem, new[] { (byte)auto, (byte)co }); }
        public void Ziadaj(Ukon u, int id, double3 p, double cislo) { if (Siet.Hostitel) park.Tovary.Vykonaj(Ja, u, id, p, cislo, ja.P); else Siet.Posli(Sprava.Ukon, Tovary.Ziadost(u, id, p, cislo)); }
        void Vybav(int kto, int auto, int co)
        {
            var a = park.Stroje[auto]; if (co != Vystupujem && !park.Tovary.MaAuto(auto)) return; if (co == Vystupujem) { foreach (var q in park.Stroje) Vstan(q, kto); }
            else if (co == Beriem) { if (a.Sedi[0] >= 0 && a.Sedi[0] != kto) return; a.Vlastnik = kto; }
            else if (co is Vodic or Spolujazdec) { if (a.Sedi[co] >= 0) return; foreach (var q in park.Stroje) Vstan(q, kto); a.Sedi[co] = kto; if (co == Vodic) a.Vlastnik = kto; } else return;
            Rozposli();
        }
        static void Vstan(Stroj a, int kto) { for (int i = 0; i < 2; i++) if (a.Sedi[i] == kto) a.Sedi[i] = -1; }

        /// Pred krokom fyziky: odošle, čo počítame my, a posunie, čo počítajú iní.
        public void Krok(double cas, double dt)
        {
            this.cas = cas; if (Ja >= 0) foreach (var a in park.Stroje) { if (!a.Moje) { poslane[a.Id] = null; continue; } string t = Stroj.Text(a.Vodic.Zostava); if (poslane[a.Id] == t) continue; poslane[a.Id] = t; Siet.Posli(Sprava.Auto, Opis(a)); }
            if (Siet.Hostitel && tovar != park.Tovary.Revizia) { tovar = park.Tovary.Revizia; Siet.Posli(Sprava.Tovar, park.Tovary.Zbal()); }
            Siet.Krok(cas, Polohy); if (!Siet.Bezi) return; foreach (var a in park.Stroje) if (!a.Moje) { a.Duch.Krok(cas); a.Obnov(); } foreach (var c in Ludia.Values) c.Krok(dt);
        }
        IEnumerable<(Sprava, byte[])> Polohy()
        {
            yield return (Sprava.Clovek, ja.Zbal()); foreach (var a in park.Stroje) { if (!a.Moje) continue; var s = Stav.Zbal(a.Vodic, a.Doplnky, cas, a.Kotva); var d = new byte[s.Length + Hlava]; d[0] = (byte)a.Id; d[1] = (byte)((byte)a.Faza | (a.Kapota ? 128 : 0)); d[2] = (byte)Math.Round(V.Clamp(a.Zdvih, 0, 1) * 200); BitConverter.TryWriteBytes(d.AsSpan(3), (float)a.Palivo); a.Vodic.Servis.Zbal(d.AsSpan(7)); s.CopyTo(d, Hlava); yield return (Sprava.Stav, d); }
        }

        /// Miesto na ceste blízko bodu, kde okolo nikto nestojí.
        public static bool Volne(Krajina svet, double x, double z, IEnumerable<double3> auta, out double nx, out double nz, out double yaw)
        {
            double naj = 1e18; nx = x; nz = z; yaw = 0; var ine = auta.ToArray(); foreach (var c in svet.Mapa.cesty) for (int i = 0; i + 5 < c.p.Length; i += 3)
            {
                double px = c.p[i], pz = c.p[i + 1], d = (px - x) * (px - x) + (pz - z) * (pz - z); if (d >= naj || ine.Any(q => (q.x - px) * (q.x - px) + (q.z - pz) * (q.z - pz) < 13 * 13)) continue; naj = d; nx = px; nz = pz; yaw = Math.Atan2(-(c.p[i + 4] - pz), c.p[i + 3] - px);
            }
            return naj < 1e18;
        }
    }
}
