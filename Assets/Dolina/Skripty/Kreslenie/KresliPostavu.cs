using System;
using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;

namespace Dolina.Kreslenie
{
    /// Postava hráča: chodí, sedí v aute alebo drží tankovaciu pištoľ. Pohyb je len z uhlov kĺbov.
    public class KresliPostavu : IDisposable
    {
        readonly Model model; readonly Dictionary<string, Transform> uzly = new(); readonly Material bunda, ostatne; readonly GameObject pistol; const float Bok = .96f, Hlava = .71f; // výška pása a hlavy nad pásom
        public KresliPostavu(Vykreslenie o, Color farba)
        {
            model = UnityEngine.Object.Instantiate(o.Zdroje.Model("postava"), o.Koren); foreach (var u in model.Uzly) uzly[u.name] = u; ostatne = KresliAuto.Telo(o.Zdroje); bunda = KresliAuto.Telo(o.Zdroje); bunda.SetColor("_Farba", farba.linear * .55f);
            foreach (var s in model.Siete) { s.Kresli.sharedMaterial = s.Meno == "bunda" ? bunda : ostatne; s.Kresli.shadowCastingMode = ShadowCastingMode.On; if (s.Meno == "pistol") pistol = s.Kresli.gameObject; if (s.Meno == "rukaPistol") s.Kresli.gameObject.SetActive(false); }
            var d = uzly["pistol"]; d.SetParent(uzly["predP"], false); d.localPosition = Prevod.P(.02 + .16, -.33, 0); d.localRotation = Prevod.Y(Math.PI);
        }
        public void Dispose() { KresliAuto.Znic(model.gameObject); KresliAuto.Znic(bunda); KresliAuto.Znic(ostatne); }
        public void Ukaz(bool a) { if (model.gameObject.activeSelf != a) model.gameObject.SetActive(a); }
        void Z(string u, double uhol) => uzly[u].localRotation = Prevod.Z(uhol);

        /// p: chodidlá, ide: rýchlosť v m/s, prejdene: metre, z ktorých sa počíta krok
        public void Stoj(double3 p, double yaw, double sklon, double ide, double prejdene, bool drzi, bool nesie = false)
        {
            double k = Math.Min(1, ide / 3.2), f = prejdene * (ide > 4.5 ? 3.1 : 4.1), s = Math.Sin(f), roz = .62 * k; uzly["trup"].localPosition = new Vector3(0, Bok + (float)(Math.Abs(Math.Cos(f)) * .035 * k), 0); Z("trup", -.06 * k); Z("hlava", sklon * .7);
            Z("nohaL", s * roz); Z("nohaP", -s * roz); Z("lytkoL", -Math.Max(0, Math.Cos(f)) * .95 * k - .04); Z("lytkoP", -Math.Max(0, -Math.Cos(f)) * .95 * k - .04); Z("rukaL", -s * roz * .8 + .05); Z("predL", .15 + .35 * k); if (nesie) { foreach (var q in new[] { "L", "P" }) { Z("ruka" + q, .25); Z("pred" + q, 1.15); } } else if (drzi) { Z("rukaP", .35); Z("predP", 1.05); } else { Z("rukaP", s * roz * .8 + .05); Z("predP", .15 + .35 * k); }
            pistol.SetActive(drzi); model.transform.SetPositionAndRotation(Prevod.P(p), Prevod.Y(yaw));
        }
        /// oko: hlava sediaceho vo svete, q: natočenie auta
        public void Sed(double3 oko, double4 q, bool volant)
        {
            uzly["trup"].localPosition = new Vector3(0, Bok, 0); Z("trup", .12); Z("hlava", -.1); foreach (var s in new[] { "L", "P" }) { Z("noha" + s, 1.38); Z("lytko" + s, -1.15); Z("ruka" + s, volant ? .85 : .35); Z("pred" + s, volant ? .75 : 1.0); }
            pistol.SetActive(false); var r = Prevod.Q(q); model.transform.SetPositionAndRotation(Prevod.P(oko) - r * new Vector3(-.06f, Bok + Hlava, 0), r);
        }
    }

    /// Tankovacia pištoľ v ruke z prvej osoby alebo zasunutá v nádrži, a hadica od stojana.
    public class KresliPistol : IDisposable
    {
        readonly Model model; readonly Material mat, hadica; readonly GameObject ruka; readonly KresliLano lano; readonly Transform drzi;
        public KresliPistol(Vykreslenie o, KresliLano lano)
        {
            this.lano = lano; model = UnityEngine.Object.Instantiate(o.Zdroje.Model("postava"), o.Koren); mat = KresliAuto.Telo(o.Zdroje); hadica = KresliAuto.Telo(o.Zdroje); hadica.SetColor("_Farba", new Color(.012f, .012f, .013f)); drzi = model.Uzol("pistol"); drzi.localPosition = Vector3.zero;
            foreach (var s in model.Siete) { bool nase = s.Meno is "pistol" or "rukaPistol"; s.Kresli.gameObject.SetActive(nase); s.Kresli.sharedMaterial = mat; s.Kresli.shadowCastingMode = ShadowCastingMode.Off; if (s.Meno == "rukaPistol") { ruka = s.Kresli.gameObject; } } Ukaz(false);
        }
        public void Dispose() { foreach (var q in new UnityEngine.Object[] { model.gameObject, mat, hadica }) KresliAuto.Znic(q); }
        public void Ukaz(bool a) { if (model.gameObject.activeSelf != a) model.gameObject.SetActive(a); }
        /// V ruke pred kamerou; os x pištole ide k hráčovi.
        public void VRuke(Transform kamera, double kyv) { Ukaz(true); ruka.SetActive(true); model.transform.SetPositionAndRotation(kamera.TransformPoint(new Vector3(.17f, -.20f + .006f * (float)Math.Sin(kyv * 8), .62f)), kamera.rotation * Quaternion.Euler(8, 90, 0)); }
        /// Zasunutá v hrdle nádrže.
        public void VNadrzi(Transform hrdlo) { Ukaz(true); ruka.SetActive(false); model.transform.SetPositionAndRotation(hrdlo.position, hrdlo.rotation); }
        /// Koniec, na ktorý sa pripája hadica.
        public double3 Koniec { get { var p = drzi.TransformPoint(new Vector3(.31f, -.03f, 0)); return new(p.x, p.y, -p.z); } }
        /// Hadica visí medzi stojanom a pištoľou; zem je výška, pod ktorú neklesne.
        public void Hadica(double3 od, double3 po, double zem)
        {
            const int N = 14; double l = math.length(po - od), previs = math.lerp(1.5, .15, math.saturate(l / 7)); double3 p = od; for (int i = 1; i <= N; i++) { double t = (double)i / N; var q = od + (po - od) * t; q.y = Math.Max(q.y - previs * 4 * t * (1 - t), Math.Min(zem + .025, Math.Max(od.y, po.y))); if (i == N) q = po; lano.Usecka(p, q, .015, hadica); p = q; }
        }
    }
}
