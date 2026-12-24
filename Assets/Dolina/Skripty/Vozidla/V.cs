using System;
using Unity.Mathematics;

namespace Dolina.Vozidla
{
    /// Počítanie s vektormi v dvojitej presnosti. Kvaternión je double4 (x, y, z, w).
    public static class V
    {
        public static readonly double4 Bez = new(0, 0, 0, 1);
        public static double3 Rot(double4 q, double3 v) { var t = 2 * math.cross(q.xyz, v); return v + t * q.w + math.cross(q.xyz, t); }
        public static double4 Inv(double4 q) => new(-q.xyz, q.w);
        public static double4 Nas(double4 a, double4 b) => new(a.w * b.xyz + b.w * a.xyz + math.cross(a.xyz, b.xyz), a.w * b.w - math.dot(a.xyz, b.xyz));
        public static double3 Norm(double3 a) { double l = math.length(a); return l > 0 ? a / l : a; }
        /// otočenie vektora okolo jednotkovej osi
        public static double3 Okolo(double3 v, double3 os, double uhol) => Rot(new double4(os * Math.Sin(uhol / 2), Math.Cos(uhol / 2)), v);
        public static double Clamp(double v, double a, double b) => Math.Min(b, Math.Max(a, v));
        public static double Wrap(double a) => a - 2 * Math.PI * Math.Floor(a / (2 * Math.PI) + .5);
        public static double4 Zmes(double4 a, double4 b, double t) { if (math.dot(a, b) < 0) b = -b; return math.normalize(a + (b - a) * t); }
        public static quaternion Q(double4 q) => new((float4)q);
        public static double4 Q(quaternion q) => q.value;
    }
}
