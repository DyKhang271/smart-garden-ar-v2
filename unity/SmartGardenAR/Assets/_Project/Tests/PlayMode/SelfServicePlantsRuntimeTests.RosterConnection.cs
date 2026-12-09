using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.UI;
using SmartGarden.Util;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    public sealed partial class SelfServicePlantsRuntimeTests
    {
        [Test]
        public void RosterPublishesCompleteSnapshotsAndPreservesFourPlantsDuringHttpFailures()
        {
            var source = new GardenStore();
            var four = Enumerable.Range(1, 4).Select(i => Plant(i)).ToList();
            var observed = new List<(RosterStatus status, int count, ConnectionMode link)>();
            void Observe() => observed.Add((source.Roster, source.Plants.Count(), source.Connection));
            source.OnConnectionChanged += Observe;
            source.OnPlantUpdated += _ => Observe();

            Assert.That(source.Roster, Is.EqualTo(RosterStatus.Pending));
            Call(source, "ReportRealtimeConnection", true);
            Assert.That(source.Roster, Is.EqualTo(RosterStatus.Pending), "A socket alone does not supply a roster.");
            Call(source, "ApplyRosterResult", source.BeginRefresh(), null, false);
            Assert.That(source.Roster, Is.EqualTo(RosterStatus.Unavailable));
            Assert.That(source.Connection, Is.EqualTo(ConnectionMode.Live));
            Call(source, "ReportRealtimeConnection", false);
            Assert.That(source.Connection, Is.EqualTo(ConnectionMode.Offline));

            observed.Clear();
            Call(source, "ApplyRosterResult", source.BeginRefresh(), four, false);
            Assert.That(observed, Is.Not.Empty);
            Assert.That(observed.Distinct(), Is.EqualTo(new[] { (RosterStatus.Synchronized, 4, ConnectionMode.Polling) }),
                "Observers must see the accepted list and connection together, even during plant notifications.");
            var olderEmpty = source.BeginRefresh();
            Call(source, "ApplyRosterResult", source.BeginRefresh(), null, false);
            Call(source, "ReportRealtimeConnection", true);
            Assert.That(Call(source, "ApplyRosterResult", olderEmpty, new List<PlantSummary>(), false), Is.False);
            Assert.That(source.Roster, Is.EqualTo(RosterStatus.Stale));
            Assert.That(source.Plants.Select(p => p.MarkerId), Is.EqualTo(four.Select(p => p.MarkerId)));

            Call(source, "ReportRealtimeConnection", false);
            observed.Clear();
            Call(source, "ApplyRosterResult", source.BeginRefresh(), new List<PlantSummary>(), false);
            Assert.That(observed, Is.Not.Empty);
            Assert.That(observed.Distinct(), Is.EqualTo(new[] { (RosterStatus.Synchronized, 0, ConnectionMode.Polling) }));
            Call(source, "ApplyRosterResult", source.BeginRefresh(), null, false);
            Assert.That(source.Roster, Is.EqualTo(RosterStatus.Stale));

            observed.Clear();
            Call(source, "ApplyRosterResult", source.BeginRefresh(), new List<PlantSummary>(), false);
            Assert.That(observed, Is.EqualTo(new[] { (RosterStatus.Synchronized, 0, ConnectionMode.Polling) }),
                "A newly confirmed empty roster has no plant event to redraw the UI.");
            Call(source, "ApplyRosterResult", source.BeginRefresh(), four, false);
            Assert.That(source.Plants.Select(p => p.MarkerId), Is.EqualTo(four.Select(p => p.MarkerId)));

            var beforeMutation = source.BeginRefresh();
            var fifth = Plant(5);
            source.ReplacePlants(four.Append(fifth).ToList(), source.BeginRefresh());
            Assert.That(Call(source, "ApplyRosterResult", beforeMutation, new List<PlantSummary>(), false), Is.False);
            Assert.That(source.Plant(fifth.Id), Is.SameAs(fifth));

            source.ReplacePlants(new List<PlantSummary>(), source.BeginRefresh());
            Assert.That(source.Roster, Is.EqualTo(RosterStatus.Pending), "Removing known plants does not confirm a server-wide empty roster.");
            observed.Clear();
            Call(source, "ApplyRosterResult", source.BeginRefresh(), new List<PlantSummary>(), false);
            Assert.That(observed, Is.EqualTo(new[] { (RosterStatus.Synchronized, 0, ConnectionMode.Polling) }));
        }

        [UnityTest]
        public IEnumerator RosterFailureAndAuthenticatedEmptyRenderSeparately()
        {
            using var server = new SettingsHttpFixture { RosterStatus = 503, DegradedHealth = true };
            var cache = new GardenCache(server.Address, server.TestKey, false);
            var restore = SaveRosterTestPrefs();
            bool wasLight = Palette.IsLight;
            try
            {
                cache.Save(new List<PlantSummary>());
                app.Config.Save(server.Address, server.TestKey, false);
                app.Config.Load();
                var blocked = server.DelayRoster();
                var restart = app.Restart();
                yield return AwaitUi(() => server.RosterCalls != 0, "The saved Live profile starts an isolated roster GET.");
                MobileProfile(1080, 1920);
                ClickVisible("TabGarden");
                yield return new WaitForSecondsRealtime(.45f);
                Assert.That(app.Config.useMock, Is.False);
                Assert.That(app.Store.Roster, Is.EqualTo(RosterStatus.Pending));
                Assert.That(Node<TMP_Text>("EmptyGarden").text, Does.Contain("Đang tải"));
                blocked.SetResult(true);
                yield return Await(restart);
                Assert.That(Node<TMP_Text>("ConnectionLabel").text, Is.EqualTo("Mất kết nối"));
                Assert.That(app.Store.Roster, Is.EqualTo(RosterStatus.Unavailable));

                // No camera or marker frames. The two canvases are the production Garden and AR views.
                Call(view, "ChangeTheme", false);
                var ar = CreateRosterAr();
                AssertUnknownRosterCopy(ar);
                CaptureRosterViews(ar, "unknown-dark");

                Call(view, "ChangeTheme", true);
                var lightAr = CreateRosterAr();
                AssertUnknownRosterCopy(lightAr);
                CaptureRosterViews(lightAr, "unknown-light");

                server.RosterStatus = 200;
                server.MalformedRoster = true;
                yield return Await(app.Refresh(app.Token));
                AssertUnknownRosterCopy(ar);
                AssertUnknownRosterCopy(lightAr);

                server.MalformedRoster = false;
                yield return Await(app.Refresh(app.Token));
                Assert.That(app.Store.Connection, Is.EqualTo(ConnectionMode.Polling), "Only REST succeeds in this fixture.");
                Assert.That(app.Store.Access, Is.EqualTo(GardenAccess.Verified));
                Assert.That(app.Store.Readiness, Is.EqualTo(ServiceReadiness.Degraded));
                Assert.That(app.Store.Roster, Is.EqualTo(RosterStatus.Synchronized));
                Assert.That(Node<TMP_Text>("GardenCount").text, Is.EqualTo("00 cây"));
                Assert.That(Node<TMP_Text>("EmptyGarden").text, Does.Contain("Chưa có cây nào").And.Contain("Thêm cây"));
                Assert.That(Field<TMP_Text>(ar, "hudStatus").text, Does.Contain("Vườn chưa có cây").And.Contain("Thêm cây"));
                Assert.That(Field<TMP_Text>(lightAr, "hudStatus").text, Does.Contain("Thêm cây"));
                CaptureRosterViews(lightAr, "confirmed-empty-light");
                Call(view, "ChangeTheme", false);
                CaptureRosterViews(ar, "confirmed-empty-dark");

                server.RosterStatus = 503;
                yield return Await(app.Refresh(app.Token));
                Assert.That(app.Store.Roster, Is.EqualTo(RosterStatus.Stale));
                AssertUnknownRosterCopy(ar);
                AssertUnknownRosterCopy(lightAr);

                Call(ar, "HandleCameraOpened", true, true);
                AssertUnknownRosterCopy(ar);
                Call(ar, "HandleCameraOpened", false, false);
                Assert.That(Field<TMP_Text>(ar, "hudStatus").text, Does.Contain("Chưa cấp quyền Camera"));
                Call(ar, "HandleCameraOpened", true, true);
                AssertUnknownRosterCopy(ar);
                Assert.That(server.OtherMethods, Is.Zero);
            }
            finally
            {
                Call(view, "ChangeTheme", wasLight);
                restore();
                RemoveCacheFixture(cache);
            }
        }

        [UnityTest]
        public IEnumerator RosterCacheSurvivesSameProfileFailureAndOldResponseCannotReachNewProfile()
        {
            using var server = new SettingsHttpFixture { RosterStatus = 503 };
            var originalCache = new GardenCache(server.Address, server.TestKey, false);
            string rejectedKey = "fixture-rejected-" + Guid.NewGuid().ToString("N");
            var differentCache = new GardenCache(server.Address, rejectedKey, false);
            var four = Enumerable.Range(1, 4).Select(i => Plant(i)).ToList();
            byte[] marker = { 12, 14, 16 };
            var restore = SaveRosterTestPrefs();
            try
            {
                string path = Path.Combine(Field<string>(originalCache, "root"), "plants.json");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                foreach (string invalid in new[] { "null", "[null]", "[{}]" })
                {
                    File.WriteAllText(path, invalid);
                    Assert.That(originalCache.Plants(), Is.Empty);
                    Assert.That(File.ReadAllText(path), Is.EqualTo(invalid), "Reading old data cannot rewrite the cache.");
                }
                originalCache.Save(four);
                originalCache.SaveMarker("pot-04", marker);
                app.Config.Save(server.Address, server.TestKey, false);
                app.Config.Load();
                yield return Await(app.Restart());
                view.Navigate("Garden");

                var original = app.Store;
                Assert.That(original.Roster, Is.EqualTo(RosterStatus.Stale));
                Assert.That(original.Plants.Select(p => p.Id), Is.EqualTo(four.Select(p => p.Id)));
                Assert.That(Node<TMP_Text>("GardenCount").text, Is.EqualTo("04 cây"));
                Assert.That(Node<TMP_Text>("AttentionCount").text, Is.EqualTo("Danh sách đã lưu"));
                Assert.That(app.Cache.Marker("pot-04"), Is.EqualTo(marker));

                server.RosterStatus = 200;
                int calls = server.RosterCalls;
                var delayed = server.DelayRoster();
                var oldRequest = app.Refresh(CancellationToken.None);
                yield return AwaitUi(() => server.RosterCalls > calls, "The original authenticated request has entered the fixture.");
                app.Config.Save(server.Address, rejectedKey, false);
                app.Config.Load();
                yield return Await(app.Restart());
                var replacement = app.Store;
                Assert.That(replacement, Is.Not.SameAs(original));
                Assert.That(replacement.Access, Is.EqualTo(GardenAccess.Rejected));
                Assert.That(replacement.Roster, Is.EqualTo(RosterStatus.Unavailable));
                Assert.That(replacement.Plants, Is.Empty);
                Assert.That(app.Cache.Marker("pot-04"), Is.Null);

                delayed.SetResult(true);
                yield return Await(oldRequest);
                Assert.That(app.Store, Is.SameAs(replacement));
                Assert.That(replacement.Roster, Is.EqualTo(RosterStatus.Unavailable));
                Assert.That(original.Roster, Is.EqualTo(RosterStatus.Stale));
                Assert.That(originalCache.Plants().Select(p => p.Id), Is.EqualTo(four.Select(p => p.Id)));
                Assert.That(originalCache.Marker("pot-04"), Is.EqualTo(marker));
                Assert.That(server.OtherMethods, Is.Zero);
            }
            finally
            {
                restore();
                RemoveCacheFixture(originalCache);
                RemoveCacheFixture(differentCache);
            }
        }

        [UnityTest]
        public IEnumerator RosterResyncPersistsOnlyTheNewestAcceptedSnapshot()
        {
            var cache = new GardenCache("roster-resync-" + Guid.NewGuid(), "fixture", false);
            var source = new GardenStore(cache.PhotoNamespace);
            var four = Enumerable.Range(1, 4).Select(i => Plant(i)).ToList();
            using var realtime = new RealtimeClient(api, source, null, "http://127.0.0.1:1", "fixture", cache);
            try
            {
                var late = new TaskCompletionSource<ApiResult<List<PlantSummary>>>();
                api.NextPlants = late.Task;
                var older = (Task)Call(realtime, "Resync", CancellationToken.None);
                api.NextPlants = Task.FromResult(ApiResult<List<PlantSummary>>.Success(four));
                yield return Await((Task)Call(realtime, "Resync", CancellationToken.None));
                Assert.That(cache.Plants().Select(p => p.MarkerId), Is.EqualTo(four.Select(p => p.MarkerId)));

                late.SetResult(ApiResult<List<PlantSummary>>.Success(new List<PlantSummary>()));
                yield return Await(older);
                yield return Await((Task)Call(realtime, "Resync", CancellationToken.None));
                Assert.That(source.Roster, Is.EqualTo(RosterStatus.Stale));
                Assert.That(cache.Plants().Select(p => p.MarkerId), Is.EqualTo(four.Select(p => p.MarkerId)));

                api.NextPlants = Task.FromResult(ApiResult<List<PlantSummary>>.Success(new List<PlantSummary>()));
                yield return Await((Task)Call(realtime, "Resync", CancellationToken.None));
                Assert.That(source.Roster, Is.EqualTo(RosterStatus.Synchronized));
                Assert.That(cache.Plants(), Is.Empty);
            }
            finally { RemoveCacheFixture(cache); }
        }

        [UnityTest]
        public IEnumerator RosterRetainsTrackedSlotsThroughFailureAndClearsInvalidCaptureAfterConfirmedEmpty()
        {
            var ar = FourTrackedMarkers();
            InstallInactiveTracker(ar);
            var four = store.Plants.ToList();
            Call(store, "ApplyRosterResult", store.BeginRefresh(), four, false);
            Call(ar, "BeginLeafPhoto", 2);
            Assert.That(Field<bool>(ar, "photoCapture"), Is.True);
            Assert.That(Field<string>(ar, "selectedPlantId"), Is.EqualTo("plant-03"));
            Call(store, "ApplyRosterResult", store.BeginRefresh(), null, false);
            Assert.That(Field<bool>(ar, "photoCapture"), Is.True);
            Assert.That(Field<bool[]>(ar, "tracked").Count(found => found), Is.EqualTo(4));
            Assert.That(Field<string>(ar, "selectedPlantId"), Is.EqualTo("plant-03"));

            Call(store, "ApplyRosterResult", store.BeginRefresh(), new List<PlantSummary>(), false);
            Assert.That(Field<bool>(ar, "photoCapture"), Is.False);
            Assert.That(Field<string>(ar, "selectedPlantId"), Is.Null);
            Assert.That(Field<IDictionary>(ar, "registeredMarkers").Count, Is.Zero);
            Assert.That(Field<TMP_Text>(ar, "hudStatus").text, Does.Contain("Vườn chưa có cây").And.Contain("Thêm cây"));
            yield return null;
        }

        static Action SaveRosterTestPrefs()
        {
            const string url = "sg.v2.url", key = "sg.v2.key", mock = "sg.v2.mock";
            bool hadUrl = PlayerPrefs.HasKey(url), hadKey = PlayerPrefs.HasKey(key), hadMock = PlayerPrefs.HasKey(mock);
            string savedUrl = PlayerPrefs.GetString(url), savedKey = PlayerPrefs.GetString(key);
            int savedMock = PlayerPrefs.GetInt(mock);
            return () =>
            {
                if (hadUrl) PlayerPrefs.SetString(url, savedUrl); else PlayerPrefs.DeleteKey(url);
                if (hadKey) PlayerPrefs.SetString(key, savedKey); else PlayerPrefs.DeleteKey(key);
                if (hadMock) PlayerPrefs.SetInt(mock, savedMock); else PlayerPrefs.DeleteKey(mock);
                PlayerPrefs.Save();
            };
        }

        static void RemoveCacheFixture(GardenCache cache)
        {
            string root = Field<string>(cache, "root");
            if (Directory.Exists(root)) Directory.Delete(root, recursive: true);
        }

        ArGardenRuntime CreateRosterAr()
        {
            var ar = Own(new GameObject("Simulated AR roster")).AddComponent<ArGardenRuntime>();
            ar.enabled = false;
            Set(ar, "font", view.font);
            Set(ar, "app", app);
            var camera = Own(new GameObject("Simulated AR camera", typeof(Camera))).GetComponent<Camera>();
            camera.enabled = false;
            Set(ar, "arCamera", camera);
            InstallInactiveTracker(ar);
            Call(ar, "BuildHud");
            var canvas = Field<Canvas>(ar, "hud");
            Own(canvas.gameObject);
            Call(ar, "PromotePanelsToHud");
            Call(ar, "RebindStore");
            canvas.enabled = false;
            return ar;
        }

        void InstallInactiveTracker(ArGardenRuntime ar)
        {
            var trackerType = typeof(ArGardenRuntime).GetField("tracker", Flags).FieldType;
            var tracker = (Behaviour)Own(new GameObject("Inactive AR image tracker")).AddComponent(trackerType);
            tracker.enabled = false;
            Set(ar, "tracker", tracker);
        }

        void AssertUnknownRosterCopy(ArGardenRuntime ar)
        {
            Assert.That(Node<TMP_Text>("GardenCount").text, Is.Empty);
            Assert.That(Node<TMP_Text>("AttentionCount").text, Is.Empty);
            Assert.That(Node<TMP_Text>("EmptyGarden").text, Does.Contain("Chưa tải được danh sách cây")
                .And.Contain("Cài đặt").And.Not.Contain("Thêm cây"));
            Assert.That(Field<TMP_Text>(ar, "hudStatus").text, Does.Contain("Chưa tải được danh sách cây")
                .And.Contain("Cài đặt").And.Not.Contain("Thêm cây"));
        }

        void CaptureRosterViews(ArGardenRuntime ar, string name)
        {
            Node<ScrollRect>("Garden").verticalNormalizedPosition = 1;
            Call(view, "Set", "Toast", false);
            MobileCapture("qa0718-garden-" + name);
            var garden = view.GetComponentInChildren<Canvas>();
            var hud = Field<Canvas>(ar, "hud");
            garden.enabled = false;
            hud.enabled = true;
            RenderCanvas(hud, 1920, "qa0718-ar-" + name, ar);
            hud.enabled = false;
            garden.enabled = true;
        }
    }
}
