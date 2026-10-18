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
            var empty = new GardenStore(); empty.SetConnection(ConnectionMode.Offline);
            View.Preview(empty, "Garden");
            AssertR11Missing("plant-01"); AssertR11Missing("plant-02");
            Assert.That(Node<TMP_Text>("GardenCount").text, Does.StartWith("00"));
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
            var command = new CommandStatus { CommandId = "review-timeout", PlantId = "plant-02", Action = "on", Status = "accepted", Duration = 5, RequestedAt = DateTimeOffset.UtcNow, AckedAt = DateTimeOffset.UtcNow };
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
                ServiceLocator.Store.Apply(new CommandStatus { CommandId = "off-" + error, PlantId = "plant-02", Action = "off", Status = "done", RequestedAt = DateTimeOffset.UtcNow, DoneAt = DateTimeOffset.UtcNow });
                // New mock session for the next failure case; no hardware transport exists.
                yield return WaitTask(ServiceLocator.App.Restart()); yield return null;
            }
        }
        [UnityTest]
        public IEnumerator ReviewR10SelectedPlantStatusRestoredAcrossScenes()
        {
            View.Select("plant-02"); yield return null;
            ServiceLocator.Store.Apply(new CommandStatus { CommandId = "review-selected", PlantId = "plant-02", Action = "on", Status = "accepted", Duration = 30, RequestedAt = DateTimeOffset.UtcNow });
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
                fake.Reply.SetResult(success ? ApiResult<PumpAccepted>.Success(new PumpAccepted { CommandId = "delayed-success", Status = "sent" }) : ApiResult<PumpAccepted>.Fail("DEVICE_OFFLINE", "Lỗi riêng cây 02."));
                yield return new WaitForSeconds(.6f);
                Assert.That(PumpText(), Does.Not.Contain("Lỗi riêng cây 02")); Assert.That(PumpText(), Does.Not.Contain("Đang gửi"));
                View.Select("plant-02"); yield return new WaitForSeconds(.6f);
                Assert.That(PumpText(), Does.Contain(success ? "Đang gửi" : "Lỗi riêng cây 02"));
                yield return WaitTask(ServiceLocator.App.Restart()); yield return null;
            }
        }
        string PumpText() => View.GetComponentsInChildren<TMPro.TMP_Text>(true).Single(t => t.name == "PumpStatus").text;
        static IEnumerator WaitTask(Task task) { while (!task.IsCompleted) yield return null; if (task.IsFaulted) throw task.Exception; }
        sealed class DeferredPumpApi : IGardenApi
        {
            readonly IGardenApi inner;
            public readonly TaskCompletionSource<ApiResult<PumpAccepted>> Reply = new TaskCompletionSource<ApiResult<PumpAccepted>>();
            public DeferredPumpApi(IGardenApi inner) { this.inner = inner; }
            public Task<ApiResult<PumpAccepted>> RequestPump(string id, string action, int? seconds, CancellationToken ct) => Reply.Task;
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
            var duplicate = ServiceLocator.App.Pump("plant-02", "on", 1, System.Threading.CancellationToken.None);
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
            string path = Path.GetFullPath("../evidence/runtime-garden-after-ar.png"); ScreenCapture.CaptureScreenshot(path);
            for (int i = 0; i < 12; i++) yield return null;
            Debug.Log("NAVIGATION_RENDERING_PASS: Main/AR/Garden/Detail/Settings/ARBack; green GPU leaves and both map models; mock only.");
        }
    }
}
