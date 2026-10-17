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
    public static class PreviewCapture
    {
        [MenuItem("SmartGarden/Capture UI Previews")]
        public static void Capture() => _ = CaptureAsync();
        static async Task CaptureAsync()
        {
            try
            {
            SceneBuilder.BuildScenes();
            var view = UnityEngine.Object.FindFirstObjectByType<GardenAppView>();
            using var mock = new MockGardenApi();
            var store = new GardenStore(); store.SetConnection(ConnectionMode.Mock);
            store.ReplacePlants(mock.GetPlants(CancellationToken.None).Result.Value);
            foreach (var p in store.Plants)
                store.SetDetail(p.Id, mock.GetReadings(p.Id, DateTimeOffset.UtcNow.AddHours(-24), DateTimeOffset.UtcNow, "15m", CancellationToken.None).Result.Value,
                    mock.GetDiagnoses(p.Id, CancellationToken.None).Result.Value, mock.GetAlerts(p.Id, CancellationToken.None).Result.Value);
            string directory = Path.GetFullPath("../evidence"); Directory.CreateDirectory(directory);
            var canvas = view.GetComponentInChildren<Canvas>(); var camera = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude).First(c => c.name == "Main Camera");
            var modelCamera = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude).FirstOrDefault(c => c.name == "V3PortraitCamera");
            if (modelCamera != null)
            {
                RenderPipeline.SubmitRenderRequest(modelCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = modelCamera.targetTexture });
            }
            var texture = new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32); texture.Create();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            var scaler = canvas.GetComponent<CanvasScaler>(); scaler.enabled = false;
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            camera.orthographic = true; camera.orthographicSize = 960; camera.aspect = 1080f / 1920; camera.targetTexture = texture;
            var safe = view.GetComponentsInChildren<SmartGarden.UI.SafeArea>(true).First(); safe.enabled = false;
            GardenAppView.Stretch((RectTransform)safe.transform);
            foreach (string panel in new[] { "Garden", "Detail", "Settings", "ARPanel" })
            {
                view.Preview(store, panel);
                await NextFrame(); await NextFrame();
                Canvas.ForceUpdateCanvases();
                foreach (var label in view.GetComponentsInChildren<TMPro.TMP_Text>(true)) label.ForceMeshUpdate(true);
                Canvas.ForceUpdateCanvases();
                GardenAppView.Stretch((RectTransform)safe.transform);
                // A newly enabled ScrollRect needs layout/bounds before an offscreen render.
                foreach (var scroll in view.GetComponentsInChildren<ScrollRect>()) { scroll.Rebuild(CanvasUpdate.Prelayout); scroll.Rebuild(CanvasUpdate.PostLayout); scroll.verticalNormalizedPosition = 1; }
                Canvas.ForceUpdateCanvases();
                foreach (string name in new[] { "Canvas", "SafeArea", "Header", "Pages", panel, panel + "Content" })
                {
                    var rt = view.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name == name);
                    if (rt != null) Debug.Log("PREVIEW_RECT " + panel + "/" + name + " pos=" + rt.anchoredPosition + " rect=" + rt.rect + " scale=" + rt.lossyScale);
                }
                ClipperRegistry.instance.Cull();
                if (modelCamera != null) RenderPipeline.SubmitRenderRequest(modelCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = modelCamera.targetTexture });
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                Save(texture, Path.Combine(directory, "ui-" + panel.ToLowerInvariant() + ".png"));
                if (panel == "Detail")
                {
                    var scroll = view.GetComponentsInChildren<ScrollRect>(true).First(s => s.name == "Detail"); scroll.verticalNormalizedPosition = 0;
                    await NextFrame(); await NextFrame();
                    Canvas.ForceUpdateCanvases(); ClipperRegistry.instance.Cull(); RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
                    Save(texture, Path.Combine(directory, "ui-detail-bottom.png")); scroll.verticalNormalizedPosition = 1;
                }
            }
            // The user requested a visible, isolated watering effect and a concise result dialog.
            store.Plant("plant-02").Latest.PumpOn = true;
            view.Preview(store, "Garden"); await NextFrame(); await NextFrame();
            Canvas.ForceUpdateCanvases(); ClipperRegistry.instance.Cull();
            if (modelCamera != null) RenderPipeline.SubmitRenderRequest(modelCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = modelCamera.targetTexture });
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
            Save(texture, Path.Combine(directory, "ui-watering.png"));
            store.Plant("plant-02").Latest.PumpOn = false;
            view.Preview(store, "Detail"); view.PreviewDiagnosis(0); await NextFrame(); await NextFrame();
            Canvas.ForceUpdateCanvases(); ClipperRegistry.instance.Cull();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = texture });
            Save(texture, Path.Combine(directory, "ui-diagnosis-dialog.png"));
            camera.targetTexture = null; texture.Release(); UnityEngine.Object.DestroyImmediate(texture);
            // Discard capture-only transforms/state; saved scenes always use screen overlay and safe area.
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity");
            Debug.Log("UI_PREVIEW_CAPTURED: Unity URP scene, 1080x1920, MOCK data, ../evidence/ui-*.png");
            if (Application.isBatchMode) EditorApplication.Exit(0);
            else InteractivePreview.Open();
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
