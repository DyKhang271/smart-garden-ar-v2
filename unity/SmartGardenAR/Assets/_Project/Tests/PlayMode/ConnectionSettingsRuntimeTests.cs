using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.UI;
using SmartGarden.Util;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    public sealed partial class SelfServicePlantsRuntimeTests
    {
        static IEnumerator AwaitUi(Func<bool> ready, string message)
        {
            float deadline = Time.realtimeSinceStartup + 9;
            while (!ready())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), message);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator MainOpensWhileFirstRosterIsStillPending()
        {
            using var server = new SettingsHttpFixture();
            var pending = server.DelayRoster();
            const string url = "sg.v2.url", key = "sg.v2.key";
            bool hadUrl = PlayerPrefs.HasKey(url), hadKey = PlayerPrefs.HasKey(key);
            string oldUrl = PlayerPrefs.GetString(url), oldKey = PlayerPrefs.GetString(key);
            try
            {
                app.Config.Save(server.Address, server.TestKey, false);
                UnityEngine.Object.Destroy(app.gameObject);
                yield return null;
                UnityEngine.SceneManagement.SceneManager.LoadScene("Bootstrap");
                yield return AwaitUi(() => (app = ServiceLocator.App) && server.RosterCalls > 0, "No initial roster request");
                yield return AwaitUi(() => (view = UnityEngine.Object.FindAnyObjectByType<GardenAppView>()) && view.State != null,
                    "Main should not block on network");
                Assert.That(server.RosterCalls, Is.EqualTo(1));
                Assert.That(Node<Button>("TabSettings").isActiveAndEnabled);
                pending.SetResult(true);
                yield return AwaitUi(() => app.Store.Roster == RosterStatus.Synchronized, "Initial roster never reached Main");
            }
            finally
            {
                pending.TrySetResult(true);
                if (hadUrl) PlayerPrefs.SetString(url, oldUrl); else PlayerPrefs.DeleteKey(url);
                if (hadKey) PlayerPrefs.SetString(key, oldKey); else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.SetInt("sg.v2.mock", 1);
                PlayerPrefs.Save();
            }
        }

        IEnumerator OpenConnectionSettings()
        {
            MobileProfile(1080, 1920);
            ClickVisible("TabSettings");
            yield return new WaitForSecondsRealtime(.35f);
            ClickVisible("EditConnection");
            yield return null;
        }

        void SettingsAction(string name)
        {
            Node<ScrollRect>("Settings").verticalNormalizedPosition = 0;
            Canvas.ForceUpdateCanvases();
            MobileHit(name, click: true);
        }

        void AssertSettingsResultVisible()
        {
            Canvas.ForceUpdateCanvases();
            var viewport = Node<ScrollRect>("Settings").viewport;
            var result = Node<RectTransform>("SettingsResult");
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, result);
            Assert.That(result.gameObject.activeInHierarchy, Is.True);
            Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(viewport.rect.yMin - 1));
            Assert.That(bounds.max.y, Is.LessThanOrEqualTo(viewport.rect.yMax + 1));
            Assert.That(Node<RectTransform>("Toast").gameObject.activeInHierarchy, Is.False);
        }

        [UnityTest] public IEnumerator SettingsChecksDraftCredentialsWithoutSavingOrReplacingGarden()
        {
            using var server = new SettingsHttpFixture();
            var originalStore = app.Store;
            var originalApi = app.Api;
            var originalCache = app.Cache;
            var originalIds = originalStore.Plants.Select(plant => plant.Id).ToArray();
            var savedUrl = PlayerPrefs.GetString("sg.v2.url");
            var savedKey = PlayerPrefs.GetString("sg.v2.key");
            var savedMock = PlayerPrefs.GetInt("sg.v2.mock");

            yield return OpenConnectionSettings();
            var address = Node<TMP_InputField>("URLInput");
            var key = Node<TMP_InputField>("KeyInput");
            var result = Node<TMP_Text>("SettingsResult");
            address.text = server.Address + "/invalid";
            key.text = "";
            SettingsAction("TestHealth");
            Assert.That(result.text, Is.EqualTo("Nhập địa chỉ máy chủ hợp lệ"));
            address.text = server.Address + "/";
            SettingsAction("TestHealth");
            Assert.That(result.text, Does.Contain("Nhập khóa"));
            Assert.That(server.HealthCalls, Is.Zero);
            Assert.That(server.RosterCalls, Is.Zero);

            key.text = "rejected-" + Guid.NewGuid().ToString("N");
            SettingsAction("TestHealth");
            yield return AwaitUi(() => result.text.Contains("bị từ chối"), "HTTP health succeeded and the garden rejected the draft key.");
            Assert.That(result.text, Is.EqualTo("Khóa bị từ chối"));
            Assert.That(result.color, Is.EqualTo(Palette.Red));
            MobileCapture("settings-check-rejected");
            Assert.That(server.HealthCalls, Is.EqualTo(1));
            Assert.That(server.RosterCalls, Is.EqualTo(1));

            server.DegradedHealth = true;
            key.text = " " + server.TestKey + " ";
            SettingsAction("TestHealth");
            yield return AwaitUi(() => result.text.Contains("Khóa hợp lệ"), "An empty authenticated roster is a valid response.");
            Assert.That(result.text, Is.EqualTo("Khóa hợp lệ · Dịch vụ hạn chế"));
            Assert.That(result.color, Is.EqualTo(Palette.Amber));
            Assert.That(server.HealthCalls, Is.EqualTo(2));
            Assert.That(server.RosterCalls, Is.EqualTo(2));
            Assert.That(server.HealthWithKey, Is.Zero);
            AssertSettingsResultVisible();
            Assert.That(Node<TMP_Text>("ModeNote").text, Is.EqualTo("Đang dùng dữ liệu mẫu"),
                "Testing draft credentials does not change the active data source shown in Settings.");
            MobileCapture("settings-draft-degraded-authenticated-empty-1080x1920");

            server.DegradedHealth = false;
            server.MalformedRoster = true;
            SettingsAction("TestHealth");
            yield return AwaitUi(() => result.text.Contains("Chưa xác minh"), "A null response is invalid even when the server returns HTTP 200.");
            server.MalformedRoster = false;

            var oldProbe = server.DelayHealth();
            SettingsAction("TestHealth");
            yield return AwaitUi(() => server.HealthCalls == 4, "The old request reached the health endpoint.");
            Assert.That(Node<TMP_Text>("TestHealthText").text, Is.EqualTo("Đang kiểm tra…"));
            Assert.That(result.text, Is.Empty);
            Assert.That(Node<Button>("TestHealth").interactable, Is.False);
            Node<ScrollRect>("Settings").verticalNormalizedPosition = 1;
            ClickVisible("EditConnection");
            yield return null;
            oldProbe.SetResult(true);
            yield return null;
            Assert.That(result.text, Is.Empty, "A closed editor cannot display its old result.");
            ClickVisible("EditConnection");
            yield return null;
            SettingsAction("TestHealth");
            yield return AwaitUi(() => result.text == "Kết nối thành công", "The reopened editor owns its own test result.");
            Assert.That(Node<TMP_Text>("TestHealthText").text, Is.EqualTo("Kiểm tra kết nối"));
            Assert.That(result.color, Is.EqualTo(Palette.Green));
            AssertSettingsResultVisible();
            MobileCapture("settings-check-success");
            Assert.That(server.RosterCalls, Is.EqualTo(4), "The canceled test never authenticated the stale draft.");

            Assert.That(app.Store, Is.SameAs(originalStore));
            Assert.That(app.Api, Is.SameAs(originalApi));
            Assert.That(app.Cache, Is.SameAs(originalCache));
            Assert.That(originalStore.Plants.Select(plant => plant.Id), Is.EqualTo(originalIds));
            Assert.That(PlayerPrefs.GetString("sg.v2.url") == savedUrl && PlayerPrefs.GetString("sg.v2.key") == savedKey &&
                PlayerPrefs.GetInt("sg.v2.mock") == savedMock, Is.True, "Testing must preserve all saved settings.");
            Assert.That(server.OtherMethods, Is.Zero);
        }

        [UnityTest] public IEnumerator SettingsSaveFencesNativeCallbacksAndAppliesOfflineAndEmptyLiveRosters()
        {
            using var server = new SettingsHttpFixture();
            const string urlPref = "sg.v2.url", keyPref = "sg.v2.key", mockPref = "sg.v2.mock";
            bool hadUrl = PlayerPrefs.HasKey(urlPref), hadKey = PlayerPrefs.HasKey(keyPref), hadMode = PlayerPrefs.HasKey(mockPref);
            string previousUrl = PlayerPrefs.GetString(urlPref), previousKey = PlayerPrefs.GetString(keyPref);
            int previousMode = PlayerPrefs.GetInt(mockPref);
            string rejectedKey = "rejected-" + Guid.NewGuid().ToString("N");
            var failedCache = new GardenCache(server.Address, rejectedKey, false);
            var emptyCache = new GardenCache(server.Address, server.TestKey, false);
            const int dismissedSession = 12001, acceptedSession = 12002;
            int restarts = 0;
            void OnRestart() => restarts++;
            app.ServicesChanged += OnRestart;
            try
            {
                failedCache.Save(new List<PlantSummary> { Plant(3, "Bản ngoại tuyến") });
                emptyCache.Save(new List<PlantSummary> { Plant(3, "Cây cũ trong bộ nhớ đệm") });
                var delayedRoster = new TaskCompletionSource<ApiResult<List<PlantSummary>>>();
                var olderStore = app.Store;
                api.NextPlants = delayedRoster.Task;
                var oldRefresh = app.Refresh(CancellationToken.None);

                yield return OpenConnectionSettings();
                Node<Toggle>("MockToggle").isOn = false;
                Node<TMP_InputField>("URLInput").text = server.Address;
                Node<TMP_InputField>("KeyInput").text = rejectedKey;
                var blockedSave = server.DelayRoster();
                SettingsAction("SaveSettings");
                yield return AwaitUi(() => server.RosterCalls == 1, "Saving must perform the active authenticated roster GET.");
                SettingsAction("SaveSettings");
                Assert.That(restarts, Is.EqualTo(1), "A repeated touch may not trigger a second restart.");
                blockedSave.SetResult(true);
                var result = Node<TMP_Text>("SettingsResult");
                yield return AwaitUi(() => result.text.Contains("Chưa kết nối"), "An unauthorized save must remain visibly disconnected.");
                Assert.That(app.Store.Connection, Is.EqualTo(ConnectionMode.Offline));
                Assert.That(app.Store.Access, Is.EqualTo(GardenAccess.Rejected));
                Assert.That(Node<TMP_Text>("ModeNote").text, Does.Contain("Khóa bị từ chối"));
                Assert.That(app.Store.Plants.Select(plant => plant.Id), Is.EqualTo(new[] { "plant-03" }));
                Assert.That(PlayerPrefs.GetString(keyPref) == rejectedKey, Is.True, "The explicit offline save should persist the submitted draft.");
                AssertSettingsResultVisible();
                MobileCapture("settings-offline-save-1080x1920");

                Set(view, "connectionEditorSession", dismissedSession);
                ClickVisible("TabGarden");
                view.OnConnectionEditorSave(Json.Write(new[] { server.Address, server.TestKey, dismissedSession.ToString() }));
                Assert.That(restarts, Is.EqualTo(1), "A native callback after leaving Settings cannot restart the active garden.");
                ClickVisible("TabSettings");
                yield return new WaitForSecondsRealtime(.35f);
                Set(view, "connectionEditorSession", acceptedSession);
                view.OnConnectionEditorSave(Json.Write(new[] { server.Address, rejectedKey, dismissedSession.ToString() }));
                view.OnConnectionEditorSave("invalid payload");
                view.OnConnectionEditorSave(null);
                Assert.That(restarts, Is.EqualTo(1), "A callback from another session or malformed data is ignored.");

                server.DegradedHealth = true;
                var fresh = Json.Write(new[] { server.Address, server.TestKey, acceptedSession.ToString() });
                view.OnConnectionEditorSave(fresh);
                view.OnConnectionEditorSave(fresh);
                Assert.That(restarts, Is.EqualTo(2), "The current native session can save exactly once.");
                yield return AwaitUi(() => app.Store.Plants.Count() == 0 &&
                    app.Store.Connection == ConnectionMode.Polling && app.Store.Readiness == ServiceReadiness.Degraded &&
                    result.text.StartsWith("Đã lưu."),
                    "An authenticated empty garden replaces the cache while service readiness remains independent.");
                Assert.That(app.Store.Access, Is.EqualTo(GardenAccess.Verified));
                Assert.That(Node<TMP_Text>("ConnectionLabel").text, Is.EqualTo("Kết nối hạn chế"));
                Assert.That(Node<TMP_Text>("ModeNote").text, Does.Contain("Đã kết nối").And.Contain("Khóa hợp lệ")
                    .And.Contain("Máy chủ đang gặp sự cố").And.Not.Contain("sẵn sàng"));
                Assert.That(result.text, Does.Contain("Đã kết nối").And.Contain("Máy chủ đang gặp sự cố")
                    .And.Not.Contain("Đang kết nối").And.Not.Contain("Chưa kết nối"));
                MobileCapture("settings-saved-degraded-authenticated-empty-1080x1920");
                Assert.That(app.Config.useMock, Is.False);
                Assert.That(PlayerPrefs.GetString(keyPref) == server.TestKey, Is.True, "The matching native callback must persist the submitted draft.");
                Assert.That(app.Cache.Plants(), Is.Empty);
                delayedRoster.SetResult(ApiResult<List<PlantSummary>>.Success(new List<PlantSummary> { Plant(39) }));
                yield return Await(oldRefresh);
                Assert.That(app.Store.Plants, Is.Empty);
                Assert.That(olderStore.Plant("plant-39"), Is.Null, "Late data from the replaced garden must be ignored.");

                server.RosterStatus = 503;
                yield return Await(app.Refresh(app.Token));
                Assert.That(app.Store.Connection, Is.EqualTo(ConnectionMode.Offline));
                Assert.That(Node<TMP_Text>("ConnectionLabel").text, Is.EqualTo("Mất kết nối"));
                Assert.That(result.text, Does.Contain("Chưa kết nối").And.Contain("Máy chủ đang gặp sự cố"));

                var calls = server.RosterCalls;
                var oldFailure = server.DelayRoster();
                var slowRefresh = app.Refresh(app.Token);
                yield return AwaitUi(() => server.RosterCalls > calls, "The older failed refresh started.");
                server.RosterStatus = 200;
                yield return Await(app.Refresh(app.Token));
                oldFailure.SetResult(true);
                yield return Await(slowRefresh);
                Assert.That(app.Store.Connection, Is.EqualTo(ConnectionMode.Polling),
                    "A late failed request cannot overwrite a newer authenticated sync.");
                Assert.That(result.text, Does.Contain("Đã kết nối").And.Not.Contain("Chưa kết nối"));
                Assert.That(server.HealthWithKey, Is.Zero);
                Assert.That(server.OtherMethods, Is.Zero);
            }
            finally
            {
                app.ServicesChanged -= OnRestart;
                if (hadUrl) PlayerPrefs.SetString(urlPref, previousUrl); else PlayerPrefs.DeleteKey(urlPref);
                if (hadKey) PlayerPrefs.SetString(keyPref, previousKey); else PlayerPrefs.DeleteKey(keyPref);
                if (hadMode) PlayerPrefs.SetInt(mockPref, previousMode); else PlayerPrefs.DeleteKey(mockPref);
                PlayerPrefs.Save();
                foreach (var cache in new[] { failedCache, emptyCache })
                {
                    var path = Field<string>(cache, "root");
                    if (Directory.Exists(path)) Directory.Delete(path, true);
                }
            }
        }

        [Test] public void ConnectionCombinesLiveChannelAndAuthenticatedRosterResults()
        {
            var source = new GardenStore();

            Call(source, "ReportRealtimeConnection", true);
            Assert.That(source.Connection, Is.EqualTo(ConnectionMode.Live));
            Call(source, "ApplyRosterResult", source.BeginRefresh(), null, false);
            Assert.That(source.Connection, Is.EqualTo(ConnectionMode.Live));
            Assert.That(source.RosterSyncFailed, Is.True);

            Call(source, "ApplyRosterResult", source.BeginRefresh(), null, true);
            Assert.That(source.Connection, Is.EqualTo(ConnectionMode.Offline));
            Assert.That(source.Access, Is.EqualTo(GardenAccess.Rejected));

            Call(source, "ApplyRosterResult", source.BeginRefresh(), new List<PlantSummary>(), false);
            Assert.That(source.Connection, Is.EqualTo(ConnectionMode.Live));
            Assert.That(source.Access, Is.EqualTo(GardenAccess.Verified));
            Call(source, "ReportRealtimeConnection", false);
            Assert.That(source.Connection, Is.EqualTo(ConnectionMode.Polling));

            Call(source, "ApplyRosterResult", source.BeginRefresh(), null, false);
            Assert.That(source.Connection, Is.EqualTo(ConnectionMode.Offline));
        }

        [UnityTest] public IEnumerator GardenDetailsKeepIdentityAcrossTouchesAndRemoteRemoval()
        {
            var first = Plant(1, "Cây trước");
            var second = Plant(2, "Cây đang xem");
            first.DeviceId = "fixture-sensor-a";
            second.DeviceId = "fixture-sensor-b";
            store.ReplacePlants(new List<PlantSummary> { first, second });

            MobileProfile(1080, 1920);
            ClickVisible("TabGarden");
            yield return new WaitForSecondsRealtime(.35f);
            Node<ScrollRect>("Garden").verticalNormalizedPosition = 0;
            yield return null;

            var oldAlerts = new TaskCompletionSource<ApiResult<List<Alert>>>();
            api.NextAlerts = oldAlerts.Task;
            ClickVisible("MapPlant" + first.Id);
            yield return AwaitUi(() => api.NextAlerts == null, "The first plant begins loading history.");
            ClickVisible("TabGarden");
            yield return new WaitForSecondsRealtime(.35f);
            Node<ScrollRect>("Garden").verticalNormalizedPosition = 0;
            yield return null;

            api.NextAlerts = Task.FromResult(ApiResult<List<Alert>>.Success(new List<Alert> {
                new Alert { Kind = "heat", Message = "Cảnh báo riêng cây thứ hai", CreatedAt = DateTimeOffset.UtcNow }
            }));
            ClickVisible("MapPlant" + second.Id);
            yield return AwaitUi(() => Node<TMP_Text>("AlertsText").text.Contains("riêng cây thứ hai"), "The second plant renders its own history.");
            oldAlerts.SetResult(ApiResult<List<Alert>>.Success(new List<Alert> {
                new Alert { Kind = "soil_dry", Message = "Cảnh báo đến muộn của cây đầu", CreatedAt = DateTimeOffset.UtcNow }
            }));
            yield return null;
            Assert.That(view.SelectedPlant, Is.EqualTo(second.Id));
            Assert.That(Node<TMP_Text>("AlertsText").text, Does.Not.Contain("đến muộn"));

            Node<ScrollRect>("Detail").verticalNormalizedPosition = 0;
            ClickVisible("PlantActionsToggle");
            yield return null;
            Node<ScrollRect>("Detail").verticalNormalizedPosition = 0;
            ClickVisible("DeletePlant");
            yield return null;
            Assert.That(Node<RectTransform>("Modal").gameObject.activeInHierarchy, Is.True);
            var tab = Node<RectTransform>("TabGarden");
            var point = mobileCamera.WorldToScreenPoint(tab.TransformPoint(tab.rect.center));
            var touch = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(touch, hits);
            Assert.That(hits, Is.Not.Empty, "The dialog overlay must catch touches outside its card.");
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.Not.EqualTo(tab.gameObject));
            Call(view, "HandleMainBack");
            Assert.That(Node<RectTransform>("Modal").gameObject.activeInHierarchy, Is.False);
            Assert.That(view.CurrentPage, Is.EqualTo("Detail"));

            store.ReplacePlants(new List<PlantSummary> { first });
            Assert.That(view.SelectedPlant, Is.EqualTo(first.Id));
            Assert.That(Node<TMP_Text>("DetailTitle").text, Is.EqualTo(first.Name));
            Assert.That(Node<TMP_Text>("AlertsText").text, Does.Not.Contain("riêng cây thứ hai"));
            store.ReplacePlants(new List<PlantSummary>());
            Assert.That(view.SelectedPlant, Is.Null);
            Assert.That(Node<RectTransform>("DetailPlantEmpty").gameObject.activeInHierarchy, Is.True);
            store.ReplacePlants(new List<PlantSummary> { second });
            Assert.That(view.SelectedPlant, Is.EqualTo(second.Id), "The first plant added after an empty roster becomes selectable.");
        }

        sealed class SettingsHttpFixture : IDisposable
        {
            readonly TcpListener listener;
            TaskCompletionSource<bool> delayedHealth, delayedRoster;
            int healthCalls, healthWithKey, rosterCalls, otherMethods;
            public volatile bool MalformedRoster, DegradedHealth;
            public volatile int RosterStatus = 200;
            public string Address { get; }
            public string TestKey { get; } = "fixture-" + Guid.NewGuid().ToString("N");
            public int HealthCalls => Volatile.Read(ref healthCalls);
            public int HealthWithKey => Volatile.Read(ref healthWithKey);
            public int RosterCalls => Volatile.Read(ref rosterCalls);
            public int OtherMethods => Volatile.Read(ref otherMethods);

            public SettingsHttpFixture()
            {
                listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                Address = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;
                _ = Task.Run(Accept);
            }

            public TaskCompletionSource<bool> DelayHealth() => delayedHealth = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            public TaskCompletionSource<bool> DelayRoster() => delayedRoster = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            async Task Accept()
            {
                try { for (;;) _ = Respond(await listener.AcceptTcpClientAsync().ConfigureAwait(false)); }
                catch (SocketException) { }
                catch (ObjectDisposedException) { }
            }

            async Task Respond(TcpClient client)
            {
                using (client)
                {
                    try
                    {
                        var stream = client.GetStream();
                        using var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, true);
                        string request = await reader.ReadLineAsync().ConfigureAwait(false);
                        if (string.IsNullOrEmpty(request)) return;
                        string key = null;
                        for (string line; !string.IsNullOrEmpty(line = await reader.ReadLineAsync().ConfigureAwait(false));)
                            if (line.StartsWith("X-API-Key:", StringComparison.OrdinalIgnoreCase)) key = line.Substring(10).Trim();
                        var route = request.Split(' ');
                        int status = 404;
                        string content = "{}";
                        if (route[0] != "GET") Interlocked.Increment(ref otherMethods);
                        else if (route[1] == "/health")
                        {
                            if (key != null) Interlocked.Increment(ref healthWithKey);
                            var delay = Interlocked.Exchange(ref delayedHealth, null);
                            Interlocked.Increment(ref healthCalls);
                            if (delay != null) await delay.Task.ConfigureAwait(false);
                            status = 200;
                            content = DegradedHealth
                                ? "{\"status\":\"degraded\",\"db\":\"connected\",\"mqtt\":\"disconnected\"}"
                                : "{\"status\":\"ok\",\"db\":\"connected\",\"mqtt\":\"connected\"}";
                        }
                        else if (route[1] == "/api/v1/plants")
                        {
                            var delay = Interlocked.Exchange(ref delayedRoster, null);
                            status = key == TestKey ? RosterStatus : 401;
                            Interlocked.Increment(ref rosterCalls);
                            if (delay != null) await delay.Task.ConfigureAwait(false);
                            content = status == 200 ? (MalformedRoster ? "null" : "[]") : "{}";
                        }
                        var payload = Encoding.ASCII.GetBytes(content);
                        var headers = Encoding.ASCII.GetBytes($"HTTP/1.1 {status} Fixture\r\nContent-Type: application/json\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n");
                        await stream.WriteAsync(headers, 0, headers.Length).ConfigureAwait(false);
                        await stream.WriteAsync(payload, 0, payload.Length).ConfigureAwait(false);
                    }
                    catch (IOException) { }
                    catch (ObjectDisposedException) { }
                }
            }

            public void Dispose()
            {
                listener.Stop();
                Interlocked.Exchange(ref delayedHealth, null)?.TrySetResult(false);
                Interlocked.Exchange(ref delayedRoster, null)?.TrySetResult(false);
            }
        }
    }
}
