using Dolina.Zvuk;
using UnityEngine;

namespace Dolina
{
    /// Púšťa zmiešaný zvuk do reproduktora. Stále v ňom hrá prázdna slučka a zvuk sa vkladá do nej: bez hrajúceho AudioSource nie je isté, že si zariadenie zvuk vôbec pýta.
    public class Repro : MonoBehaviour
    {
        static AudioClip prazdna; volatile Miesac miesac; AudioSource zdroj; int videne; float ticho;
        /// Zariadenie si zvuk pýta. Keď nie, slučka sa skúša pustiť znova.
        public bool Bezi => ticho < 2;
        public static Repro Novy(Transform rodic, Miesac m)
        {
            if (prazdna == null) { int fs = AudioSettings.outputSampleRate; prazdna = AudioClip.Create("prázdna slučka", fs, 2, fs, false); prazdna.SetData(new float[fs * 2], 0); }
            var o = new GameObject("Zvuk"); o.transform.SetParent(rodic, false); var s = o.AddComponent<AudioSource>(); s.playOnAwake = false; s.clip = prazdna; s.loop = true; s.spatialBlend = 0; s.priority = 0; s.ignoreListenerPause = true; var r = o.AddComponent<Repro>(); r.zdroj = s; r.miesac = m; s.Play(); return r;
        }
        void Update()
        {
            if (miesac == null) return; int v = miesac.Volani; if (v != videne) { videne = v; ticho = 0; return; }
            float pred = ticho; ticho += Mathf.Min(Time.unscaledDeltaTime, .25f); if ((int)ticho > (int)pred) { zdroj.Stop(); zdroj.Play(); }
        }
        void OnAudioFilterRead(float[] d, int kanalov) => miesac?.Hraj(d, kanalov);
    }
}
