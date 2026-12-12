using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Twin;
using SmartGarden.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    // HTTP outcomes are controlled; native tests use generated frames without a camera.
    public sealed partial class SelfServicePlantsRuntimeTests
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        AppBootstrap app; GardenAppView view; ControlledApi api; GardenStore store;
        int priorMock; bool hadMock; string priorPage, priorPlant;
        static object Call(object o, string name, params object[] args) => o.GetType().GetMethod(name, Flags).Invoke(o, args);
        static T Field<T>(object o, string name) => (T)o.GetType().GetField(name, Flags).GetValue(o);
        static void Set(object o, string name, object value) => o.GetType().GetField(name, Flags).SetValue(o, value);
        static void Property(object o, string name, object value) => Set(o, "<" + name + ">k__BackingField", value);
        T Own<T>(T value) where T : UnityEngine.Object { owned.Add(value); return value; }
        T Node<T>(string name) where T : Component => view.GetComponentsInChildren<T>(true).Single(t => t.name == name);
        static PlantSummary Plant(int i, string name = null) => new PlantSummary { Id = "plant-" + i.ToString("00"), MarkerId = "pot-" + i.ToString("00"), Name = name ?? "Cà chua " + i, Species = "tomato", Map = new MapPosition { X = (i % 4) / 4f, Y = (i % 3) / 3f }, Health = new Health { State = "unknown", Components = new HealthComponents() } };
        [UnitySetUp] public IEnumerator Setup()
        {
            hadMock = PlayerPrefs.HasKey("sg.v2.mock"); priorMock = PlayerPrefs.GetInt("sg.v2.mock");
            priorPage = NavigationState.MainPage; priorPlant = NavigationState.SelectedPlantId;
            PlayerPrefs.SetInt("sg.v2.mock", 1); NavigationState.MainPage = "Garden"; NavigationState.SelectedPlantId = "plant-01";
            SceneManager.LoadScene("Bootstrap");
            float until = Time.realtimeSinceStartup + 20;
            while (!(app = ServiceLocator.App) || SceneManager.GetActiveScene().name != "Main" || !(view = UnityEngine.Object.FindAnyObjectByType<GardenAppView>()))
            { Assert.That(Time.realtimeSinceStartup, Is.LessThan(until)); yield return null; }
            yield return null; yield return null;
            api = new ControlledApi(TestEvidence.PathFor("self-service/mock-" + Guid.NewGuid() + ".json"));
            store = new GardenStore(); store.SetConnection(ConnectionMode.Mock); store.ReplacePlants(new List<PlantSummary> { Plant(1), Plant(2), Plant(3) });
            app.Api.Dispose();
            Property(app, "Store", store); Property(app, "Api", api); Property(app, "Cache", new GardenCache("self-service-test-" + Guid.NewGuid(), "no-secret", false));
            Call(view, "ConnectStore"); view.Select("plant-03"); yield return null;
        }
        [UnityTearDown] public IEnumerator Teardown()
        {
            foreach (var item in owned.AsEnumerable().Reverse()) if (item) UnityEngine.Object.Destroy(item); owned.Clear();
            if (app) UnityEngine.Object.Destroy(app.gameObject);
            if (hadMock) PlayerPrefs.SetInt("sg.v2.mock", priorMock); else PlayerPrefs.DeleteKey("sg.v2.mock");
            NavigationState.MainPage = priorPage; NavigationState.SelectedPlantId = priorPlant;
            yield return null;
        }
        static IEnumerator Await(Task task) { while (!task.IsCompleted) yield return null; if (task.IsFaulted) throw task.Exception; }
        [UnityTest] public IEnumerator SensorPickerIgnoresCancelledScansAndPreservesExistingBinding()
        {
            MobileProfile(960, 1920);
            var later = new TaskCompletionSource<ApiResult<List<AvailableDevice>>>();
            api.NextDevices = later.Task;
            view.OpenPlantForm(null);
            yield return null;
            Assert.That(api.NextDevices, Is.Not.Null, "Opening the form must not start a scan");
            Node<TMP_InputField>("PlantNameInput").text = "Cà chua ban công";
            ClickVisible("PlantDeviceChoice");
            Assert.That(api.NextDevices, Is.Null);
            Assert.That(Node<Button>("SavePlantForm").interactable, Is.False);
            ClickVisible("PlantDeviceSkip");
            var channels = ApiResult<List<AvailableDevice>>.Success(new List<AvailableDevice> {
                new AvailableDevice { Id = "esp32-01-ch2", Soil = 43.5f },
                new AvailableDevice { Id = "esp32-01-ch3", SoilRaw = 0 }
            });
            later.SetResult(channels);
            yield return null;
            Assert.That(Node<RectTransform>("PlantDeviceResults").childCount, Is.Zero);
            Assert.That(Node<Button>("SavePlantForm").interactable, Is.True);
            api.NextDevices = Task.FromResult(ApiResult<List<AvailableDevice>>.Fail("DEVICE_OFFLINE", "Mạch đang ngoại tuyến. Kiểm tra nguồn và Wi-Fi."));
            ClickVisible("PlantDeviceChoice"); yield return null;
            Assert.That(Node<TMP_Text>("PlantDeviceHelp").text, Does.Contain("ngoại tuyến"));
            MobileCapture("sensors-offline");
            api.NextDevices = Task.FromResult(channels);
            ClickVisible("PlantDeviceChoice"); yield return null;
            Assert.That(Node<TMP_Text>("PlantDeviceOption0Text").text, Does.Contain("Kênh 2"));
            Assert.That(Node<TMP_Text>("PlantDeviceOption1Text").text, Does.EndWith("0"));
            MobileCapture("sensors-picker");
            ClickVisible("PlantDeviceOption0"); yield return null;
            Assert.That(Field<AvailableDevice>(view, "chosenDevice").Id, Is.EqualTo("esp32-01-ch2"));
            Assert.That(Node<TMP_InputField>("PlantNameInput").text, Is.EqualTo("Cà chua ban công"));
            MobileCapture("sensors-selected");
            ClickVisible("PlantDeviceSkip");
            Assert.That(Field<AvailableDevice>(view, "chosenDevice"), Is.Null);
            var plant = Plant(3); plant.DeviceId = "esp32-01";
            Assert.That(app.ApplyPlantMutation(store, plant), Is.True);
            view.OpenPlantForm(plant.Id); yield return null;
            ClickVisible("PlantDeviceChoice"); yield return null;
            ClickVisible("PlantDeviceSkip");
            Assert.That(Field<AvailableDevice>(view, "chosenDevice").Id, Is.EqualTo(plant.DeviceId));
            ClickVisible("PlantFormBack");
            view.Navigate("Settings"); yield return new WaitForSecondsRealtime(.4f);
            MobileHit("SetupWifi");
            MobileCapture("wifi-settings");
            ClickVisible("SetupWifi");
            Assert.That(Node<TMP_Text>("ToastText").text, Does.Contain("Android"));
        }

        [UnityTest] public IEnumerator ConfirmedMutationSurvivesFailedGetAndStaleGetArrivingLast()
        {
            var old = new TaskCompletionSource<ApiResult<List<PlantSummary>>>(); api.NextPlants = old.Task;
            var staleRefresh = app.Refresh(CancellationToken.None);
            view.OpenPlantForm(null); Node<TMP_InputField>("PlantNameInput").text = "Cây tự thêm";
            yield return Await((Task)Call(view, "SavePlantForm"));
            string id = api.LastSaved.Id;
            Assert.That(store.Plant(id)?.Name, Is.EqualTo("Cây tự thêm")); Assert.That(app.Cache.Plants().Any(p => p.Id == id), Is.True);
            old.SetResult(ApiResult<List<PlantSummary>>.Success(new List<PlantSummary> { Plant(1), Plant(2) })); yield return Await(staleRefresh);
            Assert.That(store.Plant(id), Is.Not.Null, "A GET started before POST cannot remove the confirmed plant");
            yield return Await((Task)Call(view, "Archive", id));
            Assert.That(store.Plant(id), Is.Null); Assert.That(app.Cache.Plants().Any(p => p.Id == id), Is.False);
            Assert.That(view.CurrentPage, Is.EqualTo("Garden"));
        }
        [UnityTest] public IEnumerator AmbiguousCreateKeepsRequestIdAndDoesNotCreateDuplicateOnUserRetry()
        {
            api.AmbiguousOnce = true; view.OpenPlantForm(null); Node<TMP_InputField>("PlantNameInput").text = "Mạng chập chờn";
            yield return Await((Task)Call(view, "SavePlantForm"));
            string request = api.Requests.Single(); Assert.That(Node<TMP_Text>("PlantFormError").text, Does.Contain("Lưu lại"));
            yield return Await((Task)Call(view, "SavePlantForm"));
            Assert.That(api.Requests.Count, Is.EqualTo(2)); Assert.That(api.Requests.Last(), Is.EqualTo(request));
            Assert.That(store.Plants.Count(p => p.Name == "Mạng chập chờn"), Is.EqualTo(1));
        }
        [UnityTest] public IEnumerator DelayedMarkerFromPreviousGardenCannotPopulateNewCache()
        {
            var delayed = new TaskCompletionSource<ApiResult<byte[]>>(); api.NextMarker = delayed.Task;
            var pending = app.Marker("plant-03", true, CancellationToken.None);
            var replacement = new GardenStore(); replacement.ReplacePlants(new List<PlantSummary> { Plant(3, "Vườn mới") });
            var cache = new GardenCache("different-garden-" + Guid.NewGuid(), "different-key", false);
            Property(app, "Store", replacement); Property(app, "Cache", cache);
            Assert.That(app.ApplyPlantMutation(store, Plant(4)), Is.False);
            delayed.SetResult(ApiResult<byte[]>.Success(new byte[] { 1, 2, 3 })); yield return Await(pending);
            Assert.That(pending.Result.Error.Code, Is.EqualTo("SOURCE_CHANGED")); Assert.That(cache.Marker("pot-03", true), Is.Null);
            Assert.That(replacement.Plant("plant-04"), Is.Null);
        }
        [UnityTest] public IEnumerator RebindingFencesDelayedAlertGetAndQueuedAlertEvent()
        {
            var profile = Plant(3);
            var initial = DateTimeOffset.Parse("2026-11-09T00:00:00Z");
            profile.DeviceId = "sensor-a"; profile.DeviceBoundAt = initial;
            Assert.That(app.ApplyPlantMutation(store, profile), Is.True);

            var oldResponse = new TaskCompletionSource<ApiResult<List<Alert>>>();
            api.NextAlerts = oldResponse.Task;
            var pending = app.RefreshAlerts(profile.Id, CancellationToken.None);
            var replacement = Json.Clone(profile);
            replacement.DeviceId = "sensor-b"; replacement.DeviceBoundAt = initial.AddSeconds(2);
            Assert.That(app.ApplyPlantMutation(store, replacement), Is.True);
            var returned = Json.Clone(profile); returned.DeviceBoundAt = initial.AddSeconds(4);
            Assert.That(app.ApplyPlantMutation(store, returned), Is.True);
            oldResponse.SetResult(ApiResult<List<Alert>>.Success(new List<Alert> { new Alert { Kind = "heat", CreatedAt = initial.AddSeconds(5) } }));
            yield return Await(pending);
            store.Apply(new AlertEvent { PlantId = profile.Id, Kind = "soil_dry", Time = initial.AddSeconds(1) });
            Assert.That(store.Alerts(profile.Id), Is.Empty);

            api.NextAlerts = Task.FromResult(ApiResult<List<Alert>>.Success(new List<Alert> {
                new Alert { Kind = "chill", CreatedAt = initial.AddSeconds(3) }, new Alert { Kind = "cold", CreatedAt = initial.AddSeconds(6) }
            }));
            yield return Await(app.RefreshAlerts(profile.Id, CancellationToken.None));
            store.Apply(new AlertEvent { PlantId = profile.Id, Kind = "humid", Time = initial.AddSeconds(7) });
            Assert.That(store.Alerts(profile.Id).Select(a => a.Kind), Is.EquivalentTo(new[] { "cold", "humid" }));
        }
        [UnityTest] public IEnumerator PumpConfirmRejectsRebindAndDelayedOnCannotClearCurrentOff()
        {
            const string id = "plant-03";
            var readingTime = DateTimeOffset.UtcNow.AddSeconds(-1);
            var time = readingTime.AddDays(-1);
            PlantSummary Profile(string device, DateTimeOffset boundAt, bool running = false)
            {
                var profile = Plant(3); profile.DeviceId = device; profile.DeviceBoundAt = boundAt;
                profile.Latest = new Latest { Time = readingTime, ReceivedAt = readingTime, PumpOn = running }; profile.DeviceOnline = device != null;
                return profile;
            }
            var stale = Profile("esp32-01-ch2", time);
            stale.Latest.Time = readingTime.AddMinutes(-10);
            stale.Latest.ReceivedAt = stale.Latest.Time;
            Assert.That(app.ApplyPlantMutation(store, stale), Is.True);
            view.Select(id); yield return null; store.SetConnection(ConnectionMode.Mock);
            Assert.That(Node<TMP_Text>("UpdateAge").text, Does.Contain("Số đo cũ"));
            Assert.That(Node<Button>("PumpOn").interactable, Is.False);
            Assert.That(Node<Button>("PumpOff").interactable, Is.True);
            Assert.That(app.ApplyPlantMutation(store, Profile("esp32-01-ch2", time)), Is.True);
            Node<Button>("PumpOn").onClick.Invoke();
            Assert.That(Node<RectTransform>("Modal").gameObject.activeSelf, Is.True);
            Assert.That(Node<TMP_Text>("ModalText").text, Does.StartWith("ESP32 01 · Kênh 2"));
            var queuedConfirmation = Field<Action>(view, "confirmAction");
            Assert.That(app.ApplyPlantMutation(store, Profile(null, time.AddSeconds(1))), Is.True);
            var rebound = Profile("esp32-01-ch2", time.AddSeconds(2));
            Assert.That(app.ApplyPlantMutation(store, rebound), Is.True);
            Assert.That(Node<RectTransform>("Modal").gameObject.activeSelf, Is.False);
            Node<Button>("ModalConfirm").onClick.Invoke(); queuedConfirmation();
            Assert.That(api.PumpRequests, Is.Empty, "A queued callback from the old confirmation must not submit ON, even when the device ID returns");

            var oldOn = new TaskCompletionSource<ApiResult<PumpAccepted>>(); api.NextPump = oldOn.Task;
            Node<Button>("PumpOn").onClick.Invoke(); Node<Button>("ModalConfirm").onClick.Invoke();
            Assert.That(api.PumpRequests.Single().expected.DeviceBoundAt, Is.EqualTo(rebound.DeviceBoundAt));
            Assert.That(store.PumpPending(id, "on"), Is.True);

            var current = Profile("sensor-b", time.AddSeconds(3), true);
            Assert.That(app.ApplyPlantMutation(store, current), Is.True);
            Assert.That(store.PumpPending(id, "on"), Is.False);
            store.HoldPump(id, 95, true);
            var currentOff = new TaskCompletionSource<ApiResult<PumpAccepted>>(); api.NextPump = currentOff.Task;
            Assert.That(Node<Button>("PumpOff").interactable, Is.True);
            Node<Button>("PumpOff").onClick.Invoke();
            Assert.That(api.PumpRequests.Last().action, Is.EqualTo("off"));
            Assert.That(api.PumpRequests.Last().expected, Is.Null);
            Assert.That(store.PumpPending(id, "off"), Is.True);
            oldOn.SetResult(ApiResult<PumpAccepted>.Fail("NETWORK", "Old binding")); yield return null;
            Assert.That(store.PumpPending(id, "off"), Is.True);
            Assert.That(store.PumpUncertain(id), Is.True);
            Assert.That(store.PumpError(id), Is.Null);

            var command = new CommandStatus { CommandId = "stop-current", PlantId = id, Action = "off", Status = "done", Binding = PumpBinding.From(current), RequestedAt = DateTimeOffset.UtcNow, DoneAt = DateTimeOffset.UtcNow };
            api.NextCommand = Task.FromResult(ApiResult<CommandStatus>.Success(command));
            currentOff.SetResult(ApiResult<PumpAccepted>.Success(command)); yield return null; yield return null;
            Assert.That(store.PumpPending(id, "off"), Is.False);
            Assert.That(store.PumpUncertain(id), Is.False);
            Assert.That(store.Plant(id).Latest.PumpOn, Is.False);
        }
        [UnityTest] public IEnumerator LiveRosterPollingAcceptsAnotherClientsCreateAndEmptyArchiveSnapshot()
        {
            using var cancellation = new CancellationTokenSource();
            api.NextPlants = Task.FromResult(ApiResult<List<PlantSummary>>.Success(new List<PlantSummary> { Plant(4) }));
            var loop = (Task)typeof(AppBootstrap).GetMethod("ReconcileRoster", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { api, store, app.Cache, cancellation.Token });
            float deadline = Time.realtimeSinceStartup + 8;
            while (store.Plant("plant-04") == null) { Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline)); yield return null; }
            Assert.That(store.Plants.Count(), Is.EqualTo(1)); Assert.That(app.Cache.Plants().Single().Id, Is.EqualTo("plant-04"));
            api.NextPlants = Task.FromResult(ApiResult<List<PlantSummary>>.Success(new List<PlantSummary>())); deadline = Time.realtimeSinceStartup + 8;
            while (store.Plants.Any()) { Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline)); yield return null; }
            Assert.That(app.Cache.Plants(), Is.Empty); cancellation.Cancel(); yield return Await(loop);
        }
        enum NativeView { Standard, PullBack }

        [UnityTest] public IEnumerator NativeThirdMarkerDataAndTrackerLoadWithoutCamera() => NativeMarkers(false);
        [UnityTest] public IEnumerator NativeMonochromeThirdMarkerDataAndTrackerLoadWithoutCamera() => NativeMarkers(true);
        [UnityTest] public IEnumerator NativeRecognizesTwoMonochromeMarkerIdsFromSyntheticFrames() =>
            NativeMarkers(true, "native-monochrome-recognition", NativeView.Standard, SingleMarkerPhases("pot-03", "pot-04"));
        [UnityTest] public IEnumerator NativeRecognizesPot04FirstFromSyntheticFrames() =>
            NativeMarkers(true, "native-pot04-first", NativeView.Standard, SingleMarkerPhases("pot-04", "pot-03"));
        [UnityTest] public IEnumerator FourMarkersNativeRecognizesDistinctIdsInSameSyntheticFrame()
        {
            app.Config.useMock = false;
            store.SetConnection(ConnectionMode.Live);
            yield return NativeSeedMarkerMigration("native-live-seed-migration");
        }

        IEnumerator NativeSeedMarkerMigration(string evidence, IReadOnlyDictionary<string, byte[]> supplied = null)
        {
            var old = new Dictionary<string, byte[]>
            {
                ["retired-01"] = RetiredSeedPng("pot-01"),
                ["retired-02"] = RetiredSeedPng("pot-02")
            };
            var empty = Array.Empty<string>();
            var first = new[] { "pot-01" };
            var second = new[] { "pot-02" };
            var third = new[] { "pot-03" };
            var fourth = new[] { "pot-04" };
            var all = new[] { "pot-01", "pot-02", "pot-03", "pot-04" };
            var frames = new[] { new[] { "retired-01" }, new[] { "retired-02" }, empty,
                second, empty, first, empty, third, empty, fourth, empty, all, empty,
                new[] { "retired-02", "retired-01" }, empty };
            var expected = new[] { empty, empty, empty, second, empty, first, empty, third, empty, fourth, empty,
                all, empty, empty, empty };
            yield return NativeMarkersWithExport(supplied == null, evidence, NativeView.PullBack,
                false, frames, supplied, old, expected);
        }

        static byte[] RetiredSeedPng(string markerId) => File.ReadAllBytes(Path.GetFullPath(
            "../test-fixtures/markers/retired/" + markerId + ".png"));
        [UnityTest] public IEnumerator FourMarkersNativeHighContrastPot03To06InSameFrame() =>
            NativeMarkers(true, "native-high-contrast-03-06", NativeView.Standard, Array.Empty<string>(), new[] { "pot-03", "pot-04", "pot-05", "pot-06" }, Array.Empty<string>());

        static string[][] SingleMarkerPhases(string first, string second) => new[] { Array.Empty<string>(), new[] { first },
            Array.Empty<string>(), new[] { second }, Array.Empty<string>(), new[] { first }, Array.Empty<string>() };

        IEnumerator NativeMarkers(bool monochrome, string recognitionEvidence = null, NativeView shot = NativeView.Standard, params string[][] phases) =>
            NativeMarkersWithExport(monochrome, recognitionEvidence, shot, false, phases);

        [UnityTest] public IEnumerator MarkerNativeUsesIssuedFixturePngAfterColdReload() =>
            NativeMarkersWithExport(true, "native-export-cache-restart-pot04", NativeView.Standard, true, SingleMarkerPhases("pot-04", "pot-03"));

        [UnityTest] public IEnumerator LiveSeedMarkerCachePersistsAcrossSeparateEditorProcesses()
        {
            app.Config.useMock = false;
            store.SetConnection(ConnectionMode.Live);
            var blank = Array.Empty<string>();
            yield return NativeMarkersWithExport(true, "native-live-seed-cold-restart", NativeView.PullBack, true,
                new[] { blank, new[] { "pot-01", "pot-02", "pot-03", "pot-04" }, blank },
                persistedScope: "qa-native-live-seed-0721-" + SeedQaArtworkScope());
        }

        IEnumerator NativeMarkersWithExport(bool monochrome, string recognitionEvidence, NativeView shot, bool verifyExportRestart,
            string[][] phases, IReadOnlyDictionary<string, byte[]> supplied = null,
            IReadOnlyDictionary<string, byte[]> retired = null, string[][] expectedPhases = null, string persistedScope = null)
        {
            var assembly = typeof(easyar.ImageTargetController).Assembly;
            var licenseFile = Path.GetFullPath("../../../resources/private/easyar-license-v2.txt");
            if (!File.Exists(licenseFile)) licenseFile = Path.GetFullPath("../../../resources/private/easyar-license.txt");
            if (!File.Exists(licenseFile)) Assert.Ignore("No existing private license; native test not attempted.");
            string license = File.ReadAllText(licenseFile).Trim(); var engine = assembly.GetType("easyar.Engine"); var os = assembly.GetType("easyar.EngineOperatingSystem");
            bool eligible = (bool)engine.GetMethod("isLicenseKeyMatched", BindingFlags.Public | BindingFlags.Static).Invoke(null, new object[] { license, Application.identifier, easyar.SenseLibrary.Variant, Enum.Parse(os, "Windows") });
            if (!eligible) Assert.Ignore("Existing license does not authorize Windows; no bypass.");
            Assert.That(easyar.EasyARController.Initialize(license), Is.True, "Normal licensed SDK initialization"); license = null;
            var runtime = Own(new GameObject("Native marker loader, no camera session")).AddComponent<ArGardenRuntime>(); runtime.enabled = false;
            Set(runtime, "font", view.font); Set(runtime, "app", app); Set(runtime, "store", store); Set(runtime, "sceneLifetime", CancellationTokenSource.CreateLinkedTokenSource(app.Token));
            Call(runtime, "BuildHud"); Own(Field<Canvas>(runtime, "hud").gameObject);
            var filter = Own(new GameObject("Native image tracker, no frame source")).AddComponent<easyar.ImageTrackerFrameFilter>();
            object config = Activator.CreateInstance(assembly.GetType("easyar.ImageTrackerConfig"));
            var tracker = assembly.GetType("easyar.ImageTracker").GetMethod("createWithConfig", BindingFlags.Public | BindingFlags.Static).Invoke(null, new[] { config }); ((IDisposable)config).Dispose();
            Set(filter, "tracker", tracker); filter.SimultaneousNum = ArGardenRuntime.MaxTrackedPlants; Set(runtime, "tracker", filter);
            var ids = (expectedPhases ?? phases).SelectMany(frame => frame).Distinct().DefaultIfEmpty("pot-03").ToArray();
            var plants = ids.Select(id => Plant(int.Parse(id.Substring(4)))).ToList();
            store.ReplacePlants(plants);
            var references = new Dictionary<string, Texture2D>();
            var issuedPng = new Dictionary<string, byte[]>();
            foreach (var plant in plants)
            {
                var id = plant.MarkerId;
                bool seed = id == "pot-01" || id == "pot-02";
                var path = seed ? $"Assets/_Project/Resources/Markers/{id}.png" :
                    id == "pot-05" || id == "pot-06" ? $"Assets/_Project/Tests/PlayMode/{id}.png" : // backend.app.markers.target_png, Pillow 13.0.0
                    monochrome ? $"../../docs/reviews/evidence/selfserve-plants-20261107-backend/{id}.png" : "../test-fixtures/markers/pot-03-color.png";
                var png = issuedPng[id] = supplied != null ? supplied[id] : File.ReadAllBytes(Path.GetFullPath(path));
                // Simulate the as-yet-unupdated Live API for the two seed IDs.
                api.MarkersByPlant[plant.Id] = retired != null && supplied == null && seed
                    ? retired["retired-" + id.Substring(4)] : png;
                var reference = references[id] = Own(new Texture2D(2, 2, TextureFormat.RGB24, false));
                Assert.That(reference.LoadImage(png), Is.True, id);
            }
            using var hash = SHA256.Create();
            var digests = issuedPng.ToDictionary(pair => pair.Key, pair => DigestMarkerProof(pair.Value));
            bool previousProcessCache = false;
            string liveRestartRecord = null;
            Dictionary<string, string> liveCachedBefore = null;
            int processId = System.Diagnostics.Process.GetCurrentProcess().Id;
            int? livePriorPid = null;
            if (verifyExportRestart)
            {
                app.Config.useMock = false;
                // A stable scope in the isolated QA profile also lets the final
                // run validate the marker cache written by a prior Editor process.
                string scope = persistedScope ?? "native-printed-honor-fixture-20261207";
                var firstCache = new GardenCache(scope, "fixture-no-secret", false);
                previousProcessCache = plants.All(plant => firstCache.Marker(plant.MarkerId)?.SequenceEqual(api.MarkersByPlant[plant.Id]) == true);
                if (persistedScope != null)
                {
                    liveCachedBefore = ids.ToDictionary(id => id, id => DigestMarkerProof(firstCache.Marker(id)));
                    liveRestartRecord = Path.Combine(Application.persistentDataPath, scope + ".json");
                    if (File.Exists(liveRestartRecord))
                    {
                        var prior = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(liveRestartRecord));
                        livePriorPid = (int?)prior["process_id"];
                        Assert.That(livePriorPid.HasValue, Is.True);
                        Assert.That(livePriorPid.Value, Is.Not.EqualTo(processId));
                        Assert.That(previousProcessCache, Is.True, "The new Editor process must see all four exact cached PNGs before writing.");
                    }
                }
                firstCache.Save(plants);
                Property(app, "Cache", firstCache);
                Call(view, "ConnectStore");
                foreach (var plant in plants)
                {
                    yield return Await((Task)Call(view, "ShowMarker", plant.Id));
                    var export = Field<byte[]>(view, "markerPng");
                    Assert.That(export, Is.EqualTo(api.MarkersByPlant[plant.Id]), "The sheet exports the issued bytes, not its preview texture");
                    Assert.That(firstCache.Marker(plant.MarkerId), Is.EqualTo(export));
                    var preview = (Texture2D)Node<RawImage>("MarkerImage").texture;
                    Assert.That(preview.GetPixels32(), Is.EqualTo(references[plant.MarkerId].GetPixels32()), "Sheet RGB must equal the issued marker");
                    File.WriteAllBytes(TestEvidence.PathFor("marker-handoff/" + plant.MarkerId + "-vuon-kiem-thu-honor-20261207.png"), export);
                    Call(view, "CloseMarkerSheet");
                }
                // Replace the in-memory roster, cache object and transport. The AR target
                // loads from disk while the replacement transport has no marker data.
                var restartedCache = new GardenCache(scope, "fixture-no-secret", false);
                store = new GardenStore(restartedCache.PhotoNamespace);
                store.ReplacePlants(restartedCache.Plants());
                store.SetConnection(ConnectionMode.Offline);
                Assert.That(store.Plants.Select(p => (p.Id, p.MarkerId)), Is.EqualTo(plants.OrderBy(p => p.Id).Select(p => (p.Id, p.MarkerId))));
                api = new ControlledApi(TestEvidence.PathFor("marker-handoff/restart-transport.json"));
                Property(app, "Api", api);
                Property(app, "Store", store);
                Property(app, "Cache", restartedCache);
                Call(view, "ConnectStore");
                Set(runtime, "store", store);
                foreach (var plant in persistedScope == null ? plants.Where(plant => plant.Id == "plant-04") : plants)
                {
                    yield return Await((Task)Call(view, "ShowMarker", plant.Id));
                    Assert.That(Field<byte[]>(view, "markerPng"), Is.EqualTo(restartedCache.Marker(plant.MarkerId)));
                    Call(view, "CloseMarkerSheet");
                }
            }
            if (monochrome && digests.TryGetValue("pot-03", out var issued)) Assert.That(issued, Is.EqualTo("7da36b8c8972507dc79b4c18c2372a72f2c7e795db793c11dadbf0f1c32e48df"));
            if (verifyExportRestart) Assert.That(digests["pot-04"], Is.EqualTo("c8c06476cf58b0f412de143430971ba60ea5cc4e52b88b057d194ef136b49c54"));
            if (digests.TryGetValue("pot-05", out var fifth)) Assert.That(fifth, Is.EqualTo("ee69b7f81e4dd34a52384c25fcf94a325d6ac363bae249ae1b9ea3caad657c6e"));
            if (digests.TryGetValue("pot-06", out var sixth)) Assert.That(sixth, Is.EqualTo("96f967dc179fc6f3e4d44fe864a74a66f260581044cf067600f8eaec2565eaaa"));
            var loaded = new HashSet<easyar.ImageTargetController>();
            var unloaded = new HashSet<easyar.ImageTargetController>();
            var dataLoaded = new HashSet<string>();
            var rgbDigests = new Dictionary<string, string>();
            filter.TargetLoad += (target, success) => { if (success) loaded.Add(target); Call(runtime, "MarkerLoaded", target, success); };
            filter.TargetUnload += (target, success) => { if (success) unloaded.Add(target); };
            var scheduler = typeof(easyar.EasyARController).GetMethod("RunScheduler", BindingFlags.NonPublic | BindingFlags.Static);
            try
            {
                Call(runtime, "ReconcileTargets");
                var entries = Field<IDictionary>(runtime, "registeredMarkers");
                foreach (var id in ids)
                {
                    var target = Field<easyar.ImageTargetController>(entries[id], "Target");
                    Assert.That(target.Source, Is.TypeOf<easyar.ImageTargetController.Texture2DSourceData>());
                    var source = (easyar.ImageTargetController.Texture2DSourceData)target.Source;
                    Assert.That(source.Texture.format, Is.EqualTo(TextureFormat.RGB24)); Assert.That(source.Name, Is.EqualTo(id));
                    var reference = references[id];
                    var pixels = source.Texture.GetPixels32();
                    Assert.That(MemoryMarshal.AsBytes(pixels.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(reference.GetPixels32().AsSpan())), Is.True, "Native texture normalization must preserve every pixel of " + id);
                    if (verifyExportRestart || supplied != null || retired != null)
                        rgbDigests[id] = BitConverter.ToString(hash.ComputeHash(source.Texture.GetRawTextureData())).Replace("-", "").ToLowerInvariant();
                    target.TargetDataLoad += success => { if (success) dataLoaded.Add(id); };
                    if (monochrome && id != "pot-01" && id != "pot-02")
                    {
                        Assert.That(reference.width, Is.EqualTo(945)); Assert.That(reference.height, Is.EqualTo(945));
                        Assert.That(pixels.All(pixel => pixel.r == pixel.g && pixel.g == pixel.b && (pixel.r == 0 || pixel.r == 255)), Is.True);
                        Assert.That(pixels.Select(pixel => pixel.r).Distinct().Count(), Is.EqualTo(2));
                    }
                }
                float deadline = Time.realtimeSinceStartup + 20;
                while (loaded.Count < ids.Length && Time.realtimeSinceStartup < deadline) { scheduler.Invoke(null, null); yield return null; }
                Assert.That(dataLoaded, Is.EquivalentTo(ids)); Assert.That(loaded.Count, Is.EqualTo(ids.Length));
                Assert.That(filter.SimultaneousNum, Is.EqualTo(ArGardenRuntime.MaxTrackedPlants), "Native tracker limit, not registered target count");
                foreach (var id in ids)
                {
                    var target = Field<easyar.ImageTargetController>(entries[id], "Target");
                    Assert.That(loaded, Does.Contain(target)); Assert.That(filter.Targets, Does.Contain(target));
                    Assert.That(target.Size.x, Is.EqualTo(.08f).Within(.000001));
                    Assert.That(Field<Texture2D>(entries[id], "Texture"), Is.Null, "Release texture after successful native data load: " + id);
                }
                if (retired != null)
                {
                    File.WriteAllText(TestEvidence.PathFor("marker-handoff/" + recognitionEvidence + "-loaded.json"),
                        Newtonsoft.Json.JsonConvert.SerializeObject(new
                        {
                            markers_sha256 = digests,
                            retired_png_sha256 = retired.ToDictionary(pair => pair.Key, pair => DigestMarkerProof(pair.Value)),
                            registered_rgb_bottom_up_sha256 = rgbDigests,
                            native_loaded_marker_ids = ids,
                            simultaneous_slots = filter.SimultaneousNum
                        }, Newtonsoft.Json.Formatting.Indented));
                }
                if (phases.Length > 0)
                {
                    var camera = Own(new GameObject("Synthetic marker camera", typeof(Camera))).GetComponent<Camera>(); camera.enabled = false;
                    Set(runtime, "arCamera", camera);
                    if (retired != null)
                    {
                        foreach (var pair in retired)
                        {
                            var reference = references[pair.Key] = Own(new Texture2D(2, 2, TextureFormat.RGB24, false));
                            Assert.That(reference.LoadImage(pair.Value), Is.True, pair.Key);
                        }
                    }
                    yield return RecognizeSyntheticFrames(tracker, filter, runtime, references, phases, recognitionEvidence,
                        shot, expectedPhases, persistedScope != null);
                }
                foreach (var id in ids) Call(runtime, "RemoveMarker", entries[id]);
                deadline = Time.realtimeSinceStartup + 10;
                while (unloaded.Count < ids.Length && Time.realtimeSinceStartup < deadline) { scheduler.Invoke(null, null); yield return null; }
                Assert.That(unloaded, Is.EquivalentTo(loaded)); Assert.That(filter.Targets, Is.Empty);
                if (retired != null)
                {
                    File.WriteAllText(TestEvidence.PathFor("marker-handoff/" + recognitionEvidence + "-registered.json"), Newtonsoft.Json.JsonConvert.SerializeObject(new
                    {
                        mode = supplied == null ? "Live synthetic transport with old seed PNGs" : "Mock profile with two additional plants",
                        markers_sha256 = digests,
                        retired_png_sha256 = retired.ToDictionary(pair => pair.Key, pair => DigestMarkerProof(pair.Value)),
                        registered_rgb_bottom_up_sha256 = rgbDigests, registered_and_unloaded_marker_ids = ids,
                        simultaneous_slots = filter.SimultaneousNum, synthetic_frame_trace = "self-service/" + recognitionEvidence + ".json",
                        camera_started = false
                    }, Newtonsoft.Json.Formatting.Indented));
                }
                if (liveRestartRecord != null)
                {
                    string proof = Newtonsoft.Json.JsonConvert.SerializeObject(new
                    {
                        process_id = processId,
                        prior_process_id = livePriorPid,
                        proof_scope = persistedScope,
                        cached_png_sha256_before = liveCachedBefore,
                        issued_png_sha256 = digests,
                        registered_rgb_bottom_up_sha256 = rgbDigests,
                        verified_prior_process = livePriorPid.HasValue && previousProcessCache,
                        verified_offline_roster_and_empty_transport = true,
                        marker_ids = ids,
                        synthetic_frame_trace = "self-service/" + recognitionEvidence + ".json"
                    }, Newtonsoft.Json.Formatting.Indented);
                    File.WriteAllText(liveRestartRecord, proof);
                    File.WriteAllText(TestEvidence.PathFor("marker-handoff/" + recognitionEvidence + ".json"), proof);
                }
                else if (verifyExportRestart)
                {
                    File.WriteAllText(TestEvidence.PathFor("marker-handoff/native-export-restart.json"), Newtonsoft.Json.JsonConvert.SerializeObject(new
                    {
                        mode = "read-only Honor 2026-12-07 fixture",
                        source = "docs/reviews/evidence/selfserve-plants-20261107-backend",
                        markers_sha256 = digests,
                        preview_pixels_equal_to_issued_png = true,
                        export_bytes_equal_to_issued_png = true,
                        fresh_roster_cache_and_transport = true,
                        matching_cache_existed_on_entry = previousProcessCache,
                        process_id = System.Diagnostics.Process.GetCurrentProcess().Id,
                        registered_rgb_equal_to_issued_png = true,
                        registered_rgb_bottom_up_sha256 = rgbDigests,
                        registered_and_unloaded_marker_ids = ids,
                        simultaneous_slots = filter.SimultaneousNum,
                        synthetic_frame_trace = "self-service/" + recognitionEvidence + ".json",
                        camera_started = false
                    }, Newtonsoft.Json.Formatting.Indented));
                }
                if (phases.Length == 0)
                {
                    string evidence = monochrome ? "native-monochrome-pot-03-load.json" : "native-pot-03-load.json";
                    File.WriteAllText(TestEvidence.PathFor("self-service/" + evidence), Newtonsoft.Json.JsonConvert.SerializeObject(new {
                        input_sha256 = digests["pot-03"], windows_license_matches = true, target_data_load = true, tracker_target_load = true, tracker_target_unload = true,
                        marker_id = "pot-03", width_m = .08, simultaneous_num = filter.SimultaneousNum, camera_started = false, physical_tracking_verified = false }));
                }
            }
            finally
            {
                try
                {
                    // This fixture owns initialization. Run both Unity teardown
                    // callbacks before disposing the native callback scheduler.
                    UnityEngine.Object.DestroyImmediate(runtime.gameObject);
                    scheduler.Invoke(null, null);
                    UnityEngine.Object.DestroyImmediate(filter.gameObject);
                    scheduler.Invoke(null, null);
                }
                finally { easyar.EasyARController.Deinitialize(); }
            }
        }
        // Top-left image coordinates; clip the printed square, never stretch the part visible at the frame edge.
        static void DrawNativeTile(byte[] rgb, int width, int height, Color32[] pixels, int side, int left, int top, int edge)
        {
            int firstX = Mathf.Max(0, -left), endX = Mathf.Min(edge, width - left);
            for (int y = Mathf.Max(0, -top); y < Mathf.Min(edge, height - top); y++)
            {
                int row = (side - 1 - y * side / edge) * side;
                int offset = ((y + top) * width + left + firstX) * 3;
                for (int x = firstX; x < endX; x++)
                {
                    var pixel = pixels[row + x * side / edge];
                    rgb[offset++] = (byte)(24 + pixel.r * 208 / 255);
                    rgb[offset++] = (byte)(24 + pixel.g * 208 / 255);
                    rgb[offset++] = (byte)(24 + pixel.b * 208 / 255);
                }
            }
        }

        static float CameraMove(int frame, int start, int end) =>
            Mathf.SmoothStep(0, 1, (frame - start) / (float)(end - start));

        static void SaveSyntheticMarkerFrame(string path, byte[] rgb, int width, int height)
        {
            // Portable pixmap keeps the exact top-down bytes fed to EasyAR.
            using var stream = File.Create(TestEvidence.PathFor(path));
            var header = System.Text.Encoding.ASCII.GetBytes($"P6\n{width} {height}\n255\n");
            stream.Write(header, 0, header.Length);
            stream.Write(rgb, 0, rgb.Length);
        }

        static IEnumerator RecognizeSyntheticFrames(object tracker, easyar.ImageTrackerFrameFilter filter, ArGardenRuntime runtime,
            Dictionary<string, Texture2D> references, string[][] phases, string evidence, NativeView shot, string[][] expectedPhases,
            bool verifyColdCache)
        {
            bool grid = phases.Any(frame => frame.Length > 1), pullBack = shot == NativeView.PullBack;
            const int wideFrame = 129;
            int width = grid ? 1600 : 720, height = grid ? 1080 : 540;
            int edge = grid ? 464 : 380;
            float focal = grid ? 1200 : 600;
            var samples = references.ToDictionary(kv => kv.Key, kv => kv.Value.GetPixels32());
            foreach (var reference in references.Values) Assert.That(reference.width, Is.EqualTo(reference.height));
            var assembly = tracker.GetType().Assembly;
            var feedbackType = assembly.GetType("easyar.FeedbackFrame");
            using var output = (IDisposable)assembly.GetType("easyar.OutputFrameBuffer").GetMethod("create").Invoke(null, null);
            using var outputSource = (IDisposable)Call(tracker, "outputFrameSource");
            using var outputSink = (IDisposable)Call(output, "input");
            using var feedbackSink = (IDisposable)Call(tracker, "feedbackFrameSink");
            using var camera = new easyar.CameraParameters(new easyar.Vec2I(width, height), new easyar.Vec2F(focal, focal),
                new easyar.Vec2F(width / 2, height / 2), easyar.CameraDeviceType.Back, 0);
            Call(outputSource, "connect", outputSink);
            Assert.That((bool)Call(tracker, "start"), Is.True);
            try
            {
                const double frameInterval = 1d / 30;
                bool paced = expectedPhases != null || verifyColdCache || Environment.GetEnvironmentVariable("SG_NATIVE_FRAME_PACING") == "1";
                double timestamp = 0, streamStart = Time.realtimeSinceStartupAsDouble;
                double lastSubmit = double.NegativeInfinity;
                var observed = new List<string[]>();
                var matchedFrames = new List<int>();
                var traces = new List<string[]>();
                var cadence = Environment.GetEnvironmentVariable("SG_NATIVE_FRAME_TIMING") == "1" && evidence != null
                    ? new List<object>() : null;
                int lastInput = -1;
                for (int phase = 0; phase < phases.Length; phase++)
                {
                    var printed = phases[phase];
                    var expected = (expectedPhases ?? phases)[phase];
                    bool retiredOnly = expected.Length == 0 && printed.Length > 0;
                    bool movingBoard = pullBack && printed.Length == 4;
                    var rgb = new byte[width * height * 3];
                    void DrawBoard(int frame)
                    {
                        Array.Fill(rgb, (byte)242);
                        // Fixed planar 2x2 board, 8 cm squares on 9 cm centers; fixed intrinsics throughout.
                        // Scan both upper labels in turn before stepping back to the whole board.
                        float pair = movingBoard ? CameraMove(frame, 19, 59) : 0;
                        float wide = movingBoard ? CameraMove(frame, 89, wideFrame) : 0;
                        float column = movingBoard ? pair * (1 - .5f * wide) : .5f;
                        float row = movingBoard ? .5f * wide : .5f;
                        int size = movingBoard ? Mathf.RoundToInt(Mathf.Lerp(Mathf.Lerp(920, 658, pair), edge, wide)) : edge;
                        bool scan = grid && !movingBoard && printed.Length > 1;
                        if (scan) size = Mathf.RoundToInt(Mathf.Lerp(300, edge, .5f + .5f * Mathf.Cos(frame * .09f)));
                        for (int tile = 0; tile < printed.Length; tile++)
                        {
                            int cx = width / 2, cy = height / 2;
                            if (grid)
                            {
                                float pitch = size * (9f / 8f);
                                cx = Mathf.RoundToInt(cx + (tile % 2 - column) * pitch);
                                cy = Mathf.RoundToInt(cy + (tile / 2 - row) * pitch);
                                if (scan)
                                {
                                    cx += Mathf.RoundToInt((width / 2f - (size + pitch) / 2 - 15) * Mathf.Sin(frame * .08f));
                                    cy += Mathf.RoundToInt((height / 2f - (size + pitch) / 2 - 15) * Mathf.Sin(frame * .065f));
                                }
                            }
                            DrawNativeTile(rgb, width, height, samples[printed[tile]], references[printed[tile]].width, cx - size / 2, cy - size / 2, size);
                        }
                    }
                    DrawBoard(0);
                    string[] names = null;
                    var changes = new List<string>();
                    string lastSeen = null;
                    var feed = grid ? new byte[rgb.Length] : rgb;
                    int linkedFrames = 0;
                    int acquisitionLimit = movingBoard ? wideFrame + 90 : grid ? 160 : 16;
                    int acquiredAt = -1, stableCount = 0;
                    const int holdFrames = 30;
                    var hold = expected.Length == 4 && (expectedPhases != null || verifyColdCache) ? new List<object>() : null;
                    var timedFrames = cadence == null ? null : new List<object>();
                    for (int attempt = 0; attempt < (acquiredAt < 0 ? acquisitionLimit : acquiredAt + holdFrames + 1); attempt++)
                    {
                        if (grid && !movingBoard && printed.Length > 1 || movingBoard && attempt >= 20 && attempt <= wideFrame)
                            DrawBoard(attempt);
                        // Small common translation, without resetting SDK tracking between views.
                        if (grid)
                        {
                            int dx = Mathf.RoundToInt(9 * Mathf.Sin(attempt * .16f)), dy = Mathf.RoundToInt(7 * Mathf.Sin(attempt * .21f));
                            Array.Fill(feed, (byte)242);
                            int x = Mathf.Max(0, -dx), span = (width - Mathf.Abs(dx)) * 3;
                            for (int y = Mathf.Max(0, -dy); y < height - Mathf.Max(0, dy); ++y)
                                System.Buffer.BlockCopy(rgb, (y * width + x) * 3, feed, ((y + dy) * width + x + dx) * 3, span);
                        }
                        if (expectedPhases != null && movingBoard && attempt == wideFrame)
                            SaveSyntheticMarkerFrame("self-service/" + evidence + "-four-marker-input.ppm", feed, width, height);
                        using var buffer = easyar.Buffer.create(feed.Length);
                        var pinned = GCHandle.Alloc(feed, GCHandleType.Pinned);
                        try { Assert.That(buffer.tryCopyFrom(pinned.AddrOfPinnedObject(), 0, 0, feed.Length), Is.True); }
                        finally { pinned.Free(); }
                        using var image = easyar.Image.create(buffer, easyar.PixelFormat.RGB888, width, height, width, height);
                        names = null;
                        var poses = acquiredAt >= 0 ? new Dictionary<string, float[]>() : null;
                        while (paced && Time.realtimeSinceStartupAsDouble < lastSubmit + frameInterval)
                            yield return null;
                        timestamp = paced ? Time.realtimeSinceStartupAsDouble - streamStart + frameInterval : timestamp + frameInterval;
                        using var input = easyar.InputFrame.createWithImageAndCameraParametersAndTemporal(image, camera, timestamp);
                        var previous = Call(output, "peek");
                        using var previousFrame = OptionalNativeValue(previous) as IDisposable;
                        using var feedback = (IDisposable)Activator.CreateInstance(feedbackType, input, previous);
                        // Read back the native FeedbackFrame, not just the optional passed into its constructor.
                        using var history = OptionalNativeValue(Call(feedback, "previousOutputFrame")) as IDisposable;
                        using var priorInput = history == null ? null : (easyar.InputFrame)Call(history, "inputFrame");
                        Assert.That(priorInput?.index() ?? -1, Is.EqualTo(lastInput), $"Broken feedback chain at input {input.index()}");
                        if (history != null) linkedFrames++;
                        double submittedAt = Time.realtimeSinceStartupAsDouble;
                        if (paced && !double.IsNegativeInfinity(lastSubmit))
                            Assert.That(submittedAt - lastSubmit, Is.GreaterThanOrEqualTo(frameInterval - .000001));
                        lastSubmit = submittedAt;
                        Call(feedbackSink, "handle", feedback);
                        float deadline = Time.realtimeSinceStartup + 3;
                        while (Time.realtimeSinceStartup < deadline)
                        {
                            using var frame = OptionalNativeValue(Call(output, "peek")) as IDisposable;
                            if (frame != null)
                            {
                                using var echoed = (easyar.InputFrame)Call(frame, "inputFrame");
                                if (echoed.index() == input.index())
                                {
                                    names = TrackedNativeNames(frame, filter, poses);
                                    Call(runtime, "LateUpdate");
                                    timedFrames?.Add(new
                                    {
                                        input_index = input.index(), output_input_index = echoed.index(),
                                        previous_input_index = priorInput?.index(), supplied_timestamp = input.timestamp(),
                                        echoed_timestamp = echoed.timestamp(), wall_submit_seconds = submittedAt,
                                        wait_seconds = Time.realtimeSinceStartupAsDouble - submittedAt, tracked = names
                                    });
                                    break;
                                }
                            }
                            yield return null;
                        }
                        Assert.That(names, Is.Not.Null, "EasyAR did not return an output for a generated input frame");
                        lastInput = input.index();
                        var seen = string.Join(",", names.OrderBy(id => id));
                        if (lastSeen != seen || movingBoard && attempt == wideFrame)
                            changes.Add($"frame {attempt}, input {lastInput}: {seen}");
                        lastSeen = seen;
                        // Reject a wrong plant on any frame, even when the expected
                        // target appears on a later frame. Scan old labels for a full
                        // second so a blank first frame cannot pass the negative case.
                        if (expectedPhases != null && printed.Length > 0)
                            Assert.That(names.Except(expected), Is.Empty, $"Input {lastInput}: wrong target while scanning {string.Join(", ", printed)}");
                        bool viewReady = (!movingBoard || attempt >= wideFrame) && (!retiredOnly || attempt >= 29);
                        bool allExpected = names.Length == expected.Length && expected.All(names.Contains);
                        if (poses != null)
                        {
                            var frameTracking = Field<bool[]>(runtime, "tracked");
                            var slotMarkers = Field<string[]>(runtime, "slotMarkerIds");
                            var runtimeIds = Enumerable.Range(0, frameTracking.Length).Where(i => frameTracking[i]).Select(i => slotMarkers[i]).ToArray();
                            bool validPoses = poses.Count == expected.Length && poses.Values.All(pose =>
                                pose.Length == 16 && pose.All(value => !float.IsNaN(value) && !float.IsInfinity(value)));
                            bool stable = allExpected && validPoses && runtimeIds.OrderBy(id => id).SequenceEqual(names.OrderBy(id => id));
                            if (stable) stableCount++;
                            hold.Add(new { attempt, input_index = lastInput, timestamp, tracked_ids = names,
                                runtime_marker_ids = runtimeIds, poses, all_four_valid = stable });
                        }
                        if (viewReady && allExpected && acquiredAt < 0)
                        {
                            if (hold == null) break;
                            acquiredAt = attempt;
                        }
                    }
                    if (cadence != null)
                    {
                        cadence.Add(new { phase, printed, expected, linkedFrames, frames = timedFrames, changes });
                        File.WriteAllText(TestEvidence.PathFor("self-service/" + evidence + "-frame-timing.json"),
                            Newtonsoft.Json.JsonConvert.SerializeObject(new { trajectory = shot.ToString(), width, height,
                                nominal_marker_edge = edge, paced, maximum_fps_when_paced = 30, phases = cadence }));
                    }
                    if (hold != null)
                    {
                        File.WriteAllText(TestEvidence.PathFor("self-service/" + evidence + "-wide-hold.json"),
                            Newtonsoft.Json.JsonConvert.SerializeObject(new { acquisitionLimit, acquiredAt, stableCount, hold },
                                Newtonsoft.Json.Formatting.Indented));
                        Assert.That(acquiredAt, Is.GreaterThanOrEqualTo(0).And.LessThan(acquisitionLimit),
                            "Acquire all four by the original deadline before measuring the wide hold.");
                        Assert.That(stableCount, Is.EqualTo(holdFrames),
                            "Keep all four identities and valid poses through each additional full-board output.");
                    }
                    Assert.That(names, Is.EquivalentTo(expected), $"Input {lastInput}: expected [{string.Join(",", expected)}] in one output. Linked feedback frames: {linkedFrames}; observed: [{string.Join("] [", changes)}]");
                    var tracked = Field<bool[]>(runtime, "tracked");
                    var active = Enumerable.Range(0, tracked.Length).Where(i => tracked[i]).ToArray();
                    var markers = Field<string[]>(runtime, "slotMarkerIds");
                    var plants = Field<string[]>(runtime, "slotPlantIds");
                    Assert.That(active.Select(i => markers[i]), Is.EquivalentTo(expected));
                    foreach (var i in active) Assert.That(plants[i], Is.EqualTo("plant-" + markers[i].Substring(4)));
                    observed.Add(names); matchedFrames.Add(lastInput); traces.Add(changes.ToArray());
                }
                File.WriteAllText(TestEvidence.PathFor("self-service/" + evidence + ".json"), Newtonsoft.Json.JsonConvert.SerializeObject(new {
                    synthetic_frames = true, trajectory = shot.ToString(), width, height, marker_edge = edge, printed_ids = phases,
                    expected_ids = expectedPhases ?? phases, matched_input_indices = matchedFrames, tracked_ids = observed,
                    changes = traces, camera_started = false, physical_tracking_verified = false }));
            }
            finally
            {
                try { Call(tracker, "stop"); }
                finally { Call(outputSource, "disconnect"); }
            }
        }

        static object OptionalNativeValue(object optional) => (bool)optional.GetType().GetProperty("OnSome").GetValue(optional)
            ? optional.GetType().GetProperty("Value").GetValue(optional) : null;

        static string[] TrackedNativeNames(IDisposable frame, easyar.ImageTrackerFrameFilter filter,
            Dictionary<string, float[]> poses = null)
        {
            var names = new List<string>();
            foreach (object optional in (IEnumerable)Call(frame, "results"))
            {
                using var result = OptionalNativeValue(optional) as IDisposable;
                if (result == null) continue;
                Call(filter, "OnResult", result); // Deliver native callbacks as ARSession does.
                foreach (IDisposable instance in (IEnumerable)Call(result, "targetInstances"))
                {
                    using (instance)
                    {
                        // EasyAR 4003 TargetStatus has only NotTracking/Tracking; there is no "Tracked" value.
                        if (Call(instance, "status").ToString() != "Tracking") continue;
                        using var target = (IDisposable)Call(instance, "target");
                        var name = (string)Call(target, "name");
                        names.Add(name);
                        if (poses != null) poses.Add(name, ((easyar.Matrix44F)Call(instance, "pose")).data);
                    }
                }
            }
            return names.ToArray();
        }
        [UnityTest] public IEnumerator FormsGardenMapMarkerAndEmptyGardenRenderAtBothPortraitHeights()
        {
            var name = "<size=200>Chậu</size> " + new string('Đ', 50); store.Plant("plant-03").Name = name;
            view.Preview(store, "Garden"); yield return null;
            Assert.That(Node<TMP_Text>("CardNameplant-03").richText, Is.False);
            foreach (int height in new[] { 1920, 1600 })
            {
                Node<ScrollRect>("Garden").verticalNormalizedPosition = 1; yield return null;
                Render(height, "garden-three-" + height);
                Node<ScrollRect>("Garden").verticalNormalizedPosition = 0; yield return null; Render(height, "map-three-" + height);
                view.OpenPlantForm(null); Node<TMP_InputField>("PlantNameInput").text = name;
                Render(height, "create-form-" + height); Node<ScrollRect>("PlantFormScroll").verticalNormalizedPosition = 0; yield return null; Render(height, "create-form-actions-" + height);
                Call(view, "Set", "PlantForm", false); view.Select("plant-03");
                yield return null; Node<ScrollRect>("Detail").verticalNormalizedPosition = 0; yield return null;
                Assert.That(Node<RectTransform>("ManagePlant").anchoredPosition.y + Node<RectTransform>("DetailContent").rect.height, Is.GreaterThan(300));
                Render(height, "detail-management-" + height);
                yield return Await((Task)Call(view, "ShowMarker", "plant-03")); Render(height, "marker-" + height);
                Assert.That(Node<TMP_Text>("MarkerSheetTitle").richText, Is.False); Assert.That(Node<RawImage>("MarkerImage").texture, Is.Not.Null);
                Assert.That(Node<Button>("SaveMarkerPdf").interactable, Is.True);
                Assert.That(Node<Button>("SaveMarkerPng").interactable, Is.True);
                Assert.That(Node<TMP_Text>("MarkerPrintHelp").text, Does.Contain("100%"));
                Call(view, "Set", "MarkerSheet", false); Set(view, "markerPlant", null);
                Call(view, "ConfirmArchive"); Assert.That(Node<TMP_Text>("ModalText").richText, Is.False); Render(height, "delete-confirmation-" + height); Call(view, "Set", "Modal", false);
                view.Preview(store, "Garden");
            }
            var stage = UnityEngine.Object.FindAnyObjectByType<TwinStage>(); int before = stage.GetComponentsInChildren<PlantTwinController>(true).Length;
            store.ReplacePlants(Enumerable.Range(1, 40).Select(i => Plant(i)).ToList()); view.Preview(store, "Garden"); yield return null;
            Assert.That(stage.GetComponentsInChildren<PlantTwinController>(true).Length, Is.EqualTo(before));
            Assert.That(Node<Button>("PlantCardplant-40"), Is.Not.Null); Node<ScrollRect>("Garden").verticalNormalizedPosition = 0; yield return null; Render(1600, "garden-forty-bottom");
            view.Select("plant-40"); yield return null; yield return null; Assert.That(stage.Selected.PlantId, Is.EqualTo("plant-40"));
            Call(store, "ApplyRosterResult", store.BeginRefresh(), new List<PlantSummary>(), false);
            view.Preview(store, "Garden"); yield return null;
            Assert.That(Node<TMP_Text>("EmptyGarden").text, Does.Contain("Thêm cây")); Assert.That(store.Plants, Is.Empty);
            Node<ScrollRect>("Garden").verticalNormalizedPosition = 1; yield return null;
            Render(1920, "empty-garden-1920"); Render(1600, "empty-garden-1600");
        }
        [UnityTest] public IEnumerator MapPinsRemainClickableAfterArchiveAndAcrossFivePages()
        {
            var first = Plant(1); var second = Plant(2);
            first.Map = new MapPosition { X = .37f, Y = .3f }; second.Map = new MapPosition { X = .38f, Y = .31f };
            store.ReplacePlants(new List<PlantSummary> { first, second });
            view.Preview(store, "Garden"); yield return null;
            Node<ScrollRect>("Garden").verticalNormalizedPosition = 0; yield return null;
            Render(1600, "map-two-1600");
            foreach (var id in new[] { first.Id, second.Id })
            {
                view.Navigate("Garden"); yield return null;
                Node<ScrollRect>("Garden").verticalNormalizedPosition = 0; yield return null;
                ClickVisible("MapPlant" + id); Assert.That(view.SelectedPlant, Is.EqualTo(id));
            }

            IEnumerator Add(string name)
            {
                view.OpenPlantForm(null); Node<TMP_InputField>("PlantNameInput").text = name;
                yield return Await((Task)Call(view, "SavePlantForm"));
                Node<Button>("CloseMarkerSheet").onClick.Invoke();
            }
            yield return Add("Cây xóa"); string archived = api.LastSaved.Id;
            yield return Add("Cây giữ"); var survivor = api.LastSaved;
            yield return Await((Task)Call(view, "Archive", archived));
            yield return Add("Cây mới"); var added = api.LastSaved;
            Assert.That(added.Id, Is.Not.EqualTo(archived));
            Assert.That((added.Map.X, added.Map.Y), Is.Not.EqualTo((survivor.Map.X, survivor.Map.Y)));
            foreach (var id in new[] { first.Id, second.Id, survivor.Id, added.Id })
            {
                view.Navigate("Garden"); yield return null;
                Node<ScrollRect>("Garden").verticalNormalizedPosition = 0; yield return null;
                ClickVisible("MapPlant" + id); Assert.That(view.SelectedPlant, Is.EqualTo(id));
            }

            var many = Enumerable.Range(1, 40).Select(i => Plant(i)).ToList();
            foreach (var plant in many) plant.Map = new MapPosition { X = .5f, Y = .5f };
            store.ReplacePlants(many); view.Preview(store, "Garden"); yield return null;
            for (int page = 0; page < 10; page++)
            {
                Node<ScrollRect>("Garden").verticalNormalizedPosition = 0; yield return null;
                var pageNode = Node<RectTransform>("MapPage" + page);
                Assert.That(pageNode.gameObject.activeInHierarchy, Is.True);
                Assert.That(pageNode.childCount, Is.EqualTo(4));
                Assert.That(Node<TMP_Text>("MapPageNumber").text, Is.EqualTo($"{page + 1} / 10"));
                foreach (Transform pin in pageNode)
                {
                    ClickVisible(pin.name);
                    Assert.That(view.SelectedPlant, Is.EqualTo(pin.name.Substring("MapPlant".Length)));
                    view.Navigate("Garden"); yield return null;
                    Node<ScrollRect>("Garden").verticalNormalizedPosition = 0; yield return null;
                }
                if (page < 9) ClickVisible("MapNext");
            }
            Render(1600, "map-forty-last-page-1600");
            ClickVisible("MapPrevious");
            Assert.That(Node<TMP_Text>("MapPageNumber").text, Is.EqualTo("9 / 10"));
            store.ReplacePlants(new List<PlantSummary> { first, second }); yield return null;
            Node<ScrollRect>("Garden").verticalNormalizedPosition = 0; yield return null;
            ClickVisible("MapPlant" + first.Id); Assert.That(view.SelectedPlant, Is.EqualTo(first.Id));
        }
        void ClickVisible(string name)
        {
            Call(view, "Set", "Toast", false);
            var button = Node<Button>(name); Assert.That(button.interactable, Is.True, name);
            Canvas.ForceUpdateCanvases();
            var canvas = view.GetComponentInChildren<Canvas>(); var rect = (RectTransform)button.transform;
            var center = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rect.TransformPoint(rect.rect.center));
            var pointer = new PointerEventData(EventSystem.current) { position = center, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, name);
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.EqualTo(button.gameObject), name);
            Assert.That(ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler), Is.EqualTo(button.gameObject));
        }
        [UnityTest] public IEnumerator MarkerSheetScrollReachesAllActionsAndExportsPdfInBothModes()
        {
            const string mockName = "Cà chua đỏ bên hiên";
            const string liveName = "Cà chua vườn kết nối";
            const string third = "plant-03";
            var honorPng = File.ReadAllBytes(Path.GetFullPath("../test-fixtures/markers/pot-03-honor-mock.png"));
            store.Plant(third).Name = mockName;
            api.MarkersByPlant[third] = honorPng;
            var exporter = app.gameObject.AddComponent<MarkerExport>();
            var saves = new List<(byte[] Bytes, string File, string Token)>();
            Action<byte[], string, string> receive = (bytes, file, token) => saves.Add((bytes, file, token));
            typeof(MarkerExport).GetProperty("EditorSaveOverride", Flags).SetValue(exporter, receive);

            yield return Await((Task)Call(view, "ShowMarker", third));
            Render(1600, "marker-mock-top-1600");
            var markerPreview = Node<RawImage>("MarkerImage");
            Assert.That(markerPreview.rectTransform.rect.width, Is.EqualTo(markerPreview.rectTransform.rect.height).Within(.1f));
            Assert.That(markerPreview.color, Is.EqualTo(Color.white));
            Assert.That(markerPreview.texture.filterMode, Is.EqualTo(FilterMode.Point));
            var scroll = Node<ScrollRect>("MarkerSheetScroll");
            var back = Node<Button>("CloseMarkerSheet");
            Assert.That(back.transform.IsChildOf(scroll.content), Is.False, "Back remains in the header while the marker scrolls");
            Assert.That(back.GetComponentInChildren<IconGraphic>().kind, Is.EqualTo(IconKind.Back));
            Render(1320, "marker-mock-top-short");
            var backPosition = ((RectTransform)back.transform).anchoredPosition;
            var events = EventSystem.current;
            Assert.That(events, Is.Not.Null);
            var camera = view.GetComponentInChildren<Canvas>().worldCamera;
            var viewportCenter = camera.WorldToScreenPoint(scroll.viewport.TransformPoint(scroll.viewport.rect.center));
            var pointer = new PointerEventData(events) { position = viewportCenter, scrollDelta = new Vector2(0, -10), button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>(); events.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.scrollHandler), Is.EqualTo(scroll.gameObject));
            yield return null;
            Assert.That(scroll.verticalNormalizedPosition, Is.LessThan(.01f));
            Render(1320, "marker-mock-actions-short");
            foreach (var action in new[] { "SaveMarkerPdf", "SaveMarkerPng" })
            {
                var rect = (RectTransform)Node<Button>(action).transform;
                var corners = new Vector3[4]; rect.GetWorldCorners(corners);
                Assert.That(corners.All(corner => scroll.viewport.rect.Contains(scroll.viewport.InverseTransformPoint(corner))), Is.True, action);
            }

            ClickVisible("SaveMarkerPdf");
            var cancelled = saves.Single();
            Assert.That(cancelled.File, Is.EqualTo("pot-03-vuon-mau.pdf"));
            Assert.That(Node<Button>("SaveMarkerPdf").interactable, Is.False);
            Assert.That(Node<Button>("SaveMarkerPng").interactable, Is.False);
            exporter.OnMarkerSaved(Guid.NewGuid().ToString("N") + ":saved");
            Assert.That(Node<TMP_Text>("MarkerSheetStatus").text, Does.Contain("Đang chọn"));
            exporter.OnMarkerSaved(cancelled.Token + ":cancelled");
            Assert.That(Node<TMP_Text>("MarkerSheetStatus").text, Is.EqualTo("Đã hủy lưu PDF."));

            scroll.verticalNormalizedPosition = 0;
            yield return null;
            ClickVisible("SaveMarkerPdf");
            var mock = saves.Last();
            Assert.That(mock.Token, Is.Not.EqualTo(cancelled.Token));
            exporter.OnMarkerSaved(cancelled.Token + ":saved");
            Assert.That(Node<TMP_Text>("MarkerSheetStatus").text, Does.Contain("Đang chọn"));
            File.WriteAllBytes(TestEvidence.PathFor("marker-pdf/" + mock.File), mock.Bytes);
            exporter.OnMarkerSaved(mock.Token + ":saved");
            Assert.That(Node<TMP_Text>("MarkerSheetStatus").text, Does.Contain("Đã lưu PDF"));

            scroll.verticalNormalizedPosition = 0;
            yield return null;
            ClickVisible("SaveMarkerPng");
            var png = saves.Last();
            Assert.That(png.File, Is.EqualTo("pot-03-vuon-mau.png"));
            Assert.That(png.Bytes, Is.EqualTo(honorPng));
            File.WriteAllBytes(TestEvidence.PathFor("marker-pdf/" + png.File), png.Bytes);
            Assert.That(((RectTransform)back.transform).anchoredPosition, Is.EqualTo(backPosition));

            view.Select("plant-02");
            Assert.That(scroll.gameObject.activeInHierarchy, Is.False);
            yield return Await((Task)Call(view, "ShowMarker", "plant-02"));
            string secondStatus = Node<TMP_Text>("MarkerSheetStatus").text;
            exporter.OnMarkerSaved(png.Token + ":saved");
            Assert.That(Node<TMP_Text>("MarkerSheetIdentity").text, Does.StartWith("pot-02"));
            Assert.That(Node<TMP_Text>("MarkerSheetStatus").text, Is.EqualTo(secondStatus));
            ClickVisible("CloseMarkerSheet");

            app.Config.useMock = false;
            store.Plant(third).Name = liveName;
            Property(app, "Cache", new GardenCache("self-service-live-" + Guid.NewGuid(), "no-secret", false));
            var livePng = MarkerFixturePng("pot-03");
            api.MarkersByPlant[third] = livePng;
            Call(view, "ConnectStore");
            view.Select(third);
            yield return Await((Task)Call(view, "ShowMarker", third));
            Assert.That(Node<Button>("SaveMarkerPdf").interactable, Is.True);
            Assert.That(Node<TMP_Text>("MarkerSheetIdentity").text, Is.EqualTo("pot-03 · Vườn kết nối"));
            Assert.That(Node<TMP_Text>("MarkerPrintHelp").text, Does.Contain("100%"));
            Assert.That(scroll.verticalNormalizedPosition, Is.GreaterThan(.99f));
            Render(1600, "marker-live-top-1600"); Render(1920, "marker-live-1920");
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            ClickVisible("SaveMarkerPdf");
            var failed = saves.Last();
            exporter.OnMarkerSaved(failed.Token + ":cleanup_failed");
            Assert.That(Node<TMP_Text>("MarkerSheetStatus").text, Does.Contain("có thể còn tệp lỗi"));
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            ClickVisible("SaveMarkerPdf");
            var live = saves.Last();
            Assert.That(live.File, Is.EqualTo("pot-03-vuon-ket-noi.pdf"));
            Assert.That(live.Token, Is.Not.EqualTo(failed.Token));
            File.WriteAllBytes(TestEvidence.PathFor("marker-pdf/" + live.File), live.Bytes);
            File.WriteAllBytes(TestEvidence.PathFor("marker-pdf/pot-03-vuon-ket-noi.png"), livePng);
            exporter.OnMarkerSaved(live.Token + ":saved");
            Assert.That(Node<TMP_Text>("MarkerSheetStatus").text, Does.Contain("Đã lưu PDF"));
            Assert.That(api.PdfMarkerRequests, Is.Zero, "The PDF uses preview PNG pixels rather than requesting an older server PDF");
        }

        [UnityTest] public IEnumerator MarkerExportRejectsRevokedLiveAccessAndUnsupportedPdfName()
        {
            const string id = "plant-03";
            const string unsupported = "Cà chua \U0001F345";
            app.Config.useMock = false;
            store.SetConnection(ConnectionMode.Polling);
            Call(store, "ApplyRosterResult", store.BeginRefresh(), store.Plants.ToList(), false);
            var png = MarkerFixturePng("pot-03");
            api.MarkersByPlant[id] = png;
            Call(view, "ConnectStore");
            view.Select(id);
            var exporter = app.gameObject.AddComponent<MarkerExport>();
            var saves = new List<(byte[] Bytes, string File, string Token)>();
            Action<byte[], string, string> receive = (bytes, file, token) => saves.Add((bytes, file, token));
            typeof(MarkerExport).GetProperty("EditorSaveOverride", Flags).SetValue(exporter, receive);
            yield return Await((Task)Call(view, "ShowMarker", id));
            var pdf = Node<Button>("SaveMarkerPdf");
            var pngButton = Node<Button>("SaveMarkerPng");
            Assert.That(pdf.interactable, Is.True);
            Call(store, "ApplyRosterResult", store.BeginRefresh(), (List<PlantSummary>)null, false);
            Assert.That(store.Connection, Is.EqualTo(ConnectionMode.Offline));
            Assert.That(pdf.interactable, Is.True, "A network interruption keeps usable cached marker exports");
            Call(store, "ApplyRosterResult", store.BeginRefresh(), (List<PlantSummary>)null, true);
            Assert.That(store.Access, Is.EqualTo(GardenAccess.Rejected));
            Assert.That(pdf.interactable, Is.False);
            Assert.That(pngButton.interactable, Is.False);
            Assert.That(Node<TMP_Text>("MarkerSheetStatus").text, Does.Contain("Không có quyền truy cập vườn"));
            Assert.That(Node<RawImage>("MarkerImage").texture, Is.Null);
            Render(1320, "marker-live-rejected");
            var scroll = Node<ScrollRect>("MarkerSheetScroll");
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)pdf.transform;
            var point = RectTransformUtility.WorldToScreenPoint(view.GetComponentInChildren<Canvas>().worldCamera, rect.TransformPoint(rect.rect.center));
            var pointer = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.EqualTo(pdf.gameObject));
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
            pdf.onClick.Invoke(); // Even a queued listener call cannot bypass the access check.
            Assert.That(saves, Is.Empty);
            Assert.That(Node<TMP_Text>("MarkerSheetStatus").text, Does.Contain("Không có quyền truy cập vườn"));

            Call(store, "ApplyRosterResult", store.BeginRefresh(), store.Plants.ToList(), false);
            ClickVisible("CloseMarkerSheet");
            yield return Await((Task)Call(view, "ShowMarker", id));
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            ClickVisible("SaveMarkerPdf");
            var recovered = saves.Single();
            Assert.That(recovered.File, Is.EqualTo("pot-03-vuon-ket-noi.pdf"));
            exporter.OnMarkerSaved(recovered.Token + ":cancelled");

            store.Plant(id).Name = unsupported;
            yield return Await((Task)Call(view, "ShowMarker", id));
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            ClickVisible("SaveMarkerPdf");
            Assert.That(saves, Has.Count.EqualTo(1));
            Assert.That(Node<TMP_Text>("MarkerSheetStatus").text, Is.EqualTo("PDF chưa hỗ trợ một ký tự trong tên cây. Bạn vẫn có thể lưu PNG."));
            Assert.That(store.Plant(id).Name, Is.EqualTo(unsupported));
            Assert.That(Node<TMP_Text>("MarkerSheetTitle").text, Is.EqualTo(unsupported));
            Assert.That(pngButton.interactable, Is.True);
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            ClickVisible("SaveMarkerPng");
            Assert.That(saves.Last().Bytes, Is.EqualTo(png));
            Assert.That(saves.Last().File, Is.EqualTo("pot-03-vuon-ket-noi.png"));
            exporter.OnMarkerSaved(saves.Last().Token + ":cancelled");
        }

        [UnityTest] public IEnumerator MarkerSeedPrintButtonsExportBothSeedPotsInMockAndLive()
        {
            var exporter = app.gameObject.AddComponent<MarkerExport>();
            var saves = new List<(byte[] Bytes, string File, string Token)>();
            Action<byte[], string, string> receive = (bytes, filename, token) => saves.Add((bytes, filename, token));
            typeof(MarkerExport).GetProperty("EditorSaveOverride", Flags).SetValue(exporter, receive);
            var clicks = 0;
            foreach (bool mock in new[] { true, false })
            {
                app.Config.useMock = mock;
                store.SetConnection(mock ? ConnectionMode.Mock : ConnectionMode.Polling);
                Property(app, "Cache", new GardenCache("marker-seed-print-" + Guid.NewGuid(), "no-secret", false));
                Call(view, "ConnectStore");
                foreach (int pot in new[] { 1, 2 })
                {
                    string id = "plant-0" + pot, marker = "pot-0" + pot;
                    string name = (mock ? "Cà chua vườn mẫu " : "Cà chua vườn kết nối ") + pot;
                    store.Plant(id).Name = name;
                    view.Select(id);
                    yield return Await((Task)Call(view, "ShowMarker", id));
                    Assert.That(Node<TMP_Text>("MarkerSheetTitle").text, Is.EqualTo(name));
                    Assert.That(Node<TMP_Text>("MarkerSheetIdentity").text, Does.StartWith(marker));
                    var scroll = Node<ScrollRect>("MarkerSheetScroll");
                    var preview = Field<byte[]>(view, "markerPng");
                    Assert.That(preview, Is.Not.Null);
                    string evidence = "marker-pdf/seed-" + (mock ? "mock/" : "live/");
                    string filename = marker + (mock ? "-vuon-mau" : "-vuon-ket-noi");
                    foreach (string extension in new[] { ".pdf", ".png" })
                    {
                        scroll.verticalNormalizedPosition = 0;
                        yield return null;
                        ClickVisible(extension == ".pdf" ? "SaveMarkerPdf" : "SaveMarkerPng");
                        Assert.That(saves, Has.Count.EqualTo(++clicks));
                        var picked = saves.Last();
                        Assert.That(picked.File, Is.EqualTo(filename + extension));
                        if (extension == ".png") Assert.That(picked.Bytes, Is.EqualTo(preview));
                        File.WriteAllBytes(TestEvidence.PathFor(evidence + picked.File), picked.Bytes);
                        exporter.OnMarkerSaved(picked.Token + ":saved");
                    }
                    File.WriteAllText(TestEvidence.PathFor(evidence + marker + "-identity.txt"), name + "\n" + marker);
                    ClickVisible("CloseMarkerSheet");
                }
            }
            Assert.That(clicks, Is.EqualTo(8));
            Assert.That(api.PdfMarkerRequests, Is.Zero);
        }

        [UnityTest] public IEnumerator DirectMockApiCreatesPdfOfflineFromTheSamePng()
        {
            using var local = new MockGardenApi(TestEvidence.PathFor("marker-pdf/profile-" + Guid.NewGuid() + ".json"));
            string name = "Ca\u0300 chua " + new string('Đ', 68) + " đỏ";
            var create = local.SavePlant(null, new PlantEdit
            {
                Name = name, RequestId = "qa-offline-pdf", Map = new MapPosition { X = .4f, Y = .4f }
            }, CancellationToken.None);
            yield return Await(create);
            Assert.That(create.Result.Ok, Is.True);
            var plant = create.Result.Value;
            var png = local.Marker(plant.Id, false, CancellationToken.None);
            var pdf = local.Marker(plant.Id, true, CancellationToken.None);
            yield return Await(Task.WhenAll(png, pdf));
            Assert.That(png.Result.Ok, Is.True);
            Assert.That(pdf.Result.Ok, Is.True);
            Assert.That(System.Text.Encoding.ASCII.GetString(pdf.Result.Value, 0, 8), Is.EqualTo("%PDF-1.7"));
            File.WriteAllBytes(TestEvidence.PathFor("marker-pdf/direct-mock.png"), png.Result.Value);
            File.WriteAllBytes(TestEvidence.PathFor("marker-pdf/direct-mock.pdf"), pdf.Result.Value);
            File.WriteAllText(TestEvidence.PathFor("marker-pdf/direct-mock-name.txt"), name + "\n" + plant.MarkerId);
        }
        [UnityTest] public IEnumerator ThirdMarkerUsesLazyBoundedSlotsAndKeepsCaptureAndPumpIdentity()
        {
            store.Plant("plant-01").DeviceId = "sensor-a";
            var runtime = Own(new GameObject("SIMULATED marker roster")).AddComponent<ArGardenRuntime>(); runtime.enabled = false;
            Set(runtime, "font", view.font); Set(runtime, "store", store); Set(runtime, "app", app);
            var camera = Own(new GameObject("SIMULATED AR camera", typeof(Camera))).GetComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -.45f);
            Set(runtime, "arCamera", camera); Call(runtime, "BuildHud"); Own(Field<Canvas>(runtime, "hud").gameObject); Call(runtime, "PromotePanelsToHud");
            var entries = Field<System.Collections.IDictionary>(runtime, "registeredMarkers");
            var entryType = typeof(ArGardenRuntime).GetNestedType("MarkerEntry", BindingFlags.NonPublic);
            var targetType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("easyar.ImageTargetController")).First(t => t != null);
            object AddEntry(int i)
            {
                var marker = Own(new GameObject("SIMULATED pot-" + i)); marker.transform.localScale = Vector3.one * .08f;
                var target = (Behaviour)marker.AddComponent(targetType); target.enabled = false;
                var entry = Activator.CreateInstance(entryType, true); entryType.GetField("PlantId").SetValue(entry, Plant(i).Id); entryType.GetField("MarkerId").SetValue(entry, Plant(i).MarkerId); entryType.GetField("Target").SetValue(entry, target);
                entries.Add(Plant(i).MarkerId, entry); return entry;
            }
            // Keep pot-03 as challenger and pot-04 for the later stale-diagnosis handoff.
            var fillers = Enumerable.Range(5, ArGardenRuntime.MaxTrackedPlants - 2).ToArray();
            store.ReplacePlants(store.Plants.Concat(fillers.Select(i => Plant(i))).ToList());
            var first = AddEntry(1); var second = AddEntry(2); var third = AddEntry(3);
            Assert.That(Field<GameObject[]>(runtime, "twins").Count(t => t), Is.Zero, "No V3 is created for registration alone");
            Call(runtime, "MarkerTracking", first, true); Call(runtime, "MarkerTracking", second, true); yield return null;
            Assert.That(Field<GameObject[]>(runtime, "twins").Count(t => t), Is.EqualTo(2));
            foreach (int i in fillers) Call(runtime, "MarkerTracking", AddEntry(i), true);
            var slots = Field<string[]>(runtime, "slotPlantIds");
            Assert.That(Field<bool[]>(runtime, "tracked").Count(found => found), Is.EqualTo(ArGardenRuntime.MaxTrackedPlants));
            var fullRoster = slots.ToArray();
            Call(runtime, "MarkerTracking", third, true);
            Assert.That(slots, Is.EqualTo(fullRoster), "A fifth marker cannot evict any of four visible plants");
            int firstSlot = Array.IndexOf(slots, "plant-01"); int generation = Field<int[]>(runtime, "slotGenerations")[firstSlot];
            Call(runtime, "BeginCapture", firstSlot); Call(runtime, "MarkerTracking", first, false); Call(runtime, "MarkerTracking", third, true);
            Assert.That(Field<string[]>(runtime, "slotPlantIds")[firstSlot], Is.EqualTo("plant-01"), "Frozen capture protects its slot");
            Assert.That(slots, Does.Not.Contain("plant-03"), "No free slot while capture is pinned");
            Assert.That(Field<string>(runtime, "selectedPlantId"), Is.EqualTo("plant-01")); Call(runtime, "CancelPhotoCapture");
            store.HoldPump("plant-01", 95, true); Call(runtime, "MarkerTracking", third, true);
            Assert.That(Field<string[]>(runtime, "slotPlantIds")[firstSlot], Is.EqualTo("plant-01"), "Uncertain pump protects its STOP identity");
            Assert.That(slots, Does.Not.Contain("plant-03"), "No free slot until OFF is confirmed");
            store.Apply(new CommandStatus { CommandId = Guid.NewGuid().ToString(), PlantId = "plant-01", Action = "off", Status = "done", RequestedAt = DateTimeOffset.UtcNow, DoneAt = DateTimeOffset.UtcNow, Binding = PumpBinding.From(store.Plant("plant-01")) });
            Call(runtime, "MarkerTracking", third, true); yield return null;
            Assert.That(Field<string[]>(runtime, "slotPlantIds")[firstSlot], Is.EqualTo("plant-03"));
            Assert.That((bool)Call(runtime, "SameBinding", firstSlot, "plant-01", generation), Is.False);
            Assert.That(Field<GameObject[]>(runtime, "twins")[firstSlot].GetComponent<PlantTwinController>().PlantId, Is.EqualTo("plant-03"));
            Assert.That(Field<TMP_Text[]>(runtime, "anchorText")[firstSlot].richText, Is.False);
            Field<Canvas>(runtime, "hud").gameObject.name = "SIMULATED AR third marker evidence";
            foreach (int height in new[] { 1920, 1600 }) RenderCanvas(Field<Canvas>(runtime, "hud"), height, "SIMULATED-ar-third-marker-" + height, runtime);
            store.ReplacePlants(Enumerable.Range(1, 40).Select(i => Plant(i)).ToList());
            for (int i = 4; i <= 40; i++) if (!fillers.Contains(i)) AddEntry(i);
            Assert.That(entries.Count, Is.EqualTo(40)); Assert.That(Field<GameObject[]>(runtime, "twins").Count(t => t), Is.EqualTo(ArGardenRuntime.MaxTrackedPlants));
            Call(runtime, "BeginCapture", firstSlot); Call(runtime, "RemoveMarker", third);
            Assert.That(Field<string>(runtime, "selectedPlantId"), Is.Null); Assert.That(Field<int>(runtime, "selectedTarget"), Is.EqualTo(-1));
            Assert.That(Field<GameObject>(runtime, "captureControls").activeSelf, Is.False); Assert.That(entries.Count, Is.EqualTo(39));

            Call(runtime, "MarkerTracking", first, true); Call(runtime, "BeginCapture", firstSlot);
            const string retake = "Ảnh gần như một màu. Chụp lại một lá cà chua rõ.";
            api.NextDiagnosis = Task.FromResult(ApiResult<Diagnosis>.Fail("INVALID_IMAGE", retake));
            Set(runtime, "capturing", true);
            yield return Await((Task)Call(runtime, "Diagnose", new byte[] { 1 }));
            Assert.That(Field<TMP_Text>(runtime, "hudStatus").text, Is.EqualTo(retake));
            Assert.That(store.Diagnoses("plant-01"), Is.Empty);

            Call(runtime, "BeginCapture", firstSlot);
            var diagnosis = new TaskCompletionSource<ApiResult<Diagnosis>>(); api.NextDiagnosis = diagnosis.Task;
            Set(runtime, "capturing", true);
            var oldDiagnosis = (Task)Call(runtime, "Diagnose", new byte[] { 1 });
            Assert.That(api.DiagnosisPlant, Is.EqualTo("plant-01"));
            store.ReplacePlants(store.Plants.Where(p => p.Id != "plant-01").ToList());
            Call(runtime, "RemoveMarker", first);
            Call(runtime, "MarkerTracking", entries["pot-04"], true);
            Assert.That(Field<string[]>(runtime, "slotPlantIds")[firstSlot], Is.EqualTo("plant-04"), "The replacement uses the exact slot owned by the old diagnosis");
            Call(runtime, "BeginCapture", firstSlot);
            Set(runtime, "capturing", true);
            var newFrame = new TaskCompletionSource<bool>(); Set(runtime, "frameWait", newFrame);
            diagnosis.SetResult(ApiResult<Diagnosis>.Success(new Diagnosis { Id = "discarded" })); yield return Await(oldDiagnosis);
            Assert.That(Field<string>(runtime, "selectedPlantId"), Is.EqualTo("plant-04"));
            Assert.That(Field<bool>(runtime, "capturing"), Is.True);
            Assert.That(Field<GameObject>(runtime, "captureControls").activeSelf, Is.True);
            Assert.That(Field<RectTransform>(runtime, "captureFrame").gameObject.activeSelf, Is.True);
            Assert.That(Field<TaskCompletionSource<bool>>(runtime, "frameWait"), Is.SameAs(newFrame));
            Assert.That(store.Diagnoses("plant-01"), Is.Empty); Assert.That(store.Diagnoses("plant-04"), Is.Empty);
        }
        void Render(int height, string name)
        {
            Call(view, "Set", "Toast", false);
            RenderCanvas(view.GetComponentInChildren<Canvas>(), height, name);
        }
        void RenderCanvas(Canvas canvas, int height, string name, ArGardenRuntime runtime = null)
        {
            var camera = Own(new GameObject("Self-service UI evidence camera", typeof(Camera))).GetComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -10); camera.orthographic = true; camera.orthographicSize = height / 2f; camera.cullingMask = 1 << 5;
            var output = Own(new RenderTexture(1080, height, 24)); output.Create(); camera.targetTexture = output;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            canvas.GetComponent<CanvasScaler>().enabled = false; canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, height);
            foreach (var safe in canvas.GetComponentsInChildren<SmartGarden.UI.SafeArea>(true)) { safe.enabled = false; GardenAppView.Stretch((RectTransform)safe.transform); }
            foreach (var node in canvas.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
            Canvas.ForceUpdateCanvases(); if (runtime) { Call(runtime, "Update"); Canvas.ForceUpdateCanvases(); } foreach (var text in canvas.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output });
            var previous = RenderTexture.active; RenderTexture.active = output;
            var image = Own(new Texture2D(1080, height, TextureFormat.RGB24, false)); image.ReadPixels(new Rect(0, 0, 1080, height), 0, 0); image.Apply();
            File.WriteAllBytes(TestEvidence.PathFor("self-service/" + name + ".png"), image.EncodeToPNG()); RenderTexture.active = previous; output.Release(); camera.enabled = false;
        }
        sealed class ControlledApi : IGardenApi, IPlantManagementApi
        {
            readonly MockGardenApi inner; public bool AmbiguousOnce; public PlantSummary LastSaved; public readonly List<string> Requests = new List<string>();
            public Task<ApiResult<List<PlantSummary>>> NextPlants; public Task<ApiResult<byte[]>> NextMarker;
            public Task<ApiResult<List<Alert>>> NextAlerts;
            public Task<ApiResult<PumpAccepted>> NextPump;
            public Task<ApiResult<CommandStatus>> NextCommand;
            public readonly List<(string id, string action, PumpBinding expected)> PumpRequests = new List<(string, string, PumpBinding)>();
            public readonly Dictionary<string, byte[]> MarkersByPlant = new Dictionary<string, byte[]>();
            public int PdfMarkerRequests;
            public Task<ApiResult<Diagnosis>> NextDiagnosis; public string DiagnosisPlant;
            public readonly List<(string plantId, byte[] jpeg, CancellationToken cancellation)> DiagnosisRequests = new List<(string, byte[], CancellationToken)>();
            public ControlledApi(string file) { inner = new MockGardenApi(file); }
            public Task<ApiResult<List<PlantSummary>>> GetPlants(CancellationToken ct) { var next = NextPlants; NextPlants = null; return next ?? Task.FromResult(ApiResult<List<PlantSummary>>.Fail("NETWORK", "Mạng thử nghiệm gián đoạn")); }
            public async Task<ApiResult<PlantSummary>> SavePlant(string id, PlantEdit value, CancellationToken ct)
            { Requests.Add(value.RequestId); var result = await inner.SavePlant(id, value, ct); LastSaved = result.Value; if (AmbiguousOnce) { AmbiguousOnce = false; return ApiResult<PlantSummary>.Fail("NETWORK", "Mất phản hồi"); } return result; }
            public Task<ApiResult<ArchivedPlant>> ArchivePlant(string id, CancellationToken ct) => inner.ArchivePlant(id, ct);
            public Task<ApiResult<List<AvailableDevice>>> NextDevices;
            public Task<ApiResult<List<AvailableDevice>>> AvailableDevices(CancellationToken ct)
            {
                var response = NextDevices;
                NextDevices = null;
                return response ?? inner.AvailableDevices(ct);
            }
            public Task<ApiResult<byte[]>> Marker(string id, bool pdf, CancellationToken ct) { if (pdf) ++PdfMarkerRequests; if (MarkersByPlant.TryGetValue(id, out var configured)) return Task.FromResult(ApiResult<byte[]>.Success(configured)); var next = NextMarker; NextMarker = null; if (next != null) return next; var texture = MockGardenApi.MockMarker("pot-03"); var bytes = texture.EncodeToPNG(); UnityEngine.Object.Destroy(texture); return Task.FromResult(ApiResult<byte[]>.Success(bytes)); }
            public Task<ApiResult<PlantSummary>> GetPlant(string id, CancellationToken ct) => inner.GetPlant(id, ct);
            public Task<ApiResult<Readings>> GetReadings(string id, DateTimeOffset from, DateTimeOffset to, string bucket, CancellationToken ct) => inner.GetReadings(id, from, to, bucket, ct);
            public Task<ApiResult<PumpAccepted>> RequestPump(string id, string action, int? duration, CancellationToken ct, PumpBinding expected = null)
            { PumpRequests.Add((id, action, expected)); var next = NextPump; NextPump = null; return next ?? inner.RequestPump(id, action, duration, ct, expected); }
            public Task<ApiResult<CommandStatus>> GetPumpCommand(string id, CancellationToken ct) => NextCommand ?? inner.GetPumpCommand(id, ct);
            public Task<ApiResult<Diagnosis>> Diagnose(string id, byte[] jpg, CancellationToken ct)
            {
                DiagnosisPlant = id;
                DiagnosisRequests.Add((id, (byte[])jpg.Clone(), ct));
                return NextDiagnosis ?? Task.FromResult(ApiResult<Diagnosis>.Fail("TEST_NO_INFERENCE", "No inference in these tests"));
            }
            public Task<ApiResult<List<Diagnosis>>> GetDiagnoses(string id, CancellationToken ct) => inner.GetDiagnoses(id, ct);
            public Task<ApiResult<Disease>> GetDisease(string label, CancellationToken ct) => inner.GetDisease(label, ct);
            public Task<ApiResult<List<Alert>>> GetAlerts(string id, CancellationToken ct) { var next = NextAlerts; NextAlerts = null; return next ?? inner.GetAlerts(id, ct); }
            public Task<ApiResult<HealthResponse>> CheckHealth(CancellationToken ct) => inner.CheckHealth(ct);
            public void Dispose() => inner.Dispose();
        }
    }
}
