using UnityEditor;
using UnityEngine;

namespace Dolina.Editor
{
    /// Nastavenia importu zvukov: mono, v pamäti rozbalené, aby si ich hra vedela skopírovať.
    public class NahravkyImport : AssetPostprocessor
    {
        public override uint GetVersion() => 2;
        void OnPreprocessAudio() { if (!assetPath.StartsWith("Assets/Dolina/Resources/zvuky/")) return; var a = (AudioImporter)assetImporter; a.forceToMono = true; a.loadInBackground = false; var s = a.defaultSampleSettings; s.loadType = AudioClipLoadType.DecompressOnLoad; s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = .75f; s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate; s.preloadAudioData = true; a.defaultSampleSettings = s; }
    }
}