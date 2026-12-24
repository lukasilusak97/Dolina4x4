#if UNITY_STANDALONE && !UNITY_EDITOR
using System;
using System.Collections;
using Dolina.Vozidla;
using UnityEngine;

namespace Dolina
{
    /// Zmeria, či zo zostavenej hry naozaj ide zvuk. Spúšťa ju nastroje/zvuk.ps1: Dolina.exe -zvuk
    public class SkuskaZvuku : MonoBehaviour
    {
        public static void Skus(GameObject o) { if (Array.IndexOf(Environment.GetCommandLineArgs(), "-zvuk") >= 0) o.AddComponent<SkuskaZvuku>(); }
        IEnumerator Meraj(Hra h, string co, float s, Vstup v)
        {
            var kus = new float[1024]; double suma = 0; int n = 0; float naj = 0; int volani = h.Zvuk.Miesac.Volani; for (float t = 0; t < s; t += Time.deltaTime) { h.Umely = v; AudioListener.GetOutputData(kus, 0); foreach (var q in kus) { suma += q * q; n++; naj = Mathf.Max(naj, Mathf.Abs(q)); } yield return null; }
            h.Umely = null; Debug.Log($"SKUSKA zvuk {co}: na výstupe priemer {Math.Sqrt(suma / Math.Max(1, n)):0.0000}, špička {naj:0.000}; zmiešaných blokov {h.Zvuk.Miesac.Volani - volani}, otáčky {h.Zvuk.Otacky:0}, hlasitosť {h.Zvuk.Miesac.Hlasitost}, menu ukazuje: {h.StavZvuku}");
        }
        IEnumerator Start()
        {
            var h = GetComponent<Hra>(); while (h.Vodic == null) yield return null; yield return null; Debug.Log($"SKUSKA zvuk: {AudioSettings.driverCapabilities}, {AudioSettings.outputSampleRate} Hz, zvuk zariadenia {AudioSettings.GetConfiguration().dspBufferSize}"); yield return Meraj(h, "menu", 2, default); h.DoHry(); h.Nastup(h.Park.Stroje[0]); yield return null; yield return null; h.Vodic.Motor.Nastartuj(h.Vodic.Zostava.Motor); yield return Meraj(h, "štart", 3, default); yield return Meraj(h, "voľnobeh", 3, default); yield return Meraj(h, "plyn", 4, new Vstup { Plyn = true }); h.DoMenu(); yield return new WaitForSeconds(1); yield return Meraj(h, "späť v menu", 2, default); h.DoHry(); yield return Meraj(h, "znova v hre", 2, default); Application.Quit();
        }
    }
}
#endif
