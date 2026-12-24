using System;
using Dolina.Svet;

namespace Dolina.Vozidla
{
    /// Výšky zeme okolo auta: berie ich z mapy cez malú pamäť s krokom 12,5 cm, lebo pneumatiky ich čítajú tisíckrát za sekundu.
    public class ZemAuta
    {
        const int N = 128; const double C = .125; readonly Krajina svet; readonly double dosah; readonly float[] h = new float[N * N]; readonly int[] kx = new int[N * N], kz = new int[N * N];
        public double Ox, Oz; // počiatok fyziky vo svete
        public ZemAuta(Krajina svet, double k) { this.svet = svet; dosah = .7 * k; Zabudni(); }
        public void Zabudni() => Array.Fill(kx, 1 << 30);
        public void Zabudni(double x, double z) { for (int j = (int)Math.Floor((z - dosah) / C); j <= (z + dosah) / C; j++) for (int i = (int)Math.Floor((x - dosah) / C); i <= (x + dosah) / C; i++) kx[(j & 127) * N + (i & 127)] = 1 << 30; }
        double Bunka(int i, int j)
        {
            int k = (j & 127) * N + (i & 127); if (kx[k] == i && kz[k] == j) return h[k]; kx[k] = i; kz[k] = j; double x = i * C, z = j * C, y = svet.Zem(x, z);
            foreach (var d in svet.Stavby.mosty) if (d.Nad(x, z)) y = Math.Max(y, d.y); return h[k] = (float)y;
        }
        /// Výška a sklon v bode v súradniciach fyziky.
        public double V(double x, double z, out double gx, out double gz)
        {
            double u = (x + Ox) / C, v = (z + Oz) / C; int i = (int)Math.Floor(u), j = (int)Math.Floor(v); double a = u - i, b = v - j, p = Bunka(i, j), q = Bunka(i + 1, j), r = Bunka(i, j + 1), s = Bunka(i + 1, j + 1);
            gx = ((q - p) * (1 - b) + (s - r) * b) / C; gz = ((r - p) * (1 - a) + (s - q) * a) / C; return (p * (1 - a) + q * a) * (1 - b) + (r * (1 - a) + s * a) * b;
        }
    }
}
