using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dolina.Kreslenie
{
    /// Kúpené veci: na zemi, v ruke hráča alebo nad hrdlom, do ktorého sa z nich leje.
    public class KresliTovar
    {
        class Kus { public GameObject O; public string Typ; public bool Je; }
        readonly Vykreslenie obraz; readonly Model model; readonly Dictionary<string, Material> maty = new(); readonly Dictionary<int, Kus> kusy = new(); readonly List<int> prec = new();
        public KresliTovar(Vykreslenie o) { obraz = o; model = o.Zdroje.Model("tovar"); }
        public void Zacni() { foreach (var k in kusy.Values) k.Je = false; }
        /// Čo sa v tejto snímke neukázalo, zmizne.
        public void Dokonci() { prec.Clear(); foreach (var (id, k) in kusy) if (!k.Je) prec.Add(id); foreach (int id in prec) { KresliAuto.Znic(kusy[id].O); kusy.Remove(id); } }
        Kus Daj(int id, string typ)
        {
            if (kusy.TryGetValue(id, out var k) && k.Typ == typ) { k.Je = true; return k; }
            if (k != null) KresliAuto.Znic(k.O); kusy[id] = k = new Kus { O = new GameObject("tovar " + typ), Typ = typ, Je = true }; k.O.transform.SetParent(obraz.Koren, false); foreach (var s in model.Siete)
            {
                if (s.Meno != typ) continue; string obr = s.Obr ?? ""; if (!maty.TryGetValue(obr, out var m)) maty[obr] = m = KresliAuto.Telo(obraz.Zdroje, s.Obr); var o = new GameObject(s.Typ); o.transform.SetParent(k.O.transform, false); o.AddComponent<MeshFilter>().sharedMesh = s.Tvar; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.On; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            return k;
        }
        public void Na(int id, string typ, Vector3 p, Quaternion q) => Daj(id, typ).O.transform.SetPositionAndRotation(p, q);
        /// V ruke pred kamerou, etiketou k hráčovi.
        public void VRuke(int id, string typ, Transform kamera, double kyv) { bool tazke = typ is "bateria" or "filter"; Na(id, typ, kamera.TransformPoint(new Vector3(tazke ? .10f : .25f, -.46f + .010f * (float)Math.Sin(kyv * 8), .66f)), kamera.rotation * Quaternion.Euler(tazke ? -14 : -4, tazke ? 90 : 104, 0)); }
        /// Naklonená tak, že jej hrdlo je tesne nad cieľom; blizsie: o koľko metrov ju posunúť k hráčovi, aby ju nezakrylo auto.
        public void Leje(int id, string typ, Vector3 kam, Transform kamera, float cas, float blizsie = 0)
        {
            var (z, y) = typ switch { "olej" => (.069f, .30f), "chladiaca" => (.076f, .32f), "ostrekovac" => (.063f, .27f), _ => (0f, .21f) }; var vpred = Vector3.ProjectOnPlane(kamera.forward, Vector3.up).normalized; var q = Quaternion.LookRotation(vpred) * Quaternion.Euler(0, 0, 112 + 3 * Mathf.Sin(cas * 5)) * Quaternion.Euler(0, 90, 0); Na(id, typ, kam + Vector3.up * (.07f - .4f * blizsie) - vpred * blizsie - q * new Vector3(0, y, -z), q);
        }
    }
}
