using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartGarden.Twin;
using SmartGarden.State;
using SmartGarden.UI;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    // Development diagnostic only: no threshold selection, no model/source changes.
    public sealed class FruitQualityRuntimeTests
    {
        const string ManifestFileSha = "7b8eb8d9592dc374951e704d6962ca0cfc61bee8cae756b6c40e0993d50329d6";
        const string ModelSha = "0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a";
        const string ExpectedPredictionsFileSha = "83488c689da943d1123b102238fbeb3159b263a6a5f9047e9c509b24e34d104d";
        readonly List<Texture2D> photographs = new List<Texture2D>();
        readonly List<GameObject> captureObjects = new List<GameObject>();
        readonly List<Material> captureMaterials = new List<Material>();
        readonly Dictionary<Camera, bool> priorCameras = new Dictionary<Camera, bool>();
        const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        static string Repo => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
        static string Experiment => Path.Combine(Repo, "ml/experiments/fruit20261103");
        static string Sha(byte[] bytes)
        {
            using var hash = SHA256.Create();
            return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
        }
        static void Exclusive(string path, byte[] bytes)
        {
            using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            file.Write(bytes, 0, bytes.Length);
        }
        static JArray NormalizedMarks(IReadOnlyList<FruitMark> marks)
            => new JArray(marks.Select(mark => new JObject
            {
                ["box"] = new JArray(mark.x - mark.width * .5f, 1 - mark.y - mark.height * .5f, mark.x + mark.width * .5f, 1 - mark.y + mark.height * .5f),
                ["score"] = mark.confidence, ["class_id"] = mark.modelClass
            }));
        static void Compare(JArray actual, JArray expected, string description)
        {
            Assert.That(actual.Count, Is.EqualTo(expected.Count), description + " proposal count");
            var remaining = Enumerable.Range(0, expected.Count).ToList();
            foreach (JObject detection in actual)
            {
                int match = remaining.Where(index =>
                    (int)expected[index]["class_id"] == (int)detection["class_id"] &&
                    Math.Abs((double)expected[index]["score"] - (double)detection["score"]) <= .0002 &&
                    Enumerable.Range(0, 4).All(axis => Math.Abs((double)expected[index]["box"][axis] - (double)detection["box"][axis]) <= .00002)).DefaultIfEmpty(-1).First();
                Assert.That(match, Is.GreaterThanOrEqualTo(0), description + " one-to-one coordinates/class/score parity");
                remaining.Remove(match);
            }
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            foreach (var go in captureObjects) if (go) UnityEngine.Object.Destroy(go);
            captureObjects.Clear(); yield return null;
            foreach (var pair in priorCameras) if (pair.Key) pair.Key.enabled = pair.Value;
            priorCameras.Clear();
            foreach (var material in captureMaterials) if (material) UnityEngine.Object.Destroy(material);
            captureMaterials.Clear();
            foreach (var photo in photographs) if (photo) UnityEngine.Object.Destroy(photo);
            photographs.Clear(); yield return null;
        }
        GameObject Own(GameObject value) { captureObjects.Add(value); return value; }
        static T Field<T>(ArGardenRuntime runtime, string name) => (T)typeof(ArGardenRuntime).GetField(name, PrivateInstance).GetValue(runtime);
        static void Field(ArGardenRuntime runtime, string name, object value) => typeof(ArGardenRuntime).GetField(name, PrivateInstance).SetValue(runtime, value);
        static void Call(ArGardenRuntime runtime, string name) => typeof(ArGardenRuntime).GetMethod(name, PrivateInstance).Invoke(runtime, null);
        Texture2D ScreenPixels()
        {
            var result = ScreenCapture.CaptureScreenshotAsTexture();
            Assert.That(result, Is.Not.Null, "The Game view reference screenshot must be available");
            photographs.Add(result);
            return result;
        }
        Material Unlit(Color color, Texture texture = null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit"); Assert.That(shader, Is.Not.Null);
            var material = new Material(shader); captureMaterials.Add(material);
            material.SetColor("_BaseColor", color); material.SetFloat("_Cull", 0);
            if (texture) material.SetTexture("_BaseMap", texture);
            return material;
        }
        [UnityTest, Timeout(60000)] public IEnumerator ActualTakeCapturePreservesScreenPatchPixelsAndExcludesVisibleHudAndTwinWithoutNeuralForward()
        {
            // This test uses the real TakeCapture/ReadPixels/Blit path. Its scene
            // token is cancelled in advance so ProcessFruitPhoto cannot schedule
            // any neural work. Never manually complete frameWait/EndOfFrame.
            Assert.That(Screen.width, Is.GreaterThanOrEqualTo(512), "Actual screen capture needs a >=512 Game view");
            Assert.That(Screen.height, Is.GreaterThanOrEqualTo(512));
            foreach (var existing in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
            { priorCameras[existing] = existing.enabled; existing.enabled = false; }
            var camera = Own(new GameObject("Fruit capture controlled screen camera", typeof(Camera))).GetComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -10); camera.orthographic = true; camera.orthographicSize = 1;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.black; camera.cullingMask = 1 << 30;
            var patch = new Texture2D(8, 8, TextureFormat.RGB24, false, false); photographs.Add(patch); patch.filterMode = FilterMode.Point;
            var palette = new[] { new Color(.2f, .4f, .6f), new Color(.6f, .3f, .15f), new Color(.1f, .5f, .2f), new Color(.7f, .65f, .2f) };
            for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) patch.SetPixel(x, y, palette[(x + 2 * y) % palette.Length]);
            patch.Apply();
            var quad = Own(GameObject.CreatePrimitive(PrimitiveType.Quad)); quad.name = "Controlled camera color patches"; quad.layer = 30;
            quad.transform.localScale = new Vector3(2f * Screen.width / Screen.height, 2, 1); quad.GetComponent<Renderer>().sharedMaterial = Unlit(Color.white, patch);
            var runtime = Own(new GameObject("Actual fruit capture diagnostic")).AddComponent<ArGardenRuntime>(); runtime.enabled = false;
#if UNITY_EDITOR
            Field(runtime, "font", UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSans SDF.asset"));
#endif
            Field(runtime, "store", new GardenStore()); Call(runtime, "BuildHud");
            var hud = Field<Canvas>(runtime, "hud"); captureObjects.Add(hud.gameObject);
            const string plantId = "plant-94";
            ArTestProfile.Bind(runtime, plantId, marker: "pot-94");
            Field(runtime, "selectedPlantId", plantId); Field(runtime, "selectedTarget", 0); Field(runtime, "fruitCapture", true); Field(runtime, "photoCapture", false);
            var cancelledScene = new CancellationTokenSource(); cancelledScene.Cancel(); Field(runtime, "sceneLifetime", cancelledScene);
            var frame = Field<RectTransform>(runtime, "captureFrame"); frame.gameObject.SetActive(true); Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4]; frame.GetWorldCorners(corners);
            var bottomLeft = RectTransformUtility.WorldToScreenPoint(null, corners[0]); var topRight = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
            var crop = new Rect(bottomLeft.x, bottomLeft.y, topRight.x - bottomLeft.x, topRight.y - bottomLeft.y);
            int sourceEdge = Mathf.Min(Mathf.RoundToInt(Mathf.Min(crop.width, crop.height)), Screen.width, Screen.height);
            Assert.That(ArCaptureCrop.TryFitSquare(crop, sourceEdge, Screen.width, Screen.height, out crop), Is.True);
            var magenta = Own(new GameObject("Visible HUD contamination sentinel", typeof(RectTransform), typeof(Image)));
            magenta.transform.SetParent(hud.transform, false); var sentinelRect = (RectTransform)magenta.transform;
            sentinelRect.anchorMin = sentinelRect.anchorMax = new Vector2(.5f, .5f); sentinelRect.sizeDelta = new Vector2(180, 180); sentinelRect.anchoredPosition = new Vector2(-150, 0);
            magenta.GetComponent<Image>().color = Color.magenta;
            var twin = Own(GameObject.CreatePrimitive(PrimitiveType.Cube)); twin.name = "Visible 3D contamination sentinel"; twin.layer = 30;
            twin.transform.position = new Vector3(.25f, 0, -1); twin.transform.localScale = new Vector3(.25f, .3f, .1f); twin.GetComponent<Renderer>().sharedMaterial = Unlit(Color.cyan);
            Field<GameObject[]>(runtime, "twins")[0] = twin;
            hud.gameObject.SetActive(false); twin.SetActive(false);
            for (int i = 0; i < 8; i++) yield return null;
            yield return new WaitForEndOfFrame();
            var clean = ScreenPixels(); Exclusive(TestEvidence.PathFor("fruit-capture/clean-screen.png"), clean.EncodeToPNG());
            // A black/unrendered batch-mode buffer is not a successful camera test.
            var distinct = Enumerable.Range(0, 20).Select(i => (Color32)clean.GetPixel((int)(crop.x + crop.width * ((i % 5 + .5f) / 5)), (int)(crop.y + crop.height * ((i / 5 + .5f) / 4)))).Select(c => c.r + ":" + c.g + ":" + c.b).Distinct().Count();
            Assert.That(distinct, Is.GreaterThanOrEqualTo(4), "Controlled patch scene must actually render to the screen before production capture can be tested");
            hud.gameObject.SetActive(true); twin.SetActive(true); frame.gameObject.SetActive(true);
            Field<GameObject>(runtime, "captureControls").SetActive(true);
            for (int i = 0; i < 4; i++) yield return null;
            yield return new WaitForEndOfFrame();
            var contaminated = ScreenPixels(); Exclusive(TestEvidence.PathFor("fruit-capture/visible-sentinels-screen.png"), contaminated.EncodeToPNG());
            var screen = contaminated.GetPixels32();
            int magentaPixels = screen.Count(c => c.r > 210 && c.g < 90 && c.b > 210), cyanPixels = screen.Count(c => c.r < 90 && c.g > 210 && c.b > 210);
            Assert.That(magentaPixels, Is.GreaterThan(100), "HUD sentinel is genuinely visible before capture");
            Assert.That(cyanPixels, Is.GreaterThan(100), "3D sentinel is genuinely visible before capture");
            Assert.That(cancelledScene.IsCancellationRequested, Is.True, "Pre-cancelled production detector token prevents Worker.Schedule");
            Assert.That(Field<CancellationTokenSource>(runtime, "sceneLifetime"), Is.SameAs(cancelledScene));
            Call(runtime, "TakeCapture");
            float deadline = Time.realtimeSinceStartup + 20;
            while (Field<bool>(runtime, "capturing") && Time.realtimeSinceStartup < deadline) yield return null;
            var captured = Field<Texture2D>(runtime, "captureBuffer");
            bool finished = !Field<bool>(runtime, "capturing");
            Exclusive(TestEvidence.PathFor("fruit-capture/capture-path-status.json"), System.Text.Encoding.UTF8.GetBytes(new JObject
            {
                ["finished"] = finished, ["buffer_exists"] = captured != null, ["pre_cancelled_scene_token"] = true, ["neural_forwards"] = 0,
                ["screen_width"] = Screen.width, ["screen_height"] = Screen.height, ["crop"] = new JArray(crop.x, crop.y, crop.width, crop.height),
                ["magenta_pixels_before_capture"] = magentaPixels, ["cyan_pixels_before_capture"] = cyanPixels,
                ["active_color_space"] = QualitySettings.activeColorSpace.ToString(), ["graphics_api"] = SystemInfo.graphicsDeviceType.ToString()
            }.ToString()));
            Assert.That(finished, Is.True, "Production EndOfFrame must really complete; no manual frameWait completion is permitted");
            Assert.That(captured, Is.Not.Null); Assert.That(captured.width, Is.EqualTo(512)); Assert.That(captured.height, Is.EqualTo(512));
            Exclusive(TestEvidence.PathFor("fruit-capture/actual-take-capture-512.png"), captured.EncodeToPNG());
            int maxDelta = 0; var samples = new JArray();
            for (int y = 0; y < 5; y++) for (int x = 0; x < 5; x++)
            {
                float u = (x + .5f) / 5, v = (y + .5f) / 5;
                Color32 expected = clean.GetPixel((int)(crop.x + crop.width * u), (int)(crop.y + crop.height * v));
                Color32 actual = captured.GetPixel((int)(512 * u), (int)(512 * v));
                int delta = Math.Max(Math.Abs(actual.r - expected.r), Math.Max(Math.Abs(actual.g - expected.g), Math.Abs(actual.b - expected.b)));
                maxDelta = Math.Max(maxDelta, delta); samples.Add(new JObject { ["u"] = u, ["v"] = v, ["expected_rgb"] = new JArray(expected.r, expected.g, expected.b), ["actual_rgb"] = new JArray(actual.r, actual.g, actual.b), ["max_channel_delta"] = delta });
            }
            Exclusive(TestEvidence.PathFor("fruit-capture/pixel-comparison.json"), System.Text.Encoding.UTF8.GetBytes(new JObject { ["max_rgb_byte_delta"] = maxDelta, ["samples"] = samples, ["limitation"] = "Controlled scene pixel diagnostic; not physical camera quality or field accuracy." }.ToString()));
            Assert.That(maxDelta, Is.LessThanOrEqualTo(8), "Actual screen crop/Blit color geometry must match clean reference without HUD/3D sentinels");
            Assert.That(Field<FruitPhotoSnapshot>(runtime, "pendingFruit"), Is.Null, "Cancelled diagnostic never saves or reviews user data");
        }
        [UnityTest, Timeout(600000)] public IEnumerator ActiveDetectorOnLockedPhotographs()
        {
            var bytes = File.ReadAllBytes(Path.Combine(Experiment, "locked-regression-manifest.json"));
            Assert.That(Sha(bytes), Is.EqualTo(ManifestFileSha));
            var predictions = new JObject();
            foreach (var row in JArray.Parse(System.Text.Encoding.UTF8.GetString(bytes)))
            {
                var png = File.ReadAllBytes(Path.Combine(Experiment, (string)row["path"]));
                Assert.That(Sha(png), Is.EqualTo((string)row["sha256"]));
                var photo = new Texture2D(2, 2, TextureFormat.RGB24, false, false); photographs.Add(photo);
                Assert.That(photo.LoadImage(png), Is.True);
                var task = FruitPhotoDetector.DetectAsync(photo, forceCpu: true);
                while (!task.IsCompleted) yield return null;
                predictions.Add((string)row["id"], NormalizedMarks(task.GetAwaiter().GetResult()));
            }
            Exclusive(TestEvidence.PathFor("active-fruit.json"), System.Text.Encoding.UTF8.GetBytes(predictions.ToString()));
        }
        [UnityTest, Timeout(600000)] public IEnumerator LockedCanonicalPhotographsUseActualCpuAndGpuWithOnnxBaselineParity()
        {
            var manifestBytes = File.ReadAllBytes(Path.Combine(Experiment, "locked-regression-manifest.json"));
            Assert.That(Sha(manifestBytes), Is.EqualTo(ManifestFileSha));
            Assert.That(Sha(File.ReadAllBytes(Path.Combine(Application.dataPath, "_Project/Resources/FruitDetector/LaboroTomato.onnx"))), Is.EqualTo(ModelSha));
            var manifest = JArray.Parse(System.Text.Encoding.UTF8.GetString(manifestBytes));
            var expectedBytes = File.ReadAllBytes(Path.Combine(Experiment, "runs/baseline-cpu-01/predictions.json"));
            Assert.That(Sha(expectedBytes), Is.EqualTo(ExpectedPredictionsFileSha), "Frozen ONNX Runtime CPU targets");
            var expected = JObject.Parse(System.Text.Encoding.UTF8.GetString(expectedBytes));
            Assert.That(manifest.Count, Is.EqualTo(40));
            Assert.That(SystemInfo.supportsComputeShaders, Is.True, "Strict GPU diagnostics cannot be relabelled CPU fallback");
            var results = new JArray(); int cpuRuns = 0, gpuRuns = 0, backgroundCpu = 0, leafCpu = 0;
            foreach (JObject row in manifest)
            {
                string id = (string)row["id"], kind = (string)row["kind"];
                Assert.That((string)row["split"], Is.EqualTo("development"));
                var bytes = File.ReadAllBytes(Path.Combine(Experiment, (string)row["path"]));
                Assert.That(Sha(bytes), Is.EqualTo((string)row["sha256"]), id + " immutable PNG");
                var photo = new Texture2D(2, 2, TextureFormat.RGB24, false, false); photographs.Add(photo);
                Assert.That(photo.LoadImage(bytes), Is.True);
                Assert.That(photo.width, Is.EqualTo(512)); Assert.That(photo.height, Is.EqualTo(512));
                var prepared = FruitPhotoDetector.Prepare(photo);
                var tensorBytes = new byte[prepared.Length * sizeof(float)]; Buffer.BlockCopy(prepared, 0, tensorBytes, 0, tensorBytes.Length);
                Exclusive(TestEvidence.PathFor("fruit-quality/" + id + "-prepare.f32"), tensorBytes);
                bool runCpu = kind == "fruit" || (kind == "background" && backgroundCpu++ < 2) || (kind == "leaf_only" && leafCpu++ < 2);
                JArray cpuMarks = null;
                if (runCpu)
                {
                    var task = FruitPhotoDetector.DetectLaboroAsync(photo, forceCpu: true);
                    while (!task.IsCompleted) yield return null;
                    var cpu = task.GetAwaiter().GetResult(); cpuRuns++;
                    Assert.That(cpu.Backend, Is.EqualTo("CPU")); Assert.That(cpu.FallbackReason, Is.Null);
                    cpuMarks = NormalizedMarks(cpu.Marks);
                    Exclusive(TestEvidence.PathFor("fruit-quality/" + id + "-cpu.json"), System.Text.Encoding.UTF8.GetBytes(cpuMarks.ToString()));
                    Compare(cpuMarks, (JArray)expected[id], id + " Unity CPU / ONNX Runtime CPU");
                }
                var gpuTask = FruitPhotoDetector.DetectLaboroAsync(photo, requireGpu: true);
                while (!gpuTask.IsCompleted) yield return null;
                var gpu = gpuTask.GetAwaiter().GetResult(); gpuRuns++;
                Assert.That(gpu.Backend, Is.EqualTo("GPUCompute")); Assert.That(gpu.FallbackReason, Is.Null);
                var gpuMarks = NormalizedMarks(gpu.Marks);
                Exclusive(TestEvidence.PathFor("fruit-quality/" + id + "-gpu.json"), System.Text.Encoding.UTF8.GetBytes(gpuMarks.ToString()));
                Compare(gpuMarks, (JArray)expected[id], id + " actual Unity GPU / ONNX Runtime CPU");
                if (cpuMarks != null) Compare(gpuMarks, cpuMarks, id + " actual Unity GPU / Unity CPU");
                results.Add(new JObject { ["id"] = id, ["kind"] = kind, ["png_sha256"] = Sha(bytes), ["prepare_f32_sha256"] = Sha(tensorBytes),
                    ["cpu_backend"] = runCpu ? "CPU" : null, ["gpu_backend"] = gpu.Backend, ["gpu_fallback"] = gpu.FallbackReason,
                    ["gpu_count"] = gpuMarks.Count, ["cpu_count"] = cpuMarks?.Count, ["onnx_count"] = ((JArray)expected[id]).Count });
            }
            Assert.That(cpuRuns, Is.EqualTo(10)); Assert.That(gpuRuns, Is.EqualTo(40));
            Exclusive(TestEvidence.PathFor("fruit-quality/backend-summary.json"), System.Text.Encoding.UTF8.GetBytes(new JObject
            {
                ["manifest_file_sha256"] = ManifestFileSha, ["model_sha256"] = ModelSha, ["cpu_forwards"] = cpuRuns, ["gpu_forwards"] = gpuRuns,
                ["graphics_device"] = SystemInfo.graphicsDeviceName, ["graphics_api"] = SystemInfo.graphicsDeviceType.ToString(),
                ["capture_resize_parity_proven"] = false, ["limitation"] = "Canonical decoded PNG parity only. This does not reproduce the user's live desktop camera capture or establish field quality.",
                ["images"] = results
            }.ToString()));
        }
    }
}
