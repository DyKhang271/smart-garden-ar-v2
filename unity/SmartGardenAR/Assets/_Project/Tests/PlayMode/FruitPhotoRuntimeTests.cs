using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Threading;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartGarden.State;
using SmartGarden.Data;
using SmartGarden.Util;
using SmartGarden.Twin;
using SmartGarden.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    public partial class FruitPhotoRuntimeTests
    {
        const string Id = "plant-96", OtherId = "plant-95";
        const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance;
        readonly List<GameObject> objects = new List<GameObject>(); readonly List<UnityEngine.Object> assets = new List<UnityEngine.Object>();
        T Asset<T>(T value) where T : UnityEngine.Object { assets.Add(value); return value; }
        GameObject Own(GameObject go) { objects.Add(go); return go; }
        static void Set(ArGardenRuntime r, string name, object value) => typeof(ArGardenRuntime).GetField(name, Flags).SetValue(r, value);
        static T Get<T>(ArGardenRuntime r, string name) => (T)typeof(ArGardenRuntime).GetField(name, Flags).GetValue(r);
        static void Call(ArGardenRuntime r, string name, params object[] args) => typeof(ArGardenRuntime).GetMethod(name, Flags).Invoke(r, args);
        string Fixture(string file) => Path.GetFullPath(Path.Combine(
            Environment.GetEnvironmentVariable("SG_TEST_PROJECT_ROOT") ?? Path.Combine(Application.dataPath, "../../.."),
            "unity/evidence/fruit-count-20261030/fixtures/laboro", file));
        Texture2D Photo(string file = "raw_IMG_1066.png")
        {
            var raw = Asset(new Texture2D(2, 2)); Assert.That(raw.LoadImage(File.ReadAllBytes(Fixture(file))), Is.True);
            int h = 512, w = Mathf.RoundToInt((float)raw.width / raw.height * h);
            var image = Asset(new Texture2D(w, h, TextureFormat.RGB24, false)); var pixels = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) pixels[y * w + x] = raw.GetPixelBilinear((x + .5f) / w, (y + .5f) / h);
            image.SetPixels(pixels); image.Apply(); return image;
        }
        FruitPhotoSnapshot Snapshot(int count, Texture2D image = null)
        {
            if (!image) image = Photo();
            return new FruitPhotoSnapshot { plantId = Id, capturedUtc = DateTime.UtcNow.ToString("o"), png = Convert.ToBase64String(image.EncodeToPNG()),
                marks = Enumerable.Range(0, count).Select(i => new FruitMark { x = .2f + .1f * (i % 6), y = .2f + .1f * (i % 7), radius = .03f, color = i % 3, small = i % 3 == 2 }).ToList() };
        }
        PlantTwinController Twin(string prefab, string id)
        {
            var go = Own(UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Twins/" + prefab)));
            var controller = go.GetComponent<PlantTwinController>(); controller.AutoBind = false; controller.Bind(new GardenStore(), id); return controller;
        }
        ArGardenRuntime Runtime()
        {
            var runtime = Own(new GameObject("Fruit review runtime")).AddComponent<ArGardenRuntime>(); runtime.enabled = false;
#if UNITY_EDITOR
            Set(runtime, "font", UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSans SDF.asset"));
#endif
            Set(runtime, "store", new GardenStore()); Call(runtime, "BuildHud"); objects.Add(Get<Canvas>(runtime, "hud").gameObject);
            Set(runtime, "selectedPlantId", Id); Set(runtime, "selectedTarget", 0); ArTestProfile.Bind(runtime, Id); return runtime;
        }
        void ConfigureUiCamera(ArGardenRuntime runtime, Camera camera)
        {
            var hud = Get<Canvas>(runtime, "hud"); hud.renderMode = RenderMode.ScreenSpaceCamera; hud.worldCamera = camera; hud.planeDistance = 1;
            hud.GetComponent<CanvasScaler>().enabled = false; hud.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            foreach (var safe in hud.GetComponentsInChildren<SmartGarden.UI.SafeArea>()) { safe.enabled = false; GardenAppView.Stretch((RectTransform)safe.transform); }
            camera.transform.position = new Vector3(0, 0, -10); camera.transform.rotation = Quaternion.identity; camera.orthographic = true; camera.orthographicSize = 960; camera.cullingMask = 1 << 5;
            foreach (var node in hud.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
        }
        void Save(RenderTexture output, string name)
        {
            var previous = RenderTexture.active;
            try { RenderTexture.active = output; var image = Asset(new Texture2D(output.width, output.height, TextureFormat.RGB24, false)); image.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0); image.Apply(); File.WriteAllBytes(TestEvidence.PathFor("fruit-photo/" + name), image.EncodeToPNG()); }
            finally { RenderTexture.active = previous; }
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            foreach (var go in objects) if (go) UnityEngine.Object.Destroy(go); objects.Clear(); yield return null;
            foreach (var asset in assets) if (asset) UnityEngine.Object.Destroy(asset); assets.Clear(); FruitPhotoStore.Delete(Id); FruitPhotoStore.Delete(OtherId); LeafPhotoStore.Delete(Id);
        }
        [UnityTest] public IEnumerator AuthoredFruitClustersFollowStemAndPreserveSavedCounts()
        {
            var image = Asset(new Texture2D(16, 16));
            foreach (string prefab in new[] { "PlantTwin", "PlantTwin_LOD" })
            {
                var twin = Twin(prefab, Id); var fruit = twin.GetComponent<FruitPhotoAppearance>();
                var model = twin.GetComponentInChildren<RealisticTomatoVisual>();
                var slots = (TomatoFruitSlot[])typeof(RealisticTomatoVisual).GetField("fruitSlots", Flags).GetValue(model);
                Assert.That(slots.Length, Is.EqualTo(16));
                Assert.That(slots.Select(s => s.attachment).Distinct().Count(), Is.EqualTo(16));
                Assert.That(slots.Select(s => s.mesh).Distinct().Count(), Is.EqualTo(16));
                Assert.That(fruit.Measured, Is.False); Assert.That(fruit.RenderedCount, Is.Zero);
                foreach (int count in new[] { 6, 16, 129, 512, 0 })
                {
                    FruitPhotoStore.Save(Snapshot(count, image)); yield return null;
                    int displayCount = Mathf.Min(count, slots.Length);
                    Assert.That(fruit.Measured, Is.True);
                    Assert.That(FruitPhotoStore.Load(Id).marks.Count, Is.EqualTo(count));
                    Assert.That(fruit.RenderedCount, Is.EqualTo(displayCount));
                    Assert.That(fruit.DisplaySummary, Does.StartWith(count + " quả trong ảnh"));
                    if (count > displayCount) Assert.That(fruit.DisplaySummary, Does.EndWith("3D 16 quả"));
                    var decorative = twin.GetComponentsInChildren<Renderer>(true).Where(r => r.name != "Measured fruits" && r.sharedMaterials.Any(m => m && (m.name.Contains("Fruit") || m.name.Contains("Calyx"))));
                    Assert.That(decorative.All(r => !r.enabled), Is.True, "No decorative fruit contributes to measured appearance");
                    if (count == 0) { Assert.That(model.Growth.Find("Measured fruits"), Is.Null); continue; }
                    var measured = twin.GetComponentsInChildren<MeshFilter>().Single(f => f.name == "Measured fruits");
                    var mesh = measured.sharedMesh;
                    Assert.That(measured.transform.parent, Is.EqualTo(model.Growth));
                    Assert.That(measured.transform.localPosition, Is.EqualTo(Vector3.zero));
                    Assert.That(mesh.vertexCount, Is.EqualTo(slots.Take(displayCount).Sum(s => s.mesh.vertexCount)));
                    Assert.That(mesh.uv.Length, Is.EqualTo(mesh.vertexCount));
                    Assert.That(mesh.GetTriangles(3).Length, Is.EqualTo(slots.Take(displayCount).Sum(s => s.mesh.GetTriangles(0).Length)));
                    Assert.That(measured.GetComponent<MeshRenderer>().sharedMaterials.Take(3).All(m => m.mainTexture), Is.True);
                    if (count == displayCount)
                    {
                        int vertex = 0;
                        var palette = fruit.Snapshot.marks.OrderBy(m => m.y).ThenBy(m => m.x).ToArray();
                        var baked = mesh.vertices;
                        int[] body = new int[3];
                        for (int i = 0; i < displayCount; i++)
                        {
                            int color = palette[i].color;
                            var original = slots[i].mesh;
                            float scale = color == 2 ? .72f : color == 1 ? .89f : 1;
                            Vector3 placed = slots[i].attachment + original.vertices[0] * scale;
                            Assert.That(Vector3.Distance(placed, baked[vertex]), Is.LessThan(.00001f));
                            body[color] += original.GetTriangles(1).Length;
                            vertex += original.vertexCount;
                        }
                        for (int color = 0; color < 3; color++) Assert.That(mesh.GetTriangles(color).Length, Is.EqualTo(body[color]));
                    }
                    var stem = measured.transform.parent; Vector3 before = measured.transform.TransformPoint(new Vector3(.2f, .7f, 0));
                    stem.localRotation = Quaternion.Euler(0, 0, 20); Vector3 after = measured.transform.TransformPoint(new Vector3(.2f, .7f, 0)); Assert.That(Vector3.Distance(before, after), Is.GreaterThan(.05f)); stem.localRotation = Quaternion.identity;
                }
                FruitPhotoStore.Delete(Id); yield return null; Assert.That(fruit.Measured, Is.False); Assert.That(fruit.RenderedCount, Is.Zero);
                UnityEngine.Object.Destroy(twin.gameObject); yield return null;
            }
        }
        [UnityTest] public IEnumerator RenderAuthoredFruitClustersInUnity()
        {
            var counts = Snapshot(16, Asset(new Texture2D(16, 16)));
            for (int index = 0; index < counts.marks.Count; index++)
            {
                var mark = counts.marks[index];
                mark.color = index % 7 == 5 ? 2 : index % 5 == 2 ? 1 : 0;
                mark.small = mark.color == 2;
            }
            FruitPhotoStore.Save(counts);
            var camera = Own(new GameObject("Fruit cluster preview camera", typeof(Camera))).GetComponent<Camera>();
            camera.transform.position = new Vector3(1.8f, 1.06f, -3.3f);
            camera.transform.LookAt(new Vector3(0, .63f, 0));
            camera.orthographic = true;
            camera.orthographicSize = .68f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.92f, .94f, .90f);
            var key = Own(new GameObject("Fruit key", typeof(Light))).GetComponent<Light>();
            key.type = LightType.Directional;
            key.transform.rotation = Quaternion.Euler(37, -38, 0);
            key.intensity = 1.25f;
            var output = Asset(new RenderTexture(960, 1440, 24));
            output.Create();
            camera.targetTexture = output;
            foreach (string prefab in new[] { "PlantTwin", "PlantTwin_LOD" })
            {
                var twin = Twin(prefab, Id);
                yield return null;
                Assert.That(twin.GetComponent<FruitPhotoAppearance>().RenderedCount, Is.EqualTo(counts.marks.Count));
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output });
                Save(output, prefab + "-authored-clusters.png");
                if (prefab == "PlantTwin")
                {
                    twin.transform.rotation = Quaternion.Euler(0, 66, 0);
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output });
                    Save(output, prefab + "-authored-clusters-rotated.png");
                }
                UnityEngine.Object.Destroy(twin.gameObject);
                yield return null;
            }
            output.Release();
        }
        [UnityTest] public IEnumerator RealPhotographsRunAutomaticCandidatesThenReviewCorrectPersistAndRenderBothLods()
        {
            var runtime = Runtime(); var camera = Own(new GameObject("Fruit review evidence camera", typeof(Camera))).GetComponent<Camera>();
            var output = Asset(new RenderTexture(1080, 1920, 24)); output.Create(); camera.targetTexture = output; ConfigureUiCamera(runtime, camera);
            foreach (string file in new[] { "raw_IMG_1066.png", "raw_IMG_1246.png" })
            {
                Set(runtime, "captureBuffer", Photo(file)); Set(runtime, "fruitCapture", true); var inference = (Task)typeof(ArGardenRuntime).GetMethod("ProcessFruitPhoto", Flags).Invoke(runtime, null);
                while (!inference.IsCompleted) yield return null; inference.GetAwaiter().GetResult();
                Assert.That(Get<GameObject>(runtime, "fruitReview").activeSelf, Is.True); Assert.That(FruitPhotoStore.Load(Id), Is.Null, "Review must not auto-save");
                var pending = Get<FruitPhotoSnapshot>(runtime, "pendingFruit");
                Assert.That(pending.marks.Count, Is.GreaterThan(0), "Real photo must actually run automatic suggestions");
                Assert.That(pending.method, Is.EqualTo(FruitPhotoDetector.ModelId));
                File.WriteAllText(TestEvidence.PathFor("fruit-photo/" + file + "-candidates.json"), new JObject { ["input"] = file, ["count"] = pending.marks.Count, ["method"] = pending.method, ["marks"] = JArray.FromObject(pending.marks) }.ToString());
                yield return null; Canvas.ForceUpdateCanvases(); foreach (var text in Get<Canvas>(runtime, "hud").GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate();
                var review = Get<GameObject>(runtime, "fruitReview");
                Assert.That(Get<TMP_Text>(runtime, "fruitCount").text, Is.EqualTo($"{pending.marks.Count} quả trong ảnh"));
                var image = Get<RawImage>(runtime, "fruitImage");
                var edit = Get<Button>(runtime, "fruitEdit");
                var save = Get<Button>(runtime, "fruitConfirm");
                Assert.That(save.GetComponentInParent<ScrollRect>(), Is.Null, "Save is outside scrolling content");
                Assert.That(Get<Button>(runtime, "fruitPrevious").gameObject.activeInHierarchy, Is.False);
                Assert.That(image.raycastTarget, Is.False);
                var dots = Get<List<GameObject>>(runtime, "fruitMarkerObjects");
                Assert.That(dots.Count, Is.EqualTo(pending.marks.Count));
                for (int i = 0; i < dots.Count; i++)
                {
                    Assert.That(dots[i].GetComponentInChildren<TMP_Text>().text, Is.EqualTo((i + 1).ToString()));
                    var tint = dots[i].GetComponent<Button>().targetGraphic.color;
                    int renderedColor = tint.g > tint.r ? 2 : tint.g > .4f ? 1 : 0;
                    Assert.That(renderedColor, Is.EqualTo(pending.marks[i].color));
                }
                int beforeTap = pending.marks.Count;
                image.GetComponent<FruitPhotoTap>().Tapped(new Vector2(.5f, .5f));
                Assert.That(pending.marks.Count, Is.EqualTo(beforeTap));
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, file + "-automatic-review.png");
                dots[0].GetComponent<Button>().onClick.Invoke();
                Assert.That(Get<int>(runtime, "selectedFruit"), Is.Zero);
                Assert.That(Get<Button>(runtime, "fruitRemove").gameObject.activeInHierarchy, Is.True);
                edit.onClick.Invoke();
                edit.onClick.Invoke();
                Assert.That(image.raycastTarget, Is.True);
                Assert.That(Get<Button>(runtime, "fruitPrevious").gameObject.activeInHierarchy, Is.True);
                Assert.That(Get<Button>(runtime, "fruitRemove").gameObject.activeInHierarchy, Is.False);
                Get<Button>(runtime, "fruitPrevious").onClick.Invoke();
                Assert.That(Get<Button>(runtime, "fruitRemove").gameObject.activeInHierarchy, Is.True);
                Assert.That(Get<Button>(runtime, "fruitReset").gameObject.activeInHierarchy, Is.False);
                var scroll = review.GetComponentInChildren<ScrollRect>();
                Canvas.ForceUpdateCanvases();
                scroll.verticalNormalizedPosition = .25f;
                yield return null;
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output });
                Save(output, file + "-editing.png");
                edit.onClick.Invoke();
                Assert.That(Get<List<GameObject>>(runtime, "fruitMarkerObjects").Count, Is.EqualTo(pending.marks.Count));
                Assert.That(Get<Button>(runtime, "fruitRemove").gameObject.activeInHierarchy, Is.False);

                Call(runtime, "CancelPhotoCapture"); Set(runtime, "selectedPlantId", Id); Set(runtime, "selectedTarget", 0);
            }
            // Correct the actual first photograph via production add/remove/colour actions.
            Set(runtime, "captureBuffer", Photo()); var correctionTask = (Task)typeof(ArGardenRuntime).GetMethod("ProcessFruitPhoto", Flags).Invoke(runtime, null);
            while (!correctionTask.IsCompleted) yield return null; correctionTask.GetAwaiter().GetResult(); var corrected = Get<FruitPhotoSnapshot>(runtime, "pendingFruit");
            Get<Button>(runtime, "fruitEdit").onClick.Invoke();
            while (corrected.marks.Count > 0) { Set(runtime, "selectedFruit", 0); Call(runtime, "RemoveFruit"); }
            var centers = new[] { new Vector2(588, 339), new Vector2(339, 456), new Vector2(537, 617), new Vector2(327, 733), new Vector2(566, 834), new Vector2(315, 960) };
            int[] colors = { 2, 2, 2, 1, 0, 1 }; // Human-selected observed colours for this demonstration; no stage ground truth claimed.
            for (int i = 0; i < centers.Length; i++) { Call(runtime, "AddFruitAt", new Vector2(centers[i].x / 949, 1 - centers[i].y / 1231)); Call(runtime, "SetFruitColor", colors[i]); }
            Assert.That(corrected.marks.Count, Is.EqualTo(6)); Assert.That(corrected.marks.Count(m => m.color == 2 && m.small), Is.EqualTo(3));
            yield return null; Canvas.ForceUpdateCanvases(); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, "real-photo-manually-reviewed-six.png");
            Get<Button>(runtime, "fruitConfirm").onClick.Invoke(); Assert.That(FruitPhotoStore.Load(Id).marks.Count, Is.EqualTo(6)); Assert.That(FruitPhotoStore.Load(OtherId), Is.Null);
            Get<Canvas>(runtime, "hud").gameObject.SetActive(false);
            camera.cullingMask = ~0; camera.transform.position = new Vector3(2.4f, 1.38f, -3.3f); camera.transform.LookAt(new Vector3(0, .73f, 0)); camera.orthographicSize = .84f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.94f, .95f, .91f);
            var light = Own(new GameObject("Measured fruit evidence light", typeof(Light))).GetComponent<Light>(); light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(45, -30, 0); light.intensity = 1.4f;
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .58f, .54f);
            foreach (string prefab in new[] { "PlantTwin", "PlantTwin_LOD" })
            {
                var twin = Twin(prefab, Id); yield return null; Assert.That(twin.GetComponent<FruitPhotoAppearance>().RenderedCount, Is.EqualTo(6));
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, prefab + "-real-reviewed-six.png");
                UnityEngine.Object.Destroy(twin.gameObject); yield return null;
            }
            output.Release();
        }
        [UnityTest] public IEnumerator CancelAndExplicitResetDoNotChangeLeafOrPreviousCount()
        {
            FruitPhotoStore.Save(Snapshot(3)); var before = File.ReadAllBytes(FruitPhotoStore.PathFor(Id)); var runtime = Runtime();
            Call(runtime, "EditFruitPhoto", 0);
            Set(runtime, "selectedFruit", 0); Call(runtime, "RemoveFruit"); Assert.That(FruitPhotoStore.Load(Id).marks.Count, Is.EqualTo(3)); Assert.That(FruitPhotoStore.Summary(Id), Does.StartWith("3 "));
            Call(runtime, "ResetFruitPhoto"); Assert.That(FruitPhotoStore.Load(Id).marks.Count, Is.EqualTo(3)); Call(runtime, "CancelPhotoCapture"); Assert.That(File.ReadAllBytes(FruitPhotoStore.PathFor(Id)), Is.EqualTo(before));
            Call(runtime, "EditFruitPhoto", 0);
            Get<bool[]>(runtime, "tracked")[0] = false; Call(runtime, "RetryFruitPhoto");
            Assert.That(Get<string>(runtime, "selectedPlantId"), Is.EqualTo(Id)); Assert.That(Get<bool>(runtime, "fruitCapture"), Is.True); Assert.That(Get<bool>(runtime, "photoCapture"), Is.False);
            Assert.That(Get<GameObject>(runtime, "captureControls").activeSelf, Is.True); Assert.That(Get<GameObject>(runtime, "fruitReview").activeSelf, Is.False);
            Assert.That(File.ReadAllBytes(FruitPhotoStore.PathFor(Id)), Is.EqualTo(before), "Retry without marker preserves saved identity/image/count"); Call(runtime, "CancelPhotoCapture");
            Call(runtime, "EditFruitPhoto", 0);
            Call(runtime, "ResetFruitPhoto"); Get<Button>(runtime, "fruitConfirm").onClick.Invoke(); Assert.That(FruitPhotoStore.Load(Id), Is.Null); Assert.That(Get<bool>(runtime, "fruitCapture"), Is.False); Assert.That(Get<FruitPhotoSnapshot>(runtime, "pendingFruit"), Is.Null); yield return null;
        }
        [UnityTest] public IEnumerator FocusPrioritizesCurrentMarkerZoomsWithoutDistortionAndClosesCleanly()
        {
            var runtime = Runtime(); var tracked = Get<bool[]>(runtime, "tracked"); var ever = Get<bool[]>(runtime, "everTracked"); ever[0] = ever[1] = true; tracked[1] = true;
            Call(runtime, "OpenFirstFocus"); Assert.That(Get<int>(runtime, "focusTarget"), Is.EqualTo(1));
            var camera = Get<Camera>(runtime, "focusCamera"); var image = Get<RawImage>(runtime, "focusImage");
            Assert.That(image.rectTransform.rect.width / image.rectTransform.rect.height, Is.EqualTo((float)camera.targetTexture.width / camera.targetTexture.height).Within(.001f));
            var uiCamera = Own(new GameObject("Focus portrait evidence camera", typeof(Camera))).GetComponent<Camera>();
            var output = Asset(new RenderTexture(1080, 1920, 24)); output.Create(); uiCamera.targetTexture = output; ConfigureUiCamera(runtime, uiCamera);
            yield return null; Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = camera.targetTexture });
            RenderPipeline.SubmitRenderRequest(uiCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, "modern-focus-default.png");
            float before = camera.orthographicSize; Call(runtime, "ZoomFocus", 1); Assert.That(camera.orthographicSize, Is.LessThan(before));
            for (int i = 0; i < 20; i++) Call(runtime, "ZoomFocus", 1); Assert.That(camera.orthographicSize, Is.EqualTo(.36f).Within(.001f));
            Call(runtime, "HideCaptureOverlays"); Assert.That(camera.enabled, Is.False); Assert.That(Get<GameObject>(runtime, "focusModel"), Is.Null); Assert.That(Get<GameObject>(runtime, "focusView").activeSelf, Is.False);
            Assert.That(Get<Canvas>(runtime, "hud").gameObject.activeSelf, Is.False, "No render overlay remains over the camera pixels"); output.Release(); yield return null;
        }
        [UnityTest] public IEnumerator PinnedNeuralModelCountsRawFruitPhotosOnCpuAndGpu()
        {
            foreach (string file in new[] { "raw_IMG_1066.png", "raw_IMG_1246.png" })
            {
                var raw = Asset(new Texture2D(2, 2)); Assert.That(raw.LoadImage(File.ReadAllBytes(Fixture(file))), Is.True);
                var prepared = FruitPhotoDetector.Prepare(raw); var bytes = new byte[prepared.Length * 4]; Buffer.BlockCopy(prepared, 0, bytes, 0, bytes.Length);
                File.WriteAllBytes(TestEvidence.PathFor("fruit-photo/" + file + "-input.f32"), bytes);
                var cpu = FruitPhotoDetector.DetectWithInfoAsync(raw, forceCpu: true); while (!cpu.IsCompleted) yield return null; var cpuResult = cpu.GetAwaiter().GetResult(); var marks = cpuResult.Marks; Assert.That(cpuResult.Backend, Is.EqualTo("CPU"));
                Assert.That(marks.Count, file.Contains("1066") ? Is.EqualTo(7) : Is.EqualTo(25));
                Assert.That(marks.All(m => m.automatic && m.confidence > FruitPhotoDetector.ScoreThreshold && m.modelClass == 0), Is.True);
                File.WriteAllText(TestEvidence.PathFor("fruit-photo/" + file + "-unity-cpu.json"), JArray.FromObject(marks).ToString());
                Assert.That(SystemInfo.supportsComputeShaders, Is.True, "This GPU parity case requires actual compute support");
                var gpu = FruitPhotoDetector.DetectWithInfoAsync(raw, requireGpu: true); while (!gpu.IsCompleted) yield return null; var gpuResult = gpu.GetAwaiter().GetResult(); var accelerated = gpuResult.Marks;
                Assert.That(gpuResult.Backend, Is.EqualTo("GPUCompute")); Assert.That(gpuResult.FallbackReason, Is.Null);
                File.WriteAllText(TestEvidence.PathFor("fruit-photo/" + file + "-backend.json"), new JObject { ["cpu_backend"] = cpuResult.Backend, ["accelerated_backend"] = gpuResult.Backend, ["fallback"] = gpuResult.FallbackReason, ["graphics_device"] = SystemInfo.graphicsDeviceName, ["graphics_api"] = SystemInfo.graphicsDeviceType.ToString() }.ToString());
                File.WriteAllText(TestEvidence.PathFor("fruit-photo/" + file + "-unity-gpu.json"), JArray.FromObject(accelerated).ToString());
                Assert.That(accelerated.Count, Is.EqualTo(marks.Count), "CPU/GPU must retain the same visible fruit proposals on fixed raw fixtures");
                foreach (var mark in marks) Assert.That(accelerated.Any(m => Vector2.Distance(new Vector2(m.x, m.y), new Vector2(mark.x, mark.y)) < .015f && m.color == mark.color), Is.True);
            }
        }
        [UnityTest] public IEnumerator SceneExitDuringNeuralReadbackReleasesOperationWithoutSaving()
        {
            using var cancellation = new CancellationTokenSource(); bool scheduled = false;
            var cancelled = FruitPhotoDetector.DetectAsync(Photo(), cancellation.Token, scheduled: () => { scheduled = true; cancellation.Cancel(); });
            while (!cancelled.IsCompleted) yield return null;
            Assert.That(scheduled, Is.True, "Cancel after Worker.Schedule, so GPU/CPU work has actually been submitted");
            Assert.Throws<OperationCanceledException>(() => cancelled.GetAwaiter().GetResult());
            var runtime = Runtime(); Set(runtime, "captureBuffer", Photo());
            var task = (Task)typeof(ArGardenRuntime).GetMethod("ProcessFruitPhoto", Flags).Invoke(runtime, null);
            UnityEngine.Object.Destroy(runtime.gameObject); yield return null;
            while (!task.IsCompleted) yield return null; task.GetAwaiter().GetResult();
            Assert.That(FruitPhotoStore.Load(Id), Is.Null);
        }
        [UnityTest] public IEnumerator CameraIntentsDoNotRouteFruitToLeafOrDiagnosis()
        {
            var runtime = Runtime();
            var targetArray = (Array)typeof(ArGardenRuntime).GetField("targets", Flags).GetValue(runtime);
            targetArray.SetValue(Own(new GameObject("Intent marker")).AddComponent(targetArray.GetType().GetElementType()), 0);
            Get<bool[]>(runtime, "tracked")[0] = true;
            var store = Get<GardenStore>(runtime, "store"); var plant = Json.Read<PlantSummary>(Resources.Load<TextAsset>("Fixtures/plant_summary.online").text); plant.Id = Id; store.ReplacePlants(new List<PlantSummary> { plant });
            Call(runtime, "BeginFruitPhoto", 0); Assert.That(Get<bool>(runtime, "fruitCapture"), Is.True); Assert.That(Get<bool>(runtime, "photoCapture"), Is.False); Call(runtime, "CancelPhotoCapture");
            Call(runtime, "BeginLeafPhoto", 0); Assert.That(Get<bool>(runtime, "fruitCapture"), Is.False); Assert.That(Get<bool>(runtime, "photoCapture"), Is.True); Call(runtime, "CancelPhotoCapture");
            Call(runtime, "BeginCapture", 0); Assert.That(Get<bool>(runtime, "fruitCapture") || Get<bool>(runtime, "photoCapture"), Is.False); Assert.That(Get<string>(runtime, "selectedPlantId"), Is.EqualTo(Id)); Call(runtime, "CancelPhotoCapture");
            yield return null;
        }
        [UnityTest] public IEnumerator DashboardKeepsFruitOnlyPhotoZeroResetAndOtherPlantNotesBelowViewport()
        {
            FruitPhotoStore.Save(Snapshot(6));
            var viewObject = Own(new GameObject("Fruit dashboard preview")); viewObject.SetActive(false); var view = viewObject.AddComponent<GardenAppView>();
#if UNITY_EDITOR
            view.font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSans SDF.asset");
#endif
            viewObject.SetActive(true); typeof(GardenAppView).GetField("selected", Flags).SetValue(view, Id);
            var store = new GardenStore(); store.SetConnection(ConnectionMode.Mock);
            var plant = Json.Read<PlantSummary>(Resources.Load<TextAsset>("Fixtures/plant_summary.online").text); plant.Id = Id; var other = Json.Clone(plant); other.Id = OtherId;
            store.ReplacePlants(new List<PlantSummary> { plant, other }); view.Preview(store, "Detail");
            var twin = Twin("PlantTwin", Id); twin.Bind(store, Id); var second = Twin("PlantTwin", OtherId); second.Bind(store, OtherId); second.transform.position = Vector3.right * 100;
            foreach (var node in twin.GetComponentsInChildren<Transform>(true).Concat(second.GetComponentsInChildren<Transform>(true))) node.gameObject.layer = 30;
            Camera ModelCamera(float x)
            {
                var c = Own(new GameObject("Fruit dashboard model camera", typeof(Camera))).GetComponent<Camera>(); c.transform.position = new Vector3(x + 2.4f, 1.38f, -3.3f); c.transform.LookAt(new Vector3(x, .73f, 0));
                c.orthographic = true; c.orthographicSize = .84f; c.cullingMask = 1 << 30; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = Color.clear;
                var rt = Asset(new RenderTexture(768, 960, 24)); rt.Create(); c.targetTexture = rt; return c;
            }
            var model = ModelCamera(0); var otherModel = ModelCamera(100);
            var stage = Own(new GameObject("Fruit dashboard stage")).AddComponent<TwinStage>(); stage.View = view; stage.Configure(new[] { twin, second }, new[] { model, otherModel });
            var camera = Own(new GameObject("Fruit dashboard UI camera", typeof(Camera))).GetComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10); camera.orthographic = true; camera.orthographicSize = 960; camera.cullingMask = 1 << 5;
            var output = Asset(new RenderTexture(1080, 1920, 24)); output.Create(); camera.targetTexture = output;
            var canvas = view.GetComponentInChildren<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1; canvas.GetComponent<CanvasScaler>().enabled = false; canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            foreach (var node in canvas.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
            foreach (var safe in canvas.GetComponentsInChildren<SmartGarden.UI.SafeArea>()) { safe.enabled = false; GardenAppView.Stretch((RectTransform)safe.transform); }
            yield return null;
            var fruitNote = view.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "VisibleFruitCountNote"); var leafNote = view.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "PhotographedLeafNote");
            var viewport = view.GetComponentsInChildren<RawImage>(true).Single(t => t.name == "TwinViewport"); viewport.color = Color.white;
            foreach (string state in new[] { "fruit-only", "fruit-and-leaf", "zero", "reset" })
            {
                if (state == "fruit-and-leaf")
                {
                    var leafImage = Asset(new Texture2D(2, 2)); leafImage.LoadImage(File.ReadAllBytes(Path.GetFullPath(Path.Combine(Application.dataPath, "../../../ml/artifacts/release/samples/18_tomato_healthy.jpg"))));
                    Assert.That(LeafPhotoExtractor.TryExtract(leafImage, out var cutout, out var note), Is.True, note); Asset(cutout); LeafPhotoStore.Save(Id, cutout);
                }
                if (state == "zero") FruitPhotoStore.Save(Snapshot(0)); if (state == "reset") FruitPhotoStore.Delete(Id);
                yield return null; Canvas.ForceUpdateCanvases(); Assert.That(fruitNote.gameObject.activeInHierarchy, Is.True);
                float bottom = -viewport.rectTransform.anchoredPosition.y + viewport.rectTransform.rect.height;
                Assert.That(bottom, Is.LessThan(-((RectTransform)fruitNote.transform).anchoredPosition.y));
                if (leafNote.gameObject.activeSelf)
                {
                    Assert.That(bottom, Is.LessThan(-((RectTransform)leafNote.transform).anchoredPosition.y));
                    Assert.That(-((RectTransform)leafNote.transform).anchoredPosition.y + ((RectTransform)leafNote.transform).rect.height, Is.LessThanOrEqualTo(-((RectTransform)fruitNote.transform).anchoredPosition.y));
                }
                if (state == "zero") Assert.That(fruitNote.text, Does.StartWith("0 ")); if (state == "reset") { Assert.That(fruitNote.text, Does.StartWith("Chưa đếm")); Assert.That(twin.GetComponent<LeafPhotoAppearance>().Active, Is.True); }
                RenderPipeline.SubmitRenderRequest(model, new UniversalRenderPipeline.SingleCameraRequest { destination = model.targetTexture }); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, "dashboard-" + state + ".png");
            }
            typeof(GardenAppView).GetField("selected", Flags).SetValue(view, OtherId); view.Preview(store, "Detail"); yield return null;
            Assert.That(stage.Selected.PlantId, Is.EqualTo(OtherId));
            Assert.That(stage.Selected, Is.SameAs(twin), "The detail view reuses the first presentation slot");
            Assert.That(viewport.texture, Is.SameAs(model.targetTexture));
            Assert.That(model.enabled, Is.True); Assert.That(otherModel.enabled, Is.False);
            Assert.That(fruitNote.text, Does.StartWith("Chưa đếm"));
            Assert.That(stage.Selected.GetComponent<FruitPhotoAppearance>().RenderedCount, Is.Zero);
            Assert.That(leafNote.gameObject.activeSelf, Is.False);
            LeafPhotoStore.Delete(Id); output.Release(); model.targetTexture.Release(); otherModel.targetTexture.Release();
        }
        [UnityTest] public IEnumerator LargePortraitPanelUsesReadableControlsAndPreservesSelectedPlantDuringModals()
        {
            FruitPhotoStore.Save(Snapshot(6)); var runtime = Runtime();
            if (!UnityEngine.EventSystems.EventSystem.current) Own(new GameObject("Panel test events", typeof(UnityEngine.EventSystems.EventSystem)));
            var camera = Own(new GameObject("Large panel UI camera", typeof(Camera))).GetComponent<Camera>();
            var output = Asset(new RenderTexture(1080, 1920, 24)); output.Create(); camera.targetTexture = output; ConfigureUiCamera(runtime, camera); camera.clearFlags = CameraClearFlags.Depth;
            var ar = Own(new GameObject("Panel AR background camera", typeof(Camera))).GetComponent<Camera>(); ar.fieldOfView = 60; ar.nearClipPlane = .01f; ar.transform.position = new Vector3(0, .12f, -.5f); ar.aspect = 1080f / 1920; ar.cullingMask = 1 << ArTwinPresentation.Layer;
            ar.clearFlags = CameraClearFlags.SolidColor; ar.backgroundColor = new Color(.09f, .14f, .10f); ar.targetTexture = output; Set(runtime, "arCamera", ar);
            var store = Get<GardenStore>(runtime, "store"); var plant = Json.Read<PlantSummary>(Resources.Load<TextAsset>("Fixtures/plant_summary.online").text); plant.Id = Id; plant.Latest.Time = DateTimeOffset.UtcNow;
            var other = Json.Clone(plant); other.Id = OtherId; other.MarkerId = "pot-02"; other.Name = "Cà chua 2"; other.Latest.Soil = 32; store.ReplacePlants(new List<PlantSummary> { plant, other }); store.SetConnection(ConnectionMode.Live);
            var targets = (Array)typeof(ArGardenRuntime).GetField("targets", Flags).GetValue(runtime);
            for (int i = 0; i < 2; i++)
            {
                var marker = Own(new GameObject("Physical 8cm marker " + i)); marker.transform.localScale = Vector3.one * .08f;
                var controller = Own(new GameObject("Separate marker controller " + i)).AddComponent(targets.GetType().GetElementType()); ((Behaviour)controller).enabled = false; targets.SetValue(controller, i);
                var metric = ArMarkerSpace.CreateMetricRoot(marker.transform, .08f); Call(runtime, "BuildAnchor", i, "pot-0" + (i + 1), metric);
                var twin = Twin("PlantTwin_LOD", i == 0 ? Id : OtherId); twin.transform.SetParent(metric, false); ArTwinPresentation.Configure(twin.gameObject); twin.Bind(store, i == 0 ? Id : OtherId);
                Get<GameObject[]>(runtime, "twins")[i] = twin.gameObject; Call(runtime, "BuildTwinControl", i); Get<bool[]>(runtime, "tracked")[i] = Get<bool[]>(runtime, "everTracked")[i] = true;
            }
            Get<bool[]>(runtime, "detailLoading")[0] = Get<bool[]>(runtime, "detailLoading")[1] = true;
            Call(runtime, "OnTracking", 0, true); Call(runtime, "OnTracking", 1, true);
            Call(runtime, "RefreshAll"); Call(runtime, "PromotePanelsToHud"); Call(runtime, "SelectScreenPot", 0); ArTwinPresentation.AddLighting(runtime.transform, ar.transform);
            yield return null; Call(runtime, "Update"); Canvas.ForceUpdateCanvases();
            var hud = Get<Canvas>(runtime, "hud"); var scroll = Get<ScrollRect[]>(runtime, "screenScrolls")[0]; var panel = Get<GameObject[]>(runtime, "anchors")[0];
            Assert.That(panel.GetComponent<Canvas>().rootCanvas, Is.EqualTo(hud));
            var anchors = Get<GameObject[]>(runtime, "anchors");
            Assert.That(anchors.Count(g => g), Is.EqualTo(2));
            Assert.That(anchors.Count(g => g && g.activeInHierarchy), Is.EqualTo(1));
            Assert.That(Get<Button>(runtime, "focusEntrance").gameObject.activeSelf, Is.False);
            var report = new JArray();
            foreach (float distance in new[] { .3f, .5f, .8f })
            {
                ar.transform.position = new Vector3(0, .12f, -distance); Call(runtime, "Update"); yield return null; Canvas.ForceUpdateCanvases();
                var corners = new Vector3[4]; scroll.viewport.GetWorldCorners(corners); var screen = corners.Select(camera.WorldToScreenPoint).ToArray();
                float width = screen.Max(v => v.x) - screen.Min(v => v.x); Assert.That(width / 1080, Is.EqualTo(.90f).Within(.005f), "Current Field Lens sheet reserves a 5% gutter on each side");
                var button = Get<Button[]>(runtime, "captureButtons")[0]; var rect = (RectTransform)button.transform; rect.GetWorldCorners(corners); var bc = corners.Select(camera.WorldToScreenPoint).ToArray();
                float buttonPixels = bc.Max(v => v.y) - bc.Min(v => v.y), dpi = Get<float>(runtime, "panelDpi");
                float renderDpi = dpi * 1080 / Screen.width; Assert.That(buttonPixels * 160 / renderDpi, Is.GreaterThanOrEqualTo(44), "Use density-adjusted dp, not screenshot pixels");
                var title = Get<TMP_Text[]>(runtime, "anchorText")[0]; title.ForceMeshUpdate(); Assert.That(title.text, Is.EqualTo(plant.Name)); Assert.That(title.isTextOverflowing, Is.False); Assert.That(title.textInfo.characterInfo.Count(c => c.isVisible), Is.GreaterThan(5));
                Assert.That(Get<TMP_Text[]>(runtime, "anchorStatus")[0].gameObject.activeSelf, Is.False);
                var labels = panel.GetComponentsInChildren<TMP_Text>(true);
                var text = labels.Single(t => t.name == "Metric value" && t.transform.parent.name == "Độ ẩm đất card"); text.ForceMeshUpdate();
                Assert.That(text.text, Does.Contain(plant.Latest.Soil.Value.ToString("0.#"))); Assert.That(text.isTextOverflowing, Is.False);
                Assert.That(labels.Single(t => t.name == "Health value").text, Does.Contain((plant.Health.Value.Value * 100).ToString("0")));
                report.Add(new JObject { ["distance_m"] = distance, ["panel_width_px"] = width, ["panel_width_fraction"] = width / 1080, ["button_height_px"] = buttonPixels,
                    ["layout_effective_dpi"] = dpi, ["screen_dpi_reported"] = Screen.dpi, ["render_dpi_scaled_to_1080"] = renderDpi, ["button_dp_under_assumption"] = buttonPixels * 160 / renderDpi,
                    ["dpi_fallback"] = Screen.dpi < 100 || Screen.dpi > 1000, ["fallback_assumption"] = "360dp screen width when dpi missing/invalid; desktop preview is not Honor verification", ["body_font_reference"] = text.fontSize, ["marker_width_m"] = .08 });
                RenderPipeline.SubmitRenderRequest(ar, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, "large-panel-" + Mathf.RoundToInt(distance * 100) + "cm.png");
            }
            // Null fields and deliberate pot switches update the visible typed cards, not a hidden legacy label.
            var soilBefore = plant.Latest.Soil; var healthBefore = plant.Health; plant.Latest.Soil = null; plant.Health = null;
            Call(runtime, "RefreshAll"); Call(runtime, "UpdateScreenPanels"); yield return null;
            var nullLabels = panel.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(nullLabels.Single(t => t.name == "Metric value" && t.transform.parent.name == "Độ ẩm đất card").text, Is.EqualTo("—"));
            Assert.That(nullLabels.Single(t => t.name == "Health value").text, Is.EqualTo("—")); Assert.That(nullLabels.Single(t => t.name == "Health state").text, Is.EqualTo("Thiếu dữ liệu"));
            Call(runtime, "SelectScreenPot", 1); yield return null;
            var otherPanel = Get<GameObject[]>(runtime, "anchors")[1];
            Assert.That(Get<TMP_Text[]>(runtime, "anchorText")[1].text, Is.EqualTo(other.Name));
            Assert.That(otherPanel.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Metric value" && t.transform.parent.name == "Độ ẩm đất card").text, Does.StartWith("32 "));
            plant.Latest.Soil = soilBefore; plant.Health = healthBefore; Call(runtime, "SelectScreenPot", 0);
            // Long timeout + heat advice must expand its visible card instead of being ellipsized inside the outer scroll.
            store.Apply(new CommandStatus { CommandId = Guid.NewGuid().ToString(), PlantId = Id, Action = "on", Status = "timeout", Duration = 30, RequestedAt = DateTimeOffset.UtcNow, AckedAt = DateTimeOffset.UtcNow, Binding = PumpBinding.From(store.Plant(Id)) });
            store.SetAlerts(Id, new List<Alert> { new Alert { Id = 9001, PlantId = Id, Kind = "night_heat", CreatedAt = DateTimeOffset.UtcNow,
                Message = "Nhiệt độ ban đêm cao kéo dài. Chuyển chậu tới nơi thoáng mát, tăng thông gió và kiểm tra nhiệt độ, độ ẩm đất trước khi quyết định tưới. Không tự động tăng lượng nước khi đất vẫn ẩm. Theo dõi số đo mới và kiểm tra trực tiếp cây vào sáng hôm sau." } }, default);
            Call(runtime, "RefreshAll"); Call(runtime, "UpdateScreenPanels"); yield return null; Canvas.ForceUpdateCanvases();
            var shownLabels = panel.GetComponentsInChildren<TMP_Text>(true);
            var alertLabel = shownLabels.Single(t => t.name == "Alert message"); var pumpLabel = Get<RectTransform[]>(runtime,"screenFooters")[0].GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "Pump message");
            alertLabel.ForceMeshUpdate(); pumpLabel.ForceMeshUpdate();
            Assert.That(alertLabel.isTextOverflowing, Is.False); Assert.That(alertLabel.text, Does.Contain("sáng hôm sau"));
            Assert.That(pumpLabel.text, Does.Contain("Chưa xác nhận")); Assert.That(pumpLabel.gameObject.activeInHierarchy, Is.True);
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, "large-panel-timeout-heat.png");
            scroll.verticalNormalizedPosition = 0; yield return null; Canvas.ForceUpdateCanvases(); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, "large-panel-scrolled-actions.png");
            File.WriteAllText(TestEvidence.PathFor("fruit-photo/large-panel-metrics.json"), report.ToString());
            // Real visible bindings: cached/offline data cannot produce a healthy summary.
            scroll.verticalNormalizedPosition = 1; store.SetConnection(ConnectionMode.Offline); Call(runtime, "RefreshAll"); Call(runtime, "UpdateScreenPanels"); yield return null; Canvas.ForceUpdateCanvases();
            shownLabels = panel.GetComponentsInChildren<TMP_Text>(true);
            Assert.That(shownLabels.Single(t => t.name == "Health value").text, Is.EqualTo("—"));
            Assert.That(shownLabels.Single(t => t.name == "Health state").text, Is.EqualTo("Thiếu dữ liệu"));
            Assert.That(shownLabels.Single(t => t.name == "Connection message").text, Does.Contain("Mất kết nối"));
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, "modern-panel-offline.png");
            store.SetConnection(ConnectionMode.Live); Call(runtime, "ShowDiagnosis", 0, new Diagnosis { Id = "uncertain-preview", Uncertain = true, Confidence = .4f });
            Call(runtime, "RefreshAll"); Call(runtime, "UpdateScreenPanels"); yield return null; Canvas.ForceUpdateCanvases();
            var diagnosisScroll = Get<GameObject[]>(runtime, "diagnosisScrolls")[0];
            Assert.That(diagnosisScroll.activeInHierarchy, Is.True); Assert.That(Get<TMP_Text[]>(runtime, "diagnosisBodies")[0].text, Does.Contain("Chưa chắc chắn"));
            // Scroll the outer panel to the actual diagnosis card (the inner card also scrolls).
            var diagnosisBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.content, diagnosisScroll.transform);
            float diagnosisTop = -diagnosisBounds.max.y;
            scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01(diagnosisTop / Mathf.Max(1, scroll.content.rect.height - scroll.viewport.rect.height / scroll.content.localScale.y));
            yield return null; Canvas.ForceUpdateCanvases(); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, "modern-panel-diagnosis-uncertain.png");
            Call(runtime, "CloseDiagnosis", 0); Call(runtime, "RefreshAll");
            // Pending capture/review keeps its identity; a deliberate cancel allows switching afterward.
            Call(runtime, "BeginFruitPhoto", 0); Call(runtime, "SelectScreenPot", 1); Assert.That(Get<int>(runtime, "screenPot"), Is.Zero); Assert.That(Get<string>(runtime, "selectedPlantId"), Is.EqualTo(Id)); Call(runtime, "CancelPhotoCapture");
            Call(runtime, "SelectScreenPot", 1); Assert.That(Get<int>(runtime, "screenPot"), Is.EqualTo(1)); Call(runtime, "SelectScreenPot", 0);
            Set(runtime, "selectedPlantId", Id); Set(runtime, "selectedTarget", 0); Set(runtime, "pendingFruit", Snapshot(6)); Set(runtime, "fruitReviewTexture", Photo()); Call(runtime, "ShowFruitReview");
            Call(runtime, "SelectScreenPot", 1); Assert.That(Get<int>(runtime, "screenPot"), Is.Zero); Call(runtime, "CancelPhotoCapture");
            Call(runtime, "OnTracking", 0, false); Call(runtime, "UpdateScreenPanels"); Assert.That(Get<int>(runtime, "screenPot"), Is.EqualTo(1)); Assert.That(panel.activeInHierarchy, Is.False, "Do not present stale details for a lost marker");
            Call(runtime, "HideCaptureOverlays"); Assert.That(hud.gameObject.activeSelf, Is.False); output.Release();
        }
        [UnityTest] public IEnumerator ReviewLabelsThrough512FitAndCyclingReachesOverlappedMarkers()
        {
            var runtime = Runtime(); Set(runtime, "pendingFruit", Snapshot(512)); Set(runtime, "fruitReviewTexture", Photo()); Call(runtime, "ShowFruitReview");
            yield return null; Canvas.ForceUpdateCanvases();
            Get<Button>(runtime, "fruitEdit").onClick.Invoke();
            var buttons = Get<List<GameObject>>(runtime, "fruitMarkerObjects"); Assert.That(buttons.Count, Is.EqualTo(512));
            foreach (int number in new[] { 1, 9, 10, 24, 100, 512 })
            {
                var label = buttons[number - 1].GetComponentInChildren<TMP_Text>(); label.ForceMeshUpdate();
                Assert.That(label.text, Is.EqualTo(number.ToString())); Assert.That(label.overflowMode, Is.EqualTo(TextOverflowModes.Overflow));
                Assert.That(label.GetPreferredValues(label.text).x, Is.LessThanOrEqualTo(label.rectTransform.rect.width), "Every numeric label must fit without ellipsis");
            }
            Call(runtime, "StepFruit", -1); Assert.That(Get<int>(runtime, "selectedFruit"), Is.EqualTo(511));
            Call(runtime, "StepFruit", 1); Assert.That(Get<int>(runtime, "selectedFruit"), Is.Zero);
            Set(runtime, "selectedFruit", 23); Call(runtime, "RemoveFruit"); Assert.That(Get<FruitPhotoSnapshot>(runtime, "pendingFruit").marks.Count, Is.EqualTo(511));
            Assert.That(FruitPhotoStore.Load(Id), Is.Null, "Selection/removal only changes pending review until Save");
        }
    }
}
