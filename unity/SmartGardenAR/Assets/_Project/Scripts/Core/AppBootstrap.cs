using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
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
            await Restart();
            if (this != null && SceneManager.GetActiveScene().name == "Bootstrap") SceneManager.LoadScene("Main");
        }
        public async Task Restart()
        {
            realtime?.Dispose(); session?.Cancel(); Api?.Dispose(); session?.Dispose();
            session = new CancellationTokenSource(); var ct = session.Token;
            Store = new GardenStore();
            if (Config.useMock)
            {
                var mock = new MockGardenApi(); Api = mock;
                mock.Event += Store.Apply; mock.CommandChanged += Store.Apply;
                Store.SetConnection(ConnectionMode.Mock); mock.Start();
            }
            else
            {
                Api = new HttpGardenApi(Config.apiBaseUrl, Config.apiKey);
                Store.SetConnection(ConnectionMode.Connecting);
                realtime = new RealtimeClient(Api, Store, dispatcher, Config.apiBaseUrl, Config.apiKey); realtime.Start();
            }
            ServicesChanged?.Invoke();
            try { await Refresh(ct); } catch (OperationCanceledException) { }
        }
        public async Task Refresh(CancellationToken ct)
        {
            var store = Store; var result = await Api.GetPlants(ct); ct.ThrowIfCancellationRequested();
            if (result.Ok) store.ReplacePlants(result.Value);
            else { store.SetConnection(ConnectionMode.Offline); Error?.Invoke(result.Error.Message); }
        }
        public async Task LoadDetail(string id, CancellationToken ct)
        {
            var api = Api; var store = Store; var to = DateTimeOffset.UtcNow;
            var seriesTask = api.GetReadings(id, to.AddHours(-24), to, "15m", ct);
            var historyTask = api.GetDiagnoses(id, ct); var alertsTask = api.GetAlerts(id, ct);
            await Task.WhenAll(seriesTask, historyTask, alertsTask); ct.ThrowIfCancellationRequested();
            var r = seriesTask.Result; var d = historyTask.Result; var a = alertsTask.Result;
            store.SetDetail(id, r.Ok ? r.Value : null, d.Ok ? d.Value : null, a.Ok ? a.Value : null);
            if (!r.Ok || !d.Ok || !a.Ok) Error?.Invoke("Chưa tải đủ lịch sử. Chạm Làm mới để thử lại.");
        }
        // A request is sent once. Tracking only GETs status after acceptance, including uncertain HTTP outcomes.
        public async Task<ApiResult<PumpAccepted>> Pump(string id, string action, int seconds, CancellationToken ct)
        {
            var api = Api; var store = Store;
            if (action == "on" && !store.TryBeginPump(id)) return ApiResult<PumpAccepted>.Fail("PUMP_BUSY", "Đang tưới hoặc bơm chưa hết thời gian nghỉ.", store.RetryAfter(id));
            if (action == "off" && !store.TryBeginOff(id)) return ApiResult<PumpAccepted>.Fail("PUMP_BUSY", "Đang gửi lệnh dừng cho cây này.");
            ApiResult<PumpAccepted> result;
            // The command request belongs to the session, not a scene. Navigating away cannot
            // abandon an ON that may already have reached the server.
            try
            {
                result = await api.RequestPump(id, action, action == "on" ? seconds : null, session.Token);
                if (!result.Ok) store.SetPumpError(id, result.Error.Message + (result.Error.RetryAfter.HasValue ? $" Thử lại sau {result.Error.RetryAfter} giây." : ""));
                if (action == "on" && !result.Ok)
                {
                    if (result.Error.RetryAfter.HasValue) store.HoldPump(id, result.Error.RetryAfter.Value);
                    if (result.Error.Code == "NETWORK" || result.Error.Code == "INVALID_RESPONSE") store.HoldPump(id, 95, uncertain: true);
                }
            }
            finally { store.EndPumpRequest(id, action); }
            if (!result.Ok) return result;
            var cmd = new CommandStatus { CommandId = result.Value.CommandId, PlantId = id, Action = action, Duration = action == "on" ? seconds : null, Status = "sent", RequestedAt = DateTimeOffset.UtcNow };
            store.Apply(cmd); _ = Track(api, store, cmd, session.Token);
            return result;
        }
        async Task Track(IGardenApi api, GardenStore store, CommandStatus cmd, CancellationToken ct)
        {
            var deadline = DateTimeOffset.UtcNow.AddSeconds((cmd.Duration ?? 0) + 20);
            try
            {
                while (DateTimeOffset.UtcNow < deadline)
                {
                    var r = await api.GetPumpCommand(cmd.CommandId, ct); ct.ThrowIfCancellationRequested();
                    if (r.Ok && r.Value != null)
                    {
                        store.Apply(r.Value);
                        if (r.Value.Status == "done" || r.Value.Status == "rejected" || r.Value.Status == "timeout") return;
                    }
                    await Task.Delay(1000, ct);
                }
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
