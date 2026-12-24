using System;
using UnityEngine;

namespace Dolina.Svet
{
    /// Opis mapy zo súboru Resources/mapa.json.
    [Serializable] public class Mapa
    {
        public double y0, hladina; public double[] slnko, jazero, odpocivadla; public Rieka[] rieky; public Cesta[] cesty; public Miesto[] miesta;
        [Serializable] public class Rieka { public double[] p; } // x, z, hladina, polovica šírky
        [Serializable] public class Cesta { public string nazov, druh; public double[] p; } // x, z, y
        [Serializable] public class Miesto { public string id, nazov; public double x, y, z, r; }
        public static Mapa Nacitaj() => JsonUtility.FromJson<Mapa>(Resources.Load<TextAsset>("mapa").text);
    }

    /// Pevné prekážky, mosty a sklady zo súboru Resources/stavby.json.
    [Serializable] public class Stavby
    {
        public Pevne[] pevne; public Most[] mosty; public Sklad[] sklady; public Pumpa[] pumpy; public Budova benzinka; public float[] draty;
        [Serializable] public class Pevne { public double[] p, h; public double ry; public int zvuk; } // stred, polovičné rozmery, natočenie; zvuk: 1 zem, 2 drevo, 3 kameň, 4 stavba
        [Serializable] public class Most { public double x, z, y, dx, dz, hl, hw; public bool Nad(double px, double pz) => Math.Abs((px - x) * dx + (pz - z) * dz) < hl && Math.Abs(-(px - x) * dz + (pz - z) * dx) < hw; }
        [Serializable] public class Sklad { public string site, nazov; public string[] ma; public double x, z, r, sx, sz; }
        /// Vydláždená plocha benzínky: tráva tam nerastie.
        public bool NaDlazbe(double px, double pz) { double dx = px - benzinka.x, dz = pz - benzinka.z, c = Math.Cos(benzinka.ry), s = Math.Sin(benzinka.ry); return Math.Abs(c * dx - s * dz) < 9.2 && s * dx + c * dz is > -7.4 and < 9.6; }
        [Serializable] public class Pumpa { public double x, z, r; }
        [Serializable] public class Budova { public double x, y, z, ry; }
        /// Stojan, pri ktorom sa dá tankovať, alebo nič.
        public Pumpa PriPumpe(double px, double pz) => Array.Find(pumpy, s => (s.x - px) * (s.x - px) + (s.z - pz) * (s.z - pz) < s.r * s.r);
        /// Sklad, pri ktorom sa dá nakladať: blízko materiálu alebo na jeho dvore.
        public Sklad PriSklade(double px, double pz) => Array.Find(sklady, s => Math.Sqrt((s.x - px) * (s.x - px) + (s.z - pz) * (s.z - pz)) < 28 || Math.Sqrt((s.sx - px) * (s.sx - px) + (s.sz - pz) * (s.sz - pz)) < s.r * .95);
        public static Stavby Nacitaj() => JsonUtility.FromJson<Stavby>(Resources.Load<TextAsset>("stavby").text);
    }
}