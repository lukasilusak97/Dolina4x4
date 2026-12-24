#if UNITY_STANDALONE && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Net;
using Dolina.Siet;
using Dolina.Vozidla;
using Unity.Mathematics;
using UnityEngine;

namespace Dolina
{
    /// Skúška spoločnej hry dvomi zostavenými hrami na jednom počítači. Spúšťa ju nastroje/spolu.ps1: Dolina.exe -spolu zaloz|pripoj -kam priečinok
    public class SkuskaSpolu : MonoBehaviour
    {
        string kto, kam; Hra h; float zac; void Pis(string s) => Debug.Log($"SKUSKA {kto} {Time.realtimeSinceStartup - zac:0.0}s: {s}");
        public static void Skus(GameObject o) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-spolu"); if (i < 0) return; var s = o.AddComponent<SkuskaSpolu>(); s.kto = a[i + 1]; s.kam = a[Array.IndexOf(a, "-kam") + 1]; }
        IEnumerator Fot(string m) { yield return new WaitForEndOfFrame(); ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(kam, $"spolu-{kto}-{m}.png")); yield return null; yield return null; }
        string Kde() { var p = h.Kde; return $"{p.x:0.0} {p.z:0.0}"; }
        void Stav() => Pis($"beží {h.Spolu.Bezi}, ja {h.Spolu.Ja} na {Kde()}; ostatní " + string.Join(", ", h.Spolu.Hraci.Select(d => $"{d.Miesto} na {h.Spolu.Kde(d.Miesto)?.x:0.0} {h.Spolu.Kde(d.Miesto)?.z:0.0}")) + "; autá " + string.Join(", ", h.Park.Stroje.Select(q => $"{q.Vodic.Zostava.Podvozok.Id} na {q.Druhy.P.x:0.0} {q.Druhy.P.z:0.0} vodič {q.Sedi[0]} vedľa {q.Sedi[1]}")) + $"; koľají {h.Svet.Kolaje.Vsetky().Count}, snímka {Time.smoothDeltaTime * 1000:0.0} ms, správa „{h.Spolu.Sprava}“");
        IEnumerator Cakaj(float s, Vstup v = default) { for (float t = 0; t < s; t += Time.deltaTime) { h.Umely = v; yield return null; } h.Umely = null; }

        IEnumerator Start()
        {
            h = GetComponent<Hra>(); while (h.Vodic == null) yield return null; yield return null; zac = Time.realtimeSinceStartup; h.Spolu.Len = IPAddress.Loopback; h.Menu.Otvor("spolu"); bool zaloz = kto == "zaloz"; Application.targetFrameRate = 60;
            if (zaloz)
            {
                yield return Cakaj(1); yield return Fot("hladanie"); h.Spolu.Zaloz(); yield return Cakaj(1); yield return Fot("caka"); h.DoHry(); h.Nastup(h.Park.Stroje[0]); yield return Cakaj(4, new Vstup { Plyn = true }); h.Vodic.Svetla = Svetlo.Stretavacie | Svetlo.Majak; Stav();
                for (int i = 0; i < 100 && !h.Spolu.Hraci.Any(d => h.Spolu.Kde(d.Miesto) != null); i++) yield return Cakaj(.2f); yield return Cakaj(3); Stav(); yield return Fot("hra"); yield return Cakaj(3); Stav(); yield return Fot("spolujazdec"); yield return Cakaj(2.5f, new Vstup { Plyn = true }); Stav(); yield return Fot("jazda"); h.DoMenu(); h.Menu.Otvor("spolu"); yield return Cakaj(1); yield return Fot("menu"); h.DoHry(); yield return Cakaj(9); Stav(); yield return Fot("lano"); yield return Cakaj(3); h.Spolu.Odid(); Pis("odišiel"); yield return Cakaj(1);
            }
            else
            {
                for (int i = 0; i < 100 && h.Spolu.Hry.Count == 0; i++) yield return Cakaj(.1f); yield return Fot("najdena"); if (h.Spolu.Hry.Count == 0) { Pis("nič sa nenašlo"); Application.Quit(); yield break; } Pis($"našla sa hra {h.Spolu.Hry[0].Meno}"); h.Spolu.Pripoj(h.Spolu.Hry[0].Kde); for (int i = 0; i < 100 && h.VMenu; i++) yield return Cakaj(.1f); yield return Cakaj(2); Stav(); yield return Fot("hra");
                h.Nastup(h.Park.Stroje[0], 1); yield return Cakaj(1); Pis($"spolujazdec: {h.Sedim?.Id} miesto {h.Miesto}"); yield return Fot("vedla"); h.Sledovacia.Vnutri = true; yield return Cakaj(.5f); yield return Fot("vedla-kabina"); h.Sledovacia.Vnutri = false; yield return Cakaj(5); for (int i = 0; i < 40 && h.Sedim != null; i++) { h.Vystup(); yield return Cakaj(.2f); } Pis($"vystúpil {h.Sedim == null}"); yield return Cakaj(1); yield return Fot("peso");
                h.Nastup(h.Park.Stroje[1]); yield return Cakaj(1); var d0 = h.Park.Stroje[0]; d0.Kde(out var dx, out _, out var dz, out var dy); h.Auto.Postav(dx - Math.Cos(dy) * 13, dz + Math.Sin(dy) * 13, dy); yield return Cakaj(1.5f); { var k = d0.Druhy.P - h.Auto.Druhy.P; h.Sledovacia.Otoc(Math.IEEERemainder(Math.Atan2(-k.z, k.x) - h.Sledovacia.Smer, 2 * Math.PI) / -.005, 0); } yield return Cakaj(.5f); Pis($"lano: {h.Zahakuj()}, vozidlo {h.Vodic.Auto.Lano?.Stroj}"); h.Vodic.Motor.Nastartuj(h.Vodic.Zostava.Motor); yield return Cakaj(3); double l0 = h.Vodic.Auto.DlzkaLana; yield return Cakaj(3, new Vstup { Navijaj = true }); Pis($"lano z {l0:0.0} na {h.Vodic.Auto.DlzkaLana:0.0} m"); Stav(); yield return Fot("lano");
                for (int i = 0; i < 150 && h.Spolu.Bezi; i++) yield return Cakaj(.1f); Stav(); yield return Cakaj(1); yield return Fot("koniec");
            }
            Application.Quit();
        }
    }
}
#endif
