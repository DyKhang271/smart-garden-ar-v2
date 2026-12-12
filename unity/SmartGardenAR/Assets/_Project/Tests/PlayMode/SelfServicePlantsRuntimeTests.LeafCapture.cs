using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Twin;
using SmartGarden.UI;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    public sealed partial class SelfServicePlantsRuntimeTests
    {
        const string FirstLeaf = "plant-93", SecondLeaf = "plant-94";

        static string NewLeafGarden() => Guid.NewGuid().ToString("N").Substring(0, 24).ToUpperInvariant();
        static string LeafGardenDirectory(string garden) => Path.Combine(Application.persistentDataPath, "leaf-photos-v1", garden);
        static string SavedLeaf(string garden, string plant) => Path.Combine(LeafGardenDirectory(garden), plant + ".png");
        static string ImageHash(byte[] bytes)
        {
            using var hash = SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }

        ArGardenRuntime LeafScenario(string garden)
        {
            return SetupAuditAr(photoNamespace: garden, plants: new[] { Plant(93), Plant(94) });
        }

        Texture2D SyntheticLeaf(bool hasLeaf = true, bool alternate = false)
        {
            const int size = 512;
            var texture = Own(new Texture2D(size, size, TextureFormat.RGB24, false));
            var pixels = new Color32[size * size];
            Color32 leaf = alternate ? new Color32(85, 118, 45, 255) : new Color32(48, 133, 35, 255);
            Color32 background = new Color32(237, 233, 224, 255);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - 252f) / 125f, dy = (y - 250f) / 190f;
                pixels[y * size + x] = hasLeaf && dx * dx + dy * dy < 1 ? leaf : background;
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        IEnumerator ClickLeafCaptureAndShutter(ArGardenRuntime runtime, int slot, Texture2D image, bool render = false)
        {
            RefreshAuditAr(runtime);
            yield return null;
            if (Field<bool>(runtime, "sheetCollapsed")) ClickAuditAr(Field<Button>(runtime, "sheetToggle"));
            RefreshAuditAr(runtime);
            Field<ScrollRect[]>(runtime, "screenScrolls")[slot].verticalNormalizedPosition = 1;
            Canvas.ForceUpdateCanvases();
            yield return null;
            var capture = Field<Button[]>(runtime, "captureButtons")[slot];
            Assert.That(capture.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("Chụp lá"));
            Assert.That(capture.GetComponentInParent<ScrollRect>().content.GetComponentsInChildren<Button>(true)
                .Count(button => button.GetComponentInChildren<TMP_Text>(true).text == "Chụp lá"), Is.EqualTo(1));
            ClickAuditAr(capture);
            RefreshAuditAr(runtime);
            yield return null;
            if (render) RenderLeafUiEvidence(runtime, "PC-MOCK-leaf-framing");
            var shutter = Field<Button>(runtime, "captureShutter");
            ClickAuditAr(shutter);
            var read = Field<TaskCompletionSource<bool>>(runtime, "frameWait");
            Assert.That(read, Is.Not.Null, "A shutter click schedules a frame");
            Assert.That(Field<Canvas>(runtime, "hud").gameObject.activeSelf, Is.False, "Camera readback hides the HUD");
            Assert.That(Field<GameObject[]>(runtime, "twins").Where(twin => twin).All(twin => !twin.activeSelf), Is.True);
            shutter.onClick.Invoke();
            Assert.That(Field<TaskCompletionSource<bool>>(runtime, "frameWait"), Is.SameAs(read), "Duplicate shutter cannot request a second frame");

            // Replace only the camera producer. The shutter, JPEG codec, local extractor
            // and network branch are the product paths. No camera image or phone is used.
            Set(runtime, "captureBuffer", image);
            Assert.That(read.TrySetResult(true), Is.True);
            yield return AwaitUi(() => Field<TaskCompletionSource<bool>>(runtime, "frameWait") == null &&
                !Field<bool>(runtime, "capturing"), "The shutter should finish without another tap");
            RefreshAuditAr(runtime);
            yield return null;
            Assert.That(Field<GameObject>(runtime, "photoReview").activeSelf, Is.False);
            Assert.That(Field<RawImage>(runtime, "photoReviewImage").raycastTarget, Is.False);
            Assert.That(Field<GameObject>(runtime, "captureControls").activeInHierarchy, Is.False);
            Assert.That(Field<Texture2D>(runtime, "pendingLeafImage"), Is.Null);
            Assert.That(Field<Texture2D>(runtime, "pendingLeaf"), Is.Null);
            Assert.That(Field<byte[]>(runtime, "pendingLeafJpeg"), Is.Null);
            shutter.onClick.Invoke();
            Assert.That(Field<TaskCompletionSource<bool>>(runtime, "frameWait"), Is.Null, "Stale shutter must not capture again");
        }

        void RenderLeafUiEvidencePair(ArGardenRuntime runtime, string name)
        {
            RenderLeafUiEvidence(runtime, name);
            RenderLeafUiEvidence(runtime, name + "-320dp", widthDp: 320);
        }

        void RenderLeafUiEvidence(ArGardenRuntime runtime, string name, int widthDp = 360)
        {
            var canvas = Field<Canvas>(runtime, "hud");
            var scaler = canvas.GetComponent<CanvasScaler>();
            var rect = (RectTransform)canvas.transform;
            var size = rect.sizeDelta;
            var safeAreas = canvas.GetComponentsInChildren<SmartGarden.UI.SafeArea>(true);
            var priorSafe = safeAreas.Select(safe => safe.enabled).ToArray();
            var density = Field<float>(runtime, "previewDensity");
            var fontScale = Field<float>(runtime, "previewFontScale");
            try
            {
                Set(runtime, "previewDensity", Screen.width / (float)widthDp);
                Set(runtime, "previewFontScale", widthDp == 320 ? 1.3f : 1f);
                RenderCanvas(canvas, widthDp == 320 ? 1600 : 1920, name, runtime);
                if (Field<GameObject>(runtime, "photoReview").activeInHierarchy)
                    AssertLeafReviewTouchTargets(runtime, Screen.width / (float)widthDp);
            }
            finally
            {
                Set(runtime, "previewDensity", density);
                Set(runtime, "previewFontScale", fontScale);
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
                rect.sizeDelta = size;
                scaler.enabled = true;
                for (int i = 0; i < safeAreas.Length; i++) safeAreas[i].enabled = priorSafe[i];
                RefreshAuditAr(runtime);
            }
        }

        static void AssertLeafReviewTouchTargets(ArGardenRuntime runtime, float density)
        {
            var review = Field<GameObject>(runtime, "photoReview");
            var canvas = Field<Canvas>(runtime, "hud");
            Rect ScreenBounds(Transform target)
            {
                var corners = new Vector3[4];
                ((RectTransform)target).GetWorldCorners(corners);
                var low = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, corners[0]);
                var high = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, corners[2]);
                return new Rect(low, high - low);
            }

            foreach (var button in review.GetComponentsInChildren<Button>())
            {
                var bounds = ScreenBounds(button.transform);
                Assert.That(bounds.width / density, Is.GreaterThanOrEqualTo(47.99f), button.name + " width in dp");
                Assert.That(bounds.height / density, Is.GreaterThanOrEqualTo(47.99f), button.name + " height in dp");
            }
            foreach (var stop in Field<Button[]>(runtime, "stopButtons").Where(button => button && button.gameObject.activeInHierarchy))
            foreach (string action in new[] { "photoReviewConfirm", "photoReviewCancel" })
                Assert.That(ScreenBounds(stop.transform).Overlaps(ScreenBounds(Field<Button>(runtime, action).transform)), Is.False,
                    action + " must stay clear of STOP");
        }

        [UnityTest] public IEnumerator LeafUiShutterAutomaticallyUsesSameJpegForHttpAndBoundTwin()
        {
            string garden = NewLeafGarden();
            using var loopback = new LeafHttpFixture("success");
            try
            {
                Property(app, "Api", new HttpGardenApi(loopback.Address, loopback.TestKey));
                var runtime = LeafScenario(garden);
                yield return null;
                var source = SyntheticLeaf();
                var jpeg = source.EncodeToJPG(85);
                yield return ClickLeafCaptureAndShutter(runtime, 0, source, render: true);
                Assert.That(File.Exists(SavedLeaf(garden, FirstLeaf)), Is.True);
                source.SetPixels32(Enumerable.Repeat(new Color32(33, 33, 33, 255), 512 * 512).ToArray());
                source.Apply(); // Later camera pixels must not affect either consumer.
                yield return AwaitUi(() => loopback.Request.IsCompleted && store.Diagnoses(FirstLeaf).Count == 1, "Missing loopback diagnosis");
                var upload = loopback.Request.GetAwaiter().GetResult();
                Assert.That(loopback.CallCount, Is.EqualTo(1));
                Assert.That(upload.Route, Is.EqualTo("POST /api/v1/plants/" + FirstLeaf + "/diagnose"));
                Assert.That(upload.Authenticated, Is.True);
                Assert.That(upload.Jpeg, Is.EqualTo(jpeg));
                var decoded = Own(new Texture2D(2, 2, TextureFormat.RGB24, false));
                Assert.That(decoded.LoadImage(upload.Jpeg), Is.True);
                Assert.That(new Vector2Int(decoded.width, decoded.height), Is.EqualTo(new Vector2Int(512, 512)));
                Assert.That(LeafPhotoExtractor.TryExtract(decoded, out var cutout, out var extractionNote), Is.True);
                Own(cutout);
                var png = File.ReadAllBytes(SavedLeaf(garden, FirstLeaf));
                Assert.That(png, Is.EqualTo(cutout.EncodeToPNG()));
                Assert.That(store.Diagnoses(FirstLeaf).Single().Id, Is.EqualTo("success"));
                Assert.That(store.Diagnoses(SecondLeaf), Is.Empty);
                Assert.That(File.Exists(SavedLeaf(garden, SecondLeaf)), Is.False);
                var twin = Field<GameObject[]>(runtime, "twins")[0];
                Assert.That(twin.GetComponent<PlantTwinController>().PlantId, Is.EqualTo(FirstLeaf));
                Assert.That(twin.GetComponent<LeafPhotoAppearance>().Active, Is.True);
                Assert.That(Field<TMP_Text>(runtime, "hudStatus").text, Does.Contain("Đã cập nhật lá 3D").And.Contain("Gợi ý · Kết quả thử nghiệm"));
                RefreshAuditAr(runtime);
                Assert.That(Field<TMP_Text[]>(runtime, "photoNotes")[0].text, Is.EqualTo(extractionNote));
                RenderLeafUiEvidencePair(runtime, "PC-MOCK-leaf-diagnosis-and-local-result");
                File.WriteAllText(TestEvidence.PathFor("self-service/PC-MOCK-leaf-fingerprints.json"), Json.Write(new
                {
                    camera_fixture = "synthetic 512×512; no device camera", frames_requested = 1, confirms_consumed = 0,
                    diagnose_posts = loopback.CallCount, routed_plant = FirstLeaf,
                    captured_jpeg_sha256 = ImageHash(jpeg), multipart_jpeg_sha256 = ImageHash(upload.Jpeg),
                    local_png_sha256 = ImageHash(png), extraction_of_multipart_jpeg_png_sha256 = ImageHash(cutout.EncodeToPNG())
                }));
            }
            finally { if (Directory.Exists(LeafGardenDirectory(garden))) Directory.Delete(LeafGardenDirectory(garden), true); }
        }

        [UnityTest] public IEnumerator LeafUiBusyBackgroundAppliesImmediatelyAndOptionalEditNeverDiagnosesTwice()
        {
            string garden = NewLeafGarden();
            try
            {
                var runtime = LeafScenario(garden);
                var source = SyntheticLeaf();
                var pixels = source.GetPixels32();
                for (int y = 0; y < 512; y++)
                for (int x = 0; x < 512; x++)
                    if (pixels[y * 512 + x].r > 200 && (x / 24 + y / 24) % 2 == 0)
                        pixels[y * 512 + x] = new Color32(31, 49, 80, 255);
                source.SetPixels32(pixels);
                source.Apply();
                api.NextDiagnosis = Task.FromResult(ApiResult<Diagnosis>.Success(new Diagnosis
                    { Id = "auto-leaf", PlantId = FirstLeaf, CreatedAt = DateTimeOffset.UtcNow }));
                yield return null;
                yield return ClickLeafCaptureAndShutter(runtime, 0, source);

                var saved = Own(LeafPhotoStore.Load(FirstLeaf, garden));
                Assert.That(saved, Is.Not.Null);
                Assert.That(saved.width, Is.InRange(245, 278));
                Assert.That(saved.height, Is.InRange(375, 408));
                Assert.That(saved.GetPixels32().Count(c => c.a > 0 && c.g > c.r && c.g > c.b), Is.GreaterThan(70000));
                Assert.That(Field<GameObject[]>(runtime, "twins")[0].GetComponent<LeafPhotoAppearance>().Active, Is.True);
                Assert.That(api.DiagnosisRequests.Count, Is.EqualTo(1));
                Assert.That(File.Exists(SavedLeaf(garden, SecondLeaf)), Is.False);
                File.WriteAllBytes(TestEvidence.PathFor("self-service/patterned-source.jpg"), source.EncodeToJPG(85));
                File.WriteAllBytes(TestEvidence.PathFor("self-service/patterned-cutout.png"), saved.EncodeToPNG());

                var edit = Field<Button[]>(runtime, "editLeafButtons")[0];
                Assert.That(edit.gameObject.activeInHierarchy, Is.True);
                edit.onClick.Invoke();
                Field<Button>(runtime, "photoReviewEdit").onClick.Invoke();
                Assert.That(Field<Button>(runtime, "photoReviewRotate").gameObject.activeInHierarchy, Is.True);
                store.HoldPump(FirstLeaf, 95, uncertain: true);
                RefreshAuditAr(runtime);
                Assert.That(Field<Button[]>(runtime, "stopButtons")[0].gameObject.activeInHierarchy, Is.True);
                RenderLeafUiEvidencePair(runtime, "PC-MOCK-leaf-review-tools");
                Field<Button>(runtime, "photoReviewRotate").onClick.Invoke();
                var confirm = Field<Button>(runtime, "photoReviewConfirm");
                yield return null;
                ClickAuditAr(confirm);
                confirm.onClick.Invoke();
                Assert.That(api.DiagnosisRequests.Count, Is.EqualTo(1));
                Assert.That(Field<GameObject>(runtime, "photoReview").activeSelf, Is.False);
                Assert.That(Own(LeafPhotoStore.Load(FirstLeaf, garden)).GetPixels32(), Is.EqualTo(saved.GetPixels32().Reverse().ToArray()));
            }
            finally { if (Directory.Exists(LeafGardenDirectory(garden))) Directory.Delete(LeafGardenDirectory(garden), true); }
        }

        [UnityTest] public IEnumerator LeafUiNetworkFailureStillUpdatesLocalAndExtractionFailureStillDiagnoses()
        {
            string garden = NewLeafGarden();
            using var badNetwork = new LeafHttpFixture(null);
            using var goodNetwork = new LeafHttpFixture("usable-diagnosis");
            try
            {
                Property(app, "Api", new HttpGardenApi(badNetwork.Address, badNetwork.TestKey));
                var runtime = LeafScenario(garden);
                store.SetConnection(ConnectionMode.Offline);
                yield return null;
                yield return ClickLeafCaptureAndShutter(runtime, 0, SyntheticLeaf());
                var status = Field<TMP_Text>(runtime, "hudStatus");
                yield return AwaitUi(() => status.text.Contains("Chưa có kết quả chẩn đoán. Kiểm tra kết nối."), "Expected a separate diagnosis network state");
                Assert.That(status.text, Does.Contain("Đã cập nhật lá 3D"));
                Assert.That(store.Diagnoses(FirstLeaf), Is.Empty);
                var prior = File.ReadAllBytes(SavedLeaf(garden, FirstLeaf));
                RenderLeafUiEvidencePair(runtime, "PC-MOCK-leaf-network-failure");
                app.Api.Dispose();
                Property(app, "Api", new HttpGardenApi(goodNetwork.Address, goodNetwork.TestKey));
                yield return ClickLeafCaptureAndShutter(runtime, 0, SyntheticLeaf(hasLeaf: false));
                yield return AwaitUi(() => store.Diagnoses(FirstLeaf).Any(diagnosis => diagnosis.Id == "usable-diagnosis"), "Extraction failure suppressed diagnosis");
                Assert.That(badNetwork.CallCount, Is.EqualTo(1));
                Assert.That(goodNetwork.CallCount, Is.EqualTo(1));
                Assert.That(status.text, Does.Contain("Lá 3D giữ nguyên").And.Contain("Gợi ý · Kết quả thử nghiệm"));
                Assert.That(File.ReadAllBytes(SavedLeaf(garden, FirstLeaf)), Is.EqualTo(prior));
                RenderLeafUiEvidencePair(runtime, "PC-MOCK-leaf-extraction-failure");
            }
            finally { if (Directory.Exists(LeafGardenDirectory(garden))) Directory.Delete(LeafGardenDirectory(garden), true); }
        }

        [UnityTest] public IEnumerator LeafUiCancelAndLateAResponseNeverOverwriteBOrPriorPhoto()
        {
            string garden = NewLeafGarden();
            try
            {
                var runtime = LeafScenario(garden);
                var latest = SyntheticLeaf(alternate: true);
                LeafPhotoStore.Save(FirstLeaf, latest, garden);
                var prior = File.ReadAllBytes(SavedLeaf(garden, FirstLeaf));
                yield return null;
                Call(runtime, "BeginCapture", 0);
                store.HoldPump(FirstLeaf, 95, uncertain: true);
                RefreshAuditAr(runtime);
                Assert.That(Field<Button[]>(runtime, "stopButtons")[0].gameObject.activeInHierarchy, Is.True);
                var cancel = Field<GameObject>(runtime, "captureControls").GetComponentsInChildren<Button>().Single(button => button.name == "Button Hủy chụp");
                yield return null;
                ClickAuditAr(cancel);
                store.Apply(new CommandStatus
                {
                    CommandId = Guid.NewGuid().ToString("D"), PlantId = FirstLeaf, Action = "off", Status = "done",
                    RequestedAt = DateTimeOffset.UtcNow, DoneAt = DateTimeOffset.UtcNow, Binding = PumpBinding.From(store.Plant(FirstLeaf))
                });
                Assert.That(api.DiagnosisRequests, Is.Empty);
                Assert.That(File.ReadAllBytes(SavedLeaf(garden, FirstLeaf)), Is.EqualTo(prior));

                var storageResult = new Diagnosis { Id = "with-storage-error", PlantId = FirstLeaf, CreatedAt = DateTimeOffset.UtcNow };
                api.NextDiagnosis = Task.FromResult(ApiResult<Diagnosis>.Success(storageResult));
                string blockedTemp = SavedLeaf(garden, FirstLeaf) + ".tmp";
                Directory.CreateDirectory(blockedTemp);
                yield return ClickLeafCaptureAndShutter(runtime, 0, SyntheticLeaf());
                Directory.Delete(blockedTemp);
                Assert.That(Field<TMP_Text>(runtime, "hudStatus").text, Does.Contain("chưa lưu được ảnh").And.Contain("Đã có kết quả chẩn đoán"));
                Assert.That(File.ReadAllBytes(SavedLeaf(garden, FirstLeaf)), Is.EqualTo(prior), "Atomic rollback preserves the original bytes");

                var delayedA = new TaskCompletionSource<ApiResult<Diagnosis>>();
                api.NextDiagnosis = delayedA.Task;
                yield return ClickLeafCaptureAndShutter(runtime, 0, SyntheticLeaf());
                var savedA = File.ReadAllBytes(SavedLeaf(garden, FirstLeaf));
                Assert.That(savedA, Is.Not.EqualTo(prior), "The valid local image commits before diagnosis finishes");
                RefreshAuditAr(runtime);
                yield return null;
                Assert.That(Field<TMP_Text>(runtime, "hudStatus").text, Does.Contain("Đang phân tích ảnh lá"));
                var samePlantCapture = Field<Button[]>(runtime, "captureButtons")[0];
                ClickAuditAr(samePlantCapture, interactable: false);
                samePlantCapture.onClick.Invoke();
                Assert.That(Field<GameObject>(runtime, "captureControls").activeInHierarchy, Is.False);
                Assert.That(api.DiagnosisRequests.Count, Is.EqualTo(2));

                TrackAuditMarker(runtime, "pot-94", true);
                RefreshAuditAr(runtime);
                yield return null;
                if (!Field<bool>(runtime, "sheetCollapsed")) ClickAuditAr(Field<Button>(runtime, "sheetToggle"));
                RefreshAuditAr(runtime);
                yield return null;
                ClickAuditAr(Field<Button[]>(runtime, "screenPotButtons")[1]);
                Assert.That(api.DiagnosisRequests[1].cancellation.IsCancellationRequested, Is.True);
                api.NextDiagnosis = Task.FromResult(ApiResult<Diagnosis>.Success(new Diagnosis { Id = "for-B", PlantId = SecondLeaf, CreatedAt = DateTimeOffset.UtcNow }));
                yield return ClickLeafCaptureAndShutter(runtime, 1, SyntheticLeaf(alternate: true));
                var savedB = File.ReadAllBytes(SavedLeaf(garden, SecondLeaf));
                var statusB = Field<TMP_Text>(runtime, "hudStatus").text;
                delayedA.SetResult(ApiResult<Diagnosis>.Success(new Diagnosis { Id = "late-A", PlantId = FirstLeaf }));
                yield return null;
                yield return null;
                Assert.That(api.DiagnosisRequests.Select(request => request.plantId), Is.EqualTo(new[] { FirstLeaf, FirstLeaf, SecondLeaf }));
                Assert.That(store.Diagnoses(FirstLeaf).Single().Id, Is.EqualTo("with-storage-error"));
                Assert.That(store.Diagnoses(SecondLeaf).Single().Id, Is.EqualTo("for-B"));
                Assert.That(File.ReadAllBytes(SavedLeaf(garden, FirstLeaf)), Is.EqualTo(savedA));
                Assert.That(File.ReadAllBytes(SavedLeaf(garden, SecondLeaf)), Is.EqualTo(savedB));
                Assert.That(Field<int>(runtime, "screenPot"), Is.EqualTo(1));
                Assert.That(Field<TMP_Text>(runtime, "hudStatus").text, Is.EqualTo(statusB));
            }
            finally { if (Directory.Exists(LeafGardenDirectory(garden))) Directory.Delete(LeafGardenDirectory(garden), true); }
        }

        [UnityTest] public IEnumerator LeafUiSourceRebindRejectsLateResponseForSamePlantId()
        {
            string gardenA = NewLeafGarden(), gardenB = NewLeafGarden();
            bool mockMode = app.Config.useMock;
            try
            {
                var runtime = LeafScenario(gardenA);
                var source = store;
                var deferred = new TaskCompletionSource<ApiResult<Diagnosis>>();
                api.NextDiagnosis = deferred.Task;
                yield return null;
                yield return ClickLeafCaptureAndShutter(runtime, 0, SyntheticLeaf());
                var fromA = File.ReadAllBytes(SavedLeaf(gardenA, FirstLeaf));
                var outbound = api.DiagnosisRequests.Single();
                Assert.That(outbound.plantId, Is.EqualTo(FirstLeaf));

                // Fixture substitution exercises the production source/session rebind.
                // Both gardens intentionally have the same internal ID and marker ID.
                var replacement = new GardenStore(gardenB);
                replacement.ReplacePlants(new[] { Plant(93, "Cây ở vườn B") }.ToList());
                replacement.SetConnection(ConnectionMode.Offline);
                LeafPhotoStore.Save(FirstLeaf, SyntheticLeaf(alternate: true), gardenB);
                var fromB = File.ReadAllBytes(SavedLeaf(gardenB, FirstLeaf));
                var originalSession = Field<CancellationTokenSource>(runtime, "sceneLifetime");
                Property(app, "Store", replacement);
                Property(app, "Api", new ControlledApi(TestEvidence.PathFor("self-service/leaf-rebind-" + gardenB + ".json")));
                app.Config.useMock = !mockMode;
                Call(runtime, "RebindStore");
                RefreshAuditAr(runtime);
                Assert.That(Field<CancellationTokenSource>(runtime, "sceneLifetime"), Is.Not.SameAs(originalSession));
                Assert.That(outbound.cancellation.IsCancellationRequested, Is.True);
                var afterSwitch = Field<TMP_Text>(runtime, "hudStatus").text;

                deferred.SetResult(ApiResult<Diagnosis>.Success(new Diagnosis { Id = "old-garden", PlantId = FirstLeaf, CreatedAt = DateTimeOffset.UtcNow }));
                yield return null;
                yield return null;
                Assert.That(source.Diagnoses(FirstLeaf), Is.Empty);
                Assert.That(replacement.Diagnoses(FirstLeaf), Is.Empty);
                Assert.That(replacement.Plant(FirstLeaf).Name, Is.EqualTo("Cây ở vườn B"));
                Assert.That(File.ReadAllBytes(SavedLeaf(gardenA, FirstLeaf)), Is.EqualTo(fromA));
                Assert.That(File.ReadAllBytes(SavedLeaf(gardenB, FirstLeaf)), Is.EqualTo(fromB));
                Assert.That(Field<string[]>(runtime, "displayedDiagnosisIds").All(string.IsNullOrEmpty), Is.True);
                Assert.That(Field<TMP_Text>(runtime, "hudStatus").text, Is.EqualTo(afterSwitch));
            }
            finally
            {
                app.Config.useMock = mockMode;
                if (!ReferenceEquals(app.Api, api)) api.Dispose();
                foreach (var garden in new[] { gardenA, gardenB })
                    if (Directory.Exists(LeafGardenDirectory(garden))) Directory.Delete(LeafGardenDirectory(garden), true);
            }
        }

        sealed class LeafHttpFixture : IDisposable
        {
            readonly TcpListener listener;
            readonly string resultId;
            readonly TaskCompletionSource<(string Route, bool Authenticated, byte[] Jpeg)> first =
                new TaskCompletionSource<(string, bool, byte[])>(TaskCreationOptions.RunContinuationsAsynchronously);
            int calls;
            public readonly string Address;
            public readonly string TestKey = "fixture-" + Guid.NewGuid().ToString("N");
            public Task<(string Route, bool Authenticated, byte[] Jpeg)> Request => first.Task;
            public int CallCount => Volatile.Read(ref calls);

            public LeafHttpFixture(string resultId)
            {
                this.resultId = resultId;
                listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                Address = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port;
                _ = Task.Run(Accept);
            }

            async Task Accept()
            {
                try
                {
                    while (true)
                    {
                        using var client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                        var request = await ServeRequest(client).ConfigureAwait(false);
                        if (request.HasValue) first.TrySetResult(request.Value);
                    }
                }
                catch (ObjectDisposedException) { }
                catch (SocketException) { }
                catch (IOException error) { first.TrySetException(error); }
            }

            async Task<(string, bool, byte[])?> ServeRequest(TcpClient client)
            {
                using var stream = client.GetStream();
                string route = await ReadAsciiLine(stream).ConfigureAwait(false);
                int length = 0;
                string boundary = null;
                bool authenticated = false;
                for (string line; !string.IsNullOrEmpty(line = await ReadAsciiLine(stream).ConfigureAwait(false));)
                {
                    if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) length = int.Parse(line.Substring(15));
                    if (line.StartsWith("X-API-Key:", StringComparison.OrdinalIgnoreCase)) authenticated = line.Substring(10).Trim() == TestKey;
                    if (line.StartsWith("Content-Type:", StringComparison.OrdinalIgnoreCase))
                    {
                        int parameter = line.IndexOf("boundary=", StringComparison.OrdinalIgnoreCase);
                        if (parameter >= 0) boundary = line.Substring(parameter + 9).Trim().Trim('"');
                    }
                }
                if (!route.StartsWith("POST ", StringComparison.Ordinal))
                {
                    // The follow-up roster refresh is intentionally unavailable.
                    var response = Encoding.ASCII.GetBytes("HTTP/1.1 503 Fixture\r\nContent-Type: application/json\r\nContent-Length: 2\r\nConnection: close\r\n\r\n{}");
                    await stream.WriteAsync(response, 0, response.Length).ConfigureAwait(false);
                    return null;
                }
                Interlocked.Increment(ref calls);
                if (length <= 0 || length > 1024 * 1024 || boundary == null) throw new IOException("Invalid fixture request framing");
                var body = new byte[length];
                for (int offset = 0; offset < body.Length;)
                {
                    int read = await stream.ReadAsync(body, offset, body.Length - offset).ConfigureAwait(false);
                    if (read == 0) throw new EndOfStreamException();
                    offset += read;
                }
                int first = Find(body, "\r\n\r\n", 0);
                int last = Find(body, "\r\n--" + boundary, first + 4);
                if (first < 0 || last < first + 4) throw new IOException("Missing fixture JPEG part");
                var jpeg = body.Skip(first + 4).Take(last - first - 4).ToArray();
                if (resultId != null)
                {
                    var payload = Encoding.UTF8.GetBytes(Json.Write(new Diagnosis
                    {
                        Id = resultId, PlantId = FirstLeaf, LabelVi = "Kết quả thử nghiệm", CreatedAt = DateTimeOffset.UtcNow
                    }));
                    var header = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {payload.Length}\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(header, 0, header.Length).ConfigureAwait(false);
                    await stream.WriteAsync(payload, 0, payload.Length).ConfigureAwait(false);
                }
                return (string.Join(" ", route.Split(' ').Take(2)), authenticated, jpeg);
            }

            static async Task<string> ReadAsciiLine(NetworkStream stream)
            {
                var line = new StringBuilder();
                var buffer = new byte[1];
                while (await stream.ReadAsync(buffer, 0, 1).ConfigureAwait(false) != 0)
                {
                    if (buffer[0] == '\n') break;
                    if (buffer[0] != '\r') line.Append((char)buffer[0]);
                    if (line.Length > 4096) throw new IOException("Oversized fixture header");
                }
                return line.ToString();
            }

            static int Find(byte[] haystack, string text, int start)
            {
                var needle = Encoding.ASCII.GetBytes(text);
                for (int i = start; i <= haystack.Length - needle.Length; i++)
                {
                    if (haystack[i] != needle[0]) continue;
                    int matched = 1;
                    while (matched < needle.Length && haystack[i + matched] == needle[matched]) matched++;
                    if (matched == needle.Length) return i;
                }
                return -1;
            }

            public void Dispose() => listener.Stop();
        }
    }
}
