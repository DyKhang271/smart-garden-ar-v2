using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartGarden.Core;
using SmartGarden.Twin;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.UI;
using SmartGarden.Util;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    public sealed class NavigationRenderingTests
    {
        int previousMock; bool hadMock;
        string previousUrl, previousKey; bool hadUrl, hadKey;
        GardenAppView View => UnityEngine.Object.FindFirstObjectByType<GardenAppView>();
        Button Button(string name) => View.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            hadMock = PlayerPrefs.HasKey("sg.v2.mock"); previousMock = PlayerPrefs.GetInt("sg.v2.mock", 1);
            hadUrl = PlayerPrefs.HasKey("sg.v2.url"); previousUrl = PlayerPrefs.GetString("sg.v2.url");
            hadKey = PlayerPrefs.HasKey("sg.v2.key"); previousKey = PlayerPrefs.GetString("sg.v2.key");
            PlayerPrefs.SetInt("sg.v2.mock", 1);
            NavigationState.MainPage = "Garden"; NavigationState.SelectedPlantId = "plant-01";
            SceneManager.LoadScene("Bootstrap"); yield return Ready("Main");
            Assert.That(ServiceLocator.App.Config.useMock, Is.True, "All tests must use mock; never actuate a real device.");
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (ServiceLocator.App != null) UnityEngine.Object.Destroy(ServiceLocator.App.gameObject);
            if (hadMock) PlayerPrefs.SetInt("sg.v2.mock", previousMock); else PlayerPrefs.DeleteKey("sg.v2.mock");
            if (hadUrl) PlayerPrefs.SetString("sg.v2.url", previousUrl); else PlayerPrefs.DeleteKey("sg.v2.url");
            if (hadKey) PlayerPrefs.SetString("sg.v2.key", previousKey); else PlayerPrefs.DeleteKey("sg.v2.key");
            SceneManager.CreateScene("NavigationTestCleanup"); yield return null;
        }
        static IEnumerator Ready(string name)
        {
            float deadline = Time.realtimeSinceStartup + 15;
            while (SceneManager.GetActiveScene().name != name || UnityEngine.Object.FindFirstObjectByType<GardenAppView>() == null || ServiceLocator.App?.Store?.Plants.Count() != 2)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "Scene readiness timeout: " + name);
                yield return null;
            }
            yield return null; yield return null; yield return null;
        }
        void AssertModelVisible(string imageName)
        {
            var image = View.GetComponentsInChildren<RawImage>(true).Single(r => r.name == imageName);
            Assert.That(image.gameObject.activeInHierarchy, Is.True, imageName);
            Assert.That(image.color.a, Is.GreaterThan(.9f), imageName + " alpha");
            var texture = image.texture as RenderTexture;
            Assert.That(texture, Is.Not.Null, imageName + " RenderTexture"); Assert.That(texture.IsCreated(), Is.True);
            Assert.That(UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude).Count(c => c.name == "V3PortraitCamera"), Is.EqualTo(1));
            var old = RenderTexture.active; RenderTexture.active = texture;
            var readback = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            readback.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); readback.Apply(); RenderTexture.active = old;
            int green = readback.GetPixels32().Count(c => c.a > 30 && c.g > c.r * 1.15f && c.g > c.b * 1.15f);
            UnityEngine.Object.Destroy(readback);
            Assert.That(green, Is.GreaterThan(1000), imageName + " must contain rendered green leaves, not an empty GPU texture.");
        }
        T Node<T>(string name) where T : Component => View.GetComponentsInChildren<T>(true).Single(n => n.name == name);
        GardenStore ReviewR11PopulatedStore()
        {
            View.Select("plant-02");
            var snapshot = new GardenStore(); snapshot.SetConnection(ConnectionMode.Mock);
            var plants = ServiceLocator.Store.Plants.Select(Json.Clone).ToList();
            plants[0].Latest.Soil = 42; plants[1].Latest.Soil = 25; plants[1].Latest.PumpOn = true;
            snapshot.ReplacePlants(plants);
            snapshot.SetDetail("plant-02", ServiceLocator.Store.Readings("plant-02"),
                ServiceLocator.Store.Diagnoses("plant-02").ToList(), ServiceLocator.Store.Alerts("plant-02").ToList());
            View.Preview(snapshot, "Garden");
            Assert.That(Node<TMP_Text>("CardSoilplant-02").text, Is.EqualTo("25%"));
            Assert.That(Node<WateringEffect>("V3Plantplant-02Water").IsWatering, Is.True);
            return snapshot;
        }
        void AssertR11Missing(string id)
        {
            // Dynamic rosters remove absent profiles; any deferred inactive object must be cleared too.
            if (!View.GetComponentsInChildren<TMP_Text>(true).Any(t => t.name == "CardSoil" + id))
            {
                Assert.That(View.GetComponentsInChildren<Transform>().Any(t => t.name == "PlantCard" + id || t.name == "MapPlant" + id), Is.False);
                return;
            }
            Assert.That(Node<TMP_Text>("CardSoil" + id).text, Is.EqualTo("—"), "Absent plant must not retain readings from a prior snapshot/source.");
            Assert.That(Node<TMP_Text>("MapSoil" + id).text, Is.EqualTo("—"));
            Assert.That(Node<TMP_Text>("CardStatus" + id).text, Is.EqualTo(HealthBadge.Label("unknown")));
            Assert.That(Node<TMP_Text>("MapShape" + id).text, Is.EqualTo(HealthBadge.Shape("unknown")));
            Assert.That(Node<TMP_Text>("CardStatus" + id).color, Is.EqualTo(Palette.Muted));
            Assert.That(Node<WateringEffect>("V3Plant" + id + "Water").IsWatering, Is.False);
            Assert.That(Node<WateringEffect>("V3Map" + id + "Water").IsWatering, Is.False);
        }
        [UnityTest]
        public IEnumerator ReviewR11NewEmptyStoreClearsEveryPlantPresentation()
        {
            ReviewR11PopulatedStore();
            var empty = new GardenStore();
            typeof(GardenStore).GetMethod("ApplyRosterResult", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                .Invoke(empty, new object[] { empty.BeginRefresh(), null, false });
            View.Preview(empty, "Garden");
            AssertR11Missing("plant-01"); AssertR11Missing("plant-02");
            Assert.That(Node<TMP_Text>("GardenCount").text, Is.Empty);
            Assert.That(Node<TMP_Text>("EmptyGarden").text, Does.Contain("Chưa tải được danh sách cây"));
            Assert.That(Node<TMP_Text>("SoilValue").text, Is.EqualTo("—"));
            Assert.That(Node<WateringEffect>("TwinViewportWater").IsWatering, Is.False);
            Assert.That(Button("PumpOn").interactable, Is.False); Assert.That(Button("PumpOff").interactable, Is.False);
            yield return null;
        }
        [UnityTest]
        public IEnumerator ReviewR11PartialSnapshotClearsMissingDetailButRetainsKnownOfflineAndRecovers()
        {
            var snapshot = ReviewR11PopulatedStore();
            var p1 = Json.Clone(snapshot.Plant("plant-01")); var p2 = Json.Clone(snapshot.Plant("plant-02"));
            snapshot.ReplacePlants(new List<PlantSummary> { p1 }); snapshot.SetConnection(ConnectionMode.Offline);
            View.Preview(snapshot, "Garden");
            AssertR11Missing("plant-02");
            Assert.That(Node<TMP_Text>("CardSoilplant-01").text, Is.EqualTo("42%"), "Keep valid last-known readings in the same source.");
            Assert.That(Node<TMP_Text>("GardenCount").text, Does.StartWith("01"));
            Assert.That(Node<SparklineGraphic>("SoilChart").values, Is.Empty, "No history/chart for a plant absent from the current snapshot.");
            Assert.That(Node<RectTransform>("Diagnosis0").gameObject.activeSelf, Is.False);
            p2.Latest.Soil = 73; p2.Latest.PumpOn = false; p2.Name = "Recovered plant";
            snapshot.ReplacePlants(new List<PlantSummary> { p1, p2 }); snapshot.SetConnection(ConnectionMode.Live);
            View.Preview(snapshot, "Garden");
            Assert.That(Node<TMP_Text>("CardSoilplant-02").text, Is.EqualTo("73%"));
            Assert.That(Node<TMP_Text>("MapNameplant-02").text, Is.EqualTo("Recovered plant"));
            Assert.That(Node<TMP_Text>("CardSoilplant-01").text, Is.EqualTo("42%"));
            yield return null;
            Assert.That(Node<RawImage>("V3Plantplant-02").texture, Is.Not.Null);
            yield return null;
        }
        [UnityTest]
        public IEnumerator ReviewR11MockToUnavailableLiveClearsWithoutSceneRestart()
        {
            var view = View; var original = ServiceLocator.Store;
            View.Navigate("Settings");
            Node<TMP_InputField>("URLInput").text = "http://127.0.0.1:1";
            Node<TMP_InputField>("KeyInput").text = "review-r11-loopback-only";
            Node<Toggle>("MockToggle").isOn = false;
            Button("SaveSettings").onClick.Invoke();
            float until = Time.realtimeSinceStartup + 15;
            while (ReferenceEquals(ServiceLocator.Store, original) || ServiceLocator.Store.Connection != ConnectionMode.Offline)
            { Assert.That(Time.realtimeSinceStartup, Is.LessThan(until)); yield return null; }
            View.Navigate("Garden"); yield return new WaitForSeconds(.6f);
            Assert.That(View, Is.SameAs(view), "Switch source through Settings; no app/scene restart can conceal stale fields.");
            Assert.That(ServiceLocator.Store.Plants, Is.Empty);
            AssertR11Missing("plant-01"); AssertR11Missing("plant-02");
            Assert.That(Node<TMP_Text>("ConnectionLabel").text, Is.EqualTo("Mất kết nối"));
        }
        [UnityTest]
        public IEnumerator TwinViewportUsesSelectedPlantAndClampsZoom()
        {
            View.Select("plant-02"); yield return null;
            var stage = UnityEngine.Object.FindFirstObjectByType<TwinStage>();
            Assert.That(stage.Selected.PlantId, Is.EqualTo("plant-02"));
            var images = View.GetComponentsInChildren<RawImage>(true);
            Assert.That(images.Single(i => i.name == "TwinViewport").texture, Is.SameAs(images.Single(i => i.name == "V3Plantplant-02").texture));
            Assert.That(images.Single(i => i.name == "V3Plantplant-01").texture, Is.Not.SameAs(images.Single(i => i.name == "V3Plantplant-02").texture));
            var other = UnityEngine.Object.FindObjectsByType<PlantTwinController>(FindObjectsInactive.Exclude).Single(t => t.PlantId == "plant-01");
            Quaternion initial = stage.Selected.transform.localRotation, otherInitial = other.transform.localRotation;
            var viewport = images.Single(i => i.name == "TwinViewport");
            viewport.GetComponent<TwinViewportInput>().OnDrag(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { delta = new Vector2(100, 0) });
            Assert.That(Quaternion.Angle(initial, stage.Selected.transform.localRotation), Is.EqualTo(25).Within(.01));
            Assert.That(other.transform.localRotation, Is.EqualTo(otherInitial));
            stage.Zoom(100); Assert.That(UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude).Where(c => c.name.StartsWith("V3PortraitCamera")).All(c => Mathf.Abs(c.orthographicSize - .62f) < .001f), Is.True);
            stage.Zoom(-100); Assert.That(UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude).Where(c => c.name.StartsWith("V3PortraitCamera")).All(c => Mathf.Abs(c.orthographicSize - 1.1f) < .001f), Is.True);
        }
        [UnityTest]
        public IEnumerator ReviewR9TimeoutWarningSurvivesRenderAndScene()
        {
            View.Select("plant-02"); yield return null;
            var command = new CommandStatus { CommandId = "review-timeout", PlantId = "plant-02", Action = "on", Status = "accepted", Duration = 5, RequestedAt = DateTimeOffset.UtcNow, AckedAt = DateTimeOffset.UtcNow, Binding = PumpBinding.From(ServiceLocator.Store.Plant("plant-02")) };
            ServiceLocator.Store.Apply(Json.Clone(command)); command.Status = "timeout"; ServiceLocator.Store.Apply(command);
            yield return new WaitForSeconds(.6f);
            Assert.That(PumpText(), Does.Contain("Chưa xác nhận bơm đã tắt"), "R9 timeout warning was overwritten by cooldown.");
            Assert.That(Button("PumpOn").interactable, Is.False); Assert.That(Button("PumpOff").interactable, Is.True);
            Button("TabAR").onClick.Invoke(); yield return Ready("AR"); Button("TabDetail").onClick.Invoke(); yield return Ready("Main");
            Assert.That(PumpText(), Does.Contain("Chưa xác nhận bơm đã tắt"));
        }
        [UnityTest]
        public IEnumerator ReviewR9HttpUncertainWarningSurvivesNavigation()
        {
            foreach (string error in new[] { "NETWORK", "INVALID_RESPONSE" })
            {
                var fake = new DeferredPumpApi(ServiceLocator.Api);
                typeof(AppBootstrap).GetProperty("Api").SetValue(ServiceLocator.App, fake);
                View.Select("plant-02"); yield return null;
                Button("PumpOn").onClick.Invoke(); Button("ModalConfirm").onClick.Invoke(); yield return null;
                fake.Reply.SetResult(ApiResult<PumpAccepted>.Fail(error, "Lỗi thử mock.")); yield return new WaitForSeconds(.6f);
                Assert.That(PumpText(), Does.Contain("Chưa xác nhận bơm đã tắt"), "R9 uncertain HTTP result must not claim cooldown/off.");
                Assert.That(Button("PumpOn").interactable, Is.False); Assert.That(Button("PumpOff").interactable, Is.True);
                View.Select("plant-01"); View.Select("plant-02"); yield return new WaitForSeconds(.6f);
                Assert.That(PumpText(), Does.Contain("Chưa xác nhận bơm đã tắt"));
                ServiceLocator.Store.Apply(new CommandStatus { CommandId = "off-" + error, PlantId = "plant-02", Action = "off", Status = "done", RequestedAt = DateTimeOffset.UtcNow, DoneAt = DateTimeOffset.UtcNow, Binding = PumpBinding.From(ServiceLocator.Store.Plant("plant-02")) });
                // New mock session for the next failure case; no hardware transport exists.
                yield return WaitTask(ServiceLocator.App.Restart()); yield return null;
            }
        }
        [UnityTest]
        public IEnumerator ReviewR10SelectedPlantStatusRestoredAcrossScenes()
        {
            View.Select("plant-02"); yield return null;
            ServiceLocator.Store.Apply(new CommandStatus { CommandId = "review-selected", PlantId = "plant-02", Action = "on", Status = "accepted", Duration = 30, RequestedAt = DateTimeOffset.UtcNow, AckedAt = DateTimeOffset.UtcNow, Binding = PumpBinding.From(ServiceLocator.Store.Plant("plant-02")) });
            Assert.That(PumpText(), Does.Contain("Đang tưới"));
            View.Select("plant-01"); yield return null;
            Assert.That(PumpText(), Does.Not.Contain("Đang tưới"), "R10 previous plant status leaked.");
            View.Select("plant-02"); Button("TabAR").onClick.Invoke(); yield return Ready("AR"); Button("TabDetail").onClick.Invoke(); yield return Ready("Main");
            Assert.That(PumpText(), Does.Contain("Đang tưới"), "R10 command status must be restored from store.");
        }
        [UnityTest]
        public IEnumerator ReviewR10DelayedReplyCannotWriteAnotherPlantStatus()
        {
            foreach (bool success in new[] { false, true })
            {
                var fake = new DeferredPumpApi(ServiceLocator.Api);
                typeof(AppBootstrap).GetProperty("Api").SetValue(ServiceLocator.App, fake);
                View.Select("plant-02"); yield return null;
                Button("PumpOn").onClick.Invoke(); Button("ModalConfirm").onClick.Invoke(); yield return null;
                View.Select("plant-01"); yield return new WaitForSeconds(.6f);
                Assert.That(PumpText(), Does.Not.Contain("Đang gửi"), "R10 pending request belongs to plant02.");
                fake.Reply.SetResult(success ? ApiResult<PumpAccepted>.Success(new PumpAccepted { CommandId = "delayed-success", Status = "sent", Binding = fake.Expected }) : ApiResult<PumpAccepted>.Fail("DEVICE_OFFLINE", "Lỗi riêng cây 02."));
                yield return new WaitForSeconds(.6f);
                Assert.That(PumpText(), Does.Not.Contain("Lỗi riêng cây 02")); Assert.That(PumpText(), Does.Not.Contain("Đang gửi"));
                View.Select("plant-02"); yield return new WaitForSeconds(.6f);
                Assert.That(PumpText(), Does.Contain(success ? "Đã gửi lệnh tưới" : "Lỗi riêng cây 02"));
                yield return WaitTask(ServiceLocator.App.Restart()); yield return null;
            }
        }
        string PumpText() => View.GetComponentsInChildren<TMPro.TMP_Text>(true).Single(t => t.name == "PumpStatus").text;
        static IEnumerator WaitTask(Task task) { while (!task.IsCompleted) yield return null; if (task.IsFaulted) throw task.Exception; }
        sealed class DeferredPumpApi : IGardenApi
        {
            readonly IGardenApi inner;
            public readonly TaskCompletionSource<ApiResult<PumpAccepted>> Reply = new TaskCompletionSource<ApiResult<PumpAccepted>>();
            public PumpBinding Expected { get; private set; }
            public DeferredPumpApi(IGardenApi inner) { this.inner = inner; }
            public Task<ApiResult<PumpAccepted>> RequestPump(string id, string action, int? seconds, CancellationToken ct, PumpBinding expected = null) { Expected = expected; return Reply.Task; }
            public Task<ApiResult<CommandStatus>> GetPumpCommand(string id, CancellationToken ct) => Task.FromResult(ApiResult<CommandStatus>.Fail("NOT_FOUND", "Mock chưa có trạng thái."));
            public Task<ApiResult<List<PlantSummary>>> GetPlants(CancellationToken ct) => inner.GetPlants(ct);
            public Task<ApiResult<PlantSummary>> GetPlant(string id, CancellationToken ct) => inner.GetPlant(id, ct);
            public Task<ApiResult<Readings>> GetReadings(string id, DateTimeOffset from, DateTimeOffset to, string bucket, CancellationToken ct) => inner.GetReadings(id, from, to, bucket, ct);
            public Task<ApiResult<List<Diagnosis>>> GetDiagnoses(string id, CancellationToken ct) => inner.GetDiagnoses(id, ct);
            public Task<ApiResult<List<Alert>>> GetAlerts(string id, CancellationToken ct) => inner.GetAlerts(id, ct);
            public Task<ApiResult<Disease>> GetDisease(string label, CancellationToken ct) => inner.GetDisease(label, ct);
            public Task<ApiResult<HealthResponse>> CheckHealth(CancellationToken ct) => inner.CheckHealth(ct);
            public Task<ApiResult<Diagnosis>> Diagnose(string id, byte[] bytes, CancellationToken ct) => inner.Diagnose(id, bytes, ct);
            public void Dispose() => inner.Dispose();
        }
        [UnityTest]
        public IEnumerator MockPumpConfirmationEffectOffAndCooldownSurviveNavigation()
        {
            View.Select("plant-02"); yield return null;
            var slider = View.GetComponentsInChildren<Slider>(true).Single(s => s.name == "DurationSlider"); slider.value = 30;
            Button("PumpOn").onClick.Invoke(); yield return null;
            Assert.That(ServiceLocator.Store.LastCommand("plant-02"), Is.Null, "Confirmation must not send ON.");
            Button("ModalConfirm").onClick.Invoke();
            float until = Time.realtimeSinceStartup + 5;
            while (ServiceLocator.Store.LastCommand("plant-02")?.Status != "accepted") { Assert.That(Time.realtimeSinceStartup, Is.LessThan(until)); yield return null; }
            yield return new WaitForSeconds(.6f);
            var effects = View.GetComponentsInChildren<WateringEffect>(true);
            Assert.That(effects.Single(e => e.name == "V3Plantplant-02Water").IsWatering, Is.True);
            Assert.That(effects.Single(e => e.name == "V3Plantplant-01Water").IsWatering, Is.False);
            Assert.That(Button("PumpOn").interactable, Is.False); Assert.That(Button("PumpOff").interactable, Is.True);
            var duplicate = ServiceLocator.App.Pump("plant-02", "on", 1, System.Threading.CancellationToken.None, PumpBinding.From(ServiceLocator.Store.Plant("plant-02")));
            while (!duplicate.IsCompleted) yield return null;
            Assert.That(duplicate.Result.Ok, Is.False, "No duplicate ON while busy.");
            Button("PumpOff").onClick.Invoke();
            until = Time.realtimeSinceStartup + 5;
            while (ServiceLocator.Store.Plant("plant-02").Latest.PumpOn) { Assert.That(Time.realtimeSinceStartup, Is.LessThan(until)); yield return null; }
            yield return new WaitForSeconds(.6f);
            Assert.That(ServiceLocator.Store.RetryAfter("plant-02"), Is.InRange(55, 60));
            Assert.That(Button("PumpOn").interactable, Is.False); Assert.That(Button("PumpOff").interactable, Is.True);
            Button("TabAR").onClick.Invoke(); yield return Ready("AR"); Button("TabDetail").onClick.Invoke(); yield return Ready("Main");
            Assert.That(Button("PumpOn").interactable, Is.False, "Cooldown persists across scenes.");
            Assert.That(Button("PumpOff").interactable, Is.True, "OFF bypasses cooldown.");
            View.Select("plant-01"); yield return null;
            slider = View.GetComponentsInChildren<Slider>(true).Single(s => s.name == "DurationSlider"); slider.value = 1;
            Button("PumpOn").onClick.Invoke(); Button("ModalConfirm").onClick.Invoke();
            until = Time.realtimeSinceStartup + 6;
            while (ServiceLocator.Store.LastCommand("plant-01")?.Status != "done") { Assert.That(Time.realtimeSinceStartup, Is.LessThan(until)); yield return null; }
            Assert.That(ServiceLocator.Store.RetryAfter("plant-01"), Is.InRange(58, 60));
            View.Select("plant-02"); View.Select("plant-01"); View.Select("plant-02"); yield return new WaitForSeconds(.6f);
            Assert.That(ServiceLocator.Store.Readings("plant-02"), Is.Not.Null); Assert.That(View.SelectedPlant, Is.EqualTo("plant-02"));
            Debug.Log("MOCK_UI_PASS: confirmation, accepted/done, isolated effect, OFF while busy/cooldown, no duplicate ON, cooldown across AR, rapid plant selection.");
        }
        [UnityTest]
        public IEnumerator ArPumpButtonsCompleteMockCycleAndStopUncertainWithoutOnRetry()
        {
            // Desktop UI/state test only. Disabled SDK controllers provide anchor
            // identities; explicit synthetic signals are NOT recognition evidence.
            Button("TabAR").onClick.Invoke(); yield return Ready("AR");
            var runtime = UnityEngine.Object.FindAnyObjectByType<ArGardenRuntime>();
            Assert.That(ServiceLocator.App.Api, Is.TypeOf<MockGardenApi>());
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            object Field(string name) => typeof(ArGardenRuntime).GetField(name, flags).GetValue(runtime);
            void Invoke(string name, params object[] args) => typeof(ArGardenRuntime).GetMethod(name, flags).Invoke(runtime, args);
            Invoke("RebindStore");
            var targetType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("easyar.ImageTargetController")).First(t => t != null);
            var targets = (Array)Field("targets"); var twins = (GameObject[])Field("twins");
            var anchors = (GameObject[])Field("anchors"); var starts = (Button[])Field("pumpButtons"); var stops = (Button[])Field("stopButtons");
            var status = (TMP_Text[])Field("anchorStatus"); var modal = (GameObject)Field("pumpDialog"); var duration = (Slider)Field("durationSlider");
            var store = ServiceLocator.Store; var app = ServiceLocator.App;
            var events = new List<CommandStatus>();
            Action<CommandStatus> observe = c => events.Add(Json.Clone(c)); store.OnPumpEvent += observe;
            var roots = new List<GameObject>(); RenderTexture panelOutput = null;
            try
            {
                for (int i = 0; i < 2; i++)
                {
                    var root = new GameObject("SYNTHETIC desktop anchor " + i); roots.Add(root);
                    root.transform.localScale = Vector3.one * .08f;
                    var trackingCamera = (Camera)Field("arCamera");
                    root.transform.position = trackingCamera.transform.TransformPoint(new Vector3(i * .04f, 0, .5f));
                    var controller = (Behaviour)root.AddComponent(targetType); controller.enabled = false;
                    foreach (var b in root.GetComponents<Behaviour>()) b.enabled = false;
                    targets.SetValue(controller, i);
                    var metric = ArMarkerSpace.CreateMetricRoot(root.transform, .08f);
                    Invoke("BuildAnchor", i, "pot-0" + (i + 1), metric);
                    twins[i] = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Twins/PlantTwin_LOD"), metric, false);
                    ArTwinPresentation.Configure(twins[i]); Invoke("BuildTwinControl", i);
                    var twin = twins[i].GetComponent<PlantTwinController>(); twin.AutoBind = false; twin.PlantId = "";
                    Invoke("OnTracking", i, true);
                }
                var hud = (Canvas)Field("hud");
                var cameraObject = new GameObject("Portrait pump modal test camera", typeof(Camera)); roots.Add(cameraObject); var camera = cameraObject.GetComponent<Camera>();
                camera.transform.position = new Vector3(0, 0, -10); camera.orthographic = true; camera.orthographicSize = 960; camera.cullingMask = 1 << 5;
                panelOutput = new RenderTexture(1080, 1920, 24); panelOutput.Create(); camera.targetTexture = panelOutput;
                hud.renderMode = RenderMode.ScreenSpaceCamera; hud.worldCamera = camera; hud.planeDistance = 1; hud.GetComponent<CanvasScaler>().enabled = false; hud.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
                foreach (var node in hud.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
                foreach (var safe in hud.GetComponentsInChildren<SmartGarden.UI.SafeArea>()) { safe.enabled = false; GardenAppView.Stretch((RectTransform)safe.transform); }
                Invoke("PromotePanelsToHud"); Invoke("SelectScreenPot", 0); yield return null; Canvas.ForceUpdateCanvases();
                var safeRect = (RectTransform)hud.transform.Find("AR safe controls"); safeRect.offsetMin = new Vector2(0, 80); safeRect.offsetMax = new Vector2(0, -200);
                Invoke("UpdateScreenPanels"); var scrolls = (ScrollRect[])Field("screenScrolls"); scrolls[0].verticalNormalizedPosition = 0; yield return null;
                Assert.That(duration.minValue, Is.EqualTo(1)); Assert.That(duration.maxValue, Is.EqualTo(30));
                starts[0].onClick.Invoke();
                var original = store.Plant("plant-01"); var rebound = Json.Clone(original);
                rebound.DeviceBoundAt = DateTimeOffset.UtcNow;
                store.ReplacePlants(store.Plants.Select(p => p.Id == rebound.Id ? rebound : p).ToList()); Invoke("RefreshAll");
                Assert.That(modal.activeSelf, Is.False, "The same sensor ID with a different binding closes AR confirmation.");
                Invoke("SendMockPump"); Assert.That(events, Is.Empty, "A queued confirmation cannot send ON after rebinding.");
                store.ReplacePlants(store.Plants.Select(p => p.Id == original.Id ? original : p).ToList()); Invoke("RefreshAll");
                starts[0].onClick.Invoke(); Assert.That(modal.activeSelf, Is.True);
                Assert.That(modal.transform.parent, Is.EqualTo(hud.transform.Find("AR safe controls")), "Screen confirmation must sit outside scrolling content");
                Assert.That(modal.GetComponentsInParent<RectMask2D>().Length, Is.Zero); Assert.That(((TMP_Text)Field("dialogText")).text, Does.Contain("5 giây").And.Contain(store.Plant("plant-01").Name));
                duration.value = 20;
                var confirmationText = (TMP_Text)Field("dialogText");
                Assert.That(confirmationText.text, Does.Contain("20 giây"));
                Assert.That(((RectTransform)Field("screenPanelGroup")).gameObject.activeSelf, Is.False,
                    "Panel text should be hidden during confirmation.");
                var glass = modal.transform.Find("Confirmation card/Rounded surface").GetComponent<SurfaceGraphic>();
                Assert.That(glass.color.a, Is.EqualTo(1), "Text and camera detail cannot show through the dialog card.");

                string originalName = original.Name;
                original.Name = new string('Đ', 80);
                Invoke("UpdatePumpDialogText");
                confirmationText.ForceMeshUpdate();
                Assert.That(confirmationText.isTextTruncated, Is.False);
                Assert.That(confirmationText.text, Does.EndWith("20 giây"));
                original.Name = originalName;
                Invoke("UpdatePumpDialogText");
                Invoke("SelectScreenPot", 1); Assert.That((int)Field("screenPot"), Is.Zero); Assert.That((string)Field("pumpPlantId"), Is.EqualTo("plant-01"));
                modal.SetActive(false); Canvas.ForceUpdateCanvases(); UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = panelOutput }); var baseline = ReadPanel(panelOutput);
                modal.SetActive(true); yield return null; Canvas.ForceUpdateCanvases(); Assert.That(modal.activeInHierarchy, Is.True);
                foreach (var text in modal.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate();
                foreach (var button in modal.GetComponentsInChildren<Button>())
                {
                    var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(hud.transform, button.transform); var area = hud.GetComponent<RectTransform>().rect;
                    Assert.That(bounds.min.y, Is.GreaterThan(area.yMin)); Assert.That(bounds.max.y, Is.LessThan(area.yMax));
                }
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = panelOutput });
                var preview = ReadPanel(panelOutput); var beforePixels = baseline.GetPixels32(); var afterPixels = preview.GetPixels32();
                Assert.That(Enumerable.Range(0, beforePixels.Length).Count(i => Math.Abs(beforePixels[i].r - afterPixels[i].r) + Math.Abs(beforePixels[i].g - afterPixels[i].g) + Math.Abs(beforePixels[i].b - afterPixels[i].b) > 24), Is.GreaterThan(200000), "The dark modal and its scrim must change a substantial area above the scrolled viewport");
                File.WriteAllBytes(TestEvidence.PathFor("fruit-photo/large-panel-pump-confirm-20s.png"), preview.EncodeToPNG()); UnityEngine.Object.Destroy(preview); UnityEngine.Object.Destroy(baseline);
                modal.GetComponentsInChildren<Button>().Single(b => b.name == "Button Hủy").onClick.Invoke();
                Assert.That(events, Is.Empty, "Cancel must not send a command."); Invoke("SelectScreenPot", 1); Assert.That((int)Field("screenPot"), Is.EqualTo(1)); Invoke("SelectScreenPot", 0);

                starts[0].onClick.Invoke();
                Assert.That(modal.activeSelf, Is.True, "The ON guard is tested while the plant is eligible.");
                app.Config.useMock = false;
                try
                {
                    modal.GetComponentsInChildren<Button>().Single(b => b.name == "Button Tưới thử").onClick.Invoke();
                    Assert.That(events, Is.Empty, "An already-open ON confirmation cannot send after switching out of mock mode.");
                }
                finally { app.Config.useMock = true; }

                starts[0].onClick.Invoke(); duration.value = 30; Assert.That(((TMP_Text)Field("dialogText")).text, Does.Contain("30 giây").And.Contain(store.Plant("plant-01").Name));
                modal.GetComponentsInChildren<Button>().Single(b => b.name == "Button Tưới thử").onClick.Invoke();
                Assert.That(store.LastCommand("plant-01").Status, Is.EqualTo("sent")); Assert.That(store.LastCommand("plant-01").Duration, Is.EqualTo(30)); Assert.That(store.LastCommand("plant-02"), Is.Null);
                Invoke("SendMockPump"); // Even a duplicate listener invocation cannot retry ON.
                float until = Time.realtimeSinceStartup + 5;
                while (store.LastCommand("plant-01")?.Status != "accepted")
                { Assert.That(Time.realtimeSinceStartup, Is.LessThan(until)); yield return null; }
                yield return null;
                Assert.That(twins[0].GetComponent<PlantTwinController>().Watering, Is.True);
                Assert.That(twins[1].GetComponent<PlantTwinController>().Watering, Is.False);
                Invoke("RefreshAll"); Invoke("UpdateScreenPanels");
                Assert.That(((RectTransform[])Field("screenFooters"))[0].GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Pump message").text, Does.Contain("Đang tưới"));
                Invoke("OnTracking", 0, false); Invoke("UpdateScreenPanels");
                Assert.That((int)Field("screenPot"), Is.EqualTo(1), "Details follow the remaining tracked plant.");
                Assert.That(stops[0].gameObject.activeInHierarchy, Is.True, "OFF stays visible for the running pump even after losing its marker.");
                var uncertain = Json.Clone(store.LastCommand("plant-01")); uncertain.Status = "timeout"; store.Apply(uncertain);
                Invoke("RefreshAll"); Assert.That(starts[0].interactable, Is.False); Assert.That(stops[0].interactable, Is.True);
                Invoke("SendMockPump");
                Assert.That(events.Where(c => c.PlantId == "plant-01" && c.Action == "on").Select(c => c.CommandId).Distinct().Count(), Is.EqualTo(1));
                int timeoutHold = store.RetryAfter("plant-01");
                Invoke("UpdateScreenPanels"); Canvas.ForceUpdateCanvases();
                var stopBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scrolls[0].content, stops[0].transform);
                float logicalViewport = scrolls[0].viewport.rect.height / scrolls[0].content.localScale.y;
                float stopOffset = -stopBounds.center.y - logicalViewport * .5f;
                scrolls[0].verticalNormalizedPosition = 1 - Mathf.Clamp01(stopOffset / Mathf.Max(1, scrolls[0].content.rect.height - logicalViewport));
                yield return null; Canvas.ForceUpdateCanvases();
                var stopRect = (RectTransform)stops[0].transform; var stopPoint = camera.WorldToScreenPoint(stopRect.TransformPoint(stopRect.rect.center)); var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                foreach (var raycaster in hud.GetComponentsInChildren<GraphicRaycaster>()) raycaster.Raycast(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = stopPoint }, hits);
                Assert.That(hits.Any(h => h.gameObject == stops[0].gameObject || h.gameObject.transform.IsChildOf(stops[0].transform)), Is.True, "OFF remains touchable after selected marker loss and timeout");
                stops[0].onClick.Invoke(); yield return null;
                Assert.That(store.LastCommand("plant-01").Action, Is.EqualTo("off"));
                Assert.That(store.LastCommand("plant-01").Status, Is.EqualTo("done"));
                Assert.That(store.PumpUncertain("plant-01"), Is.False);
                // The shared store deliberately retains the longer conservative
                // timeout hold. OFF must still work; it must not unlock ON early.
                Assert.That(store.RetryAfter("plant-01"), Is.InRange(58, Math.Max(60, timeoutHold)));
                Assert.That(twins[0].GetComponent<PlantTwinController>().Watering, Is.False);

                Invoke("SelectScreenPot", 1); starts[1].onClick.Invoke(); duration.value = 1;
                modal.GetComponentsInChildren<Button>().Single(b => b.name == "Button Tưới thử").onClick.Invoke();
                until = Time.realtimeSinceStartup + 5;
                while (store.LastCommand("plant-02")?.Status != "done")
                { Assert.That(Time.realtimeSinceStartup, Is.LessThan(until)); yield return null; }
                yield return null; Invoke("RefreshAll");
                Assert.That(events.Where(c => c.PlantId == "plant-02").Select(c => c.Status), Does.Contain("sent").And.Contain("accepted").And.Contain("done"));
                Assert.That(store.RetryAfter("plant-02"), Is.InRange(58, 60));
                Assert.That(starts[1].interactable, Is.False); Assert.That(twins[1].GetComponent<PlantTwinController>().Watering, Is.False);
                int count = events.Count;
                var command = store.LastCommand("plant-02").CommandId;
                var priorConnection = store.Connection;
                Assert.That(app.Api, Is.TypeOf<MockGardenApi>(), "This Live-mode state must retain the mock transport.");
                app.Config.useMock = false;
                store.SetConnection(ConnectionMode.Live);
                try
                {
                    store.HoldPump("plant-01", 95, uncertain: true);
                    Invoke("RefreshAll");
                    Invoke("UpdateScreenPanels");
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    Assert.That(stops[0].gameObject.activeInHierarchy && stops[0].IsInteractable(), Is.True);
                    var rect = (RectTransform)stops[0].transform;
                    var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                    {
                        position = camera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center)),
                        button = UnityEngine.EventSystems.PointerEventData.InputButton.Left
                    };
                    var liveStopHits = new List<UnityEngine.EventSystems.RaycastResult>();
                    hud.GetComponent<GraphicRaycaster>().Raycast(pointer, liveStopHits);
                    Assert.That(liveStopHits, Is.Not.Empty);
                    var target = UnityEngine.EventSystems.ExecuteEvents.GetEventHandler<UnityEngine.EventSystems.IPointerClickHandler>(liveStopHits[0].gameObject);
                    Assert.That(target, Is.EqualTo(stops[0].gameObject), "The fixed safety lane must win the STOP raycast.");
                    UnityEngine.EventSystems.ExecuteEvents.ExecuteHierarchy(liveStopHits[0].gameObject, pointer, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
                    yield return null;
                    var liveStopEvents = events.Skip(count).ToArray();
                    Assert.That(liveStopEvents, Is.Not.Empty);
                    Assert.That(liveStopEvents.All(c => c.PlantId == "plant-01" && c.Action == "off"), Is.True);
                    Assert.That(liveStopEvents.Select(c => c.CommandId).Distinct().Count(), Is.EqualTo(1));
                    Assert.That(store.LastCommand("plant-01").Status, Is.EqualTo("done"));
                    Assert.That(store.LastCommand("plant-01").Binding.Matches(store.Plant("plant-01")), Is.True);
                    Assert.That(store.PumpUncertain("plant-01"), Is.False);
                }
                finally
                {
                    app.Config.useMock = true;
                    store.SetConnection(priorConnection);
                }
                ((Canvas)Field("hud")).GetComponentsInChildren<Button>().Single(b => b.name == "Button Về khu vườn").onClick.Invoke();
                yield return Ready("Main");
                Assert.That(ServiceLocator.Store, Is.SameAs(store)); Assert.That(store.LastCommand("plant-02").CommandId, Is.EqualTo(command));
                Assert.That(store.RetryAfter("plant-02"), Is.GreaterThan(0));
                Debug.Log("AR_MOCK_DESKTOP_PASS: actual AR confirmation/cancel, sent/accepted/countdown, isolated V3 irrigation, timeout/no-ON-retry/OFF, natural done/cooldown, config guard, scene persistence. SYNTHETIC tracking only; no native camera/phone/hardware acceptance.");
            }
            finally
            {
                store.OnPumpEvent -= observe;
                foreach (var root in roots) if (root) UnityEngine.Object.Destroy(root);
                if (panelOutput) { panelOutput.Release(); UnityEngine.Object.Destroy(panelOutput); }
            }
        }

        [UnityTest]
        public IEnumerator ArSmoothedAnchorKeepsButtonsRaycastableAndLocksOnLoss()
        {
            var raw = new GameObject("Synthetic noisy marker"); raw.transform.localScale = Vector3.one * .08f;
            var metric = ArMarkerSpace.CreateMetricRoot(raw.transform, .08f);
            var cameraObject = new GameObject("Smoothing test camera", typeof(Camera));
            var camera = cameraObject.GetComponent<Camera>(); camera.transform.position = new Vector3(0, .12f, -.5f);
            camera.nearClipPlane = .01f; camera.cullingMask = 1 << 5;
            var runtimeObject = new GameObject("Smoothing test runtime"); var runtime = runtimeObject.AddComponent<ArGardenRuntime>();
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(ArGardenRuntime).GetField("font", flags).SetValue(runtime, View.font);
            typeof(ArGardenRuntime).GetField("arCamera", flags).SetValue(runtime, camera);
            typeof(ArGardenRuntime).GetMethod("BuildAnchor", flags).Invoke(runtime, new object[] { 0, "pot-01", metric });
            var smoother = metric.gameObject.AddComponent<ArAnchorStabilizer>(); smoother.Bind(raw.transform, camera.transform);
            ((ArAnchorStabilizer[])typeof(ArGardenRuntime).GetField("stabilizers", flags).GetValue(runtime))[0] = smoother;
            var panel = metric.GetComponentInChildren<Canvas>(true); var raycaster = panel.GetComponent<GraphicRaycaster>();
            var button = panel.GetComponentsInChildren<Button>(true).Single(b => b.name == "Button Chụp lá");
            foreach (var node in panel.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
            var onTracking = typeof(ArGardenRuntime).GetMethod("OnTracking", flags);
            var hits = new List<UnityEngine.EventSystems.RaycastResult>();
            try
            {
                onTracking.Invoke(runtime, new object[] { 0, true });
                for (int i = 0; i < 20; i++)
                {
                    raw.transform.SetPositionAndRotation(new Vector3(i % 2 == 0 ? .003f : -.003f, 0, 0), Quaternion.Euler(0, i % 2 == 0 ? 2 : -2, 0));
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var buttonRect = button.GetComponent<RectTransform>();
                    var point = camera.WorldToScreenPoint(buttonRect.TransformPoint(buttonRect.rect.center));
                    var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = point };
                    hits.Clear(); raycaster.Raycast(pointer, hits);
                    Assert.That(hits.Any(h => h.gameObject == button.gameObject || h.gameObject.transform.IsChildOf(button.transform)), Is.True, "Noisy marker must retain a usable world-space touch target.");
                }
                var stablePosition = metric.position;
                onTracking.Invoke(runtime, new object[] { 0, false });
                raw.transform.position = new Vector3(1, 2, 3); yield return null;
                Assert.That(Vector3.Distance(metric.position, stablePosition), Is.LessThan(.00001f));
                Assert.That(panel.GetComponent<CanvasGroup>().alpha, Is.EqualTo(.4f));
                Assert.That(panel.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);
                hits.Clear();
                var rect = button.GetComponent<RectTransform>();
                raycaster.Raycast(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                    { position = camera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center)) }, hits);
                Assert.That(hits, Is.Empty, "A visually held lost pose must never remain interactive.");
            }
            finally { UnityEngine.Object.Destroy(runtimeObject); UnityEngine.Object.Destroy(raw); UnityEngine.Object.Destroy(cameraObject); }
        }

        [UnityTest]
        public IEnumerator ArTwinStaysBesidePanelAndUpdatesFromOfflinePhotoDiagnosis()
        {
            var raw = new GameObject("AR presentation marker"); raw.transform.localScale = Vector3.one * .08f;
            var metric = ArMarkerSpace.CreateMetricRoot(raw.transform, .08f);
            var runtimeObject = new GameObject("AR presentation runtime"); var runtime = runtimeObject.AddComponent<ArGardenRuntime>();
            var cameraObject = new GameObject("AR presentation camera", typeof(Camera)); var camera = cameraObject.GetComponent<Camera>();
            camera.transform.position = new Vector3(0, .12f, -.45f); camera.nearClipPlane = .01f;
            camera.cullingMask = (1 << 5) | (1 << ArTwinPresentation.Layer); camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .09f, .08f);
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(ArGardenRuntime).GetField("font", flags).SetValue(runtime, View.font);
            typeof(ArGardenRuntime).GetField("arCamera", flags).SetValue(runtime, camera);
            typeof(ArGardenRuntime).GetMethod("BuildAnchor", flags).Invoke(runtime, new object[] { 0, "pot-01", metric });
            var panel = metric.GetComponentInChildren<Canvas>(true); panel.gameObject.SetActive(true);
            foreach (var node in panel.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
            var twinObject = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Twins/PlantTwin_LOD"), metric, false);
            ArTwinPresentation.Configure(twinObject); var twin = twinObject.GetComponent<PlantTwinController>(); twin.SmoothSeconds = .05f;
            ((GameObject[])typeof(ArGardenRuntime).GetField("twins", flags).GetValue(runtime))[0] = twinObject;
            typeof(ArGardenRuntime).GetMethod("BuildTwinControl", flags).Invoke(runtime, new object[] { 0 });
            var drag = panel.GetComponentInChildren<ArTwinDragHandle>();
            foreach (var node in panel.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
            var store = new GardenStore(); store.SetConnection(ConnectionMode.Live);
            var plant = Json.Read<PlantSummary>(Resources.Load<TextAsset>("Fixtures/plant_summary.online").text);
            plant.DeviceOnline = false; plant.Health = new Health { State = "unknown" }; plant.LastDiagnosis = null;
            store.ReplacePlants(new List<PlantSummary> { plant }); twin.Bind(store, plant.Id);
            ((TMP_Text[])typeof(ArGardenRuntime).GetField("anchorText", flags).GetValue(runtime))[0].text = plant.Name;
            ArTwinPresentation.AddLighting(runtimeObject.transform, camera.transform);
            var output = new RenderTexture(1080, 1920, 24); output.Create(); camera.targetTexture = output;
            try
            {
                foreach (float tilt in new[] { 0f, 35f, -35f })
                {
                    raw.transform.rotation = Quaternion.Euler(15, tilt, 12);
                    yield return null;
                    var renderers = twinObject.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
                    float lowest = float.PositiveInfinity;
                    foreach (var renderer in renderers)
                    {
                        var b = renderer.bounds;
                        for (int i = 0; i < 8; i++)
                        {
                            var p = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                            lowest = Mathf.Min(lowest, camera.WorldToScreenPoint(p).y);
                        }
                    }
                    var corners = new Vector3[4]; panel.GetComponent<RectTransform>().GetWorldCorners(corners);
                    Assert.That(lowest, Is.GreaterThan(corners.Max(c => camera.WorldToScreenPoint(c).y)), "Whole V3 silhouette must remain above panel/buttons at tilt=" + tilt);
                    Assert.That(lowest, Is.LessThan(camera.pixelHeight), "Large tree must remain in the portrait camera view.");
                }
                var dragRect = drag.GetComponent<RectTransform>(); var dragPoint = camera.WorldToScreenPoint(dragRect.TransformPoint(dragRect.rect.center));
                var pointer = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current) { position = dragPoint, delta = new Vector2(100, 0) };
                var hits = new List<UnityEngine.EventSystems.RaycastResult>(); panel.GetComponent<GraphicRaycaster>().Raycast(pointer, hits);
                Assert.That(hits.Any(h => h.gameObject == drag.gameObject), Is.True, "The separate model column must receive touch drags.");
                UnityEngine.EventSystems.ExecuteEvents.Execute(drag.gameObject, pointer, UnityEngine.EventSystems.ExecuteEvents.dragHandler);
                Assert.That(Quaternion.Angle(drag.Rotation, Quaternion.Euler(0, 90, 0)), Is.LessThan(.01f)); yield return null;
                Assert.That(Quaternion.Angle(twinObject.transform.rotation, panel.transform.rotation * Quaternion.Euler(0, 90, 0)), Is.LessThan(.01f));
                pointer.delta = new Vector2(400, 0); drag.OnDrag(pointer); yield return null;
                Assert.That(Quaternion.Angle(drag.Rotation, Quaternion.Euler(0, 90, 0)), Is.LessThan(.01f), "Repeated swipes must complete full turns.");
                Assert.That(Quaternion.Angle(twinObject.transform.rotation, panel.transform.rotation * Quaternion.Euler(0, 90, 0)), Is.LessThan(.01f));
                pointer.delta = new Vector2(-800, 0); drag.OnDrag(pointer); yield return null;
                Assert.That(Quaternion.Angle(drag.Rotation, Quaternion.Euler(0, 90, 0)), Is.LessThan(.01f), "Multiple turns must also work in reverse.");
                var centerBefore = twinObject.transform.TransformPoint(Vector3.Scale(drag.CenterInMeters, new Vector3(1 / drag.BaseModelScale.x, 1 / drag.BaseModelScale.y, 1 / drag.BaseModelScale.z)));
                var expected = drag.Rotation;
                foreach (var delta in new[] { new Vector2(0, 100), new Vector2(120, -90), new Vector2(-40, -200) })
                {
                    pointer.delta = delta;
                    expected = Quaternion.AngleAxis(delta.magnitude * .9f, new Vector3(-delta.y, delta.x, 0).normalized) * expected;
                    drag.OnDrag(pointer); yield return null;
                    Assert.That(Quaternion.Angle(drag.Rotation, expected), Is.LessThan(.02f), "Vertical/diagonal drags must rotate in 3D, not just around Y.");
                    Assert.That(Quaternion.Angle(twinObject.transform.rotation, panel.transform.rotation * expected), Is.LessThan(.02f));
                    var centerAfter = twinObject.transform.TransformPoint(Vector3.Scale(drag.CenterInMeters, new Vector3(1 / drag.BaseModelScale.x, 1 / drag.BaseModelScale.y, 1 / drag.BaseModelScale.z)));
                    Assert.That(Vector3.Distance(centerBefore, centerAfter), Is.LessThan(.00001f), "Free rotation must pivot around the tree center, not swing around its pot base.");
                    var panelCorners = new Vector3[4]; panel.GetComponent<RectTransform>().GetWorldCorners(panelCorners);
                    foreach (var renderer in twinObject.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)))
                    {
                        var b = renderer.bounds;
                        for (int corner = 0; corner < 8; corner++)
                        {
                            var point = camera.WorldToScreenPoint(b.center + Vector3.Scale(b.extents, new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1)));
                            Assert.That(point.x, Is.GreaterThan(0));
                            Assert.That(point.x, Is.LessThan(camera.pixelWidth));
                            Assert.That(point.y, Is.GreaterThan(panelCorners.Max(c => camera.WorldToScreenPoint(c).y)), "Free 3D rotation must stay above the buttons.");
                            Assert.That(point.y, Is.LessThan(camera.pixelHeight));
                        }
                    }
                }
                var heldRotation = drag.Rotation;
                var group = panel.GetComponent<CanvasGroup>(); group.interactable = group.blocksRaycasts = false;
                drag.OnDrag(pointer); Assert.That(Quaternion.Angle(drag.Rotation, heldRotation), Is.LessThan(.01f), "Lost tracking must lock model interaction too.");
                group.interactable = group.blocksRaycasts = true;
                raw.transform.rotation = Quaternion.identity; yield return null;
                var diagnosis = Json.Read<Diagnosis>(Resources.Load<TextAsset>("Fixtures/diagnosis.early_blight").text);
                diagnosis.PlantId = plant.Id; diagnosis.CreatedAt = DateTimeOffset.UtcNow; diagnosis.Advice.Severity = "medium";
                store.Apply(new DiagnosisEvent { PlantId = plant.Id, Diagnosis = diagnosis });
                Assert.That(twin.Target.SpotLevel, Is.EqualTo(2)); Assert.That(twin.Target.HoldPose || twin.Target.Greyed, Is.False);
                Assert.That(twin.Target.Droop, Is.Null); Assert.That(plant.DeviceOnline, Is.False);
                yield return new WaitForSecondsRealtime(.4f);
                Assert.That(Vector4.Distance(twin.CurrentLeafColor, TwinStateMapper.Yellow), Is.LessThan(.04f));
                typeof(ArGardenRuntime).GetMethod("ShowDiagnosis", flags).Invoke(runtime, new object[] { 0, diagnosis });
                Canvas.ForceUpdateCanvases();
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = output });
                var disease = ReadPanel(output); File.WriteAllBytes(TestEvidence.PathFor("phase09/ar-layout-disease.png"), disease.EncodeToPNG()); UnityEngine.Object.Destroy(disease);
                var healthy = Json.Read<Diagnosis>(Resources.Load<TextAsset>("Fixtures/diagnosis.healthy").text);
                healthy.PlantId = plant.Id; healthy.CreatedAt = DateTimeOffset.UtcNow;
                store.Apply(new DiagnosisEvent { PlantId = plant.Id, Diagnosis = healthy });
                Assert.That(twin.Target.SpotLevel, Is.Zero); yield return new WaitForSecondsRealtime(.4f);
                Assert.That(Vector4.Distance(twin.CurrentLeafColor, TwinStateMapper.Green), Is.LessThan(.04f));
                typeof(ArGardenRuntime).GetMethod("ShowDiagnosis", flags).Invoke(runtime, new object[] { 0, healthy }); Canvas.ForceUpdateCanvases();
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = output });
                var clean = ReadPanel(output); File.WriteAllBytes(TestEvidence.PathFor("phase09/ar-layout-healthy.png"), clean.EncodeToPNG());
                Assert.That(clean.GetPixels32().Count(c => c.g > c.r * 1.15f && c.g > c.b * 1.1f && c.g > 45), Is.GreaterThan(100), "Lit V3 leaves must remain visible and green in the AR render."); UnityEngine.Object.Destroy(clean);
                var uncertain = Json.Clone(healthy); uncertain.Id = Guid.NewGuid().ToString(); uncertain.Uncertain = true; uncertain.CreatedAt = DateTimeOffset.UtcNow;
                store.Apply(new DiagnosisEvent { PlantId = plant.Id, Diagnosis = uncertain }); Assert.That(twin.Target.SpotLevel, Is.Zero); Assert.That(twin.Target.Greyed, Is.True);
            }
            finally
            {
                camera.targetTexture = null; output.Release(); UnityEngine.Object.Destroy(output);
                UnityEngine.Object.Destroy(runtimeObject); UnityEngine.Object.Destroy(raw); UnityEngine.Object.Destroy(cameraObject);
            }
        }

        [UnityTest]
        public IEnumerator ArWorldPanelUsesMetersAndRendersLabels()
        {
            var target = new GameObject("Synthetic normalized target");
            target.transform.localScale = Vector3.one * .08f;
            var metric = ArMarkerSpace.CreateMetricRoot(target.transform, .08f);
            var runtimeObject = new GameObject("World panel visual check");
            var runtime = runtimeObject.AddComponent<ArGardenRuntime>();
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            typeof(ArGardenRuntime).GetField("font", flags).SetValue(runtime, View.font);
            typeof(ArGardenRuntime).GetMethod("BuildAnchor", flags).Invoke(runtime, new object[] { 0, "pot-01", metric });
            var panel = metric.GetComponentInChildren<Canvas>(true);
            panel.gameObject.SetActive(true);
            foreach (var node in panel.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
            var rect = panel.GetComponent<RectTransform>(); var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            Assert.That(Vector3.Distance(corners[0], corners[3]), Is.EqualTo(.18f).Within(.00001f));
            Assert.That(rect.position.y, Is.EqualTo(.12f).Within(.00001f));
            var cameraObject = new GameObject("World panel preview camera", typeof(Camera)); var camera = cameraObject.GetComponent<Camera>();
            camera.transform.position = new Vector3(0, .12f, -.45f); camera.cullingMask = 1 << 5;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black;
            camera.nearClipPlane = .01f; panel.worldCamera = camera;
            var output = new RenderTexture(1080, 1920, 24); output.Create(); camera.targetTexture = output;
            Texture2D withText = null, withoutText = null;
            try
            {
                Canvas.ForceUpdateCanvases(); yield return null;
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = output });
                withText = ReadPanel(output);
                File.WriteAllBytes(TestEvidence.PathFor("phase09/ar-world-panel.png"), withText.EncodeToPNG());
                foreach (var label in panel.GetComponentsInChildren<TMP_Text>()) label.enabled = false;
                Canvas.ForceUpdateCanvases(); yield return null;
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = output });
                withoutText = ReadPanel(output);
                var a = withText.GetPixels32(); var b = withoutText.GetPixels32(); int changed = 0;
                for (int i = 0; i < a.Length; i++) if (Math.Abs(a[i].r - b[i].r) + Math.Abs(a[i].g - b[i].g) + Math.Abs(a[i].b - b[i].b) > 60) changed++;
                Assert.That(changed, Is.GreaterThan(400), "World-space labels must produce visible glyph pixels, not just panel/button backgrounds.");
            }
            finally
            {
                camera.targetTexture = null; output.Release(); UnityEngine.Object.Destroy(output);
                if (withText) UnityEngine.Object.Destroy(withText); if (withoutText) UnityEngine.Object.Destroy(withoutText);
                UnityEngine.Object.Destroy(cameraObject); UnityEngine.Object.Destroy(runtimeObject); UnityEngine.Object.Destroy(target);
            }
        }

        static Texture2D ReadPanel(RenderTexture target)
        {
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target; var readback = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
                readback.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); readback.Apply(); return readback;
            }
            finally { RenderTexture.active = previous; }
        }

        [UnityTest]
        public IEnumerator ArHudReturnsToGardenAndDisposesAcrossTenSceneChanges()
        {
            var store = ServiceLocator.Store;
            for (int cycle = 0; cycle < 10; cycle++)
            {
                View.Select("plant-02"); yield return null;
                Button("TabAR").onClick.Invoke(); yield return Ready("AR");
                Assert.That(UnityEngine.Object.FindObjectsByType<ArGardenRuntime>(FindObjectsInactive.Include).Length, Is.EqualTo(1));
                var hud = GameObject.Find("AR Interaction HUD"); Assert.That(hud, Is.Not.Null);
                Assert.That(View.GetComponentsInChildren<Transform>(true).Single(t => t.name == "ARPanel").gameObject.activeInHierarchy, Is.False, "The former placeholder must not cover the camera or fallback HUD.");
                Assert.That(Node<Transform>("Loading").gameObject.activeInHierarchy, Is.False, "AR loads details on marker detection; a Main loading overlay must not cover the camera.");
                if (cycle == 0)
                {
                    var controls = hud.GetComponentsInChildren<RectTransform>(true).Single(t => t.name == "Capture controls");
                    // Batch Editor GameView is landscape; check the Android
                    // portrait reference layout without depending on that window.
                    var canvas = hud.GetComponent<Canvas>(); var scaler = hud.GetComponent<CanvasScaler>();
                    var priorMode = canvas.renderMode; var priorScaler = scaler.enabled;
                    canvas.renderMode = RenderMode.WorldSpace; scaler.enabled = false;
                    hud.GetComponent<RectTransform>().sizeDelta = scaler.referenceResolution;
                    controls.gameObject.SetActive(true); Canvas.ForceUpdateCanvases();
                    var capture = controls.GetComponentsInChildren<Button>().Single(button => button.name == "Button Chụp ảnh");
                    var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(hud.transform, capture.transform);
                    var hudRect = hud.GetComponent<RectTransform>().rect;
                    Assert.That(bounds.min.x, Is.GreaterThanOrEqualTo(hudRect.xMin));
                    Assert.That(bounds.max.x, Is.LessThanOrEqualTo(hudRect.xMax));
                    Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(hudRect.yMin), "Capture button must remain inside the screen, not below a default centered 100x100 controls root.");
                    Assert.That(bounds.max.y, Is.LessThanOrEqualTo(hudRect.yMax));
                    var safe = hud.GetComponentsInChildren<RectTransform>().Single(t => t.name == "AR safe controls");
                    var back = hud.GetComponentsInChildren<Button>().Single(b => b.name == "Button Về khu vườn");
                    foreach (float screenHeight in new[] { 1920f, 2362.5f })
                    {
                        hud.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, screenHeight); Canvas.ForceUpdateCanvases();
                        var footer = RectTransformUtility.CalculateRelativeRectTransformBounds(safe, back.transform);
                        var shutter = RectTransformUtility.CalculateRelativeRectTransformBounds(safe, capture.transform);
                        Assert.That(footer.min.y - safe.rect.yMin, Is.EqualTo(24).Within(.1f), "Footer must stay near the safe bottom on tall Honor screens too.");
                        Assert.That(shutter.min.y - footer.max.y, Is.EqualTo(24).Within(.1f));
                    }
                    hud.GetComponent<RectTransform>().sizeDelta = scaler.referenceResolution;
                    canvas.renderMode = priorMode; scaler.enabled = priorScaler; Canvas.ForceUpdateCanvases();
                    yield return RenderArHudPreview(hud.GetComponent<Canvas>());
                    controls.gameObject.SetActive(false);
                }
                hud.GetComponentsInChildren<Button>().Single(button => button.name == "Button Về khu vườn").onClick.Invoke();
                yield return Ready("Main");
                Assert.That(View.CurrentPage, Is.EqualTo("Garden"));
                Assert.That(View.SelectedPlant, Is.EqualTo("plant-02")); Assert.That(ServiceLocator.Store, Is.SameAs(store));
                Assert.That(UnityEngine.Object.FindObjectsByType<ArGardenRuntime>(FindObjectsInactive.Include), Is.Empty);
                Assert.That(GameObject.Find("AR Interaction HUD"), Is.Null);
            }
            Debug.Log("AR_HUD_LIFECYCLE_PASS: ten actual HUD back-button scene cycles; selection/store retained; AR runtime/HUD removed each cycle. Camera tracking and Profiler remain device checks.");
        }

        static IEnumerator RenderArHudPreview(Canvas hud)
        {
            var camera = Camera.main;
            var priorTarget = camera.targetTexture; var priorMode = hud.renderMode; var priorCamera = hud.worldCamera; var priorDistance = hud.planeDistance;
            var output = new RenderTexture(1080, 1920, 24); output.Create();
            Texture2D image = null;
            try
            {
                camera.targetTexture = output; hud.renderMode = RenderMode.ScreenSpaceCamera; hud.worldCamera = camera; hud.planeDistance = 1;
                Canvas.ForceUpdateCanvases(); yield return null;
                UnityEngine.Rendering.RenderPipeline.SubmitRenderRequest(camera, new UnityEngine.Rendering.Universal.UniversalRenderPipeline.SingleCameraRequest { destination = output });
                var priorActive = RenderTexture.active;
                try
                {
                    RenderTexture.active = output; image = new Texture2D(output.width, output.height, TextureFormat.RGB24, false);
                    image.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0); image.Apply();
                }
                finally { RenderTexture.active = priorActive; }
                Assert.That(image.GetPixels32().Count(pixel => pixel.r > 180 && pixel.g > 180 && pixel.b > 180), Is.GreaterThan(100), "AR status/back labels must be readable on the unavailable-camera background.");
                File.WriteAllBytes(TestEvidence.PathFor("phase09/ar-hud.png"), image.EncodeToPNG());
            }
            finally
            {
                hud.renderMode = priorMode; hud.worldCamera = priorCamera; hud.planeDistance = priorDistance; camera.targetTexture = priorTarget;
                output.Release(); UnityEngine.Object.Destroy(output); if (image) UnityEngine.Object.Destroy(image);
            }
        }
        [UnityTest]
        public IEnumerator ArTabsReturnToMainWithModelsAndSelection()
        {
            var store = ServiceLocator.Store;
            AssertModelVisible("V3Plantplant-01"); AssertModelVisible("V3Plantplant-02");
            foreach (var destination in new[] { "Garden", "Detail", "Settings", "Garden" })
            {
                View.Select("plant-02"); yield return null;
                Button("TabAR").onClick.Invoke(); yield return Ready("AR");
                Assert.That(View.arPlaceholder, Is.True);
                Button("Tab" + destination).onClick.Invoke(); yield return Ready("Main");
                Assert.That(View.arPlaceholder, Is.False); Assert.That(View.CurrentPage, Is.EqualTo(destination));
                Assert.That(View.SelectedPlant, Is.EqualTo("plant-02")); Assert.That(ServiceLocator.Store, Is.SameAs(store));
                if (destination == "Garden") { AssertModelVisible("V3Plantplant-01"); AssertModelVisible("V3Plantplant-02"); AssertModelVisible("V3Mapplant-01"); AssertModelVisible("V3Mapplant-02"); }
                if (destination == "Detail") AssertModelVisible("TwinViewport");
            }
            Button("TabAR").onClick.Invoke(); yield return Ready("AR"); Button("ARBack").onClick.Invoke(); yield return Ready("Main");
            Assert.That(View.CurrentPage, Is.EqualTo("Garden")); AssertModelVisible("V3Plantplant-02");
            string path = TestEvidence.PathFor("phase09/runtime-garden-after-ar.png"); ScreenCapture.CaptureScreenshot(path);
            for (int i = 0; i < 12; i++) yield return null;
            Debug.Log("NAVIGATION_RENDERING_PASS: Main/AR/Garden/Detail/Settings/ARBack; green GPU leaves and both map models; mock only.");
        }
    }
}
