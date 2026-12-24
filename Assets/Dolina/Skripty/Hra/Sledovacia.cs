using System;
using Dolina.Svet;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEngine;

namespace Dolina
{
    /// Kamera za autom. Prst ju otočí, po rozbehnutí sa sama vráti za auto.
    public class Sledovacia
    {
        public double Bok, Sklon = .30, Dialka = 6.4; double smer, y, drz; Zostava z;
        double Mierka => z.Podvozok.Nakladiak ? 1.55 : Math.Max(1, (z.Podvozok.Predok + z.Podvozok.Zadok) * z.Podvozok.K / 2.6 * .85);
        public void Nove(Vodic v) { z = v.Zostava; Dialka = 6.4 * Mierka; y = 0; if (menu) predDialka = Dialka; else Bok = 0; smer = Yaw(v.Auto); }
        /// otočenie auta okolo zvislej osi, smer jazdy je (cos, -sin)
        public static double Yaw(Auto a) { a.Poloha(a.Ram, out _, out var q); var f = V.Rot(q, new double3(1, 0, 0)); return Math.Atan2(-f.z, f.x); }
        /// Kam sa kamera pozerá, v rovnakom uhle ako natočenie auta.
        public double Smer => smer + Bok;
        /// Pohľad zboku na korbu pri nakladaní.
        public void NaKorbu() { Sklon = .36; Bok = .75; Dialka = 6 * Mierka; }
        bool menu; double predSklon, predDialka;
        /// V menu kamera nízko krúži okolo auta, po návrate do hry má znova svoju výšku a vzdialenosť.
        public void Menu(bool a) { if (a == menu) return; menu = a; if (a) { predSklon = Sklon; predDialka = Dialka; Sklon = .14; Dialka = 6.6 * Mierka; Bok = 2.4; } else { Sklon = predSklon; Dialka = predDialka; Bok = 0; } }
        public void Otoc(double dx, double dy) { drz = 3; Bok -= dx * .006; Sklon = V.Clamp(Sklon + dy * .005, -.12, 1.35); }
        public void Priblizenie(double k) => Dialka = V.Clamp(Dialka * k, 2.6 * Mierka, 26);
        public void Krok(double dt, Vodic v, Krajina svet, Transform t)
        {
            var a = v.Auto; a.Poloha(a.Ram, out var p, out _); double h = Yaw(a), m = z.Podvozok.Stred * z.Podvozok.K; p += new double3(Math.Cos(h), 0, -Math.Sin(h)) * m; drz = Math.Max(0, drz - dt); if (menu) Bok += dt * .07; else if (drz <= 0 && Math.Abs(a.Rychlost) > .8) Bok -= Bok * Math.Min(1, dt * .7);
            smer += V.Wrap(h - smer) * Math.Min(1, dt * 2.6); y = y == 0 ? p.y : y + (p.y - y) * Math.Min(1, dt * 7); double u = smer + Bok, cs = Math.Cos(Sklon); var c = new double3(p.x, y + .95 * (1 + (Mierka - 1) * .35), p.z); var q = new double3(c.x - Math.Cos(u) * cs * Dialka, c.y + Math.Sin(Sklon) * Dialka, c.z + Math.Sin(u) * cs * Dialka);
            q.y = Math.Max(q.y, Math.Max(svet.Zem(q.x, q.z) + .45, svet.Voda.V(q.x, q.z) + .4)); t.position = Kreslenie.Prevod.P(q); t.LookAt(Kreslenie.Prevod.P(c));
        }
    }
}