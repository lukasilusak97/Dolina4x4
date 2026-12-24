using System;
using UnityEngine;

namespace Dolina.Svet
{
    /// Druh záznamu v Resources/stromy.bytes. Skaly pri cestách sú zvlášť v skaly.json.
    public enum Rastlina : byte { Smrek, Osika, Suchar, Krik, Balvan, Ina, Kmen }

    /// Stromy, kríky, balvany a padnuté kmene, usporiadané po štvorcoch 128 m.
    public class Stromy
    {
        public readonly int Pocet; public readonly float[] X, Y, Z, H, R, Svetlo; public readonly Rastlina[] Druh; public readonly int[] Od = new int[257];
        public Stromy(byte[] d)
        {
            Pocet = BitConverter.ToInt32(d, 0); for (int c = 0; c < 256; c++) Od[c + 1] = Od[c] + BitConverter.ToInt32(d, 4 + c * 4); X = new float[Pocet]; Y = new float[Pocet]; Z = new float[Pocet]; H = new float[Pocet]; R = new float[Pocet]; Svetlo = new float[Pocet]; Druh = new Rastlina[Pocet];
            for (int i = 0; i < Pocet; i++) { int q = 1028 + i * 16; X[i] = BitConverter.ToSingle(d, q); Y[i] = BitConverter.ToSingle(d, q + 4); Z[i] = BitConverter.ToSingle(d, q + 8); H[i] = d[q + 12] / 10f; Druh[i] = (Rastlina)d[q + 13]; Svetlo[i] = d[q + 14] / 255f; R[i] = d[q + 15] / 255f * 2 * Mathf.PI; }
        }
        public static Stromy Nacitaj() { var t = Resources.Load<TextAsset>("stromy"); var o = new Stromy(t.bytes); Resources.UnloadAsset(t); return o; }

        public void Okolo(double x, double z, double r, Action<int, double> f)
        {
            int j0 = Math.Max(0, (int)Math.Floor((z - r + 1024) / 128)), j1 = Math.Min(15, (int)Math.Floor((z + r + 1024) / 128)), i0 = Math.Max(0, (int)Math.Floor((x - r + 1024) / 128)), i1 = Math.Min(15, (int)Math.Floor((x + r + 1024) / 128));
            for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++) for (int k = Od[j * 16 + i]; k < Od[j * 16 + i + 1]; k++) { double dx = X[k] - x, dz = Z[k] - z, d = Math.Sqrt(dx * dx + dz * dz); if (d < r) f(k, d); }
        }
        /// Padnutý kmeň leží podľa terénu: výška stredu a sklon.
        public void Lezi(Teren t, int i, out double y, out double sklon) { double L = H[i], a = R[i], c = Math.Cos(a) * L * .4, s = -Math.Sin(a) * L * .4, y0 = t.V(X[i] - c, Z[i] - s), y1 = t.V(X[i] + c, Z[i] + s); y = (y0 + y1) / 2 + .24; sklon = Math.Atan2(y1 - y0, L * .8); }
    }
}