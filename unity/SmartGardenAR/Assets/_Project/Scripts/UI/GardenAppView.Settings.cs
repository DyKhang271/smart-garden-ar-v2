using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Core;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Util;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed partial class GardenAppView
    {
        static int nextConnectionEditorSession;
        int connectionEditorSession, settingsRevision;
        bool savingSettings, showSavedConnection;
        CancellationTokenSource settingsProbe;

        void BindSettings()
        {
            C<TMP_InputField>("URLInput").onValueChanged.AddListener(_ => SettingsDraftChanged());
            C<TMP_InputField>("KeyInput").onValueChanged.AddListener(_ => SettingsDraftChanged());
            C<Toggle>("MockToggle").onValueChanged.AddListener(_ => SettingsDraftChanged());
            Bind("TestHealth", () => _ = TestHealth());
            Bind("SaveSettings", () => _ = SaveSettings());
            UpdateSettingsActions();
        }

        void SettingsDraftChanged()
        {
            ResetSettingsFeedback();
            bool draftMock = C<Toggle>("MockToggle").isOn;
            if (app != null && draftMock != app.Config.useMock)
                Text("SettingsResult", "Mở Chỉnh kết nối và lưu để đổi chế độ dữ liệu.");
        }

        void ResetSettingsFeedback()
        {
            ++settingsRevision;
            showSavedConnection = false;
            var probe = settingsProbe;
            settingsProbe = null;
            probe?.Cancel();
            Text("SettingsResult", "");
            UpdateSettingsActions();
        }

        void LeaveSettings()
        {
            CloseConnectionEditor();
            ResetSettingsFeedback();
        }

        void CloseConnectionEditor()
        {
            int session = connectionEditorSession;
            connectionEditorSession = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (session != 0) DismissNativeConnectionEditor(session);
#endif
        }

        void OnEnable()
        {
            if (nodes.ContainsKey("EditConnection")) UpdateSettingsActions();
        }

        void OnDisable()
        {
            CloseConnectionEditor();
            ++settingsRevision;
            var probe = settingsProbe;
            settingsProbe = null;
            probe?.Cancel();
        }

        void UpdateSettingsActions()
        {
            C<Button>("EditConnection").interactable = !savingSettings;
            C<Button>("SaveSettings").interactable = !savingSettings;
            C<Button>("TestHealth").interactable = !savingSettings && settingsProbe == null;
            C<TMP_InputField>("URLInput").interactable = !savingSettings;
            C<TMP_InputField>("KeyInput").interactable = !savingSettings;
            C<Toggle>("MockToggle").interactable = !savingSettings;
        }

        void RenderConnectionStatus()
        {
            Text("ConnectionLabel", ConnectionPresentation.Badge(store));
            Text("ModeNote", app?.Config.useMock == true ? "Đang dùng dữ liệu mẫu" : ConnectionPresentation.Settings(store));
            bool warning = store.Connection == ConnectionMode.Offline || store.Readiness == ServiceReadiness.Degraded;
            C<Graphic>("ConnectionPill").color = warning ? Palette.AmberSurface : Palette.Surface;
            C<TMP_Text>("ConnectionLabel").color = warning ? Palette.Amber : Palette.Green;
            if (page == "Settings" && showSavedConnection)
                Text("SettingsResult", ConnectionPresentation.Saved(store));
        }

        void ShowSettingsResult(string message)
        {
            Text("SettingsResult", message);
            if (!connectionSettingsExpanded || !settingsScroll || !settingsScroll.isActiveAndEnabled) return;
            Canvas.ForceUpdateCanvases();
            settingsScroll.StopMovement();
            settingsScroll.verticalNormalizedPosition = 0;
        }

        bool TrySettingsDraft(bool requireKey, out string address, out string key)
        {
            address = C<TMP_InputField>("URLInput").text.Trim().TrimEnd('/');
            key = C<TMP_InputField>("KeyInput").text.Trim();
            if (!AppConfig.ValidUrl(address))
            {
                ShowSettingsResult("Nhập địa chỉ http:// hoặc https:// hợp lệ, không kèm đường dẫn.");
                return false;
            }
            if (key.Any(character => character < ' ' || character > '~'))
            {
                ShowSettingsResult("Khóa truy cập chứa ký tự không hợp lệ.");
                return false;
            }
            if (requireKey && string.IsNullOrEmpty(key))
            {
                ShowSettingsResult("Nhập khóa truy cập để kiểm tra hoặc kết nối khu vườn.");
                return false;
            }
            return true;
        }

        async Task TestHealth()
        {
            if (page != "Settings" || !connectionSettingsExpanded || savingSettings || settingsProbe != null) return;
            if (!TrySettingsDraft(true, out var address, out var key)) return;
            using var probe = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            probe.CancelAfter(TimeSpan.FromSeconds(6));
            settingsProbe = probe;
            Set("Toast", false);
            UpdateSettingsActions();
            ShowSettingsResult("Đang kiểm tra kết nối…");
            try
            {
                if (FirebaseSettings.IsFirebaseUrl(address))
                {
                    if (!FirebaseSettings.TryParseCredential(key, out _, out _))
                    {
                        ShowSettingsResult("Với Firebase, nhập khóa dạng email:mật khẩu của tài khoản chủ vườn.");
                        return;
                    }
                    using var cloud = new FirebaseGardenApi(address, key);
                    var owner = await cloud.CheckHealth(probe.Token);
                    probe.Token.ThrowIfCancellationRequested();
                    ShowSettingsResult(owner.Ok ? "Đã kết nối Firebase. Tài khoản có quyền chủ vườn." : owner.Error.Message);
                    return;
                }
                using var healthApi = new HttpGardenApi(address, "");
                var health = await healthApi.CheckHealth(probe.Token);
                probe.Token.ThrowIfCancellationRequested();
                if (!health.Ok)
                {
                    ShowSettingsResult(health.Error.Code == "NETWORK"
                        ? "Không nhận được phản hồi. Kiểm tra địa chỉ và mạng."
                        : ConnectionPresentation.Service(ServiceReadiness.Unverified));
                    return;
                }

                var readiness = health.Value.Status == "ok" ? ServiceReadiness.Ready : ServiceReadiness.Degraded;
                using var gardenApi = new HttpGardenApi(address, key);
                var roster = await gardenApi.GetPlants(probe.Token);
                probe.Token.ThrowIfCancellationRequested();
                string access = roster.Ok ? "Khóa truy cập hợp lệ."
                    : roster.Error.Code == "UNAUTHORIZED" ? "Khóa truy cập bị từ chối."
                    : "Chưa xác minh được khóa truy cập.";
                ShowSettingsResult(ConnectionPresentation.Service(readiness) + "\n" + access);
            }
            catch (OperationCanceledException)
            {
                if (this != null && settingsProbe == probe)
                    ShowSettingsResult("Hết thời gian kiểm tra. Vui lòng thử lại.");
            }
            finally
            {
                if (this != null && settingsProbe == probe) { settingsProbe = null; UpdateSettingsActions(); }
            }
        }

        async Task SaveSettings()
        {
            if (app == null || page != "Settings" || savingSettings) return;
            bool mock = C<Toggle>("MockToggle").isOn;
            if (!TrySettingsDraft(!mock, out var address, out var key)) return;
            ResetSettingsFeedback();
            if (app.Config.apiBaseUrl == address && app.Config.apiKey == key && app.Config.useMock == mock)
            {
                ShowSettingsResult("Cấu hình này đã được lưu.");
                return;
            }

            savingSettings = true;
            Set("Toast", false);
            int revision = settingsRevision;
            UpdateSettingsActions();
            ShowSettingsResult("Đang áp dụng cài đặt…");
            try
            {
                app.Config.Save(address, key, mock);
                var restart = app.Restart();
                var source = app.Store;
                await restart;
                if (this == null || !isActiveAndEnabled || page != "Settings" || revision != settingsRevision || app.Store != source) return;
                showSavedConnection = true;
                ShowSettingsResult(ConnectionPresentation.Saved(source));
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (this != null) { savingSettings = false; UpdateSettingsActions(); }
            }
        }
    }
}
