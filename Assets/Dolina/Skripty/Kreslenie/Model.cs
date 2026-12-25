using System;
using UnityEngine;

namespace Dolina.Kreslenie
{
    /// Model z Blenderu (.dmodel). Pohyblivé diely sú uzly podľa mena, každá sieť vie, akým materiálom sa má kresliť.
    public class Model : MonoBehaviour
    {
        [Serializable] public class Siet { public MeshRenderer Kresli; public Mesh Tvar, Lahky; public string Typ, Obr, Meno; public bool Drobne, Priehladne; } // Typ: telo, obr, pneu, sklo; Meno: korba_<id>, druh rastliny, sklad; Lahky: menej trojuholníkov na diaľku alebo nič
        public Siet[] Siete; public Transform[] Uzly;
        public Transform Uzol(string meno) { foreach (var u in Uzly) if (u.name == meno) return u; return null; }
        public Mesh Podla(string meno) { foreach (var s in Siete) if (s.Meno == meno) return s.Tvar; throw new ArgumentException("model nemá " + meno); }
    }
}