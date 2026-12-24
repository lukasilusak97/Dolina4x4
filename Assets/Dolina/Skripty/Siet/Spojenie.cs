using System;
using System.Net.Sockets;

namespace Dolina.Siet
{
    public enum Sprava : byte { Ahoj = 1, Vitaj, Hrac, Stav, Kolaje, Odisiel, Plno, Auto, Miesta, Chcem, Clovek, Tovar, Ukon }

    /// Jedno spojenie TCP s inou hrou. Nikdy nečaká: čo sa hneď neodošle, ostane v zásobníku. Správa je dĺžka (4 bajty), druh, číslo hráča a údaje.
    public class Spojenie : IDisposable
    {
        const int Hlava = 6, Najviac = 64 * 1024, Strop = 8 * 1024 * 1024; // väčšiu správu hra neposiela, väčší zásobník znamená, že druhá strana nečíta
        readonly Socket s; byte[] prislo = new byte[32 * 1024], ide = new byte[32 * 1024]; int nPrislo, odIde, nIde; bool pripojene; readonly double zaciatok;
        public bool Zive = true; public double Naposledy; public int Caka => nIde - odIde;
        public Spojenie(Socket s, double cas, bool pripojene) { this.s = s; this.pripojene = pripojene; zaciatok = Naposledy = cas; s.Blocking = false; s.NoDelay = true; }
        public void Dispose() { Zive = false; try { s.Close(); } catch (SocketException) { } }

        public void Posli(Sprava druh, int kto, byte[] d)
        {
            if (!Zive) return; int n = d.Length; if (odIde > 0 && nIde + n + Hlava > ide.Length) { Buffer.BlockCopy(ide, odIde, ide, 0, nIde - odIde); nIde -= odIde; odIde = 0; }
            if (nIde + n + Hlava > Strop) { Dispose(); return; } while (nIde + n + Hlava > ide.Length) Array.Resize(ref ide, ide.Length * 2);
            int l = n + 2; ide[nIde] = (byte)l; ide[nIde + 1] = (byte)(l >> 8); ide[nIde + 2] = (byte)(l >> 16); ide[nIde + 3] = 0; ide[nIde + 4] = (byte)druh; ide[nIde + 5] = (byte)kto; Buffer.BlockCopy(d, 0, ide, nIde + Hlava, n); nIde += Hlava + n;
        }
        public void Krok(double cas, Action<Spojenie, Sprava, int, byte[]> prijmi)
        {
            if (!Zive) return; try
            {
                if (!pripojene) { if (s.Poll(0, SelectMode.SelectError) || cas - zaciatok > 5) { Dispose(); return; } if (!s.Poll(0, SelectMode.SelectWrite)) return; pripojene = true; Naposledy = cas; }
                Vyprazdni(); for (int kolo = 0; kolo < 64 && Zive; kolo++)
                {
                    if (nPrislo == prislo.Length) Array.Resize(ref prislo, prislo.Length * 2); int n = s.Receive(prislo, nPrislo, prislo.Length - nPrislo, SocketFlags.None, out var chyba); if (chyba == SocketError.WouldBlock) break; if (chyba != SocketError.Success || n == 0) { Dispose(); break; } nPrislo += n; Naposledy = cas;
                    int o = 0; while (nPrislo - o >= 4)
                    {
                        int l = prislo[o] | prislo[o + 1] << 8 | prislo[o + 2] << 16 | prislo[o + 3] << 24; if (l < 2 || l > Najviac) { Dispose(); return; } if (nPrislo - o < 4 + l) break;
                        var d = new byte[l - 2]; Buffer.BlockCopy(prislo, o + Hlava, d, 0, d.Length); prijmi(this, (Sprava)prislo[o + 4], prislo[o + 5], d); o += 4 + l; if (!Zive) return;
                    }
                    if (o > 0) { Buffer.BlockCopy(prislo, o, prislo, 0, nPrislo - o); nPrislo -= o; }
                }
            }
            catch (Exception e) when (e is SocketException || e is ObjectDisposedException) { Dispose(); }
        }
        public void Vyprazdni()
        {
            if (!Zive || !pripojene) return; try { while (odIde < nIde) { int n = s.Send(ide, odIde, nIde - odIde, SocketFlags.None, out var chyba); if (chyba == SocketError.WouldBlock) return; if (chyba != SocketError.Success) { Dispose(); return; } odIde += n; } odIde = nIde = 0; }
            catch (Exception e) when (e is SocketException || e is ObjectDisposedException) { Dispose(); }
        }
    }
}
