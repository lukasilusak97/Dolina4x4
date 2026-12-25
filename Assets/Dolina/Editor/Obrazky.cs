using UnityEditor;
using UnityEngine;

namespace Dolina.Editor
{
    /// Nastavenia importu textúr podľa mena súboru, aby ich netreba klikať ručne.
    public class Obrazky : AssetPostprocessor
    {
        public override uint GetVersion() => 4;
        void OnPreprocessTexture()
        {
            bool ikona = assetPath.StartsWith("Assets/Dolina/Resources/ikony/"); if (!ikona && !assetPath.StartsWith("Assets/Dolina/Textury/")) return; var t = (TextureImporter)assetImporter; string m = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            t.textureType = TextureImporterType.Default; t.mipmapEnabled = true; t.sRGBTexture = m is not ("les" or "lakyn"); t.alphaIsTransparency = false; t.npotScale = TextureImporterNPOTScale.None; t.anisoLevel = ikona ? 1 : 4; t.isReadable = false; t.wrapMode = ikona || m is "les" or "trava" or "listie" ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; t.filterMode = ikona ? FilterMode.Bilinear : FilterMode.Trilinear;
            bool vrstvy = m is "povrchy" or "laky" or "lakyn"; if (vrstvy) { t.textureShape = TextureImporterShape.Texture2DArray; var s = new TextureImporterSettings(); t.ReadTextureSettings(s); s.flipbookColumns = m == "povrchy" ? 5 : 4; s.flipbookRows = m == "povrchy" ? 1 : 3; t.SetTextureSettings(s); }
            t.mipMapsPreserveCoverage = m is "les" or "trava" or "listie" or "listy"; t.alphaTestReferenceValue = m == "les" ? .32f : .4f; t.maxTextureSize = 8192;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 8192, format = ikona ? TextureImporterFormat.ASTC_4x4 : m is "povrchy" or "lakyn" or "les" or "listy" or "trava" ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6, compressionQuality = 50 });
        }
    }
}