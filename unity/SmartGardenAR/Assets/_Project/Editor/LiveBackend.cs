using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SmartGarden.Editor
{
    // Editor-only switch between mock data and the local Docker backend. The API key is read
    // from the ignored infra/.env at click time and stored only in this machine's PlayerPrefs.
    public static class LiveBackend
    {
        const string LocalUrl = "http://127.0.0.1:8002";

        [MenuItem("SmartGarden/Live/Use Local Backend (infra .env)")]
        public static void UseLocal()
        {
            Configure(LocalUrl, ReadApiKey(), false);
            Debug.Log("LIVE_BACKEND: PlayerPrefs set to " + LocalUrl + ", mock=false. Press Play or use SmartGarden/Open Interactive Preview.");
        }

        [MenuItem("SmartGarden/Live/Use Mock Data")]
        public static void UseMock()
        {
            PlayerPrefs.SetInt("sg.v2.mock", 1); PlayerPrefs.Save();
            Debug.Log("LIVE_BACKEND: mock=true");
        }

        [MenuItem("SmartGarden/Live/Open Live Preview")]
        public static void OpenLive() { UseLocal(); InteractivePreview.Open(); }

        static void Configure(string url, string key, bool mock)
        {
            PlayerPrefs.SetString("sg.v2.url", url); PlayerPrefs.SetString("sg.v2.key", key);
            PlayerPrefs.SetInt("sg.v2.mock", mock ? 1 : 0); PlayerPrefs.Save();
        }

        static string ReadApiKey()
        {
            string env = Path.GetFullPath("../../infra/.env");
            if (!File.Exists(env)) throw new FileNotFoundException("Missing infra/.env; run python infra/manage.py init first.", env);
            string line = File.ReadAllLines(env).FirstOrDefault(l => l.StartsWith("API_KEY=", StringComparison.Ordinal));
            string key = line?.Substring("API_KEY=".Length).Trim().Trim('"', '\'');
            if (string.IsNullOrEmpty(key)) throw new InvalidOperationException("API_KEY is empty in infra/.env.");
            return key;
        }

        // Batch: -executeMethod SmartGarden.Editor.LiveBackend.CaptureLive
        // Renders Garden/Detail with data fetched through the app's own HttpGardenApi.
        public static void CaptureLive() => _ = CaptureLiveAsync();

        static async Task CaptureLiveAsync()
        {
            try
            {
                using var api = new HttpGardenApi(LocalUrl, ReadApiKey());
                var plants = await api.GetPlants(CancellationToken.None);
                if (!plants.Ok) throw new InvalidOperationException("GET /plants failed: " + plants.Error.Code);
                var store = new GardenStore(); store.SetConnection(ConnectionMode.Live); store.ReplacePlants(plants.Value);
                foreach (var p in store.Plants)
                {
                    var readings = await api.GetReadings(p.Id, DateTimeOffset.UtcNow.AddHours(-24), DateTimeOffset.UtcNow, "15m", CancellationToken.None);
                    var diagnoses = await api.GetDiagnoses(p.Id, CancellationToken.None);
                    var alerts = await api.GetAlerts(p.Id, CancellationToken.None);
                    store.SetDetail(p.Id, readings.Ok ? readings.Value : null, diagnoses.Ok ? diagnoses.Value : null, alerts.Ok ? alerts.Value : null);
                }
                var live = store.Plant("plant-01")?.Latest;
                Debug.Log($"LIVE_DATA plant-01 online={store.Plant("plant-01")?.DeviceOnline} temp={live?.Temperature} humidity={live?.Humidity} time={live?.Time:O}");

                // Open the committed scene only: BuildScenes regenerates scenes/twin meshes and must not run here.
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity");
                var view = UnityEngine.Object.FindFirstObjectByType<GardenAppView>();
                var canvas = view.GetComponentInChildren<Canvas>();
                var camera = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude).First(c => c.name == "Main Camera");
                var modelCamera = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude).FirstOrDefault(c => c.name == "V3PortraitCamera");
                var texture = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32); texture.Create();
                canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
                canvas.GetComponent<CanvasScaler>().enabled = false;
                canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
                camera.orthographic = true; camera.orthographicSize = 960; camera.aspect = 1080f / 1920; camera.targetTexture = texture;
                var safe = view.GetComponentsInChildren<SmartGarden.UI.SafeArea>(true).First(); safe.enabled = false;
                GardenAppView.Stretch((RectTransform)safe.transform);
                string directory = Path.GetFullPath("../evidence/live"); Directory.CreateDirectory(directory);
                foreach (string panel in new[] { "Garden", "Detail" })
                {
                    view.Preview(store, panel);
                    await NextFrame(); await NextFrame();
                    Canvas.ForceUpdateCanvases();
                    foreach (var label in view.GetComponentsInChildren<TMPro.TMP_Text>(true)) label.ForceMeshUpdate(true);
                    GardenAppView.Stretch((RectTransform)safe.transform);
                    foreach (var scroll in view.GetComponentsInChildren<ScrollRect>()) { scroll.Rebuild(CanvasUpdate.Prelayout); scroll.Rebuild(CanvasUpdate.PostLayout); scroll.verticalNormalizedPosition = 1; }
                    Canvas.ForceUpdateCanvases(); ClipperRegistry.instance.Cull();
                    if (modelCamera != null) RenderPipeline.SubmitRenderRequest(modelCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = modelCamera.targetTexture });
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                    Save(texture, Path.Combine(directory, "live-" + panel.ToLowerInvariant() + ".png"));
                }
                camera.targetTexture = null; texture.Release(); UnityEngine.Object.DestroyImmediate(texture);
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity");
                Debug.Log("LIVE_PREVIEW_CAPTURED: LIVE data from " + LocalUrl + ", ../evidence/live/live-*.png");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception error) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); }
        }

        static Task NextFrame()
        {
            var completion = new TaskCompletionSource<bool>();
            void Tick() { EditorApplication.update -= Tick; completion.SetResult(true); }
            EditorApplication.update += Tick; EditorApplication.QueuePlayerLoopUpdate(); return completion.Task;
        }

        static void Save(RenderTexture rt, string path)
        {
            var previous = RenderTexture.active; RenderTexture.active = rt;
            var png = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); png.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); png.Apply();
            File.WriteAllBytes(path, png.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(png); RenderTexture.active = previous;
        }
    }
}
