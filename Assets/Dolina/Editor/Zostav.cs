using System;
using System.IO;
using System.Linq;
using Dolina.Kreslenie;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dolina.Editor
{
    /// Príprava projektu a kompilácia z príkazového riadka:
    ///   Unity.exe -batchmode -quit -projectPath . -executeMethod Dolina.Editor.Zostav.Android -vystup Build/Dolina4x4.apk -cislo 12
    /// Podpisový kľúč je mimo repozitára, cesta je v premennej DOLINA_PODPIS.
    public static class Zostav
    {
        const string Scena = "Assets/Dolina/Hra.unity", Nast = "Assets/Dolina/Nastavenia";

        [MenuItem("Dolina/Pripraviť projekt")]
        public static void Priprav()
        {
            Directory.CreateDirectory(Nast);
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Nast + "/Kreslenie.asset");
            if (rd == null) { rd = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(rd, Nast + "/Kreslenie.asset"); }
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(Nast + "/URP.asset");
            if (rp == null) { rp = UniversalRenderPipelineAsset.Create(rd); AssetDatabase.CreateAsset(rp, Nast + "/URP.asset"); }
            rp.renderScale = 1f; rp.msaaSampleCount = 2; rp.shadowDistance = 30; rp.mainLightShadowmapResolution = 2048; rp.supportsHDR = false; rp.shadowCascadeCount = 1; rp.useSRPBatcher = true;
            rp.supportsCameraDepthTexture = false; rp.supportsCameraOpaqueTexture = false;
            EditorUtility.SetDirty(rp);
            GraphicsSettings.defaultRenderPipeline = rp;
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = rp; QualitySettings.vSyncCount = 0; QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable; }

            var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]); gs.FindProperty("m_InstancingStripping").intValue = 2; gs.ApplyModifiedPropertiesWithoutUndo(); // materiály vznikajú až v hre, preto sa varianty s dávkami nesmú vyhodiť
            PripravZdroje();

            PlayerSettings.companyName = "Lukas"; PlayerSettings.productName = "Dolina 4x4"; PlayerSettings.colorSpace = ColorSpace.Linear;
            var a = NamedBuildTarget.Android;
            PlayerSettings.SetApplicationIdentifier(a, "sk.dolina.offroad4x4");
            PlayerSettings.SetScriptingBackend(a, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetManagedStrippingLevel(a, ManagedStrippingLevel.Low);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowUnsafeCode = true; PlayerSettings.runInBackground = true;

            var so = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var vstup = so.FindProperty("activeInputHandler"); if (vstup != null) { vstup.intValue = 1; so.ApplyModifiedPropertiesWithoutUndo(); }

            var s = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("Hra").AddComponent<Hra>();
            EditorSceneManager.SaveScene(s, Scena);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scena, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("DOLINA pripravené");
        }

        /// Zapíše do Resources/zdroje.asset odkazy na všetky shadery, textúry a modely.
        static void PripravZdroje()
        {
            const string D = "Assets/Dolina/"; var z = AssetDatabase.LoadAssetAtPath<Zdroje>(D + "Resources/zdroje.asset"); if (z == null) { z = ScriptableObject.CreateInstance<Zdroje>(); AssetDatabase.CreateAsset(z, D + "Resources/zdroje.asset"); }
            Shader S(string m) => AssetDatabase.LoadAssetAtPath<Shader>(D + "Shadery/" + m + ".shader"); z.Teren = S("Teren"); z.Telo = S("Telo"); z.Sklo = S("Sklo"); z.Priroda = S("Priroda"); z.Les = S("Les"); z.Trava = S("Trava"); z.Voda = S("Voda"); z.Obloha = S("Obloha"); z.Horizont = S("Horizont"); z.Castice = S("Castice"); z.Ziara = S("Ziara");
            z.Povrchy = AssetDatabase.LoadAssetAtPath<Texture2DArray>(D + "Textury/povrchy.png"); z.Laky = AssetDatabase.LoadAssetAtPath<Texture2DArray>(D + "Textury/laky.png"); z.LakyN = AssetDatabase.LoadAssetAtPath<Texture2DArray>(D + "Textury/lakyn.png"); z.Obrazky = Directory.GetFiles(D + "Textury", "*.png").OrderBy(f => f, StringComparer.Ordinal).Select(f => AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace('\\', '/'))).Where(o => o != null).ToArray();
            z.Modely = Directory.GetFiles(D + "Modely", "*.dmodel").OrderBy(f => f, StringComparer.Ordinal).Select(f => AssetDatabase.LoadAssetAtPath<GameObject>(f.Replace('\\', '/')).GetComponent<Model>()).ToArray(); EditorUtility.SetDirty(z); Debug.Log($"DOLINA zdroje: obrázkov {z.Obrazky.Length}, modelov {z.Modely.Length}, povrchov {z.Povrchy?.depth}, lakov {z.Laky?.depth}");
        }

        static string Arg(string n, string d) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-" + n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : d; }

        /// Hra pre Windows len na kontrolu: v editore sa nevyhadzujú varianty shaderov, v zostavenej hre áno. Spúšťa ju nastroje/kontrola.ps1.
        public static void Windows()
        {
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.Direct3D11 });
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scena }, locationPathName = "Build/windows/Dolina.exe", target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone, options = BuildOptions.None }); PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, true);
            Debug.Log($"DOLINA kompilácia Windows: {r.summary.result}, chýb {r.summary.totalErrors}, {r.summary.totalSize / 1048576f:0.0} MB"); EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 2);
        }

        [Serializable] class Podpis { public string subor, alias, heslo; }

        public static void Android()
        {
            string von = Arg("vystup", "Build/Dolina4x4.apk"); int cislo = int.Parse(Arg("cislo", "1"));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(von)));
            PlayerSettings.bundleVersion = "0." + cislo; PlayerSettings.Android.bundleVersionCode = cislo;
            string kde = Environment.GetEnvironmentVariable("DOLINA_PODPIS"), js = string.IsNullOrEmpty(kde) ? "" : Path.Combine(kde, "podpis.json");
            if (!File.Exists(js)) { Debug.LogError("DOLINA chýba podpisový kľúč (premenná DOLINA_PODPIS)"); EditorApplication.Exit(3); return; }
            var p = JsonUtility.FromJson<Podpis>(File.ReadAllText(js));
            PlayerSettings.Android.useCustomKeystore = true; PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36; PlayerSettings.Android.forceInternetPermission = true; // od 37 by si miestna sieť pýtala povolenie za behu
            PlayerSettings.Android.keystoreName = Path.Combine(kde, p.subor); PlayerSettings.Android.keystorePass = p.heslo;
            PlayerSettings.Android.keyaliasName = p.alias; PlayerSettings.Android.keyaliasPass = p.heslo;
            EditorUserBuildSettings.buildAppBundle = false;
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scena }, locationPathName = von, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = BuildOptions.None });
            // heslá nesmú ostať v nastaveniach projektu
            PlayerSettings.Android.useCustomKeystore = false; PlayerSettings.Android.keystoreName = ""; PlayerSettings.Android.keyaliasName = "";
            Debug.Log($"DOLINA kompilácia: {r.summary.result}, chýb {r.summary.totalErrors}, {r.summary.totalSize / 1048576f:0.0} MB, {r.summary.totalTime.TotalMinutes:0.0} min");
            if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 2);
        }
    }
}
