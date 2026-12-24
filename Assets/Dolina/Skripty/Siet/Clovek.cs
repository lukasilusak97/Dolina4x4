using System;
using System.IO;
using Dolina.Vozidla;
using Unity.Mathematics;

namespace Dolina.Siet
{
    /// Hráč ako postava: kde stojí a kam sa pozerá. Pistol: ktorú pištoľ z benzínky drží (-1 žiadnu), Tankuje: číslo auta, v ktorom je tá pištoľ zasunutá (-1 v žiadnom).
    public class Clovek
    {
        public double3 P; public double Yaw, Sklon, Ide, Prejdene; public int Pistol = -1, Tankuje = -1; public bool Je; double3 ciel; double cYaw, cSklon, cIde; double prislo = -1;
        public byte[] Zbal() { using var m = new MemoryStream(32); using var w = new BinaryWriter(m); w.Write((float)P.x); w.Write((float)P.y); w.Write((float)P.z); w.Write((float)V.Wrap(Yaw)); w.Write((float)Sklon); w.Write((float)Ide); w.Write((sbyte)Pistol); w.Write((sbyte)Tankuje); w.Flush(); return m.ToArray(); }
        /// Čo príde zo siete, tomu sa neverí.
        public void Prijmi(byte[] b, double cas)
        {
            if (b.Length != 26) return; using var r = new BinaryReader(new MemoryStream(b)); var f = new double[6]; for (int i = 0; i < 6; i++) { f[i] = r.ReadSingle(); if (!(Math.Abs(f[i]) < 1200)) return; } int p = r.ReadSByte(), t = r.ReadSByte(); if (p < -1 || p > 3 || t < -1 || t > 1) return;
            ciel = new(f[0], f[1], f[2]); cYaw = f[3]; cSklon = V.Clamp(f[4], -1.5, 1.5); cIde = V.Clamp(f[5], 0, 10); Pistol = p; Tankuje = p < 0 ? -1 : t; if (!Je || math.length(ciel - P) > 6) { P = ciel; Yaw = cYaw; } Je = true; prislo = cas;
        }
        /// Medzi správami ide postava plynulo za posledným známym miestom.
        public void Krok(double dt) { if (!Je) return; double k = 1 - Math.Exp(-dt * 12); var d = (ciel - P) * k; P += d; Prejdene += math.length(d.xz); Yaw += V.Wrap(cYaw - Yaw) * k; Sklon += (cSklon - Sklon) * k; Ide += (cIde - Ide) * k; }
    }
}
