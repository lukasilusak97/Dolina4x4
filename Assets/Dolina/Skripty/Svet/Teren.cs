using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Dolina.Svet
{
    /// Výšky a povrchy celej mapy 2048 x 2048 m s bodom na meter. Súradnice sú z webovej verzie: x dopredu, y hore, z doprava.
    public class Teren
    {
        public const int S = 2049; public const double Pol = 1024;
        public readonly double Y0; public readonly ushort[] Vyska = new ushort[S * S]; public readonly byte[] Slnko, Les, Povrchy; // Povrchy: blato, cesta, skala, vzdialenosť od osi

        public Teren(double y0, byte[] zbalene)
        {
            Y0 = y0; const int n = S * S; var d = new byte[n * 8];
            using (var z = new DeflateStream(new MemoryStream(zbalene), CompressionMode.Decompress)) { int k = 0, r; while (k < d.Length && (r = z.Read(d, k, d.Length - k)) > 0) k += r; if (k != d.Length) throw new InvalidDataException("teren.bytes je neúplný"); }
            for (int j = 0; j < S; j++) { ushort a = 0; for (int i = j * S, e = i + S; i < e; i++) Vyska[i] = a += (ushort)(d[i] | d[n + i] << 8); } // uložené sú rozdiely susedov
            byte[] Kanal(int c, byte[] o, int krok, int p) { for (int j = 0; j < S; j++) { byte a = 0; for (int i = j * S, e = i + S; i < e; i++) o[i * krok + p] = a += d[c * n + i]; } return o; }
            Slnko = Kanal(2, new byte[n], 1, 0); Les = Kanal(3, new byte[n], 1, 0); Povrchy = new byte[n * 4]; for (int c = 0; c < 4; c++) Kanal(4 + c, Povrchy, 4, c);
        }
        public static Teren Nacitaj(Mapa m) { var t = Resources.Load<TextAsset>("teren"); var o = new Teren(m.y0, t.bytes); Resources.UnloadAsset(t); return o; }

        static void Bunka(double x, double z, out int k, out double a, out double b, out int i, out int j)
        {
            double u = Math.Min(2047.999, Math.Max(0, x + Pol)), v = Math.Min(2047.999, Math.Max(0, z + Pol)); i = (int)u; j = (int)v; a = u - i; b = v - j; k = j * S + i;
        }
        public double V(double x, double z)
        {
            Bunka(x, z, out int k, out double a, out double b, out _, out _);
            return Y0 + ((Vyska[k] * (1 - a) + Vyska[k + 1] * a) * (1 - b) + (Vyska[k + S] * (1 - a) + Vyska[k + S + 1] * a) * b) / 256;
        }
        static double Bs(double x) { x = Math.Abs(x); return x < 1 ? 2.0 / 3 - x * x + x * x * x / 2 : x < 2 ? (2 - x) * (2 - x) * (2 - x) / 6 : 0; }

        public void Zisti(double x, double z, out Povrch o)
        {
            Bunka(x, z, out int k, out double a, out double b, out int i, out int j); double w0 = (1 - a) * (1 - b) / 255, w1 = a * (1 - b) / 255, w2 = (1 - a) * b / 255, w3 = a * b / 255; int q = k * 4; var B = Povrchy;
            double C(int c) => B[q + c] * w0 + B[q + 4 + c] * w1 + B[q + S * 4 + c] * w2 + B[q + S * 4 + 4 + c] * w3;
            o.Blato = C(0); o.Cesta = C(1); o.Skala = C(2); double os = C(3);
            if (o.Cesta > .05)
            { // vzdialenosť od osi je uložená po 5 cm; hladké váhy (B-splajn) z nej spravia plynulú koľaj bez schodíkov, ktoré by trhali volantom
                double s = 0, W = 0; for (int q1 = -1; q1 <= 2; q1++) { int jj = j + q1; if (jj < 0 || jj >= S) continue; double wb = Bs(q1 - b); for (int p1 = -1; p1 <= 2; p1++) { int ii = i + p1; if (ii < 0 || ii >= S) continue; double w = Bs(p1 - a) * wb; s += w * B[(jj * S + ii) * 4 + 3]; W += w; } }
                double e = s / W / 255; if (Math.Abs(e - os) < .06) os = e;
            }
            o.Os = os * 12 - 6; o.Slnko = Slnko[k] / 255.0; o.Les = Les[k] / 255.0;
        }

        static double Gs(double x, double w) => Math.Exp(-(x * x) / (w * w));
        static double Cl(double v) => v < 0 ? 0 : v > 1 ? 1 : v;
        /// najmokrejšie miesta močiara
        public static double Mokro(double x, double z) { double t = Cl((Sum.V(x / 19 + 3.7, z / 19 + 8.1) - .38) / .24); return t * t * (3 - 2 * t); }
        /// Jemný reliéf: koľaje, výtlky, hrbole. Tá istá funkcia je v Shadery/Teren.hlsl.
        public static double Detail(double x, double z, in Povrch p)
        {
            double mud = p.Blato, track = p.Cesta, n1 = Sum.V(x / 1.1, z / 1.1), n2 = Sum.V(x / 4.3 + 31.5, z / 4.3 + 7.5), d = Math.Abs(p.Os), rut = 0, side = 0;
            if (track > 0)
            {
                double on = track * (1 - Cl((d - 2.6) / 1.2)); rut = (Gs(d - .80, .33) - .36 * Gs(d - .26, .22) - .42 * Gs(d - 1.32, .26)) * on * (.025 + .145 * mud) * (.35 + 1.1 * n2);
                if (mud > .4) { double wide = track * Cl((mud - .4) * 3) * Cl((Sum.V(x / 13 + 5.5, z / 13 + 61.5) - .34) * 4); side = (Gs(d - 2.75, .36) - .4 * Gs(d - 3.35, .26) - .4 * Gs(d - 2.1, .24) + Gs(d - 4.45, .38) - .4 * Gs(d - 5.05, .26)) * wide * .15 * (.3 + 1.1 * n2); } // v širokom blate sú vyjazdené aj obchádzky
            }
            return -rut - side + (n1 - .5) * (.05 - .034 * track * (1 - mud) + .13 * mud) - Cl((n2 - .66) * 5) * .045 * track * (1 - mud);
        }
        /// Koľko mäkkého blata je nad pevným dnom (m): do .5 plytké, do .75 hlboké, vyššie bahnisko
        public static double HlbkaBlata(double x, double z, double mud) { double w = mud + (Mokro(x, z) - .5) * .10; return w < .24 ? 0 : w < .5 ? (w - .24) * .38 : w < .75 ? .10 + (w - .5) * .60 : Math.Min(.52, .25 + (w - .75) * 1.35); }
    }
}