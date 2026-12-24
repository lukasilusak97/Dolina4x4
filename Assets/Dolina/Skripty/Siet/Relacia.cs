using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using Dolina.Svet;
using Dolina.Vozidla;

namespace Dolina.Siet
{
    /// Hráč v spoločnej hre. Zostava je text „vozidlo|korba|náklad,náklad“.
    public class Hrac
    {
        public int Miesto; public string Meno = "", Zostava = ""; internal Spojenie Spoj; internal List<int> Obnova; // Obnova: koľaje, ktoré ešte nováčik nedostal
        public static string Ciste(string s) { s = new string((s ?? "").Where(c => !char.IsControl(c) && c != '<' && c != '>').ToArray()).Trim(); return s.Length > 24 ? s[..24] : s.Length == 0 ? "Hráč" : s; }
        public static string Text(Zostava z) => $"{z.Podvozok.Id}|{z.KorbaId}|{string.Join(",", z.Naklad.Veci.Select(t => t.Id))}";
        /// Čo príde zo siete, tomu sa neverí: neznáme vozidlo znamená null, neznámy náklad sa vynechá.
        public static Zostava Postav(string s) { var p = s.Split('|'); if (p.Length != 3 || !Katalog.Vozidla.Any(v => v.Id == p[0])) return null; var z = new Zostava(p[0], korba: p[1]); z.Naklad.Uloz(p[2].Split(',').Take(6).Select(q => Array.Find(Naklad.Typy, t => t.Id == q)).Where(t => t != null)); return z; }
    }

    /// Spoločná hra v miestnej sieti bez servera: jeden hráč ju založí, ostatní sa pripoja priamo k nemu a on ich správy podáva ďalej.
    /// Všetko beží z hlavného vlákna v Krok, nič nečaká.
    public class Relacia : IDisposable
    {
        public const int Verzia = 1, Najviac = 4; public const double Tik = .05, Ticho = 60; const int Pomaly = 24 * 1024; // Ticho: telefón môže byť chvíľu v pozadí
        public readonly bool Hostitel; public int Ja { get; private set; } = -1; public readonly SortedDictionary<int, Hrac> Hraci = new(); public bool Bezi { get; private set; } = true; public string Preco = ""; public readonly string Meno;
        public Action<Hrac> Prisiel, Odisiel; public Action<Hrac, byte[]> Poloha; public Action Vnutri; public Func<(double x, double z)> Kde;
        readonly Socket pocuva, otazky; readonly int port; readonly List<Spojenie> spoje = new(); readonly byte[] buf = new byte[512]; readonly KolajeSiete kolaje; readonly Kolaje svet; string zostava = ""; double dalej;

        Relacia(string meno, string zostava, Kolaje k, bool hostitel) { Meno = Hrac.Ciste(meno); this.zostava = zostava; svet = k; Hostitel = hostitel; kolaje = new KolajeSiete(k); }
        /// Založí hru. len: počúvať iba na tejto adrese (skúška na jednom počítači)
        public Relacia(string meno, string zostava, Kolaje k, IPAddress len = null) : this(meno, zostava, k, true)
        {
            Ja = 0; var tu = len ?? IPAddress.Any; pocuva = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { Blocking = false }; otazky = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, EnableBroadcast = true };
            try { try { pocuva.Bind(new IPEndPoint(tu, Adresy.Port)); } catch (SocketException) { pocuva.Bind(new IPEndPoint(tu, 0)); } pocuva.Listen(4); port = ((IPEndPoint)pocuva.LocalEndPoint).Port; otazky.Bind(new IPEndPoint(tu, Adresy.Port)); } catch (SocketException) { Dispose(); throw; }
        }
        /// Pripojí sa k hre.
        public Relacia(string meno, string zostava, Kolaje k, IPEndPoint kam, double cas) : this(meno, zostava, k, false)
        {
            var s = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp) { Blocking = false }; try { s.Connect(kam); } catch (SocketException e) when (e.SocketErrorCode is SocketError.WouldBlock or SocketError.InProgress or SocketError.IOPending) { } catch (SocketException) { s.Close(); Dispose(); throw; }
            var c = new Spojenie(s, cas, false); spoje.Add(c); c.Posli(Sprava.Ahoj, 0, Predstav(Verzia, Meno, zostava));
        }
        static byte[] Predstav(int verzia, string meno, string zostava) { using var m = new MemoryStream(); using var w = new BinaryWriter(m, Encoding.UTF8); w.Write((byte)verzia); w.Write(meno); w.Write(zostava); w.Flush(); return m.ToArray(); }
        static bool Precitaj(byte[] d, out int verzia, out string meno, out string zostava)
        {
            verzia = 0; meno = zostava = ""; try { using var r = new BinaryReader(new MemoryStream(d), Encoding.UTF8); verzia = r.ReadByte(); meno = Hrac.Ciste(r.ReadString()); zostava = r.ReadString(); return zostava.Length < 200; }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { return false; }
        }

        public void Dispose() { Bezi = false; kolaje.Koniec(); foreach (var c in spoje) { c.Vyprazdni(); c.Dispose(); } spoje.Clear(); pocuva?.Close(); otazky?.Close(); }
        void Skonci(string preco) { Preco = preco; Dispose(); }

        /// Keď hráč zmení vozidlo, korbu alebo náklad.
        public void NovaZostava(string z) { if (z == zostava) return; zostava = z; if (Ja >= 0) Vsetkym(Sprava.Hrac, Ja, Predstav(Verzia, Meno, zostava)); }
        /// Kto nestíha, tomu sa polohy vynechajú, koľaje nie.
        void Vsetkym(Sprava s, int kto, byte[] d, Spojenie okrem = null) { foreach (var c in spoje) if (c != okrem && (!Hostitel || Hraci.Values.Any(h => h.Spoj == c)) && !(s == Sprava.Stav && c.Caka > Pomaly)) c.Posli(s, kto, d); }

        /// stav: zbalená poloha nášho auta, pýta sa len vtedy, keď sa má poslať
        public void Krok(double cas, Func<byte[]> stav)
        {
            if (!Bezi) return; if (Hostitel) { Prijimaj(cas); Hladanie.Odpovedz(otazky, buf, port, Hraci.Count + 1, Meno); }
            foreach (var c in spoje.ToArray()) { c.Krok(cas, Prijmi); if (!Bezi) return; if (c.Zive && cas - c.Naposledy > Ticho) c.Dispose(); if (!c.Zive) Stratene(c); if (!Bezi) return; }
            if (cas < dalej || Ja < 0) return; dalej = Math.Max(dalej + Tik, cas); // po prestávke sa nič nedobieha
            if (Hraci.Count > 0) { var d = stav(); if (d != null) Vsetkym(Sprava.Stav, Ja, d); }
            if (spoje.All(c => c.Caka < Pomaly)) { var d = kolaje.Nove(cas); if (d != null) Vsetkym(Sprava.Kolaje, Ja, d); }
            foreach (var h in Hraci.Values) if (h.Obnova != null) { for (int i = 0; i < 3 && h.Obnova.Count > 0 && h.Spoj.Caka < Pomaly; i++) h.Spoj.Posli(Sprava.Kolaje, Ja, kolaje.Dalsie(h.Obnova)); if (h.Obnova.Count == 0) h.Obnova = null; }
            foreach (var c in spoje) c.Vyprazdni();
        }
        void Prijimaj(double cas) { try { while (pocuva.Poll(0, SelectMode.SelectRead)) { var c = pocuva.Accept(); if (spoje.Count >= 8) c.Close(); else spoje.Add(new Spojenie(c, cas, true)); } } catch (SocketException) { } }
        void Stratene(Spojenie c)
        {
            spoje.Remove(c); if (!Hostitel) { Skonci(Ja < 0 ? "Pripojiť sa nepodarilo." : "Hostiteľ odišiel, jazdíš ďalej sám."); return; }
            var h = Hraci.Values.FirstOrDefault(q => q.Spoj == c); if (h == null) return; Hraci.Remove(h.Miesto); Vsetkym(Sprava.Odisiel, h.Miesto, Array.Empty<byte>()); Odisiel?.Invoke(h);
        }

        void Prijmi(Spojenie c, Sprava druh, int kto, byte[] d)
        {
            if (Hostitel)
            { // číslo odosielateľa určuje spojenie, nie správa
                var h = Hraci.Values.FirstOrDefault(q => q.Spoj == c); if (h == null) { if (druh == Sprava.Ahoj) Privitaj(c, d); else c.Dispose(); return; }
                if (druh != Sprava.Stav && druh != Sprava.Kolaje && druh != Sprava.Hrac) return; if (druh == Sprava.Hrac) { if (!Precitaj(d, out _, out _, out var zh)) return; h.Zostava = zh; d = Predstav(Verzia, h.Meno, zh); }
                Vsetkym(druh, h.Miesto, d, c); Spracuj(h, druh, d); return;
            }
            if (druh == Sprava.Plno) { Skonci(d.Length > 0 && d[0] == 1 ? "Hra má inú verziu, stiahnite si obaja najnovšiu." : "Hra je už plná."); return; }
            if (kto >= Najviac) return; if (druh == Sprava.Vitaj) { if (Ja >= 0) return; Ja = kto; svet.Vycisti(); svet.Zmeny.Clear(); svet.Prislo?.Invoke(int.MinValue, 0); Vnutri?.Invoke(); return; }
            if (Ja < 0 || kto == Ja) return; Hraci.TryGetValue(kto, out var p); if (druh == Sprava.Hrac) { if (!Precitaj(d, out _, out var meno, out var z)) return; if (p == null) Hraci[kto] = p = new Hrac { Miesto = kto }; p.Meno = meno; p.Zostava = z; Prisiel?.Invoke(p); return; }
            if (p == null) return; if (druh == Sprava.Odisiel) { Hraci.Remove(kto); Odisiel?.Invoke(p); } else Spracuj(p, druh, d);
        }
        void Spracuj(Hrac h, Sprava druh, byte[] d) { if (druh == Sprava.Stav) Poloha?.Invoke(h, d); else if (druh == Sprava.Kolaje) kolaje.Prijmi(d); else if (druh == Sprava.Hrac) Prisiel?.Invoke(h); }
        void Privitaj(Spojenie c, byte[] d)
        {
            int m = Enumerable.Range(1, Najviac - 1).FirstOrDefault(i => !Hraci.ContainsKey(i)); if (!Precitaj(d, out int verzia, out var meno, out var z)) { c.Dispose(); return; }
            if (verzia != Verzia || m == 0) { c.Posli(Sprava.Plno, 0, new[] { (byte)(verzia != Verzia ? 1 : 0) }); c.Vyprazdni(); c.Dispose(); return; }
            var h = new Hrac { Miesto = m, Meno = meno, Zostava = z, Spoj = c }; c.Posli(Sprava.Vitaj, m, Array.Empty<byte>()); c.Posli(Sprava.Hrac, 0, Predstav(Verzia, Meno, zostava)); foreach (var q in Hraci.Values) c.Posli(Sprava.Hrac, q.Miesto, Predstav(Verzia, q.Meno, q.Zostava));
            var (x, y) = Kde?.Invoke() ?? default; h.Obnova = kolaje.Vsetky(x, y); Vsetkym(Sprava.Hrac, m, Predstav(Verzia, meno, z)); Hraci[m] = h; Prisiel?.Invoke(h);
        }
    }
}
