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
                var sizesType = assembly.GetType("UnityEditor.GameViewSizes", true);
                var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
                const BindingFlags instanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var activeGroup = sizesType.GetProperty("currentGroupType", instanceFlags).GetValue(singleton);
                var group = sizesType.GetMethod("GetGroup").Invoke(singleton, new[] { activeGroup });
                int count = (int)group.GetType().GetMethod("GetTotalCount").Invoke(group, null);
                int selected = -1;
                for (int i = 0; i < count; i++)
                {
                    var existing = group.GetType().GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
                    if ((int)sizeType.GetProperty("width", instanceFlags).GetValue(existing) == 1080
                        && (int)sizeType.GetProperty("height", instanceFlags).GetValue(existing) == 1920
                        && sizeType.GetProperty("sizeType", instanceFlags).GetValue(existing).Equals(Enum.Parse(modeType, "FixedResolution")))
                    { selected = i; break; }
                }
                if (selected < 0)
                {
                    var size = Activator.CreateInstance(sizeType, Enum.Parse(modeType, "FixedResolution"), 1080, 1920, "Smart Garden Portrait");
                    group.GetType().GetMethod("AddCustomSize").Invoke(group, new[] { size });
                    selected = count;
                }
                var game = EditorWindow.GetWindow(gameType);
                gameType.GetProperty("selectedSizeIndex", instanceFlags).SetValue(game, selected);
                game.maximized = true; game.Focus(); game.Repaint();
                int checks = 0;
                EditorApplication.CallbackFunction verify = null;
                verify = () =>
                {
                    if (!game) return;
                    try
                    {
                        var actual = (Vector2)gameType.GetProperty("targetSize", instanceFlags).GetValue(game);
                        if (actual == new Vector2(1080, 1920)) Debug.Log("INTERACTIVE_PORTRAIT_READY 1080x1920 group=" + activeGroup);
                        else if (++checks < 30) EditorApplication.delayCall += verify;
                        else Debug.LogWarning("Portrait preview not ready; actual Game view is " + actual + ". Select 1080x1920 manually.");
                    }
                    catch (Exception error) { Debug.LogWarning("Cannot verify portrait Game view: " + error.GetType().Name); }
                };
                EditorApplication.delayCall += verify;
            }
            catch (Exception error) { Debug.LogWarning("Select portrait resolution in Game view: " + error.GetType().Name); }
        }
    }
}
