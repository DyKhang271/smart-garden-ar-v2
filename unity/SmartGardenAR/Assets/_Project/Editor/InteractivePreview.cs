using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SmartGarden.Editor
{
    public static class InteractivePreview
    {
        [MenuItem("SmartGarden/Open Interactive Preview")]
        public static void Open()
        {
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity");
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Project/Scenes/Bootstrap.unity");
            ConfigurePortrait();
            EditorApplication.isPlaying = true;
        }
        public static void ConfigurePortrait()
        {
            EditorApplication.ExecuteMenuItem("Window/General/Game");
            try
            {
                // Unity has no public GameView resolution API. Reflection is isolated here,
                // checked against this installed Editor; failure leaves manual resolution selection.
                var assembly = typeof(EditorWindow).Assembly;
                var gameType = assembly.GetType("UnityEditor.GameView", true);
                var sizeType = assembly.GetType("UnityEditor.GameViewSize", true);
                var modeType = assembly.GetType("UnityEditor.GameViewSizeType", true);
                var groupType = assembly.GetType("UnityEditor.GameViewSizeGroupType", true);
                var sizesType = assembly.GetType("UnityEditor.GameViewSizes", true);
                var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
                var group = sizesType.GetMethod("GetGroup").Invoke(singleton, new[] { Enum.Parse(groupType, "Standalone") });
                var size = Activator.CreateInstance(sizeType, Enum.Parse(modeType, "FixedResolution"), 1080, 1920, "Smart Garden Portrait");
                group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { size });
                int count = (int)group.GetType().GetMethod("GetTotalCount").Invoke(group, null);
                var game = EditorWindow.GetWindow(gameType);
                gameType.GetProperty("selectedSizeIndex", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(game, count - 1);
                game.maximized = true; game.Focus(); Debug.Log("INTERACTIVE_PORTRAIT_READY 1080x1920");
            }
            catch (Exception error) { Debug.LogWarning("Select portrait resolution in Game view: " + error.GetType().Name); }
        }
    }
}
