using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Twin;
using SmartGarden.Util;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SmartGarden.Core
{
    public static class ServiceLocator
    {
        public static AppBootstrap App { get; internal set; }
        public static IGardenApi Api => App.Api;
        public static GardenStore Store => App.Store;
    }
    public sealed class AppBootstrap : MonoBehaviour
    {
        public AppConfig Config { get; private set; }
        public IGardenApi Api { get; private set; }
        public GardenStore Store { get; private set; }
        public GardenCache Cache { get; private set; }
        internal Task InitialRoster { get; private set; }
        public CancellationToken Token => session.Token;
        CancellationTokenSource session;
        RealtimeClient realtime;
        MainThreadDispatcher dispatcher;
        public event Action ServicesChanged;
        public event Action<string> Error;
        async void Awake()
        {
            if (ServiceLocator.App != null && ServiceLocator.App != this) { Destroy(gameObject); return; }
            ServiceLocator.App = this; DontDestroyOnLoad(gameObject);
            dispatcher = gameObject.AddComponent<MainThreadDispatcher>();
            Config = ScriptableObject.CreateInstance<AppConfig>(); Config.Load();
            // Restart creates the store synchronously. Show cached plants while the first request runs.
            var startup = Restart();
            if (this != null && SceneManager.GetActiveScene().name == "Bootstrap") SceneManager.LoadScene("Main");
            await startup;
        }
        public async Task Restart()
        {
            bool starting = session == null;
            realtime?.Dispose(); session?.Cancel(); Api?.Dispose(); session?.Dispose();
            session = new CancellationTokenSource(); var ct = session.Token;
            bool firebase = !Config.useMock && FirebaseSettings.IsFirebaseUrl(Config.apiBaseUrl);
            // Firebase keeps one namespace per account: the password is swapped for a refresh token after sign-in.
            Cache = new GardenCache(Config.apiBaseUrl, firebase ? FirebaseSettings.CacheIdentity(Config.apiKey) : Config.apiKey, Config.useMock);
            if (starting) GardenPhotoPath.AssignLegacyOwner(Cache.PhotoNamespace);
            Store = new GardenStore(Cache.PhotoNamespace);
            if (!Config.useMock) Store.ReplacePlants(Cache.Plants());
            if (Config.useMock)
            {
                var mock = new MockGardenApi(); Api = mock;
                mock.Event += Store.Apply; mock.CommandChanged += Store.Apply;
                Store.SetConnection(ConnectionMode.Mock); mock.Start();
            }
            else if (firebase)
            {
                var store = Store; var cloud = new FirebaseGardenApi(Config.apiBaseUrl, Config.apiKey); Api = cloud;
                cloud.Event += store.Apply; cloud.ConnectionChanged += store.ReportRealtimeConnection;
                Store.SetConnection(ConnectionMode.Connecting); cloud.StartStream();
            }
            else
            {
                Api = new HttpGardenApi(Config.apiBaseUrl, Config.apiKey);
                Store.SetConnection(ConnectionMode.Connecting);
                realtime = new RealtimeClient(Api, Store, dispatcher, Config.apiBaseUrl, Config.apiKey, Cache); realtime.Start();
            }
            ServicesChanged?.Invoke();
            if (!Config.useMock) _ = MonitorServiceReadiness(Api, Store, ct);
            InitialRoster = Refresh(ct);
            try { await InitialRoster; if (!ct.IsCancellationRequested) { _ = ReconcileAlerts(Api, Store, ct); if (!Config.useMock) _ = ReconcileRoster(Api, Store, Cache, ct); } } catch (OperationCanceledException) { }
        }
        public async Task Refresh(CancellationToken ct)
        {
            var store = Store; var api = Api; var cache = Cache; var request = store.BeginRefresh(); var result = await api.GetPlants(ct); ct.ThrowIfCancellationRequested();
            // Only retry the read if Firebase has already established the live stream.
            if (api is FirebaseGardenApi && store.IsLive && result.Error?.Code == "NETWORK" && Api == api)
            {
                Debug.LogWarning("Firebase: retrying garden read after network failure.");
                result = await api.GetPlants(ct);
                ct.ThrowIfCancellationRequested();
            }
            if (Store != store || Api != api || Cache != cache) return;
            bool current = store.ApplyRosterResult(request, result.Ok ? result.Value : null, result.Error?.Code == "UNAUTHORIZED");
            if (result.Ok)
            {
                // A newer realtime resync may already own the roster. Cache the store's accepted snapshot.
                if (!current && store.Access != GardenAccess.Verified) return;
                try { cache.Save(store.Plants.ToList()); } catch (System.IO.IOException) { Error?.Invoke("Không lưu được bản ngoại tuyến."); }
                _ = SyncMarkers(api, store, cache, ct);
            }
            else if (current)
            {
                if (api is FirebaseGardenApi) Debug.LogWarning("Firebase: garden read failed (" + result.Error.Code + ").");
                if (Config.useMock) store.SetConnection(ConnectionMode.Offline);
                Error?.Invoke(store.Connection == ConnectionMode.Live ? "Chưa đồng bộ được khu vườn. Hãy thử lại." : result.Error.Message);
            }
        }
        public async Task LoadDetail(string id, CancellationToken ct)
        {
            var api = Api; var store = Store; var to = DateTimeOffset.UtcNow; var request = store.BeginRefresh();
            var profile = store.Plant(id); var device = profile?.DeviceId; var boundAt = profile?.DeviceBoundAt;
            var seriesTask = api.GetReadings(id, to.AddHours(-24), to, "15m", ct);
            var historyTask = api.GetDiagnoses(id, ct); var alertsTask = api.GetAlerts(id, ct);
            await Task.WhenAll(seriesTask, historyTask, alertsTask); ct.ThrowIfCancellationRequested();
            if (Store != store || Api != api || store.Plant(id) == null || store.Plant(id).DeviceId != device || store.Plant(id).DeviceBoundAt != boundAt) return;
            var r = seriesTask.Result; var d = historyTask.Result; var a = alertsTask.Result;
            store.SetDetail(id, r.Ok ? r.Value : null, d.Ok ? d.Value : null, a.Ok ? a.Value : null, request);
            if (!r.Ok || !d.Ok || !a.Ok) Error?.Invoke("Chưa tải đủ lịch sử. Chạm Làm mới để thử lại.");
        }
        public bool ApplyPlantMutation(GardenStore expected, PlantSummary saved, string archived = null)
        {
            if (Store != expected) return false;
            var plants = Store.Plants.Where(p => p.Id != archived && p.Id != saved?.Id).ToList();
            if (saved != null) plants.Add(saved);
            Store.ReplacePlants(plants, Store.BeginRefresh());
            try { Cache.Save(plants); } catch (System.IO.IOException) { Error?.Invoke("Không lưu được bản ngoại tuyến."); }
            return true;
        }
        public Task RefreshAlerts(string id, CancellationToken ct) => RefreshAlerts(Api, Store, id, ct);
        static async Task RefreshAlerts(IGardenApi api, GardenStore store, string id, CancellationToken ct)
        {
            var request = store.BeginRefresh(); var result = await api.GetAlerts(id, ct);
            ct.ThrowIfCancellationRequested();
            if (result.Ok) store.SetAlerts(id, result.Value, request);
        }
        static async Task ReconcileAlerts(IGardenApi api, GardenStore store, CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    foreach (var id in store.Plants.Select(p => p.Id).ToArray())
                    {
                        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        deadline.CancelAfter(TimeSpan.FromSeconds(10));
                        try { await RefreshAlerts(api, store, id, deadline.Token); }
                        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
                    }
                    await Task.Delay(5000, ct);
                }
            }
            catch (OperationCanceledException) { }
        }
        static async Task ReconcileRoster(IGardenApi api, GardenStore store, GardenCache cache, CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    await Task.Delay(5000, ct);
                    var stamp = store.BeginRefresh(); var result = await api.GetPlants(ct); ct.ThrowIfCancellationRequested();
                    if (!store.ApplyRosterResult(stamp, result.Ok ? result.Value : null, result.Error?.Code == "UNAUTHORIZED") || !result.Ok) continue;
                    try { cache.Save(store.Plants.ToList()); } catch (System.IO.IOException) { }
                    _ = SyncMarkers(api, store, cache, ct);
                }
            }
            catch (OperationCanceledException) { }
        }
        static async Task MonitorServiceReadiness(IGardenApi api, GardenStore store, CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    var health = await api.CheckHealth(ct);
                    ct.ThrowIfCancellationRequested();
                    store.ReportServiceReadiness(health.Value?.Status switch
                    {
                        "ok" => ServiceReadiness.Ready,
                        "degraded" => ServiceReadiness.Degraded,
                        _ => ServiceReadiness.Unverified
                    });
                    await Task.Delay(TimeSpan.FromSeconds(30), ct);
                }
            }
            catch (OperationCanceledException) { }
        }

        public async Task<ApiResult<byte[]>> Marker(string id, bool pdf, CancellationToken ct)
        {
            var store = Store; var api = Api; var cache = Cache;
            ct.ThrowIfCancellationRequested();
            var plant = store.Plant(id);
            if (plant == null) return ApiResult<byte[]>.Fail("PLANT_NOT_FOUND", "Cây đã được xóa. Hãy tải lại vườn.");
            var marker = plant.MarkerId;
            if (string.IsNullOrEmpty(marker)) return ApiResult<byte[]>.Fail("MARKER_MISSING", "Cây này chưa có mã chậu.");
            if (MarkerPng.IsMigratedSeed(marker))
            {
                // The existing roster supplies the binding. The bundled revision keeps
                // preview, print and AR consistent before a Live server can be updated.
                if (store.Access == GardenAccess.Rejected)
                    return ApiResult<byte[]>.Fail("UNAUTHORIZED", "Không có quyền truy cập vườn này.");
                var seed = MarkerPng.SeedBytes(marker);
                if (!MarkerPng.HasSignature(seed))
                    return ApiResult<byte[]>.Fail("INVALID_MARKER_PNG", "Ảnh mã chậu không hợp lệ.");
                if (pdf)
                {
                    try { return ApiResult<byte[]>.Success(MarkerPdf.Create(seed, plant.Name, marker, Config.useMock)); }
                    catch (Exception error) when (error is System.IO.InvalidDataException || error is ArgumentException)
                    { return ApiResult<byte[]>.Fail("INVALID_MARKER_PDF", "Không tạo được PDF cho mã chậu này."); }
                }

                var cachedSeed = cache.Marker(marker);
                if (cachedSeed == null || !cachedSeed.SequenceEqual(seed))
                    TrySaveMarker(cache, marker, seed, false);
                return ApiResult<byte[]>.Success(seed);
            }

            var saved = cache.Marker(marker, pdf);
            if (pdf ? saved != null && store.Connection == ConnectionMode.Offline : MarkerPng.IsUsable(saved))
                return ApiResult<byte[]>.Success(saved);
            if (!(api is IPlantManagementApi management)) return ApiResult<byte[]>.Fail("UNAVAILABLE", "Chưa có dịch vụ marker.");
            var result = await management.Marker(id, pdf, ct);
            ct.ThrowIfCancellationRequested();
            if (Store != store || Api != api || Cache != cache || store.Plant(id)?.MarkerId != marker)
                return ApiResult<byte[]>.Fail("SOURCE_CHANGED", "Khu vườn đã đổi. Hãy mở lại mã chậu.");
            if (!result.Ok) return result;
            if (!pdf && !MarkerPng.IsUsable(result.Value))
                return ApiResult<byte[]>.Fail("INVALID_MARKER_PNG", "Ảnh mã chậu không hợp lệ. Hãy thử tải lại.");
            TrySaveMarker(cache, marker, result.Value, pdf);
            return result;
        }
        static void TrySaveMarker(GardenCache cache, string marker, byte[] bytes, bool pdf)
        {
            try { cache.SaveMarker(marker, bytes, pdf); }
            catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException) { }
        }
        static async Task SyncMarkers(IGardenApi api, GardenStore store, GardenCache cache, CancellationToken ct)
        {
            if (!(api is IPlantManagementApi management)) return;
            try
            {
                foreach (var p in store.Plants.ToArray())
                {
                    string marker = p.MarkerId;
                    if (string.IsNullOrEmpty(marker) || MarkerPng.IsMigratedSeed(marker) ||
                        MarkerPng.HasSignature(cache.Marker(marker))) continue;
                    var result = await management.Marker(p.Id, false, ct);
                    ct.ThrowIfCancellationRequested();
                    if (result.Ok && store.Plant(p.Id)?.MarkerId == marker && MarkerPng.IsUsable(result.Value))
                        cache.SaveMarker(marker, result.Value);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception error) when (error is System.IO.IOException || error is UnauthorizedAccessException) { }
        }
        // A request is sent once. Tracking only GETs status after acceptance, including uncertain HTTP outcomes.
        public async Task<ApiResult<PumpAccepted>> Pump(string id, string action, int seconds, CancellationToken ct, PumpBinding expected = null)
        {
            var api = Api; var store = Store; var sessionToken = session.Token;
            var observed = PumpBinding.From(store.Plant(id));
            if (action == "on" && !store.MatchesPumpBinding(id, expected))
                return ApiResult<PumpAccepted>.Fail("PLANT_CHANGED", "Cảm biến của cây đã đổi. Hãy mở lại xác nhận tưới.");
            if (observed == null) return ApiResult<PumpAccepted>.Fail("DEVICE_OFFLINE", "Cây chưa ghép cảm biến.");
            if (action == "on" && (seconds < 1 || seconds > 30))
                return ApiResult<PumpAccepted>.Fail("VALIDATION", "Thời lượng tưới phải từ 1 đến 30 giây.");
            if (action == "on" && !store.TryBeginPump(id)) return ApiResult<PumpAccepted>.Fail("PUMP_BUSY", "Đang tưới hoặc bơm chưa hết thời gian nghỉ.", store.RetryAfter(id));
            if (action == "off" && !store.TryBeginOff(id)) return ApiResult<PumpAccepted>.Fail("PUMP_BUSY", "Đang gửi lệnh dừng cho cây này.");
            ApiResult<PumpAccepted> result;
            // The command request belongs to the session, not a scene. Navigating away cannot
            // abandon an ON that may already have reached the server.
            try
            {
                result = await api.RequestPump(id, action, action == "on" ? seconds : null, sessionToken, expected);
                if (!result.Ok && store.MatchesPumpBinding(id, observed))
                {
                    store.SetPumpError(id, result.Error.Message + (result.Error.RetryAfter.HasValue ? $" Thử lại sau {result.Error.RetryAfter} giây." : ""));
                    if (action == "on")
                    {
                        if (result.Error.RetryAfter.HasValue) store.HoldPump(id, result.Error.RetryAfter.Value);
                        if (result.Error.Code == "NETWORK" || result.Error.Code == "INVALID_RESPONSE" || result.Error.Code == "MQTT_UNAVAILABLE") store.HoldPump(id, 95, uncertain: true);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                if (action == "on" && store.MatchesPumpBinding(id, observed)) store.HoldPump(id, 95, uncertain: true);
                throw;
            }
            finally { if (store.MatchesPumpBinding(id, observed)) store.EndPumpRequest(id, action); }
            if (!result.Ok || sessionToken.IsCancellationRequested || !store.MatchesPumpBinding(id, result.Value?.Binding)) return result;
            var cmd = new CommandStatus { CommandId = result.Value.CommandId, PlantId = id, Action = action, Duration = action == "on" ? seconds : null,
                Status = "sent", RequestedAt = DateTimeOffset.UtcNow, Binding = result.Value.Binding };
            store.Apply(cmd); _ = Track(api, store, cmd, sessionToken);
            return result;
        }
        async Task Track(IGardenApi api, GardenStore store, CommandStatus cmd, CancellationToken ct)
        {
            var deadline = DateTimeOffset.UtcNow.AddSeconds((cmd.Duration ?? 0) + 20);
            try
            {
                while (DateTimeOffset.UtcNow < deadline && store.MatchesPumpBinding(cmd.PlantId, cmd.Binding))
                {
                    var r = await api.GetPumpCommand(cmd.CommandId, ct); ct.ThrowIfCancellationRequested();
                    if (!store.MatchesPumpBinding(cmd.PlantId, cmd.Binding)) return;
                    if (r.Ok && r.Value != null)
                    {
                        store.Apply(r.Value);
                        if (r.Value.Status == "done" && r.Value.DoneAt.HasValue || r.Value.Status == "rejected" || r.Value.Status == "timeout") return;
                    }
                    await Task.Delay(1000, ct);
                }
                if (!store.MatchesPumpBinding(cmd.PlantId, cmd.Binding)) return;
                var timeout = Json.Clone(store.LastCommand(cmd.PlantId)?.CommandId == cmd.CommandId ? store.LastCommand(cmd.PlantId) : cmd); timeout.Status = "timeout"; store.Apply(timeout);
            }
            catch (OperationCanceledException) { }
        }
        void OnDestroy()
        {
            if (ServiceLocator.App != this) return;
            realtime?.Dispose(); session?.Cancel(); Api?.Dispose(); session?.Dispose();
            Destroy(Config); ServiceLocator.App = null;
        }
    }
}
