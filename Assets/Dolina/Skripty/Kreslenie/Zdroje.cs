using System;
using UnityEngine;

namespace Dolina.Kreslenie
{
    /// Zoznam shaderov, textúr a modelov pre hru. Vytvára ho Dolina.Editor.Zostav.Priprav, ručne sa neupravuje.
    public class Zdroje : ScriptableObject
    {
        public Shader Teren, Telo, Sklo, Priroda, Les, Trava, Voda, Obloha, Horizont, Castice, Ziara; public Texture2DArray Povrchy, Laky, LakyN; public Texture2D[] Obrazky; public Model[] Modely;
        public static Zdroje Nacitaj() => Resources.Load<Zdroje>("zdroje");
        public Texture2D Obrazok(string meno) { foreach (var o in Obrazky) if (o.name == meno) return o; throw new ArgumentException("chýba obrázok " + meno); }
        public Model Model(string meno) { foreach (var m in Modely) if (m.name == meno) return m; throw new ArgumentException("chýba model " + meno); }
    }
}