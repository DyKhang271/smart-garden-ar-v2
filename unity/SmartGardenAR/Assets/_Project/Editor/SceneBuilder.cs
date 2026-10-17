using System;
using System.IO;
using System.Linq;
using SmartGarden.Core;
using SmartGarden.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace SmartGarden.Editor
{
    [InitializeOnLoad]
    public static class SceneBuilder
    {
        const string Root = "Assets/_Project/";
        static SceneBuilder()
        {
            // First import only: materialize editable scene hierarchy for the user's visual review.
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling && !File.Exists(Root + "Scenes/Main.unity")) BuildScenes();
            };
        }
        [MenuItem("SmartGarden/Sync Fixtures")]
        public static void SyncFixtures()
        {
            string source = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../docs/contracts/fixtures"));
            string target = Root + "Resources/Fixtures"; Directory.CreateDirectory(target);
            foreach (string file in Directory.GetFiles(source, "*.json", SearchOption.TopDirectoryOnly))
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            AssetDatabase.Refresh(); Debug.Log("Sync Fixtures: " + Directory.GetFiles(target, "*.json").Length + " valid fixtures; invalid/ excluded.");
        }
        [MenuItem("SmartGarden/Build Scenes")]
        public static void BuildScenes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            SyncFixtures(); Directory.CreateDirectory(Root + "Scenes"); Directory.CreateDirectory(Root + "Settings");
            Configure(); var font = Font();
            var bootstrap = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new GameObject("AppBootstrap").AddComponent<AppBootstrap>();
            EditorSceneManager.SaveScene(bootstrap, Root + "Scenes/Bootstrap.unity");
            CreateUI(false, font); EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), Root + "Scenes/Main.unity");
            CreateUI(true, font); EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), Root + "Scenes/AR.unity");
            EditorBuildSettings.scenes = new[] { "Bootstrap", "Main", "AR" }.Select(n => new EditorBuildSettingsScene(Root + "Scenes/" + n + ".unity", true)).ToArray();
            EditorSceneManager.OpenScene(Root + "Scenes/Main.unity");
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Root + "Scenes/Bootstrap.unity");
            AssetDatabase.SaveAssets(); Debug.Log("SCENES_BUILT: Bootstrap, Main, AR. Ready for visual review.");
        }
        static void CreateUI(bool ar, TMP_FontAsset font)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera", typeof(Camera)); camera.tag = "MainCamera";
            camera.GetComponent<Camera>().backgroundColor = Util.Palette.Paper; camera.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
            var view = new GameObject("GardenAppView").AddComponent<GardenAppView>(); view.arPlaceholder = ar; view.Build(font);
            if (!ar) TwinPrefabBuilder.CreateStage(view);
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }
        static TMP_FontAsset Font()
        {
            string path = Root + "Art/Fonts/NotoSans SDF.asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path); if (existing != null) return existing;
            // TMP bundled shaders/default settings; no external package or executable download.
            string essentials = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            if (!File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset"))
            {
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
                if (package != null) AssetDatabase.ImportPackage(Path.Combine(package.resolvedPath, "Package Resources/TMP Essential Resources.unitypackage"), false);
            }
            var source = AssetDatabase.LoadAssetAtPath<UnityEngine.Font>(Root + "Art/Fonts/NotoSans-Regular.ttf");
            var font = TMP_FontAsset.CreateFontAsset(source, 72, 8, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            font.name = "NotoSans SDF"; AssetDatabase.CreateAsset(font, path);
            foreach (var atlas in font.atlasTextures) { atlas.name = "NotoSans Atlas"; AssetDatabase.AddObjectToAsset(atlas, font); }
            AssetDatabase.AddObjectToAsset(font.material, font);
            font.TryAddCharacters("ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789ÀÁÂÃÈÉÊÌÍÒÓÔÕÙÚĂĐĨŨƠƯẠẢẤẦẨẪẬẮẰẲẴẶẸẺẼẾỀỂỄỆỈỊỌỎỐỒỔỖỘỚỜỞỠỢỤỦỨỪỬỮỰỲỴỶỸàáâãèéêìíòóôõùúăđĩũơưạảấầẩẫậắằẳẵặẹẻẽếềểễệỉịọỏốồổỗộớờởỡợụủứừửữựỳỵỷỹ%°—…·!?:;.,/()-+×›+↻", out string missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning("Font glyph fallback needed: " + missing);
            EditorUtility.SetDirty(font); return font;
        }
        public static void Configure()
        {
            EditorSettings.serializationMode = SerializationMode.ForceText;
            PlayerSettings.companyName = "SmartGarden"; PlayerSettings.productName = "Mầm · Smart Garden v2";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.smartgarden.ar.v2");
            PlayerSettings.bundleVersion = "0.7.0"; PlayerSettings.Android.bundleVersionCode = 7;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.insecureHttpOption = InsecureHttpOption.DevelopmentOnly;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.runInBackground = true; PlayerSettings.defaultScreenWidth = 1080; PlayerSettings.defaultScreenHeight = 1920;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var input = settings.FindProperty("activeInputHandler"); if (input != null) { input.intValue = 1; settings.ApplyModifiedPropertiesWithoutUndo(); }
            string rendererPath = Root + "Settings/GardenRenderer.asset", pipelinePath = Root + "Settings/GardenURP.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null) { renderer = ScriptableObject.CreateInstance<UniversalRendererData>(); AssetDatabase.CreateAsset(renderer, rendererPath); }
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null) { pipeline = UniversalRenderPipelineAsset.Create(renderer); AssetDatabase.CreateAsset(pipeline, pipelinePath); }
            pipeline.msaaSampleCount = 2; pipeline.renderScale = 1;
            // In this 6000.6/URP17.6 render configuration, SRP batching applied the first
            // submaterial color to the entire supplied OBJ. On/off screenshots reproduce it.
            pipeline.useSRPBatcher = false;
            GraphicsSettings.defaultRenderPipeline = pipeline;
            for (int i = 0; i < QualitySettings.names.Length; i++) { QualitySettings.SetQualityLevel(i); QualitySettings.renderPipeline = pipeline; }
            EditorUserBuildSettings.development = true;
        }
        [MenuItem("SmartGarden/Build Android Development APK")]
        public static void BuildAndroid()
        {
            Configure(); AssetDatabase.SaveAssets(); Directory.CreateDirectory("Builds");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = "Builds/SmartGarden-v2-phase07.apk", target = BuildTarget.Android,
                options = BuildOptions.Development
            });
            string evidence = Path.GetFullPath("../evidence"); Directory.CreateDirectory(evidence);
            File.WriteAllText(Path.Combine(evidence, "android-build.json"), JsonUtility.ToJson(new BuildEvidence { result = report.summary.result.ToString(), size = report.summary.totalSize.ToString(), seconds = report.summary.totalTime.TotalSeconds, errors = report.summary.totalErrors, unity = Application.unityVersion }, true));
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Android build failed: " + report.summary.result);
        }
        [Serializable] class BuildEvidence { public string result, size, unity; public double seconds; public int errors; }
    }
}
