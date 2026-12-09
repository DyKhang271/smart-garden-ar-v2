using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Twin;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmartGarden.Tests
{
    // Independent reviewer regressions. No HTTP, MQTT, model server or device is used.
    public class UiStateReview20261024Tests
    {
        static readonly DateTimeOffset T0 = DateTimeOffset.Parse("2026-10-24T03:00:00Z");
        static PlantSummary Plant(DateTimeOffset time, bool pump = false) => new PlantSummary {
            Id = "plant-01", DeviceId = "esp32-01", MarkerId = "pot-01", DeviceOnline = true,
            Latest = new Latest { Time = time, Sequence = 1, Soil = 55, Temperature = 25, PumpOn = pump },
            Health = new Health { Value = 1, State = "healthy", Components = new HealthComponents { Soil = 1 } }
        };
        static Diagnosis Diagnosis(string id, DateTimeOffset time) => new Diagnosis {
            Id = id, PlantId = "plant-01", CreatedAt = time, Label = "tomato_early_blight", LabelVi = "Bệnh đốm vòng", Confidence = .9f,
            Advice = new Advice { Severity = "high" }
        };
        static GardenStore Store() { var s = new GardenStore(); s.SetConnection(ConnectionMode.Live); s.ReplacePlants(new List<PlantSummary> { Plant(T0) }); return s; }

        [Test] public void LateHttpSnapshotMustNotRegressNewerWebSocketReading()
        {
            var store = Store(); var staleHttpResponse = new List<PlantSummary> { Plant(T0) };
            store.Apply(new ReadingEvent { PlantId = "plant-01", Online = true, Latest = new Latest { Time = T0.AddSeconds(1), Sequence = 2, Soil = 20, PumpOn = true }, Health = new Health { Value = .2f, State = "critical" } });
            store.ReplacePlants(staleHttpResponse);
            Assert.That(store.Plant("plant-01").Latest.Time, Is.EqualTo(T0.AddSeconds(1)), "GET /plants began before WS reading but completed after it");
            Assert.That(store.Plant("plant-01").Latest.PumpOn, Is.True);
            Assert.That(store.Plant("plant-01").Health.State, Is.EqualTo("critical"));
        }
        [Test] public void LateHttpSnapshotMustNotEraseNewerDiagnosisSummary()
        {
            var store = Store(); var staleHttpResponse = new List<PlantSummary> { Plant(T0) };
            store.Apply(new DiagnosisEvent { PlantId = "plant-01", Diagnosis = Diagnosis("new", T0.AddSeconds(1)) });
            store.ReplacePlants(staleHttpResponse);
            Assert.That(store.Plant("plant-01").LastDiagnosis?.CreatedAt, Is.EqualTo(T0.AddSeconds(1)));
        }
        [Test] public void LateDetailHistoryMustRetainNewerWebSocketDiagnosis()
        {
            var store = Store(); var staleHistory = new List<Diagnosis> { Diagnosis("old", T0.AddMinutes(-1)) };
            store.Apply(new DiagnosisEvent { PlantId = "plant-01", Diagnosis = Diagnosis("new", T0.AddSeconds(1)) });
            store.SetDetail("plant-01", null, staleHistory, null);
            Assert.That(store.Diagnoses("plant-01")[0].Id, Is.EqualTo("new"), "Concurrent history GET may not erase the WS result just shown");
        }
        [Test] public void RemovingPlantMustClearBoundTwinWateringTarget()
        {
            var store = Store(); store.ReplacePlants(new List<PlantSummary> { Plant(T0, true) });
            var go = new GameObject("Reviewer removed-plant twin");
            try {
                var twin = go.AddComponent<PlantTwinController>(); twin.AutoBind = false; twin.Bind(store, "plant-01");
                Assert.That(twin.Target.Watering, Is.True, "Repro requires active watering target first");
                store.ReplacePlants(new List<PlantSummary>());
                Assert.That(store.Plant("plant-01"), Is.Null);
                Assert.That(twin.Target.Watering, Is.False, "Removed plant must notify its already bound controller");
                Assert.That(twin.Target.Greyed, Is.True);
            } finally { UnityEngine.Object.DestroyImmediate(go); }
        }
        [TestCase("MQTT_UNAVAILABLE", true)]
        [TestCase("DEVICE_OFFLINE", false)]
        [TestCase("NETWORK", true)]
        [TestCase("INVALID_RESPONSE", true)]
        [TestCase("VALIDATION", false)]
        [TestCase("UNAUTHORIZED", false)]
        public async Task PumpFailureMustDistinguishUnknownPublishOutcome(string errorCode, bool uncertain)
        {
            var go = new GameObject("Reviewer isolated inactive bootstrap"); go.SetActive(false);
            var session = new CancellationTokenSource();
            try {
                var app = go.AddComponent<AppBootstrap>(); var store = Store(); var fake = new FailingPumpApi(errorCode);
                typeof(AppBootstrap).GetField("<Store>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, store);
                typeof(AppBootstrap).GetField("<Api>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, fake);
                typeof(AppBootstrap).GetField("session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, session);
                var request = app.Pump("plant-01", "on", 5, CancellationToken.None, PumpBinding.From(store.Plant("plant-01")));
                Assert.That(store.PumpPending("plant-01", "on"), Is.True, "While server outcome is pending, repeated ON is blocked");
                Assert.That(store.CanStartPump("plant-01"), Is.False);
                fake.CompleteFailure();
                var result = await request;
                Assert.That(fake.RequestCount, Is.EqualTo(1), "No automatic retry may send another physical command");
                Assert.That(result.Error.Code, Is.EqualTo(errorCode));
                Assert.That(store.PumpPending("plant-01", "on"), Is.False);
                Assert.That(store.PumpUncertain("plant-01"), Is.EqualTo(uncertain), "MQTT publish may have reached the broker before its exception");
                Assert.That(store.CanStartPump("plant-01"), Is.EqualTo(!uncertain));
            } finally { session.Dispose(); UnityEngine.Object.DestroyImmediate(go); }
        }
        [Test] public void SnapshotStartedBeforeDeviceEventPreservesItButFreshSnapshotCanSetOffline()
        {
            var store = Store(); var pending = store.BeginRefresh();
            store.Apply(new DeviceEvent { PlantId = "plant-01", Online = false, Time = T0.AddSeconds(1) });
            store.ReplacePlants(new List<PlantSummary> { Plant(T0) }, pending);
            Assert.That(store.Plant("plant-01").DeviceOnline, Is.False);
            var fresh = Plant(T0); fresh.DeviceOnline = true;
            store.ReplacePlants(new List<PlantSummary> { fresh }, store.BeginRefresh());
            Assert.That(store.Plant("plant-01").DeviceOnline, Is.True);
            fresh = Plant(T0); fresh.DeviceOnline = false;
            store.ReplacePlants(new List<PlantSummary> { fresh }, store.BeginRefresh());
            Assert.That(store.Plant("plant-01").DeviceOnline, Is.False, "Equal telemetry timestamp cannot hide a fresh authoritative device status");
        }
        [Test] public void OlderSnapshotCannotResurrectRemovedIdsAndRemovalPublishesCompleteState()
        {
            var store = Store(); var other = Plant(T0); other.Id = "plant-02";
            store.ReplacePlants(new List<PlantSummary> { Plant(T0), other });
            var old = store.BeginRefresh(); var newer = store.BeginRefresh();
            int notifications = 0;
            store.OnPlantUpdated += id => { if (id == "plant-02") { notifications++; Assert.That(store.Plant(id), Is.Null); } };
            store.ReplacePlants(new List<PlantSummary> { Plant(T0) }, newer);
            store.ReplacePlants(new List<PlantSummary> { Plant(T0), other }, old);
            Assert.That(notifications, Is.EqualTo(1)); Assert.That(store.Plant("plant-02"), Is.Null);
            store.ReplacePlants(new List<PlantSummary>(), store.BeginRefresh());
            Assert.That(store.Plant("plant-01"), Is.Null);
        }
        [Test] public void OutOfOrderDiagnosisCannotRegressSummaryOrHistory()
        {
            var store = Store();
            store.Apply(new DiagnosisEvent { PlantId = "plant-01", Diagnosis = Diagnosis("new", T0.AddSeconds(2)) });
            store.Apply(new DiagnosisEvent { PlantId = "plant-01", Diagnosis = Diagnosis("old", T0) });
            Assert.That(store.Plant("plant-01").LastDiagnosis.CreatedAt, Is.EqualTo(T0.AddSeconds(2)));
            Assert.That(store.Diagnoses("plant-01")[0].Id, Is.EqualTo("new"));
        }
        [Test] public void OlderDetailCannotReplaceNewerChartSeries()
        {
            var store = Store(); var older = store.BeginRefresh(); var newer = store.BeginRefresh();
            var current = new Readings { Points = new List<Reading> { new Reading { Time = T0.AddMinutes(15), Soil = 25 } } };
            store.SetDetail("plant-01", current, null, null, newer);
            store.SetDetail("plant-01", new Readings { Points = new List<Reading> { new Reading { Time = T0, Soil = 60 } } }, null, null, older);
            Assert.That(store.Readings("plant-01"), Is.SameAs(current));
            Assert.That(store.Readings("plant-01").Points[0].Soil, Is.EqualTo(25));
        }
        [UnityTest] public IEnumerator InteractivePortraitUsesActiveGroupAndReusesExistingResolution()
        {
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            var editorAssembly = typeof(EditorWindow).Assembly;
            var sizesType = editorAssembly.GetType("UnityEditor.GameViewSizes", true);
            var sizes = typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance", BindingFlags.Public | BindingFlags.Static).GetValue(null);
            var active = sizesType.GetProperty("currentGroupType", flags).GetValue(sizes);
            var group = sizesType.GetMethod("GetGroup").Invoke(sizes, new[] { active });
            var previewType = Type.GetType("SmartGarden.Editor.InteractivePreview, SmartGarden.Editor", true);
            previewType.GetMethod("ConfigurePortrait").Invoke(null, null);
            for (int i = 0; i < 5; i++) yield return null;
            int firstCount = (int)group.GetType().GetMethod("GetTotalCount").Invoke(group, null);
            previewType.GetMethod("ConfigurePortrait").Invoke(null, null);
            for (int i = 0; i < 5; i++) yield return null;
            Assert.That((int)group.GetType().GetMethod("GetTotalCount").Invoke(group, null), Is.EqualTo(firstCount), "Repeated preview must not add duplicate custom sizes");
            var gameType = editorAssembly.GetType("UnityEditor.GameView", true); var game = EditorWindow.GetWindow(gameType);
            var selected = (int)gameType.GetProperty("selectedSizeIndex", flags).GetValue(game);
            var size = group.GetType().GetMethod("GetGameViewSize").Invoke(group, new object[] { selected });
            Assert.That((int)size.GetType().GetProperty("width", flags).GetValue(size), Is.EqualTo(1080));
            Assert.That((int)size.GetType().GetProperty("height", flags).GetValue(size), Is.EqualTo(1920));
            Assert.That((Vector2)gameType.GetProperty("targetSize", flags).GetValue(game), Is.EqualTo(new Vector2(1080, 1920)));
            Debug.Log("UI_REPAIR_PREVIEW_VERIFIED group=" + active + " actual=1080x1920 count=" + firstCount);
        }
        [Test] public void AlertsReconcileResolutionWithoutDroppingConcurrentCreationOrAcceptingOlderGet()
        {
            var store = Store(); var old = store.BeginRefresh();
            store.Apply(new AlertEvent { PlantId = "plant-01", Kind = "heat", Message = "Nóng", Time = T0 });
            store.SetAlerts("plant-01", new List<Alert>(), old);
            Assert.That(store.Alerts("plant-01").Count, Is.EqualTo(1), "Event after GET began must remain visible");
            var current = store.BeginRefresh(); store.SetAlerts("plant-01", new List<Alert>(), current);
            Assert.That(store.Alerts("plant-01"), Is.Empty, "Next successful GET reconciles resolution");
            store.SetAlerts("plant-01", new List<Alert> { new Alert { Kind = "heat", CreatedAt = T0 } }, old);
            Assert.That(store.Alerts("plant-01"), Is.Empty, "Old GET cannot restore a resolved alert");
        }
        [Test] public async Task CanceledAlertGetCannotMutateStoreEvenIfTransportCompletesLate()
        {
            var go = new GameObject("Canceled alerts"); go.SetActive(false);
            using var session = new CancellationTokenSource();
            try
            {
                var app = go.AddComponent<AppBootstrap>(); var store = Store(); var fake = new FailingPumpApi("DEVICE_OFFLINE");
                SetApp(app, store, fake, session); var request = app.RefreshAlerts("plant-01", session.Token);
                session.Cancel(); fake.CompleteAlerts(new List<Alert> { new Alert { Kind = "heat", CreatedAt = T0 } });
                try { await request; Assert.Fail("Expected cancellation"); } catch (OperationCanceledException) { }
                Assert.That(store.Alerts("plant-01"), Is.Empty);
                Assert.That(fake.AlertRequests, Is.EqualTo(1));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
        [Test] public async Task SessionAlertLoopRefreshesOpenBannerWithoutManualActionAndStopsAfterCancellation()
        {
            var store = Store(); var fake = new FailingPumpApi("DEVICE_OFFLINE") { ImmediateAlerts = new List<Alert> { new Alert { Kind = "heat", CreatedAt = T0 } } };
            using var session = new CancellationTokenSource();
            var loop = (Task)typeof(AppBootstrap).GetMethod("ReconcileAlerts", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { fake, store, session.Token });
            Assert.That(store.Alerts("plant-01").Count, Is.EqualTo(1));
            fake.ImmediateAlerts = new List<Alert>();
            await Task.Delay(5600);
            Assert.That(store.Alerts("plant-01"), Is.Empty); Assert.That(fake.AlertRequests, Is.EqualTo(2));
            session.Cancel(); await loop;
            Assert.That(fake.AlertRequests, Is.EqualTo(2));
        }
        [Test] public async Task CanceledPendingOnIsReleasedButRemainsUncertainAndIsNotRetried()
        {
            var go = new GameObject("Canceled pending pump"); go.SetActive(false);
            using var session = new CancellationTokenSource();
            try
            {
                var app = go.AddComponent<AppBootstrap>(); var store = Store(); var fake = new FailingPumpApi("NETWORK");
                SetApp(app, store, fake, session); var request = app.Pump("plant-01", "on", 5, CancellationToken.None, PumpBinding.From(store.Plant("plant-01")));
                Assert.That(store.PumpPending("plant-01", "on"), Is.True);
                fake.CancelPump();
                try { await request; Assert.Fail("Expected cancellation"); } catch (OperationCanceledException) { }
                Assert.That(store.PumpPending("plant-01", "on"), Is.False);
                Assert.That(store.PumpUncertain("plant-01"), Is.True); Assert.That(store.CanStartPump("plant-01"), Is.False);
                Assert.That(fake.RequestCount, Is.EqualTo(1));
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
        static void SetApp(AppBootstrap app, GardenStore store, IGardenApi api, CancellationTokenSource session)
        {
            typeof(AppBootstrap).GetField("<Store>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, store);
            typeof(AppBootstrap).GetField("<Api>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, api);
            typeof(AppBootstrap).GetField("session", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(app, session);
        }
        sealed class FailingPumpApi : IGardenApi
        {
            readonly string code;
            readonly TaskCompletionSource<ApiResult<PumpAccepted>> completion = new TaskCompletionSource<ApiResult<PumpAccepted>>();
            public int RequestCount { get; private set; }
            public int AlertRequests { get; private set; }
            public List<Alert> ImmediateAlerts;
            readonly TaskCompletionSource<ApiResult<List<Alert>>> alertCompletion = new TaskCompletionSource<ApiResult<List<Alert>>>();
            public FailingPumpApi(string code) { this.code = code; }
            public void CompleteFailure() => completion.SetResult(ApiResult<PumpAccepted>.Fail(code, "Không xác nhận được gửi lệnh."));
            public void CancelPump() => completion.SetCanceled();
            public void CompleteAlerts(List<Alert> alerts) => alertCompletion.SetResult(ApiResult<List<Alert>>.Success(alerts));
            public Task<ApiResult<PumpAccepted>> RequestPump(string id, string action, int? duration, CancellationToken ct, PumpBinding expected = null) { RequestCount++; return completion.Task; }
            public Task<ApiResult<List<PlantSummary>>> GetPlants(CancellationToken ct) => throw new NotSupportedException();
            public Task<ApiResult<PlantSummary>> GetPlant(string id, CancellationToken ct) => throw new NotSupportedException();
            public Task<ApiResult<Readings>> GetReadings(string id, DateTimeOffset from, DateTimeOffset to, string bucket, CancellationToken ct) => throw new NotSupportedException();
            public Task<ApiResult<CommandStatus>> GetPumpCommand(string id, CancellationToken ct) => throw new NotSupportedException();
            public Task<ApiResult<Diagnosis>> Diagnose(string id, byte[] jpg, CancellationToken ct) => throw new NotSupportedException();
            public Task<ApiResult<List<Diagnosis>>> GetDiagnoses(string id, CancellationToken ct) => throw new NotSupportedException();
            public Task<ApiResult<Disease>> GetDisease(string label, CancellationToken ct) => throw new NotSupportedException();
            public Task<ApiResult<List<Alert>>> GetAlerts(string id, CancellationToken ct) { AlertRequests++; return ImmediateAlerts == null ? alertCompletion.Task : Task.FromResult(ApiResult<List<Alert>>.Success(ImmediateAlerts)); }
            public Task<ApiResult<HealthResponse>> CheckHealth(CancellationToken ct) => throw new NotSupportedException();
            public void Dispose() { }
        }
    }
}
