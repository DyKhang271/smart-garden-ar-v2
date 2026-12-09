using System;
using System.IO;
using System.Linq;
using System.Reflection;
using easyar;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SmartGarden.Editor
{
    public static class Phase09Build
    {
        const string PrivateAsset = "Assets/_Project/Resources/Phase09LocalLicense.txt";

        [MenuItem("SmartGarden/Build Current Android Release")]
        public static void BuildCurrentRelease()
        {
            var filename = $"Builds/SmartGarden-{PlayerSettings.bundleVersion}-{PlayerSettings.Android.bundleVersionCode}";
            BuildTo(filename + ".apk", filename + ".json", BuildOptions.None);
        }

        public static void Build()
            => BuildTo("Builds/SmartGarden-v2-phase09.apk", "../evidence/phase09-build.json");

        public static void BuildLeafPhoto()
            => BuildTo("Builds/SmartGarden-v2-leaf-photo-20261030.apk", "../evidence/leaf-photo-20261030/build.json");

        public static void BuildLeafPhotoR2()
            => BuildTo("Builds/SmartGarden-v2-leaf-photo-20261030-r2.apk", "../evidence/leaf-photo-20261030/build-r2/build.json");

        public static void BuildFruitPhoto()
            => BuildTo("Builds/SmartGarden-v2-fruit-count-20261102.apk", "../evidence/fruit-count-20261030/build/build.json");

        public static void BuildFieldLens()
            => BuildTo("Builds/SmartGarden-v2-field-lens-20261104.apk", "../evidence/field-lens-build-20261104/build.json");

        public static void BuildLeafFruitRepair()
            => BuildTo("Builds/SmartGarden-v2-leaf-fruit-repair-20261105.apk", "../evidence/leaf-fruit-build-20261105/build.json");

        public static void BuildSelfServicePlants()
            => BuildTo("Builds/SmartGarden-v2-self-service-20261113.apk", "../evidence/selfserve-plants-build-20261113/build.json");

        [MenuItem("SmartGarden/Build Phone Review APK")]
        public static void BuildPhoneReview()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/SmartGardenLauncher.png");
            if (!icon) throw new InvalidOperationException("Smart Garden launcher artwork is missing.");
            var kind = AndroidPlatformIconKind.Adaptive;
            var slots = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (var slot in slots) slot.SetTextures(icon, icon);
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, slots);
            PlayerSettings.bundleVersion = "0.7.9";
            PlayerSettings.Android.bundleVersionCode = 16;
            var priorHttp = PlayerSettings.insecureHttpOption;
            try
            {
                // The phone review build connects to the existing local Smart Garden server.
                PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
                BuildTo("Builds/SmartGarden-v2-leaf-outline-20261203.apk", "../evidence/leaf-outline-20261203/build.json", BuildOptions.None);
            }
            finally
            {
                PlayerSettings.insecureHttpOption = priorHttp;
                AssetDatabase.SaveAssets();
            }
        }

        static void BuildTo(string apkPath, string evidencePath, BuildOptions options = BuildOptions.Development)
        {
            var evidence = new Evidence { unity = Application.unityVersion, result = "Blocked" };
            var path = Path.GetFullPath(evidencePath);
            bool privateAssetCreated = false;
            try
            {
                EasyARRendererSetup.EnsureFeature();
                var settings = AssetDatabase.LoadAssetAtPath<EasyARSettings>("Assets/XR/Settings/EasyAR Settings.asset");
                var privateFile = Path.GetFullPath("../../../resources/private/easyar-license-v2.txt");
                if (!File.Exists(privateFile)) privateFile = Path.GetFullPath("../../../resources/private/easyar-license.txt");
                evidence.privateLicenseSource = Path.GetFileName(privateFile);
                var license = settings ? settings.LicenseKey?.Trim() : null;
                if (string.IsNullOrWhiteSpace(license) && File.Exists(privateFile)) license = File.ReadAllText(privateFile).Trim();
                evidence.licenseConfigured = !string.IsNullOrWhiteSpace(license);
                if (!evidence.licenseConfigured)
                    throw new InvalidOperationException("No local EasyAR license is available; no license content was written to tracked settings.");
                // This is the same version-specific native check used by the embedded
                // SDK's BuildProcessor. Check first so SDK failure dialogs never print
                // even a partial license value into logs.
                var assembly = typeof(EasyARSettings).Assembly;
                var engine = assembly.GetType("easyar.Engine", true);
                var operatingSystem = assembly.GetType("easyar.EngineOperatingSystem", true);
                var check = engine.GetMethod("isLicenseKeyMatched", BindingFlags.Public | BindingFlags.Static);
                evidence.package = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android);
                evidence.variant = SenseLibrary.Variant;
                evidence.androidLicenseMatches = (bool)check.Invoke(null, new object[] { license, evidence.package, evidence.variant, Enum.Parse(operatingSystem, "Android") });
                if (!evidence.androidLicenseMatches)
                    throw new InvalidOperationException("The preserved private EasyAR license does not match the v2 Android package/SDK variant. A matching license is required; package and validation were not changed.");
                if (File.Exists(PrivateAsset))
                {
                    if (File.ReadAllText(PrivateAsset).Trim() != license)
                        throw new InvalidOperationException("An unrelated local license resource already exists; preserve it and resolve before building.");
                    // A terminated editor cannot run finally. Recover only this
                    // exact generated resource after checking its private content.
                    AssetDatabase.DeleteAsset(PrivateAsset);
                    if (File.Exists(PrivateAsset)) File.Delete(PrivateAsset);
                    if (File.Exists(PrivateAsset + ".meta")) File.Delete(PrivateAsset + ".meta");
                }
                privateAssetCreated = true;
                File.WriteAllText(PrivateAsset, license);
                AssetDatabase.ImportAsset(PrivateAsset, ImportAssetOptions.ForceSynchronousImport);
                var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
                var expected = new[] { "Bootstrap", "Main", "AR" }.Select(name => "Assets/_Project/Scenes/" + name + ".unity").ToArray();
                if (!scenes.SequenceEqual(expected)) throw new InvalidOperationException("Unexpected enabled build scenes; refusing to regenerate existing scenes.");
                Directory.CreateDirectory("Builds");
                evidence.result = "Building";
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, JsonUtility.ToJson(evidence, true));
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes, locationPathName = apkPath,
                    target = BuildTarget.Android, options = options
                });
                evidence.result = report.summary.result.ToString(); evidence.errors = report.summary.totalErrors;
                evidence.seconds = report.summary.totalTime.TotalSeconds;
                if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Phase09 Android build failed; inspect Unity build diagnostics.");
            }
            catch (Exception exception) { if (evidence.result == "Building") evidence.result = "Failed"; evidence.reason = exception.Message; throw; }
            finally
            {
                if (privateAssetCreated)
                {
                    AssetDatabase.DeleteAsset(PrivateAsset);
                    if (File.Exists(PrivateAsset)) File.Delete(PrivateAsset);
                    if (File.Exists(PrivateAsset + ".meta")) File.Delete(PrivateAsset + ".meta");
                }
                Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, JsonUtility.ToJson(evidence, true));
            }
        }

        [Serializable] sealed class Evidence
        {
            public string unity, result, reason, package, variant, privateLicenseSource;
            public bool licenseConfigured, androidLicenseMatches;
            public int errors;
            public double seconds;
        }
    }
}
