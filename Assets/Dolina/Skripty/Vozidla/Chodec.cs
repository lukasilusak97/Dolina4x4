using System;
using System.Collections.Generic;
using Dolina.Svet;
using Unity.Mathematics;

namespace Dolina.Vozidla
{
    /// Prekážka v podobe kvádra otočeného okolo zvislej osi: X a Z sú polovičné rozmery.
    public struct Stena { public double3 P; public double Yaw, X, Z, Y0, Y1; }

    /// Človek na nohách: valec, ktorý chodí po zemi, vystúpi na nízky schod a cez steny, stromy a autá neprejde. Os x auta aj človeka smeruje dopredu, yaw 0 je +x a rastie doľava.
    public class Chodec
    {
        public const double Polomer = .3, Vyska = 1.78, Oci = 1.66, Schod = .45, Rychlost = 3.6, Beh = 6; const double Brod = 1.25;
        readonly Krajina svet; public double3 P; public double Yaw, Sklon, Ide; double pad; public double Prejdene; // P: chodidlá, Ide: rýchlosť v m/s, Prejdene: metre pre kývanie
        public Chodec(Krajina svet) => this.svet = svet;
        public double3 Smer => new(Math.Cos(Yaw) * Math.Cos(Sklon), Math.Sin(Sklon), -Math.Sin(Yaw) * Math.Cos(Sklon)); public double3 Oko => P + new double3(0, Oci, 0);
        /// y: výška, okolo ktorej sa hľadá zem, napríklad auto na moste
        public void Postav(double x, double z, double yaw, double y = double.NaN) { P = new double3(x, Zem(x, z, double.IsNaN(y) ? svet.Zem(x, z) + .1 : y), z); Yaw = yaw; Sklon = pad = Ide = 0; }
        public void Otoc(double dx, double dy) { Yaw = V.Wrap(Yaw - dx); Sklon = V.Clamp(Sklon + dy, -1.35, 1.3); }

        /// Najvyššia plocha, na ktorú sa dá z výšky y vystúpiť.
        double Zem(double x, double z, double y)
        {
            double h = svet.Zem(x, z); foreach (var m in svet.Stavby.mosty) if (m.y < y + 1 && m.Nad(x, z)) h = Math.Max(h, m.y);
            foreach (var p in svet.Stavby.pevne) { double top = p.p[1] + p.h[1]; if (top > h && top <= y + Schod && Math.Abs(p.p[0] - x) + Math.Abs(p.p[2] - z) < 40 && Vnutri(Pevna(p), x, z, 0)) h = top; } return h;
        }
        public double Podlaha(double x, double z) => Zem(x, z, P.y);
        static Stena Pevna(Stavby.Pevne p) => new() { P = new double3(p.p[0], p.p[1], p.p[2]), Yaw = p.ry, X = p.h[0], Z = p.h[2], Y0 = p.p[1] - p.h[1], Y1 = p.p[1] + p.h[1] };
        static bool Vnutri(in Stena s, double x, double z, double okraj) { double c = Math.Cos(s.Yaw), n = Math.Sin(s.Yaw), dx = x - s.P.x, dz = z - s.P.z; return Math.Abs(c * dx - n * dz) < s.X + okraj && Math.Abs(n * dx + c * dz) < s.Z + okraj; }
        /// Vytlačí kruh z kvádra. Vráti true, keď sa dotýkali.
        static bool Vytlac(ref double x, ref double z, in Stena s)
        {
            double c = Math.Cos(s.Yaw), n = Math.Sin(s.Yaw), dx = x - s.P.x, dz = z - s.P.z, u = c * dx - n * dz, v = n * dx + c * dz, qu = V.Clamp(u, -s.X, s.X), qv = V.Clamp(v, -s.Z, s.Z), a = u - qu, b = v - qv, d = Math.Sqrt(a * a + b * b); if (d >= Polomer) return false;
            if (d > 1e-6) { u = qu + a / d * Polomer; v = qv + b / d * Polomer; } else if (s.X - Math.Abs(u) < s.Z - Math.Abs(v)) u = (u < 0 ? -1 : 1) * (s.X + Polomer); else v = (v < 0 ? -1 : 1) * (s.Z + Polomer);
            x = s.P.x + c * u + n * v; z = s.P.z - n * u + c * v; return true;
        }
        bool Prekaza(double y0, double y1) => y1 > P.y + Schod && y0 < P.y + Vyska;
        bool Odtlac(ref double x, ref double z, IReadOnlyList<Stena> steny)
        {
            bool dotyk = false; foreach (var s in steny) if (Prekaza(s.Y0, s.Y1)) dotyk |= Vytlac(ref x, ref z, s);
            foreach (var p in svet.Stavby.pevne) { double dx = p.p[0] - x, dz = p.p[2] - z, r = p.h[0] + p.h[2] + 1; if (dx * dx + dz * dz < r * r && Prekaza(p.p[1] - p.h[1], p.p[1] + p.h[1])) dotyk |= Vytlac(ref x, ref z, Pevna(p)); }
            double px = x, pz = z; svet.Prekazky(x, z, 5, o =>
            {
                double r = o.Polomer; if (!o.Kapsula) { double h = o.Y - (P.y + Schod); if (o.Y + r < P.y + Schod || o.Y - r > P.y + Vyska) return; if (h < 0) r = Math.Sqrt(Math.Max(0, r * r - h * h)); }
                double dx = px - o.X, dz = pz - o.Z, l = Math.Sqrt(dx * dx + dz * dz); r += Polomer; if (l >= r) return; dotyk = true; if (l < 1e-6) { dx = 1; l = 1; } px = o.X + dx / l * r; pz = o.Z + dz / l * r;
            }); x = px; z = pz; return dotyk;
        }
        /// Dá sa tu stáť? Pri vystupovaní z auta.
        public bool Volne(double x, double z, double y, IReadOnlyList<Stena> steny) { var bolo = P; P = new double3(x, Zem(x, z, y), z); bool ok = Math.Abs(P.y - y) < 1.6 && svet.Voda.V(x, z) - P.y < Brod; double a = x, b = z; ok &= !Odtlac(ref a, ref b, steny); P = bolo; return ok; }

        /// chod: x doprava, y dopredu, dĺžka najviac 1
        public void Krok(double dt, double2 chod, bool bezi, IReadOnlyList<Stena> steny)
        {
            double l = math.length(chod); if (l > 1) { chod /= l; l = 1; } double ponor = svet.Voda.V(P.x, P.z) - P.y, rych = (bezi ? Beh : Rychlost) * (ponor > .3 ? V.Clamp(1.2 - ponor * .75, .3, 1) : 1); double c = Math.Cos(Yaw), s = Math.Sin(Yaw), vx = (c * chod.y + s * chod.x) * rych, vz = (-s * chod.y + c * chod.x) * rych, x0 = P.x, z0 = P.z;
            int n = Math.Max(1, (int)Math.Ceiling(rych * l * dt / .15)); for (int i = 0; i < n; i++)
            {
                double x = P.x + vx * dt / n, z = P.z + vz * dt / n; for (int k = 0; k < 4 && Odtlac(ref x, ref z, steny); k++) { } x = V.Clamp(x, -1010, 1010); z = V.Clamp(z, -1010, 1010); double y = Zem(x, z, P.y);
                if (y > P.y + Schod || svet.Voda.V(x, z) - y > Brod && svet.Voda.V(x, z) - y > ponor + 1e-3) { if (l > 0) break; } // príliš vysoký schod alebo hlboká voda
                P.x = x; P.z = z; if (y >= P.y - .02) { P.y += (y - P.y) * Math.Min(1, dt / n * 18); pad = 0; } else { pad += 9.81 * dt / n; P.y = Math.Max(y, P.y - Math.Max(pad, rych * .8) * dt / n); if (P.y <= y) pad = 0; }
            }
            double d = Math.Sqrt((P.x - x0) * (P.x - x0) + (P.z - z0) * (P.z - z0)); if (dt > 0) Ide += (d / dt - Ide) * Math.Min(1, dt * 10); Prejdene += d;
        }
    }
}
