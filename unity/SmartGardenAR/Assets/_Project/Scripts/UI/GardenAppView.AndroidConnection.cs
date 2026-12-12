using System.Globalization;
using Newtonsoft.Json;
using TMPro;
using SmartGarden.Util;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed partial class GardenAppView
    {
        void OpenGardenWifi()
        {
            if (page != "Settings" || savingSettings) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var setup = new AndroidJavaClass("com.smartgarden.ar.v2.GardenWifiSetup");
                setup.CallStatic("open", activity, Palette.IsLight);
            }
            catch (AndroidJavaException) { Toast("Không mở được cài đặt Wi-Fi. Hãy thử lại."); }
#else
            Toast("Mở ứng dụng trên điện thoại Android để đổi Wi-Fi cho ESP32.");
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static int AndroidColor(Color32 c) => unchecked((int)(((uint)c.a << 24) | ((uint)c.r << 16) | ((uint)c.g << 8) | c.b));

        void OpenConnectionEditor()
        {
            if (page != "Settings" || savingSettings) return;
            ResetSettingsFeedback();
            connectionEditorSession = ++nextConnectionEditorSession;
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using var editor = new AndroidJavaClass("com.smartgarden.settings.ConnectionEditor");
            editor.CallStatic("show", activity, gameObject.name, C<TMP_InputField>("URLInput").text,
                C<TMP_InputField>("KeyInput").text, C<Toggle>("MockToggle").isOn, new[] {
                    AndroidColor(Palette.Ink), AndroidColor(Palette.Muted), AndroidColor(Palette.Green), AndroidColor(Palette.OnGreen),
                    AndroidColor(Palette.Surface), AndroidColor(Palette.Raised), AndroidColor(Palette.Recessed), AndroidColor(Palette.Line),
                    AndroidColor(Palette.Red), AndroidColor(Palette.Paper), AndroidColor(Palette.Amber) }, connectionEditorSession);
        }

        static void DismissNativeConnectionEditor(int session)
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            if (activity == null) return;
            using var editor = new AndroidJavaClass("com.smartgarden.settings.ConnectionEditor");
            editor.CallStatic("dismiss", activity, session);
        }
#endif

        [Preserve] public void OnConnectionEditorSave(string payload)
        {
            if (!isActiveAndEnabled || page != "Settings" || savingSettings || connectionEditorSession == 0 || string.IsNullOrEmpty(payload)) return;
            string[] values;
            try { values = JsonConvert.DeserializeObject<string[]>(payload); }
            catch (JsonException) { return; }
            if (values == null || values.Length != 3 || values[0] == null || values[1] == null ||
                !int.TryParse(values[2], NumberStyles.None, CultureInfo.InvariantCulture, out var session) ||
                session != connectionEditorSession) return;

            connectionEditorSession = 0;
            C<TMP_InputField>("URLInput").SetTextWithoutNotify(values[0]);
            C<TMP_InputField>("KeyInput").SetTextWithoutNotify(values[1]);
            _ = SaveSettings();
        }
    }
}
