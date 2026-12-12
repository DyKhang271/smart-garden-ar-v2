using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.UI;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    public sealed partial class SelfServicePlantsRuntimeTests
    {
        [UnityTest]
        public IEnumerator CameraHeaderLeavesMarkerExportInPlantDetailAndKeepsStopWithItsOwner()
        {
            var sourceView = view;
            var runtime = SetupAuditAr(() => Call(sourceView, "OpenMainPage", "Garden"), plants: new[]
            {
                Plant(1, "Cà chua sân trước"), Plant(2, "Cà chua sân sau")
            });
            var hud = Field<Canvas>(runtime, "hud");
            var status = Field<TMP_Text>(runtime, "lensScanStatus");
            var back = Field<Button>(runtime, "lensBackButton");
            Assert.That(status.transform.parent.parent, Is.EqualTo(back.transform.parent), "Status shares Back's row.");
            Assert.That(status.raycastTarget, Is.False);
            Assert.That(status.GetComponentInParent<Button>(), Is.Null);
            void AssertGuideAbsent()
            {
                Assert.That(hud.GetComponentsInChildren<TMP_Text>(true).Any(label =>
                    label.text == "Mã chậu trong vườn" || label.text == "Ẩn danh sách mã"), Is.False);
                Assert.That(hud.GetComponentsInChildren<Button>(true).Any(button =>
                    button.name.StartsWith("Garden marker ", StringComparison.Ordinal)), Is.False);
            }
            TrackAuditMarker(runtime, "pot-01", false);
            Assert.That(status.gameObject.activeInHierarchy, Is.True);
            Assert.That(status.text, Is.EqualTo("Dữ liệu mẫu · Chưa nhận mã"));
            var feedback = Field<TMP_Text>(runtime, "lensFeedback");
            Assert.That(feedback.gameObject.activeInHierarchy, Is.True);
            Assert.That(feedback.text, Is.EqualTo("Danh sách cây đã lưu."));
            Call(store, "ApplyRosterResult", store.BeginRefresh(), store.Plants.ToList(), false);
            RefreshAuditAr(runtime);
            Assert.That(feedback.gameObject.activeInHierarchy, Is.False, "A current roster needs no duplicate camera hint.");
            AssertGuideAbsent();

            TrackAuditMarker(runtime, "pot-01", true);
            Assert.That(status.text, Is.EqualTo("Dữ liệu mẫu · Đã nhận mã"));
            TrackAuditMarker(runtime, "pot-02", true);
            store.HoldPump("plant-01", 95, uncertain: true);
            TrackAuditMarker(runtime, "pot-01", false);
            Assert.That(status.text, Is.EqualTo("Dữ liệu mẫu · Đã nhận mã"), "Another marker is still tracked.");
            TrackAuditMarker(runtime, "pot-02", false);
            Assert.That(status.text, Is.EqualTo("Dữ liệu mẫu · Chưa nhận mã"));
            AssertGuideAbsent();

            app.Config.useMock = false;
            RefreshAuditAr(runtime);
            Assert.That(status.text, Is.EqualTo("Vườn kết nối · Chưa nhận mã"));
            app.Config.useMock = true;
            Set(runtime, "previewDensity", Screen.width / 320f);
            Set(runtime, "previewFontScale", 2f);
            RefreshAuditAr(runtime);
            Assert.That(status.text, Does.Contain("Dữ liệu mẫu").And.Contain("Chưa nhận mã"));
            var stop = Field<Button[]>(runtime, "stopButtons")[0];
            Assert.That(stop.GetComponentInChildren<TMP_Text>().text, Does.Contain("Cà chua sân trước"));
            var binding = PumpBinding.From(store.Plant("plant-01"));
            const string stopId = "ar-header-stop";
            api.NextPump = Task.FromResult(ApiResult<PumpAccepted>.Success(new PumpAccepted
                { CommandId = stopId, Status = "sent", Binding = binding }));
            api.NextCommand = Task.FromResult(ApiResult<CommandStatus>.Success(new CommandStatus
            {
                CommandId = stopId, PlantId = "plant-01", Action = "off", Status = "done", Binding = binding,
                RequestedAt = DateTimeOffset.UtcNow, DoneAt = DateTimeOffset.UtcNow
            }));
            yield return null;
            Canvas.ForceUpdateCanvases();
            ClickAuditAr(stop);
            yield return AwaitUi(() => !store.PumpUncertain("plant-01") && !store.AwaitingStop("plant-01"),
                "STOP did not resolve for the original plant.");
            Assert.That(api.PumpRequests.Single(), Is.EqualTo(("plant-01", "off", (PumpBinding)null)));

            var png = Resources.Load<TextAsset>("Markers/Issued/pot-02").bytes;
            Set(sourceView, "arPlaceholder", true); // Exercise AR's real Main navigation callback.
            ClickAuditAr(back);
            yield return AwaitUi(() =>
            {
                var destination = UnityEngine.Object.FindAnyObjectByType<GardenAppView>();
                if (!destination || destination == sourceView || destination.CurrentPage != "Garden") return false;
                view = destination;
                return true;
            }, "Back did not return to Garden.");
            view.Select("plant-02");
            Assert.That(view.CurrentPage, Is.EqualTo("Detail"));
            var marker = Node<Button>("ViewPlantMarker");
            var scroll = marker.GetComponentInParent<ScrollRect>();
            Assert.That(scroll, Is.Not.Null);
            yield return null;
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 0;
            yield return null;
            Canvas.ForceUpdateCanvases();
            ClickVisible("ViewPlantMarker");
            yield return AwaitUi(() => Node<RawImage>("MarkerImage").texture, "Plant Detail did not open the marker.");
            Assert.That(Node<TMP_Text>("MarkerSheetIdentity").text, Is.EqualTo("pot-02 · Dữ liệu mẫu"));
            Assert.That(Field<byte[]>(view, "markerPng"), Is.EqualTo(png));
            Assert.That(Node<Button>("SaveMarkerPng").IsInteractable(), Is.True);
            Assert.That(Node<Button>("SaveMarkerPdf").gameObject.activeInHierarchy, Is.True);
            File.WriteAllBytes(TestEvidence.PathFor("marker-handoff/pot-02-vuon-mau.png"), png);
        }

        [UnityTest]
        public IEnumerator MarkerPreviewRejectsPendingMockResponseAfterSwitchToLiveWithSameIds()
        {
            var pending = new TaskCompletionSource<ApiResult<byte[]>>();
            api.NextMarker = pending.Task;
            var first = (Task)Call(view, "ShowMarker", "plant-03");
            Assert.That(Node<Button>("SaveMarkerPng").IsInteractable(), Is.False);
            var previousCache = app.Cache;
            app.Config.useMock = false;
            var newStore = new GardenStore();
            newStore.ReplacePlants(new List<PlantSummary> { Plant(3, "Cà chua vườn kết nối") });
            Property(app, "Store", newStore);
            Property(app, "Cache", new GardenCache("marker-mode-test-" + Guid.NewGuid(), "no-secret", false));
            Call(view, "ConnectStore");
            var issued = MarkerFixturePng("pot-03");
            api.MarkersByPlant["plant-03"] = issued;
            yield return Await((Task)Call(view, "ShowMarker", "plant-03"));
            pending.SetResult(ApiResult<byte[]>.Success(Own(MockGardenApi.MockMarker("pot-03")).EncodeToPNG()));
            yield return Await(first);
            Assert.That(Node<TMP_Text>("MarkerSheetIdentity").text, Is.EqualTo("pot-03 · Vườn kết nối"));
            Assert.That(Node<TMP_Text>("MarkerSheetTitle").text, Is.EqualTo("Cà chua vườn kết nối"));
            Assert.That(Field<byte[]>(view, "markerPng"), Is.EqualTo(issued));
            Assert.That(previousCache.Marker("pot-03"), Is.Null);
            Assert.That(app.Cache.Marker("pot-03"), Is.EqualTo(issued));
        }

        static byte[] MarkerFixturePng(string markerId) => File.ReadAllBytes(Path.GetFullPath(
            "../../docs/reviews/evidence/selfserve-plants-20261107-backend/" + markerId + ".png"));

        [UnityTest]
        public IEnumerator MarkerPreviewRecoversInvalidCachedPngAndExportsOriginalBytes()
        {
            app.Cache.SaveMarker("pot-03", new byte[] { 1, 2, 3 });
            var png = MarkerFixturePng("pot-03");
            api.MarkersByPlant["plant-03"] = png;
            yield return Await((Task)Call(view, "ShowMarker", "plant-03"));
            Assert.That(Field<byte[]>(view, "markerPng"), Is.EqualTo(png));
            Assert.That(app.Cache.Marker("pot-03"), Is.EqualTo(png));
            Assert.That(Node<Button>("SaveMarkerPng").IsInteractable(), Is.True);
        }

        [UnityTest]
        public IEnumerator LiveSeedMigrationIgnoresRetiredFilesAndKeepsTheRestOfTheCache()
        {
            app.Config.useMock = false;
            store.SetConnection(ConnectionMode.Live);
            var scope = "live-seed-revision-" + Guid.NewGuid();
            var cache = new GardenCache(scope, "fixture-no-secret", false);
            Property(app, "Cache", cache);
            cache.Save(store.Plants.ToList());
            string cacheRoot = Path.Combine(Application.persistentDataPath, "gardens-v1", cache.PhotoNamespace);
            var remembered = store.Plants.Select(p => (p.Id, p.Name, p.MarkerId)).ToArray();
            var ids = new[] { "pot-01", "pot-02" };
            var retired = ids.ToDictionary(id => id, RetiredSeedPng);
            string previousPdf = "%PDF-1.4 retired seed cache";
            foreach (var id in ids)
            {
                File.WriteAllBytes(Path.Combine(cacheRoot, id + "-v1.png"), retired[id]);
                File.WriteAllText(Path.Combine(cacheRoot, id + "-v1.pdf"), previousPdf);
                api.MarkersByPlant[id.Replace("pot-", "plant-")] = retired[id];
                Assert.That(cache.Marker(id), Is.Null);
                Assert.That(cache.Marker(id, true), Is.Null);
            }
            var third = MarkerFixturePng("pot-03");
            cache.SaveMarker("pot-03", third);
            // Even an incorrect v2 cache entry cannot win over the issued bytes.
            cache.SaveMarker("pot-01", retired["pot-01"]);

            foreach (var id in ids)
            {
                var expected = Resources.Load<TextAsset>("Markers/Issued/" + id).bytes;
                var fetch = app.Marker(id.Replace("pot-", "plant-"), false, CancellationToken.None);
                yield return Await(fetch);
                Assert.That(fetch.Result.Value, Is.EqualTo(expected));
                Assert.That(cache.Marker(id), Is.EqualTo(expected));
            }

            var restarted = new GardenCache(scope, "fixture-no-secret", false);
            var offline = new GardenStore(restarted.PhotoNamespace);
            offline.ReplacePlants(restarted.Plants());
            offline.SetConnection(ConnectionMode.Offline);
            Property(app, "Store", offline);
            Property(app, "Cache", restarted);
            Assert.That(offline.Plants.Select(p => (p.Id, p.Name, p.MarkerId)), Is.EqualTo(remembered));
            foreach (var id in ids)
            {
                var fetch = app.Marker(id.Replace("pot-", "plant-"), false, CancellationToken.None);
                yield return Await(fetch);
                Assert.That(fetch.Result.Value, Is.EqualTo(restarted.Marker(id)));
                Assert.That(File.ReadAllBytes(Path.Combine(cacheRoot, id + "-v1.png")), Is.EqualTo(retired[id]));
                Assert.That(File.ReadAllText(Path.Combine(cacheRoot, id + "-v1.pdf")), Is.EqualTo(previousPdf));
            }
            Assert.That(restarted.Marker("pot-03"), Is.EqualTo(third));
            offline.ReplacePlants(new List<PlantSummary>());
            var missing = app.Marker("plant-01", false, CancellationToken.None);
            yield return Await(missing);
            Assert.That(missing.Result.Error.Code, Is.EqualTo("PLANT_NOT_FOUND"));
        }

        [UnityTest]
        public IEnumerator MarkerMockNewMonochromePngRemainsIdenticalAfterProfileRestart()
        {
            // The profile and cache names are reserved for this test. A second
            // Editor process can inspect the roster and PNGs before any writes.
            string artwork = SeedQaArtworkScope();
            string root = Path.Combine(Application.persistentDataPath, "marker-proof-0721-" + artwork);
            Directory.CreateDirectory(root);
            string profile = Path.Combine(root, "mock-profile-v1.json");
            string priorRunPath = Path.Combine(root, "mock-issued-run.json");
            var cache = new GardenCache("qa-native-mock-issued-markers-0721-" + artwork, "fixture-no-secret", false);
            string profileBefore = File.Exists(profile) ? DigestMarkerProof(File.ReadAllBytes(profile)) : null;
            var markerIds = new[] { "pot-01", "pot-02", "pot-03", "pot-04" };
            var previousBytes = markerIds.ToDictionary(id => id, id => cache.Marker(id));
            int processId = System.Diagnostics.Process.GetCurrentProcess().Id;
            var priorRun = File.Exists(priorRunPath)
                ? Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(priorRunPath)) : null;

            var issued = new Dictionary<string, byte[]>();
            using (var first = new MockGardenApi(profile))
            {
                var list = first.GetPlants(CancellationToken.None);
                yield return Await(list);
                Assert.That(list.Result.Ok, Is.True);
                foreach (int number in new[] { 3, 4 })
                {
                    string id = "plant-0" + number;
                    if (list.Result.Value.Any(plant => plant.Id == id)) continue;
                    var create = first.SavePlant(null, new PlantEdit
                    {
                        Name = "Cà chua thử in " + number, RequestId = "qa-marker-proof-" + number,
                        Map = new MapPosition { X = .2f * number, Y = .5f }
                    }, CancellationToken.None);
                    yield return Await(create);
                    Assert.That(create.Result.Ok, Is.True);
                    Assert.That(create.Result.Value.MarkerId, Is.EqualTo("pot-0" + number));
                }
                foreach (var id in markerIds)
                {
                    var marker = first.Marker(id.Replace("pot-", "plant-"), false, CancellationToken.None);
                    yield return Await(marker);
                    Assert.That(marker.Result.Ok, Is.True);
                    issued[id] = marker.Result.Value;
                    if (previousBytes[id] != null) Assert.That(previousBytes[id], Is.EqualTo(issued[id]), id);
                }
                Assert.That(DigestMarkerProof(issued["pot-03"]), Is.EqualTo("500f09e684771b1c66961278aea1eb4acb585c4e127fbdef6ad1139b6f9aba8f"),
                    "The existing Mock pot-03 must still match the actual Honor export");
                Assert.That(issued.Values.Select(DigestMarkerProof).Distinct().Count(), Is.EqualTo(4));
            }

            using (var restarted = new MockGardenApi(profile))
            {
                var roster = restarted.GetPlants(CancellationToken.None);
                yield return Await(roster);
                Assert.That(roster.Result.Value.Select(p => p.MarkerId), Is.EqualTo(markerIds));
                foreach (var plant in roster.Result.Value)
                {
                    string id = plant.MarkerId;
                    var marker = restarted.Marker(plant.Id, false, CancellationToken.None);
                    yield return Await(marker);
                    Assert.That(marker.Result.Value, Is.EqualTo(issued[id]));
                    var texture = Own(new Texture2D(2, 2, TextureFormat.RGB24, false));
                    Assert.That(texture.LoadImage(marker.Result.Value), Is.True);
                    Assert.That(texture.width, Is.EqualTo(texture.height));
                    var pixels = texture.GetPixels32();
                    Assert.That(pixels.All(p => p.r == p.g && p.g == p.b && (p.r == 0 || p.r == 255)), Is.True);
                    Assert.That(pixels.Select(p => p.r).Distinct().Count(), Is.EqualTo(2));
                    File.WriteAllBytes(TestEvidence.PathFor("marker-handoff/" + id + "-vuon-mau-test-co-lap.png"), marker.Result.Value);
                    if (previousBytes[id] == null) cache.SaveMarker(id, marker.Result.Value);
                }
            }

            Property(app, "Cache", cache);
            yield return NativeSeedMarkerMigration("native-mock-seed-migration", issued);
            string profileAfter = DigestMarkerProof(File.ReadAllBytes(profile));
            if (priorRun != null) Assert.That(profileAfter, Is.EqualTo(profileBefore), "A persisted four-plant profile was read without reseeding");
            string record = Newtonsoft.Json.JsonConvert.SerializeObject(new
            {
                process_id = processId, prior_process_id = (int?)priorRun?["process_id"],
                product = Application.companyName + "/" + Application.productName, cache_namespace = cache.PhotoNamespace,
                artwork_scope = artwork,
                profile_sha256_before = profileBefore, profile_sha256_after = profileAfter,
                cached_png_sha256_before = previousBytes.ToDictionary(pair => pair.Key, pair => DigestMarkerProof(pair.Value)),
                issued_png_sha256 = issued.ToDictionary(pair => pair.Key, pair => DigestMarkerProof(pair.Value)),
                marker_ids = markerIds, verified_prior_process = priorRun != null && (int?)priorRun["process_id"] != processId &&
                    previousBytes.Values.All(bytes => bytes != null)
            }, Newtonsoft.Json.Formatting.Indented);
            File.WriteAllText(TestEvidence.PathFor("marker-handoff/mock-profile-restart.json"), record);
            File.WriteAllText(priorRunPath, record);
        }

        static string SeedQaArtworkScope() => string.Join("-", new[] { "pot-01", "pot-02" }
            .Select(id => DigestMarkerProof(Resources.Load<TextAsset>("Markers/Issued/" + id).bytes).Substring(0, 16)));

        static string DigestMarkerProof(byte[] bytes)
        {
            if (bytes == null) return null;
            using var hash = System.Security.Cryptography.SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
    }
}
