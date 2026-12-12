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
                Text("SettingsResult", connectionSettingsExpanded ? "Lưu để đổi chế độ" : "Mở Chỉnh kết nối để lưu");
        }

        void ResetSettingsFeedback()
        {
            ++settingsRevision;
            showSavedConnection = false;
            var probe = settingsProbe;
            settingsProbe = null;
            probe?.Cancel();
            C<TMP_Text>("SettingsResult").color = Palette.Muted;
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
            C<Button>("SetupWifi").interactable = !savingSettings;
            C<Button>("SaveSettings").interactable = !savingSettings;
            C<Button>("TestHealth").interactable = !savingSettings && settingsProbe == null;
            Text("TestHealthText", settingsProbe == null ? "Kiểm tra kết nối" : "Đang kiểm tra…");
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

        void ShowSettingsResult(string message, Color? color = null)
        {
            C<TMP_Text>("SettingsResult").color = color ?? Palette.Muted;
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
                ShowSettingsResult("Nhập địa chỉ máy chủ hợp lệ", Palette.Red);
                return false;
            }
            if (key.Any(character => character < ' ' || character > '~'))
            {
                ShowSettingsResult("Khóa chứa ký tự không hợp lệ", Palette.Red);
                return false;
            }
            if (requireKey && string.IsNullOrEmpty(key))
            {
                ShowSettingsResult(FirebaseSettings.IsFirebaseUrl(address)
                    ? "Nhập email:mật khẩu" : "Nhập khóa truy cập", Palette.Red);
                return false;
            }
            return true;
        }

        async Task TestHealth()
        {
            if (page != "Settings" || !connectionSettingsExpanded || savingSettings || settingsProbe != null) return;
            showSavedConnection = false;
            if (!TrySettingsDraft(true, out var address, out var key)) return;
            using var probe = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            probe.CancelAfter(TimeSpan.FromSeconds(6));
            settingsProbe = probe;
            Set("Toast", false);
            UpdateSettingsActions();
            Text("SettingsResult", "");
            try
            {
                if (FirebaseSettings.IsFirebaseUrl(address))
                {
                    if (!FirebaseSettings.TryParseCredential(key, out _, out _))
                    {
                        ShowSettingsResult("Nhập email:mật khẩu", Palette.Red);
                        return;
                    }
                    using var cloud = new FirebaseGardenApi(address, key, persistSession: false);
                    var owner = await cloud.CheckHealth(probe.Token);
                    probe.Token.ThrowIfCancellationRequested();
                    if (owner.Ok) ShowSettingsResult("Kết nối thành công", Palette.Green);
                    else ShowSettingsResult(owner.Error.Code switch
                    {
                        "NETWORK" => "Kiểm tra mạng và địa chỉ",
                        "CONFIG" => "Thiếu cấu hình Firebase",
                        "UNAUTHORIZED" => "Kiểm tra tài khoản chủ vườn",
                        _ => "Chưa kết nối được Firebase"
                    }, Palette.Red);
                    return;
                }
                using var healthApi = new HttpGardenApi(address, "");
                var health = await healthApi.CheckHealth(probe.Token);
                probe.Token.ThrowIfCancellationRequested();
                if (!health.Ok)
                {
                    ShowSettingsResult(health.Error.Code == "NETWORK"
                        ? "Kiểm tra mạng và địa chỉ"
                        : "Chưa xác minh được máy chủ", Palette.Red);
                    return;
                }

                using var gardenApi = new HttpGardenApi(address, key);
                var roster = await gardenApi.GetPlants(probe.Token);
                probe.Token.ThrowIfCancellationRequested();
                if (!roster.Ok)
                    ShowSettingsResult(roster.Error.Code == "UNAUTHORIZED"
                        ? "Khóa bị từ chối" : "Chưa xác minh được khóa", Palette.Red);
                else if (health.Value.Status != "ok")
                    ShowSettingsResult("Khóa hợp lệ · Dịch vụ hạn chế", Palette.Amber);
                else ShowSettingsResult("Kết nối thành công", Palette.Green);
            }
            catch (OperationCanceledException)
            {
                if (this != null && settingsProbe == probe)
                    ShowSettingsResult("Quá thời gian chờ. Thử lại", Palette.Red);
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
