using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SmartGarden.Data;
using SmartGarden.State;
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
    public partial class LeafPhotoRuntimeTests
    {
        const string Id = "plant-98", OtherId = "plant-97";
        const BindingFlags Flags = BindingFlags.NonPublic | BindingFlags.Instance;
        readonly List<GameObject> objects = new List<GameObject>();
        readonly List<UnityEngine.Object> assets = new List<UnityEngine.Object>();
        static string PhotoPath(string id) => Path.Combine(Application.persistentDataPath, "leaf-photos-v1", id + ".png");
        T Own<T>(T asset) where T : UnityEngine.Object { assets.Add(asset); return asset; }
        GameObject Own(GameObject go) { objects.Add(go); return go; }
        static void Set(ArGardenRuntime runtime, string name, object value) => typeof(ArGardenRuntime).GetField(name, Flags).SetValue(runtime, value);
        static T Get<T>(ArGardenRuntime runtime, string name) => (T)typeof(ArGardenRuntime).GetField(name, Flags).GetValue(runtime);

        static void OpenLeafReviewFixture(ArGardenRuntime runtime, int slot, Texture2D image, bool manualEdit = true)
        {
            Call(runtime, "CaptureBinding", slot);
            Set(runtime, "photoCapture", true);
            Call(runtime, "BindLeafCapture");
            // Lossless synthetic fixture keeps the established exact pixel/mask checks.
            Assert.That(Call(runtime, "PrepareLeafReview", image.EncodeToPNG()), Is.EqualTo(true));
            if (manualEdit) Call(runtime, "ProcessLeafPhoto");
        }
        static object Call(ArGardenRuntime runtime, string name, params object[] args) => typeof(ArGardenRuntime).GetMethod(name, Flags).Invoke(runtime, args);
        Texture2D Photograph(string name = "08_tomato_septoria_leaf_spot.jpg")
        {
            var t = Own(new Texture2D(2, 2));
            var samples = Environment.GetEnvironmentVariable("SG_TEST_LEAF_SAMPLE_DIR") ??
                Path.GetFullPath(Path.Combine(Application.dataPath, "../../../ml/artifacts/release/samples/"));
            Assert.That(t.LoadImage(File.ReadAllBytes(Path.Combine(samples, name))), Is.True);
            return t;
        }
        Texture2D Cutout()
        {
            Assert.That(LeafPhotoExtractor.TryExtract(Photograph(), out var result, out var message), Is.True, message); return Own(result);
        }
        PlantTwinController Twin(string prefab, string id)
        {
            var go = Own(UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Twins/" + prefab)));
            var t = go.GetComponent<PlantTwinController>(); t.AutoBind = false;
            t.Bind(new GardenStore(), id); return t;
        }
        static MaterialPropertyBlock FoliageProperties(PlantTwinController twin)
        {
            var model = twin.GetComponentInChildren<RealisticTomatoVisual>();
            Assert.That(model, Is.Not.Null);
            var foliage = model.Branches[0].GetComponent<MeshRenderer>();
            int slot = Array.FindIndex(foliage.sharedMaterials, m => m.shader.name == "SmartGarden/Tomato Foliage");
            Assert.That(slot, Is.GreaterThanOrEqualTo(0));
            var properties = new MaterialPropertyBlock();
            foliage.GetPropertyBlock(properties, slot);
            return properties;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            foreach (var go in objects) if (go) UnityEngine.Object.Destroy(go); objects.Clear();
            yield return null;
            foreach (var asset in assets) if (asset) UnityEngine.Object.Destroy(asset); assets.Clear();
            foreach (string id in new[] { Id, OtherId }) { LeafPhotoStore.Delete(id); FruitPhotoStore.Delete(id); if (Directory.Exists(PhotoPath(id) + ".tmp")) Directory.Delete(PhotoPath(id) + ".tmp"); }
        }

        [UnityTest] public IEnumerator PersistRecreateIsolateResetAndHideLesionsWithoutTelemetry()
        {
            var twin = Twin("PlantTwin_LOD", Id); var other = Twin("PlantTwin_LOD", OtherId);
            twin.Apply(new TwinVisualState { SpotLevel = 3 });
            twin.Apply(new TwinVisualState { HoldPose = true });
            yield return null;
            Assert.That(FoliageProperties(twin).GetFloat("_Lesions"), Is.EqualTo(3));
            var cutout = Cutout(); LeafPhotoStore.Save(Id, cutout); yield return null;
            var photo = twin.GetComponent<LeafPhotoAppearance>(); Assert.That(photo.Active, Is.True); Assert.That(photo.LeafCount, Is.EqualTo(94));
            Assert.That(FoliageProperties(twin).GetFloat("_Lesions"), Is.Zero, "A saved photo hides synthetic lesions while offline");
            Assert.That(other.GetComponent<LeafPhotoAppearance>().Active, Is.False);
            Assert.That(FoliageProperties(twin).GetTexture("_PhotoMap"), Is.Not.Null);
            Assert.That(FoliageProperties(other).GetFloat("_HasPhoto"), Is.Zero);
            var read = Own(LeafPhotoStore.Load(Id)); Assert.That(read.EncodeToPNG(), Is.EqualTo(cutout.EncodeToPNG()));
            UnityEngine.Object.Destroy(twin.gameObject); yield return null;
            twin = Twin("PlantTwin_LOD", Id); yield return null; Assert.That(twin.GetComponent<LeafPhotoAppearance>().Active, Is.True, "Survives scene recreation");
            twin.Apply(new TwinVisualState { SpotLevel = 3 }); twin.Apply(new TwinVisualState { HoldPose = true });
            LeafPhotoStore.Delete(Id); yield return null;
            Assert.That(twin.GetComponent<LeafPhotoAppearance>().Active, Is.False); Assert.That(LeafPhotoStore.Has(Id), Is.False);
            Assert.That(FoliageProperties(twin).GetFloat("_Lesions"), Is.EqualTo(3), "Reset restores lesions without new reading");
            Assert.That(FoliageProperties(twin).GetFloat("_HasPhoto"), Is.Zero);
        }

        [UnityTest] public IEnumerator FailedSaveAndCorruptFileKeepFallbackUsable()
        {
            var cutout = Cutout(); LeafPhotoStore.Save(Id, cutout); byte[] before = File.ReadAllBytes(PhotoPath(Id));
            Directory.CreateDirectory(PhotoPath(Id) + ".tmp");
            Assert.Throws<UnauthorizedAccessException>(() => LeafPhotoStore.Save(Id, cutout));
            Assert.That(File.ReadAllBytes(PhotoPath(Id)), Is.EqualTo(before));
            Directory.Delete(PhotoPath(Id) + ".tmp");
            // Huge dimensions are rejected before texture allocation, even if a fake PNG header looks valid.
            var malformed = new byte[40]; new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }.CopyTo(malformed, 0);
            new byte[] { 73, 72, 68, 82 }.CopyTo(malformed, 12); malformed[16] = 127; malformed[20] = 127;
            File.WriteAllBytes(PhotoPath(Id), malformed);
            int count = Resources.FindObjectsOfTypeAll<Texture2D>().Length;
            Assert.Throws<IOException>(() => LeafPhotoStore.Load(Id)); Assert.That(Resources.FindObjectsOfTypeAll<Texture2D>().Length, Is.EqualTo(count));
            var twin = Twin("PlantTwin_LOD", Id); yield return null;
            Assert.That(twin.GetComponent<LeafPhotoAppearance>().Active, Is.False);
            Assert.That(twin.GetComponentsInChildren<Renderer>().Any(r => r.sharedMaterials.Any(m => m.name.Contains("Leaf"))), Is.True);
        }

        [UnityTest] public IEnumerator OfflineMarkerHasLocalCaptureAndVisiblePhotoControls()
        {
            var cutout = Cutout(); LeafPhotoStore.Save(Id, cutout);
            var runtime = Own(new GameObject("Offline photo marker runtime")).AddComponent<ArGardenRuntime>(); runtime.enabled = false;
#if UNITY_EDITOR
            Set(runtime, "font", UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSans SDF.asset"));
#endif
            var camera = Own(new GameObject("Offline photo AR preview camera", typeof(Camera))).GetComponent<Camera>();
            camera.transform.position = new Vector3(0, .12f, -.45f); camera.nearClipPlane = .01f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.12f, .16f, .13f);
            camera.cullingMask = (1 << 5) | (1 << ArTwinPresentation.Layer);
            Set(runtime, "arCamera", camera); var store = new GardenStore(); store.SetConnection(ConnectionMode.Offline); Set(runtime, "store", store);
            Call(runtime, "BuildHud"); var hud = Get<Canvas>(runtime, "hud"); objects.Add(hud.gameObject); hud.gameObject.SetActive(false);
            var raw = Own(new GameObject("Offline known marker")); raw.transform.localScale = Vector3.one * .08f;
            var targetArray = (Array)typeof(ArGardenRuntime).GetField("targets", Flags).GetValue(runtime);
            var target = Own(new GameObject("Offline target controller")).AddComponent(targetArray.GetType().GetElementType()); targetArray.SetValue(target, 0);
            var metric = ArMarkerSpace.CreateMetricRoot(raw.transform, .08f);
            Call(runtime, "BuildAnchor", 0, "pot-01", metric);
            Get<bool[]>(runtime, "tracked")[0] = Get<bool[]>(runtime, "everTracked")[0] = true;
            // A previously synchronized profile remains usable offline; no automatic seed fallback.
            ArTestProfile.Bind(runtime, "plant-01");
            Call(runtime, "RefreshPlant", 0);
            Assert.That(Get<Button[]>(runtime, "captureButtons")[0].interactable, Is.True);
            Get<Button[]>(runtime, "captureButtons")[0].onClick.Invoke();
            Assert.That(Get<string>(runtime, "selectedPlantId"), Is.EqualTo("plant-01"));
            Assert.That(Get<GameObject>(runtime, "captureControls").activeSelf, Is.True);
            Call(runtime, "CancelPhotoCapture");
            var plant = SmartGarden.Data.Json.Read<PlantSummary>(Resources.Load<TextAsset>("Fixtures/plant_summary.online").text); plant.Id = Id; plant.MarkerId = "pot-01"; plant.DeviceOnline = false;
            store.ReplacePlants(new List<PlantSummary> { plant });
            var twin = Twin("PlantTwin_LOD", Id); twin.transform.SetParent(metric, false); ArTwinPresentation.Configure(twin.gameObject); twin.Bind(store, Id);
            Get<GameObject[]>(runtime, "twins")[0] = twin.gameObject;
            ArTestProfile.Bind(runtime, Id); Call(runtime, "BuildTwinControl", 0); Call(runtime, "RefreshPlant", 0);
            var panel = Get<GameObject[]>(runtime, "anchors")[0]; panel.SetActive(true);
            foreach (var node in panel.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
            var output = Own(new RenderTexture(1080, 1920, 24)); output.Create(); camera.targetTexture = output;
            ArTwinPresentation.AddLighting(runtime.transform, camera.transform);
            Call(runtime, "Update"); yield return null; Canvas.ForceUpdateCanvases();
            foreach (var text in panel.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate();
            var buttons = panel.GetComponentsInChildren<Button>().Where(b => b.gameObject.activeInHierarchy).ToArray();
            for (int i = 0; i < buttons.Length; i++) for (int j = i + 1; j < buttons.Length; j++)
            {
                var a = (RectTransform)buttons[i].transform; var b = (RectTransform)buttons[j].transform;
                if (a.parent != b.parent) continue;
                var ra = new Rect(a.anchoredPosition.x, a.anchoredPosition.y - a.rect.height, a.rect.width, a.rect.height);
                var rb = new Rect(b.anchoredPosition.x, b.anchoredPosition.y - b.rect.height, b.rect.width, b.rect.height);
                Assert.That(ra.Overlaps(rb), Is.False, buttons[i].name + " overlaps " + buttons[j].name);
            }
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, "portrait-ar-photo-controls.png"); output.Release();
        }

        [UnityTest] public IEnumerator RepeatedReplacementAndTeardownReleaseOwnedResources()
        {
            var cutout = Cutout(); var twin = Twin("PlantTwin_LOD", Id);
            int Fitted() => Resources.FindObjectsOfTypeAll<Texture2D>().Count(t => t.name == "Fitted tomato leaf photo");
            int Textures() => Resources.FindObjectsOfTypeAll<Texture2D>().Count(t => t.name == "Leaf photo " + Id);
            int baseFitted = Fitted(), baseTextures = Textures();
            for (int cycle = 0; cycle < 8; cycle++)
            {
                LeafPhotoStore.Save(Id, cutout); yield return null;
                Assert.That(Fitted(), Is.EqualTo(baseFitted + 1), "Young and mature leaflets share one photo atlas");
                Assert.That(Textures(), Is.EqualTo(baseTextures + 1));
                Assert.That(twin.GetComponent<LeafPhotoAppearance>().LeafCount, Is.EqualTo(94));
            }
            UnityEngine.Object.Destroy(twin.gameObject); yield return null;
            Assert.That(Fitted(), Is.EqualTo(baseFitted)); Assert.That(Textures(), Is.EqualTo(baseTextures));
            LeafPhotoStore.Save(Id, cutout); yield return null;
            Assert.That(Fitted(), Is.EqualTo(baseFitted), "Destroyed appearance unsubscribed from local photo event");
        }

        [UnityTest] public IEnumerator RegisteredPhotoKeepsPetioleToTipDirectionAndInteriorHole()
        {
            var twin = Twin("PlantTwin_LOD", Id);
            var sample = Own(new Texture2D(32, 64, TextureFormat.RGBA32, false));
            var pixels = new Color32[32 * 64];
            for (int y = 2; y < 62; y++)
                for (int x = 4; x < 28; x++)
                {
                    if (y >= 27 && y <= 37 && x >= 13 && x <= 19) continue;
                    pixels[y * 32 + x] = y < 32 ? new Color32(205, 68, 20, 255) : new Color32(23, 141, 33, 255);
                }
            sample.SetPixels32(pixels);
            sample.Apply();
            LeafPhotoStore.Save(Id, sample);
            yield return null;
            var atlas = FoliageProperties(twin).GetTexture("_PhotoMap");
            Assert.That(atlas, Is.Not.Null);
            var output = Own(new RenderTexture(atlas.width, atlas.height, 0, RenderTextureFormat.ARGB32));
            Graphics.Blit(atlas, output);
            var readback = Own(new Texture2D(atlas.width, atlas.height, TextureFormat.RGBA32, false));
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = output;
                readback.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0);
                readback.Apply();
            }
            finally { RenderTexture.active = previous; }
            int center = readback.width / 2;
            var tip = readback.GetPixel(center, readback.height / 4);
            var petiole = readback.GetPixel(center, 3 * readback.height / 4);
            Assert.That(tip.g, Is.GreaterThan(tip.r));
            Assert.That(petiole.r, Is.GreaterThan(petiole.g));
            Assert.That(readback.GetPixel(center, readback.height / 2).a, Is.LessThan(.1f));
            output.Release();
        }

        [UnityTest] public IEnumerator DashboardShowsPhotographicSnapshotNote()
        {
            LeafPhotoStore.Save(Id, Cutout());
            var viewObject = Own(new GameObject("Leaf photo dashboard preview")); viewObject.SetActive(false);
            var view = viewObject.AddComponent<GardenAppView>();
#if UNITY_EDITOR
            view.font = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSans SDF.asset");
#endif
            viewObject.SetActive(true);
            typeof(GardenAppView).GetField("selected", Flags).SetValue(view, Id);
            var store = new GardenStore(); store.SetConnection(ConnectionMode.Mock);
            var plant = SmartGarden.Data.Json.Read<PlantSummary>(Resources.Load<TextAsset>("Fixtures/plant_summary.online").text); plant.Id = Id;
            var other = SmartGarden.Data.Json.Clone(plant); other.Id = OtherId; other.MarkerId = "pot-9902";
            store.ReplacePlants(new List<PlantSummary> { plant, other }); view.Preview(store, "Detail");
            var twin = Twin("PlantTwin", Id); twin.Bind(store, Id);
            foreach (var node in twin.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 30;
            var model = Own(new GameObject("Dashboard photo model camera", typeof(Camera))).GetComponent<Camera>();
            model.transform.position = new Vector3(2.4f, 1.38f, -3.3f); model.transform.LookAt(new Vector3(0, .73f, 0)); model.orthographic = true; model.orthographicSize = .84f; model.cullingMask = 1 << 30; model.clearFlags = CameraClearFlags.SolidColor; model.backgroundColor = Color.clear;
            var modelOutput = Own(new RenderTexture(768, 960, 24)); modelOutput.Create(); model.targetTexture = modelOutput;
            var stage = Own(new GameObject("Dashboard photo stage")).AddComponent<TwinStage>(); stage.View = view; stage.Configure(new[] { twin }, new[] { model });
            var camera = Own(new GameObject("Dashboard photo UI camera", typeof(Camera))).GetComponent<Camera>(); camera.transform.position = new Vector3(0, 0, -10); camera.orthographic = true; camera.orthographicSize = 960; camera.cullingMask = 1 << 5;
            var output = Own(new RenderTexture(1080, 1920, 24)); output.Create(); camera.targetTexture = output;
            var canvas = view.GetComponentInChildren<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1; canvas.GetComponent<CanvasScaler>().enabled = false; canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            foreach (var node in canvas.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
            foreach (var safe in canvas.GetComponentsInChildren<SmartGarden.UI.SafeArea>()) { safe.enabled = false; GardenAppView.Stretch((RectTransform)safe.transform); }
            yield return null; Canvas.ForceUpdateCanvases();
            var note = view.GetComponentsInChildren<TMP_Text>(true).Single(t => t.name == "PhotographedLeafNote"); Assert.That(note.gameObject.activeInHierarchy, Is.True);
            var viewport = view.GetComponentsInChildren<RawImage>(true).Single(t => t.name == "TwinViewport"); viewport.color = Color.white;
            Assert.That(viewport.texture, Is.EqualTo(modelOutput));
            var imageRect = viewport.rectTransform;
            float photographedHeight = imageRect.sizeDelta.y;
            Assert.That(-imageRect.anchoredPosition.y + imageRect.rect.height, Is.LessThan(-((RectTransform)note.transform).anchoredPosition.y), "Snapshot note occupies its own line below the tree viewport");
            foreach (var text in canvas.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate();
            RenderPipeline.SubmitRenderRequest(model, new UniversalRenderPipeline.SingleCameraRequest { destination = modelOutput });
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, "portrait-dashboard-photo-note.png");
            typeof(GardenAppView).GetField("selected", Flags).SetValue(view, OtherId); view.Preview(store, "Detail"); yield return null;
            float baselineHeight = imageRect.sizeDelta.y;
            Assert.That(baselineHeight, Is.GreaterThan(photographedHeight));
            Assert.That(note.gameObject.activeSelf, Is.False, "Switching to another plant restores its baseline layout");
            typeof(GardenAppView).GetField("selected", Flags).SetValue(view, Id); view.Preview(store, "Detail"); yield return null;
            Assert.That(imageRect.sizeDelta.y, Is.EqualTo(photographedHeight)); Assert.That(note.gameObject.activeSelf, Is.True);
            LeafPhotoStore.Delete(Id); yield return null; Assert.That(note.gameObject.activeSelf, Is.False);
            Assert.That(imageRect.sizeDelta.y, Is.EqualTo(baselineHeight), "Reset restores the original viewport size");
            modelOutput.Release(); output.Release();
        }

        [UnityTest] public IEnumerator RenderRealPhotoTreeBothLodsAndPortraitReview()
        {
            var cutout = Cutout(); LeafPhotoStore.Save(Id, cutout);
            var camera = Own(new GameObject("Leaf photo evidence camera", typeof(Camera))).GetComponent<Camera>();
            camera.transform.position = new Vector3(2.4f, 1.38f, -3.3f); camera.transform.LookAt(new Vector3(0, .73f, 0));
            camera.orthographic = true; camera.orthographicSize = .84f; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.94f, .95f, .91f);
            var light = Own(new GameObject("Leaf photo evidence light", typeof(Light))).GetComponent<Light>(); light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(45, -30, 0);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .58f, .54f);
            var output = Own(new RenderTexture(1080, 1920, 24)); output.Create(); camera.targetTexture = output;
            foreach (string prefab in new[] { "PlantTwin", "PlantTwin_LOD" })
            {
                var twin = Twin(prefab, Id); yield return null;
                Assert.That(twin.GetComponent<LeafPhotoAppearance>().LeafCount, Is.EqualTo(prefab == "PlantTwin" ? 143 : 94));
                Assert.That(FoliageProperties(twin).GetTexture("_PhotoMap"), Is.Not.Null);
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output });
                Save(output, prefab + ".png");
                UnityEngine.Object.Destroy(twin.gameObject); yield return null;
            }
            var runtime = Own(new GameObject("Leaf photo UI evidence")).AddComponent<ArGardenRuntime>();
            Set(runtime, "font", TMP_Settings.defaultFontAsset);
#if UNITY_EDITOR
            Set(runtime, "font", UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSans SDF.asset"));
#endif
            if (!Get<TMP_FontAsset>(runtime, "font")) Set(runtime, "font", Resources.FindObjectsOfTypeAll<TMP_FontAsset>().FirstOrDefault());
            Set(runtime, "arCamera", camera); Set(runtime, "store", new GardenStore());
            Call(runtime, "BuildHud"); objects.Add(Get<Canvas>(runtime, "hud").gameObject);
            ArTestProfile.Bind(runtime, Id);
            // Use the actual production extraction/approval screen, with an existing photographic fixture.
            OpenLeafReviewFixture(runtime, 0, Photograph(), manualEdit: false);
            Assert.That(Get<GameObject>(runtime, "photoReview").activeSelf, Is.True);
            var hud = Get<Canvas>(runtime, "hud"); hud.renderMode = RenderMode.ScreenSpaceCamera; hud.worldCamera = camera; hud.planeDistance = 1;
            hud.GetComponent<CanvasScaler>().enabled = false; hud.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            foreach (var safe in hud.GetComponentsInChildren<SmartGarden.UI.SafeArea>()) { safe.enabled = false; GardenAppView.Stretch((RectTransform)safe.transform); }
            camera.transform.position = new Vector3(0, 0, -10); camera.transform.rotation = Quaternion.identity; camera.orthographicSize = 960;
            yield return null; Canvas.ForceUpdateCanvases();
            foreach (var text in hud.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate();
            foreach (var button in Get<GameObject>(runtime, "photoReview").GetComponentsInChildren<Button>())
            {
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(hud.transform, button.transform);
                Assert.That(bounds.min.y, Is.GreaterThan(hud.GetComponent<RectTransform>().rect.yMin)); Assert.That(bounds.max.y, Is.LessThan(hud.GetComponent<RectTransform>().rect.yMax));
            }
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, "portrait-photo-review.png");
            // Confirm approval path persists only the selected local identity; no App/Api object exists.
            Call(runtime, "AcceptLeafPhoto"); Assert.That(LeafPhotoStore.Has(Id), Is.True); Assert.That(LeafPhotoStore.Has(OtherId), Is.False);
            output.Release();
        }
        void Save(RenderTexture output, string name)
        {
            var prior = RenderTexture.active;
            try { RenderTexture.active = output; var image = Own(new Texture2D(output.width, output.height, TextureFormat.RGB24, false)); image.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0); image.Apply(); File.WriteAllBytes(TestEvidence.PathFor("leaf-photo/" + name), image.EncodeToPNG()); }
            finally { RenderTexture.active = prior; }
        }
    }
}
