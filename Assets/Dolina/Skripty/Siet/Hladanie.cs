using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Dolina.Siet
{
    /// Adresy tohto zariadenia v miestnej sieti.
    public static class Adresy
    {
        public const int Port = 47404;
        public static List<(IPAddress ja, IPAddress vsetkym)> Vsetky()
        {
            var von = new List<(IPAddress, IPAddress)>(); void Pridaj(IPAddress a, IPAddress maska)
            {
                if (a.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(a) || von.Exists(q => q.Item1.Equals(a))) return; var b = a.GetAddressBytes(); if (b[0] == 169 && b[1] == 254) return;
                var m = maska?.GetAddressBytes(); if (m == null || m.Length != 4 || m[0] == 0) m = new byte[] { 255, 255, 255, 0 }; for (int i = 0; i < 4; i++) b[i] |= (byte)~m[i]; von.Add((a, new IPAddress(b)));
            }
            try { foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) if (n.OperationalStatus != OperationalStatus.Down) foreach (var u in n.GetIPProperties().UnicastAddresses) { IPAddress maska = null; try { maska = u.IPv4Mask; } catch (Exception) { } Pridaj(u.Address, maska); } } catch (Exception) { } // niektoré Androidy zoznam rozhraní nedajú
            if (von.Count == 0) try { using var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp); s.Connect(new IPAddress(new byte[] { 192, 168, 255, 254 }), 9); Pridaj(((IPEndPoint)s.LocalEndPoint).Address, null); } catch (SocketException) { } // UDP connect nič neposiela, len vyberie rozhranie
            return von;
        }
    }

    /// Hľadá hry v tej istej sieti. Pýta sa všesmerovo a hra odpovie priamo. Keď sieť všesmerové správy zahadzuje, opýta sa každej adresy zvlášť.
    public class Hladanie : IDisposable
    {
        public class Najdena { public IPEndPoint Kde; public string Meno; public int Hracov, Verzia; public double Naposledy; }
        public readonly List<Najdena> Hry = new(); readonly Socket s; readonly IPAddress len; readonly byte[] buf = new byte[512]; readonly List<IPEndPoint> rad = new(); double dalej = -1, zvlast = -1; static readonly byte[] Otazka = { (byte)'D', (byte)'4', (byte)'x', (byte)'4', (byte)'?' };
        /// len: pýtať sa iba tejto adresy (skúška na jednom počítači)
        public Hladanie(IPAddress len = null) { this.len = len; s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp) { Blocking = false, EnableBroadcast = true }; s.Bind(new IPEndPoint(len ?? IPAddress.Any, 0)); }
        public void Dispose() => s.Close();
        void Opytaj(IPEndPoint kam) { try { s.SendTo(Otazka, kam); } catch (SocketException) { } }

        public void Krok(double cas)
        {
            if (zvlast < 0) zvlast = cas + 3;
            if (cas >= dalej)
            {
                dalej = cas + 1; if (len != null) Opytaj(new IPEndPoint(len, Adresy.Port)); else { Opytaj(new IPEndPoint(IPAddress.Broadcast, Adresy.Port)); foreach (var a in Adresy.Vsetky()) Opytaj(new IPEndPoint(a.vsetkym, Adresy.Port)); }
                if (len == null && Hry.Count == 0 && cas >= zvlast) { zvlast = cas + 8; rad.Clear(); foreach (var a in Adresy.Vsetky()) { var b = a.ja.GetAddressBytes(); int ja = b[3]; for (int i = 1; i < 255; i++) if (i != ja) { b[3] = (byte)i; rad.Add(new IPEndPoint(new IPAddress(b), Adresy.Port)); } } }
            }
            for (int i = 0; i < 6 && rad.Count > 0; i++) { Opytaj(rad[^1]); rad.RemoveAt(rad.Count - 1); }
            for (int i = 0; i < 32; i++)
            {
                EndPoint od = new IPEndPoint(IPAddress.Any, 0); int n; try { if (s.Available == 0) break; n = s.ReceiveFrom(buf, ref od); } catch (SocketException) { continue; }
                try
                {
                    using var r = new BinaryReader(new MemoryStream(buf, 0, n)); if (r.ReadByte() != 'D' || r.ReadByte() != '4' || r.ReadByte() != 'x' || r.ReadByte() != '4' || r.ReadByte() != '!') continue; int verzia = r.ReadByte(), port = r.ReadUInt16(), hracov = r.ReadByte(); string meno = Hrac.Ciste(r.ReadString()); if (port == 0) continue; var kde = new IPEndPoint(((IPEndPoint)od).Address, port);
                    var h = Hry.Find(q => q.Kde.Equals(kde)); if (h == null) { if (Hry.Count >= 16) continue; Hry.Add(h = new Najdena { Kde = kde }); } h.Meno = meno; h.Hracov = hracov; h.Verzia = verzia; h.Naposledy = cas;
                }
                catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { }
            }
            Hry.RemoveAll(h => cas - h.Naposledy > 5);
        }
        /// Odpovie na otázky, ktoré prišli hostiteľovi.
        public static void Odpovedz(Socket u, byte[] buf, int port, int hracov, string meno)
        {
            for (int i = 0; i < 16; i++)
            {
                EndPoint od = new IPEndPoint(IPAddress.Any, 0); try
                {
                    if (u.Available == 0) return; int n = u.ReceiveFrom(buf, ref od); if (n != Otazka.Length || !buf.AsSpan(0, n).SequenceEqual(Otazka)) continue;
                    using var m = new MemoryStream(); using var w = new BinaryWriter(m); foreach (char c in "D4x4!") w.Write((byte)c); w.Write((byte)Relacia.Verzia); w.Write((ushort)port); w.Write((byte)hracov); w.Write(meno); w.Flush(); u.SendTo(m.ToArray(), od);
                }
                catch (SocketException) { }
            }
        }
    }
}
