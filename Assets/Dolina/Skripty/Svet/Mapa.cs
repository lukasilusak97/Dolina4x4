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
        public Pevne[] pevne; public Most[] mosty; public Sklad[] sklady; public Pumpa[] pumpy; public Budova benzinka, garaz; public float[] draty;
        [Serializable] public class Pevne { public double[] p, h; public double ry; public int zvuk; } // stred, polovičné rozmery, natočenie; zvuk: 1 zem, 2 drevo, 3 kameň, 4 stavba
        [Serializable] public class Most { public double x, z, y, dx, dz, hl, hw; public bool Nad(double px, double pz) => Math.Abs((px - x) * dx + (pz - z) * dz) < hl && Math.Abs(-(px - x) * dz + (pz - z) * dx) < hw; }
        [Serializable] public class Sklad { public string site, nazov; public string[] ma; public double x, z, r, sx, sz; }
        /// Podlaha benzínky a garáže: tráva tam nerastie.
        public bool NaDlazbe(double px, double pz) { benzinka.Dnu(px, pz, out double x, out double z); if (Math.Abs(x) < 9.2 && z is > -7.4 and < 9.6) return true; garaz.Dnu(px, pz, out x, out z); return x is > -7.2 and < 8 && Math.Abs(z) < 5.3; }
        [Serializable] public class Pumpa { public double x, z, r; }
        [Serializable] public class Budova
        { // osi budovy: x dopredu, z doprava
            public double x, y, z, ry;
            public void Dnu(double px, double pz, out double lx, out double lz) { double dx = px - x, dz = pz - z, c = Math.Cos(ry), s = Math.Sin(ry); lx = c * dx - s * dz; lz = s * dx + c * dz; }
            public void Von(double lx, double lz, out double px, out double pz) { double c = Math.Cos(ry), s = Math.Sin(ry); px = x + c * lx + s * lz; pz = z - s * lx + c * lz; }
        }
        /// Kde na regáli v obchode stojí tovar i; rovnaké miesta má nastroje/blender/servis.py.
        public void Regal(int i, out double x, out double y, out double z) { benzinka.Von(-3.0 + i * .72, 8.84, out x, out z); y = benzinka.y + 1.10; }
        /// Koľko eur je za kus nákladu, ktorý prišiel z iného skladu. Platí sa za vzdialenosť a miesto na korbe.
        public int Odmena(string odkial, Sklad kam, int miest, bool nakladiak) { var o = kam == null ? null : Array.Find(sklady, s => s.site == odkial); if (o == null || o.site == kam.site) return 0; double km = Math.Sqrt((o.x - kam.x) * (o.x - kam.x) + (o.z - kam.z) * (o.z - kam.z)) / 1000; return (int)Math.Round(miest * (12 + km * 45) * (nakladiak ? 1 : .7)); }
        /// Stojan, pri ktorom sa dá tankovať, alebo nič.
        public Pumpa PriPumpe(double px, double pz) => Array.Find(pumpy, s => (s.x - px) * (s.x - px) + (s.z - pz) * (s.z - pz) < s.r * s.r);
        /// Sklad, pri ktorom sa dá nakladať: blízko materiálu alebo na jeho dvore.
        public Sklad PriSklade(double px, double pz) => Array.Find(sklady, s => Math.Sqrt((s.x - px) * (s.x - px) + (s.z - pz) * (s.z - pz)) < 28 || Math.Sqrt((s.sx - px) * (s.sx - px) + (s.sz - pz) * (s.sz - pz)) < s.r * .95);
        public static Stavby Nacitaj() => JsonUtility.FromJson<Stavby>(Resources.Load<TextAsset>("stavby").text);
    }
}