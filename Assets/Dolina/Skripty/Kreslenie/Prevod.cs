using Unity.Mathematics;
using UnityEngine;

namespace Dolina.Kreslenie
{
    /// Fyzika a mapa majú z doprava (ako webová verzia), Unity doľava. Prevádza sa až tu, pri kreslení.
    public static class Prevod
    {
        public static Vector3 P(double3 p) => new((float)p.x, (float)p.y, -(float)p.z);
        public static Vector3 P(double x, double y, double z) => new((float)x, (float)y, -(float)z);
        public static Quaternion Q(double4 q) => new(-(float)q.x, -(float)q.y, (float)q.z, (float)q.w);
        public static Vector4 Web(double3 p, double w = 0) => new((float)p.x, (float)p.y, (float)p.z, (float)w);
        /// Uhly okolo osí vo webových súradniciach v poradí násobenia x, y, z.
        public static Quaternion Xyz(double x, double y, double z) => X(x) * Y(y) * Z(z);
        public static Quaternion X(double a) => Quaternion.AngleAxis(-(float)a * Mathf.Rad2Deg, Vector3.right);
        public static Quaternion Y(double a) => Quaternion.AngleAxis(-(float)a * Mathf.Rad2Deg, Vector3.up);
        public static Quaternion Z(double a) => Quaternion.AngleAxis((float)a * Mathf.Rad2Deg, Vector3.forward);
        /// Natočenie z troch kolmých osí.
        public static double4 Baza(double3 x, double3 y, double3 z) => new quaternion(new float3x3((float3)x, (float3)y, (float3)z)).value;
    }
}