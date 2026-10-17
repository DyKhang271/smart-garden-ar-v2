using System;
using System.IO;
using System.Linq;
using SmartGarden.Core;
using SmartGarden.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.Editor
{
    public static class BuildVerification
    {
        static readonly string[] Names = { "Bootstrap", "Main", "AR" };
        const string Scenes = "Assets/_Project/Scenes/";
        public static void RecreateAndBuildAndroid()
        {
            VerifyRecreation();
            SceneBuilder.BuildAndroid();
        }
        public static void VerifyRecreation()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
            string backup = Path.GetFullPath("Temp/Phase07SceneRecreationBackup"); Directory.CreateDirectory(backup);
            string assets = Path.GetFullPath(Application.dataPath) + Path.DirectorySeparatorChar;
            foreach (string name in Names)
            {
                string path = Path.GetFullPath(Scenes + name + ".unity");
                if (!path.StartsWith(assets, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Scene outside project Assets.");
                File.Copy(path, Path.Combine(backup, name + ".unity"), true);
                File.Copy(path + ".meta", Path.Combine(backup, name + ".unity.meta"), true);
            }
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                foreach (string name in Names)
                    if (!AssetDatabase.DeleteAsset(Scenes + name + ".unity")) throw new IOException("Cannot delete generated scene " + name);
                SceneBuilder.BuildScenes();
                foreach (string name in Names)
                {
                    var scene = EditorSceneManager.OpenScene(Scenes + name + ".unity");
                    var objects = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToArray();
                    if (objects.Sum(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount) != 0) throw new InvalidOperationException("Missing script in recreated " + name);
                    if (name == "Bootstrap" && UnityEngine.Object.FindFirstObjectByType<AppBootstrap>() == null) throw new InvalidOperationException("Bootstrap missing.");
                    if (name != "Bootstrap" && UnityEngine.Object.FindFirstObjectByType<GardenAppView>() == null) throw new InvalidOperationException("UI missing.");
                    if (name == "Main")
                    {
                        var images = UnityEngine.Object.FindFirstObjectByType<GardenAppView>().GetComponentsInChildren<RawImage>(true);
                        if (images.Length != 5 || images.Any(image => image.texture == null)) throw new InvalidOperationException("Main model textures missing after recreation.");
                        if (UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include).Count(c => c.name == "V3PortraitCamera") != 1) throw new InvalidOperationException("Model camera missing/duplicated.");
                    }
                }
                if (!EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).SequenceEqual(Names.Select(n => Scenes + n + ".unity"))) throw new InvalidOperationException("Unexpected Android build scenes.");
                EditorSceneManager.OpenScene(Scenes + "Main.unity");
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Scenes + "Bootstrap.unity");
                File.WriteAllText(Path.GetFullPath("../evidence/scene-recreation.json"), "{\"result\":\"passed\",\"deleted_and_recreated\":[\"Bootstrap\",\"Main\",\"AR\"],\"missing_scripts\":0,\"main_model_textures\":5,\"model_cameras\":1,\"review_scenes_excluded\":true}\n");
                Debug.Log("SCENE_RECREATION_PASS: deleted/rebuilt all three scenes; scripts, model textures/camera and build list verified.");
            }
            catch
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                foreach (string name in Names)
                {
                    File.Copy(Path.Combine(backup, name + ".unity"), Scenes + name + ".unity", true);
                    File.Copy(Path.Combine(backup, name + ".unity.meta"), Scenes + name + ".unity.meta", true);
                }
                AssetDatabase.Refresh();
                EditorBuildSettings.scenes = Names.Select(n => new EditorBuildSettingsScene(Scenes + n + ".unity", true)).ToArray();
                EditorSceneManager.OpenScene(Scenes + "Main.unity");
                throw;
            }
        }
    }
}
