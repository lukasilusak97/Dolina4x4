#if UNITY_STANDALONE && !UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using System.Net;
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
        string Kde() { var a = h.Vodic.Auto; var p = a.VoSvete(a.Ram.P); return $"{p.x:0.0} {p.z:0.0}"; }
        void Stav() => Pis($"beží {h.Spolu.Bezi}, ja {h.Spolu.Ja} na {Kde()}; ostatní " + string.Join(", ", h.Spolu.Duchovia.Select(d => $"{d.Hrac.Miesto} {d.Vodic.Zostava.Podvozok.Id} na {d.Druhy.P.x:0.0} {d.Druhy.P.z:0.0}")) + $"; koľají {h.Svet.Kolaje.Vsetky().Count}, snímka {Time.smoothDeltaTime * 1000:0.0} ms, správa „{h.Spolu.Sprava}“");
        IEnumerator Cakaj(float s, Vstup v = default) { for (float t = 0; t < s; t += Time.deltaTime) { h.Umely = v; yield return null; } h.Umely = null; }

        IEnumerator Start()
        {
            h = GetComponent<Hra>(); while (h.Vodic == null) yield return null; yield return null; zac = Time.realtimeSinceStartup; h.Spolu.Len = IPAddress.Loopback; h.Menu.Otvor("spolu"); bool zaloz = kto == "zaloz"; Application.targetFrameRate = 60;
            if (zaloz)
            {
                yield return Cakaj(1); yield return Fot("hladanie"); h.Spolu.Zaloz(); yield return Cakaj(1); yield return Fot("caka"); h.DoHry(); yield return Cakaj(4, new Vstup { Plyn = true }); h.Vodic.Svetla = Svetlo.Stretavacie | Svetlo.Majak; Stav();
                for (int i = 0; i < 100 && !h.Spolu.Duchovia.Any(d => d.Vidno); i++) yield return Cakaj(.2f); yield return Cakaj(3); Stav(); yield return Fot("hra"); yield return Cakaj(2.5f, new Vstup { Plyn = true }); Stav(); yield return Fot("jazda"); h.DoMenu(); h.Menu.Otvor("spolu"); yield return Cakaj(1); yield return Fot("menu"); h.DoHry(); yield return Cakaj(9); Stav(); yield return Fot("lano"); yield return Cakaj(3); h.Spolu.Odid(); Pis("odišiel"); yield return Cakaj(1);
            }
            else
            {
                for (int i = 0; i < 100 && h.Spolu.Hry.Count == 0; i++) yield return Cakaj(.1f); yield return Fot("najdena"); if (h.Spolu.Hry.Count == 0) { Pis("nič sa nenašlo"); Application.Quit(); yield break; } Pis($"našla sa hra {h.Spolu.Hry[0].Meno}"); h.Spolu.Pripoj(h.Spolu.Hry[0].Kde); for (int i = 0; i < 100 && h.VMenu; i++) yield return Cakaj(.1f); yield return Cakaj(2); Stav(); yield return Fot("hra");
                yield return Cakaj(5); h.Spolu.Ist(0); yield return Cakaj(1); foreach (var d in h.Spolu.Duchovia) { var a = h.Vodic.Auto; var k = d.Druhy.P - a.VoSvete(a.Ram.P); h.Sledovacia.Otoc(Math.IEEERemainder(Math.Atan2(-k.z, k.x) - h.Sledovacia.Smer, 2 * Math.PI) / -.005, 0); } yield return Cakaj(.5f); Pis($"lano: {h.Zahakuj()}, hráč {h.Vodic.Auto.Lano?.Hrac}"); h.Vodic.Motor.Nastartuj(h.Vodic.Zostava.Motor); yield return Cakaj(3); double l0 = h.Vodic.Auto.DlzkaLana; yield return Cakaj(3, new Vstup { Navijaj = true }); Pis($"lano z {l0:0.0} na {h.Vodic.Auto.DlzkaLana:0.0} m"); Stav(); yield return Fot("lano");
                for (int i = 0; i < 150 && h.Spolu.Bezi; i++) yield return Cakaj(.1f); Stav(); yield return Cakaj(1); yield return Fot("koniec");
            }
            Application.Quit();
        }
    }
}
#endif
