using System;

namespace Dolina.Svet
{
    /// Šum, ktorý rovnako počíta procesor (fyzika) aj grafika (tá istá textúra 256 x 256).
    public static class Sum
    {
        public const int N = 256;
        public static readonly byte[] Data = Vyrob();

        static byte[] Vyrob()
        {
            long s = 9; var g = new float[N * N]; var o = new byte[N * N];
            for (int i = 0; i < g.Length; i++) { s = s * 16807 % 2147483647; g[i] = (float)(s / 2147483647.0); }
            for (int j = 0; j < N; j++) for (int i = 0; i < N; i++)
            {
                double G(int a, int b) => g[((j + b) & 255) * N + ((i + a) & 255)];
                double v = .4 * G(0, 0); v += .15 * G(1, 0); v += .15 * G(-1, 0); v += .15 * G(0, 1); v += .15 * G(0, -1);
                o[j * N + i] = (byte)(Math.Min(1, Math.Max(0, (v - .5) * 1.7 + .5)) * 255);
            }
            return o;
        }

        public static double V(double x, double z)
        {
            x -= .5; z -= .5; int i = (int)Math.Floor(x), j = (int)Math.Floor(z);
            double a = Math.Floor((x - i) * 256 + .5) / 256, b = Math.Floor((z - j) * 256 + .5) / 256; // grafika má na váhy 8 bitov
            int p = (j & 255) * N, q = ((j + 1) & 255) * N, u = i & 255, v = (i + 1) & 255;
            return ((Data[p + u] * (1 - a) + Data[p + v] * a) * (1 - b) + (Data[q + u] * (1 - a) + Data[q + v] * a) * b) / 255;
        }
    }
}