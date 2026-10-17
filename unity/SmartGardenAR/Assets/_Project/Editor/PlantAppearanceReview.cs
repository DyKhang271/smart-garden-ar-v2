using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SmartGarden.Editor
{
    // Visual review only. These illustrative stages are never inferred from sensor readings,
    // and neither review scene is included in the Android build settings.
    public static class PlantAppearanceReview
    {
        const string Art = "Assets/_Project/Art/TomatoV3Preview/";
        const string Output = Art + "AppearanceReview/";
        static readonly Color Ink = new Color(.13f, .19f, .15f);
        static readonly Color Muted = new Color(.43f, .49f, .44f);
        static readonly Color Paper = new Color(.96f, .96f, .93f);
        static readonly string[] Keys = { "seedling", "young", "flowering", "fruiting", "fresh", "wilted", "dry" };
        static readonly string[] Names = { "Cây con", "Đang lớn", "Ra hoa", "Có quả", "Tươi tốt", "Héo", "Khô" };
        static TMP_FontAsset Font => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSans SDF.asset");

        [MenuItem("SmartGarden/Review/Create Plant Appearance Previews")]
        public static void Create() => _ = CreateAsync();
        static async Task CreateAsync()
        {
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Stop Play Mode first.");
                SceneBuilder.BuildScenes();
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Directory.CreateDirectory(Output);
                Directory.CreateDirectory(Path.GetFullPath("../evidence/appearance-review"));
                var materials = ModelPresentation.Materials();
                var metadata = JObject.Parse(File.ReadAllText(Art + "Parts/PartManifest.json"))["parts"];
                var camera = new GameObject("AppearanceCamera", typeof(Camera)).GetComponent<Camera>();
                var center = new Vector3(50, .73f, 0);
                camera.transform.position = center + new Vector3(2.4f, .65f, -3.3f);
                camera.transform.LookAt(center);
                camera.orthographic = true; camera.orthographicSize = .82f; camera.aspect = .8f;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.clear;
                camera.cullingMask = 1 << 30; camera.allowHDR = false; camera.nearClipPlane = .05f; camera.farClipPlane = 20;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
                var target = new RenderTexture(768, 960, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                target.Create(); camera.targetTexture = target;
                MakeLight("Key", new Vector3(42, -30, 0), 1.5f, new Color(1, .98f, .94f));
                MakeLight("Fill", new Vector3(20, 145, 0), .5f, new Color(.91f, .95f, 1));
                RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .58f, .54f);
                for (int state = 0; state < Keys.Length; state++)
                {
                    var root = BuildPlant(state, metadata, materials);
                    await Frame(); await Frame();
                    RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                    Save(target, Output + Keys[state] + ".png", true);
                    UnityEngine.Object.DestroyImmediate(root);
                }
                camera.targetTexture = null; target.Release(); UnityEngine.Object.DestroyImmediate(target);
                AssetDatabase.Refresh();
                foreach (string key in Keys)
                {
                    var importer = (TextureImporter)AssetImporter.GetAtPath(Output + key + ".png");
                    importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
                    importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
                }
                BuildGallery(false); await CaptureGallery("ui-growth.png");
                BuildGallery(true); await CaptureGallery("ui-health-states.png");
                ShowGrowth();
                Debug.Log("APPEARANCE_REVIEW_READY: 4 illustrative growth stages, 3 condition examples; supplied V3 parts; no telemetry mapping or actuator calls.");
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            catch (Exception error) { Debug.LogException(error); if (Application.isBatchMode) EditorApplication.Exit(1); }
        }

        static GameObject BuildPlant(int state, JToken metadata, Dictionary<string, Material> materials)
        {
            var root = new GameObject("Review_" + Keys[state]); root.transform.position = new Vector3(50, 0, 0);
            Place("Base", root.transform, Vector3.zero, materials, state);
            var growth = new GameObject("AboveSoil").transform; growth.SetParent(root.transform, false);
            float height = state == 0 ? .24f : state == 1 ? .59f : 1;
            float width = state == 0 ? .37f : state == 1 ? .72f : 1;
            growth.localPosition = new Vector3(0, .28f * (1 - height), 0);
            growth.localScale = new Vector3(width, height, width);
            var trunk = Place("Trunk", growth, Vector3.zero, materials, state);
            for (int i = 0; i < 19; i++)
            {
                if (state == 0 && !new[] { 12, 15, 17, 18 }.Contains(i)) continue;
                if (state == 1 && !new[] { 2, 5, 8, 11, 14, 16, 17, 18 }.Contains(i)) continue;
                string name = "Branch_" + i.ToString("00"); var item = metadata[name];
                var anchor = new Vector3((float)item["xyz"][0], (float)item["xyz"][1], (float)item["xyz"][2]);
                var pivot = new GameObject("Attached_" + name).transform; pivot.SetParent(growth, false); pivot.localPosition = anchor;
                var branch = Place(name, pivot, anchor, materials, state);
                // Derive the outward direction from the imported geometry: OBJ import may
                // reflect an axis, so source yaw alone can rotate some leaves upwards.
                var bounds = branch.GetComponentsInChildren<Renderer>().First().bounds;
                foreach (var renderer in branch.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(renderer.bounds);
                var direction = growth.InverseTransformPoint(bounds.center) - anchor; direction.y = 0;
                float droop = state == 5 ? 18 + 4 * Mathf.Sin(i * .9f) : state == 6 ? 67 : 0;
                float lowerLimit = state == 5 ? 12 : 18;
                droop = Mathf.Min(droop, Mathf.Lerp(lowerLimit, 75, Mathf.InverseLerp(.43f, .85f, anchor.y)));
                pivot.localRotation = Quaternion.AngleAxis(droop, Vector3.Cross(Vector3.up, direction));
                if (state == 6) pivot.localScale = new Vector3(.68f, 1, .68f);
            }
            if (state >= 3 && state != 6)
            {
                Place("FruitCluster_00", growth, Vector3.zero, materials, state);
                Place("FruitCluster_01", growth, Vector3.zero, materials, state);
            }
            if (state == 2) AddVisibleFlowers(growth, trunk, materials);
            else if (state >= 3 && state < 5) Place("TopFlower", growth, Vector3.zero, materials, state);
            return root;
        }
        static Vector3[] PartPoints(GameObject part)
        {
            return part.GetComponentsInChildren<MeshFilter>().SelectMany(filter => filter.sharedMesh.vertices
                .Select(vertex => part.transform.InverseTransformPoint(filter.transform.TransformPoint(vertex)))).ToArray();
        }
        static void AddVisibleFlowers(Transform growth, GameObject trunk, Dictionary<string, Material> materials)
        {
            // Reuse the supplied flower mesh with its attached stalk. Keep each stalk rooted
            // on the trunk, and present the petals towards the portrait camera for legibility.
            var trunkPoints = PartPoints(trunk);
            float[] heights = { .85f, 1.06f, 1.28f };
            float[] turns = { 200, 240, 215 };
            for (int index = 0; index < heights.Length; index++)
            {
                float height = heights[index];
                var nearest = trunkPoints.OrderBy(point => Mathf.Abs(point.y - height)).Take(24).ToArray();
                var anchor = nearest.Aggregate(Vector3.zero, (sum, point) => sum + point) / nearest.Length;
                var pivot = new GameObject("FlowerStalk_" + index).transform;
                pivot.SetParent(growth, false); pivot.localPosition = anchor;
                pivot.localRotation = Quaternion.AngleAxis(48, new Vector3(-3.3f, 0, -2.4f)) * Quaternion.Euler(0, turns[index], 0);
                var flower = Place("TopFlower", pivot, Vector3.zero, materials, 2);
                var points = PartPoints(flower); float bottom = points.Min(point => point.y);
                var basePoints = points.Where(point => point.y < bottom + .003f).ToArray();
                var stemBase = basePoints.Aggregate(Vector3.zero, (sum, point) => sum + point) / basePoints.Length;
                const float scale = 2.2f;
                flower.transform.localScale = Vector3.one * scale;
                flower.transform.localPosition = -stemBase * scale;
            }
        }
        static GameObject Place(string name, Transform parent, Vector3 anchor, Dictionary<string, Material> palette, int state)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(Art + "Parts/" + name + ".obj");
            if (source == null) throw new InvalidOperationException("Missing supplied V3 part: " + name);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source); go.transform.SetParent(parent, false); go.transform.localPosition = -anchor;
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                renderer.gameObject.layer = 30;
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => palette.TryGetValue(m.name, out var replacement) ? replacement : m).ToArray();
                for (int i = 0; i < renderer.sharedMaterials.Length; i++)
                {
                    var mat = renderer.sharedMaterials[i]; string key = mat.name;
                    bool leaf = key.Contains("Leaf") || key.Contains("Vein");
                    bool soil = key.Contains("Soil");
                    if (!leaf && !soil) continue;
                    Color color = mat.GetColor("_BaseColor");
                    if (leaf && state == 5) color = Color.Lerp(color, new Color(.54f, .48f, .18f), .18f);
                    if (leaf && state == 6) color = Color.Lerp(new Color(.39f, .25f, .12f), new Color(.63f, .47f, .23f), color.g);
                    if (soil && state >= 5) color = Color.Lerp(color, new Color(.48f, .35f, .23f), state == 6 ? .8f : .4f);
                    var block = new MaterialPropertyBlock(); block.SetColor("_BaseColor", color); renderer.SetPropertyBlock(block, i);
                }
            }
            return go;
        }

        static void BuildGallery(bool conditions)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camera = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>(); camera.tag = "MainCamera";
            camera.orthographic = true; camera.backgroundColor = Paper; camera.clearFlags = CameraClearFlags.SolidColor;
            var canvas = new GameObject("PlantAppearanceReview", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1080, 1920);
            Box(canvas.transform, "Paper", 0, 0, 1080, 1920, Paper);
            Text(canvas.transform, "Eyebrow", "KHU VƯỜN CỦA TÔI", 54, 50, 970, 50, 24, Muted);
            Text(canvas.transform, "Title", conditions ? "Nhìn cây, hiểu trạng thái" : "Từ cây con đến mùa quả", 54, 125, 970, 155, 52, Ink);
            Text(canvas.transform, "Intro", conditions ? "Dáng lá và màu sắc thay đổi rõ ràng." : "Mỗi giai đoạn có hình dáng riêng.", 54, 280, 970, 70, 28, Muted);
            int count = conditions ? 3 : 4;
            for (int index = 0; index < count; index++)
            {
                int state = conditions ? index + 4 : index;
                float x = conditions ? 48 : 48 + index % 2 * 504;
                float y = conditions ? 390 + index * 440 : 390 + index / 2 * 650;
                float w = conditions ? 984 : 480, h = conditions ? 410 : 610;
                var card = Box(canvas.transform, Keys[state], x, y, w, h, Color.white);
                Text(card, "Stage", Names[state], 28, 25, conditions ? 450 : 424, 60, 36, Ink);
                string[] notes = { "Ít lá · chưa có hoa, quả", "Thêm cành, tán lá mở rộng", "Hoa vàng trên các cuống", "Quả xanh và quả chín", "Lá xanh, tán mở", "Lá hơi chùng, tán vẫn mở", "Lá nâu, co lại và rũ sâu" };
                Text(card, "Note", notes[state], 28, conditions ? 102 : 97, conditions ? 440 : 424, 100, 25, Muted);
                var imageRoot = Rect(card, "Plant", conditions ? 596 : 78, conditions ? 12 : 172, conditions ? 304 : 324, conditions ? 380 : 405);
                var image = imageRoot.gameObject.AddComponent<RawImage>(); image.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Output + Keys[state] + ".png"); image.raycastTarget = false;
            }
            Text(canvas.transform, "ReviewNote", "Hình minh họa để duyệt giao diện", 54, 1770, 970, 60, 26, Muted);
            string path = "Assets/_Project/Scenes/Review" + (conditions ? "Conditions" : "Growth") + ".unity";
            EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), path);
        }
        static async Task CaptureGallery(string name)
        {
            var canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>(); var camera = Camera.main;
            var target = new RenderTexture(1080, 1920, 24); target.Create();
            camera.orthographicSize = 960; camera.aspect = 1080f / 1920; camera.targetTexture = target;
            canvas.GetComponent<CanvasScaler>().enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camera; canvas.planeDistance = 1;
            canvas.GetComponent<RectTransform>().sizeDelta = new Vector2(1080, 1920);
            await Frame(); await Frame(); Canvas.ForceUpdateCanvases();
            foreach (var text in canvas.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate(true);
            Canvas.ForceUpdateCanvases();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            Save(target, Path.GetFullPath("../evidence/appearance-review/" + name), false);
            camera.targetTexture = null; target.Release(); UnityEngine.Object.DestroyImmediate(target);
        }
        [MenuItem("SmartGarden/Review/Show Growth Examples")]
        public static void ShowGrowth() => Show("Growth");
        [MenuItem("SmartGarden/Review/Show Condition Examples")]
        public static void ShowConditions() => Show("Conditions");
        static void Show(string page)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.isPlaying = false;
                EditorApplication.delayCall += () => Show(page); return;
            }
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/Review" + page + ".unity");
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/_Project/Scenes/Review" + page + ".unity");
            if (!Application.isBatchMode) { InteractivePreview.ConfigurePortrait(); EditorApplication.isPlaying = true; }
        }
        static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>(); rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h); return rt;
        }
        static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color)
        { var rt = Rect(parent, name, x, y, w, h); rt.gameObject.AddComponent<Image>().color = color; return rt; }
        static void Text(Transform parent, string name, string value, float x, float y, float w, float h, int size, Color color)
        {
            var text = Rect(parent, name, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = Font; text.text = value; text.fontSize = size; text.color = color; text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal; text.overflowMode = TextOverflowModes.Overflow;
        }
        static void MakeLight(string name, Vector3 rotation, float intensity, Color color)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>(); light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(rotation); light.intensity = intensity; light.color = color; light.cullingMask = 1 << 30;
        }
        static Task Frame()
        {
            var promise = new TaskCompletionSource<bool>();
            void Tick() { EditorApplication.update -= Tick; promise.SetResult(true); }
            EditorApplication.update += Tick; EditorApplication.QueuePlayerLoopUpdate(); return promise.Task;
        }
        static void Save(RenderTexture target, string path, bool transparent)
        {
            var previous = RenderTexture.active; RenderTexture.active = target;
            var texture = new Texture2D(target.width, target.height, transparent ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(texture); RenderTexture.active = previous;
        }
    }
}
