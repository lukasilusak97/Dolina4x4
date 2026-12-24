using UnityEngine;

namespace Dolina.Kreslenie
{
    /// Kamera pre túto snímku: poloha vo webových súradniciach a roviny obrazu.
    public class Pohlad
    {
        public Camera Kamera; public double X, Y, Z; public float NadZemou; public Vector3 Oko; public readonly Vector4[] Roviny = new Vector4[6]; readonly Plane[] pl = new Plane[6];
        public void Nastav(Camera c, Svet.Krajina s)
        {
            Kamera = c; Oko = c.transform.position; X = Oko.x; Y = Oko.y; Z = -Oko.z; NadZemou = Mathf.Max(0, (float)(Y - s.Teren.V(X, Z))); GeometryUtility.CalculateFrustumPlanes(c, pl); for (int i = 0; i < 6; i++) Roviny[i] = new Vector4(pl[i].normal.x, pl[i].normal.y, pl[i].normal.z, pl[i].distance);
        }
        public bool Vidno(Vector3 lo, Vector3 hi) { foreach (var p in Roviny) if (p.x * (p.x > 0 ? hi.x : lo.x) + p.y * (p.y > 0 ? hi.y : lo.y) + p.z * (p.z > 0 ? hi.z : lo.z) + p.w < 0) return false; return true; }
    }

    /// Koľko detailov sa kreslí. Hodnoty sú pre tablet.
    public static class Kvalita { public static float Stromy = 30, Kriky = 60, Balvany = 120, Kmene = 100, Jemnost = 1; }
}