using System;
using System.IO;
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
            rp.renderScale = 1f; rp.msaaSampleCount = 2; rp.shadowDistance = 60; rp.supportsHDR = false; rp.shadowCascadeCount = 1; rp.useSRPBatcher = true;
            rp.supportsCameraDepthTexture = false; rp.supportsCameraOpaqueTexture = false;
            EditorUtility.SetDirty(rp);
            GraphicsSettings.defaultRenderPipeline = rp;
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i, false); QualitySettings.renderPipeline = rp; QualitySettings.vSyncCount = 0; QualitySettings.anisotropicFiltering = AnisotropicFiltering.Enable; }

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

        static string Arg(string n, string d) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, "-" + n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : d; }

        [Serializable] class Podpis { public string subor, alias, heslo; }

        public static void Android()
        {
            string von = Arg("vystup", "Build/Dolina4x4.apk"); int cislo = int.Parse(Arg("cislo", "1"));
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(von)));
            PlayerSettings.bundleVersion = "0." + cislo; PlayerSettings.Android.bundleVersionCode = cislo;
            string kde = Environment.GetEnvironmentVariable("DOLINA_PODPIS"), js = string.IsNullOrEmpty(kde) ? "" : Path.Combine(kde, "podpis.json");
            if (!File.Exists(js)) { Debug.LogError("DOLINA chýba podpisový kľúč (premenná DOLINA_PODPIS)"); EditorApplication.Exit(3); return; }
            var p = JsonUtility.FromJson<Podpis>(File.ReadAllText(js));
            PlayerSettings.Android.useCustomKeystore = true;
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
