using Dolina.Zvuk;
using UnityEngine;

namespace Dolina
{
    /// Púšťa zmiešaný zvuk do reproduktora. Je na kamere, lebo tam Unity volá OnAudioFilterRead vždy.
    [RequireComponent(typeof(AudioListener))]
    public class Repro : MonoBehaviour { public volatile Miesac Miesac; void OnAudioFilterRead(float[] d, int kanalov) => Miesac?.Hraj(d, kanalov); }
}