using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SmartGarden.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SmartGarden.Editor
{
    // User-requested visual integration in 07. No sensor mapping, deformation, disease or irrigation FX.
    public static class ModelPresentation
    {
        const string Root = "Assets/_Project/Art/TomatoV3Preview/";
        public static void Create(GardenAppView view)
        {
            var materials = Materials();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Tomato_Healthy_V3.obj");
            if (model == null) throw new Exception("Supplied V3 OBJ is not imported.");
            var rig = new GameObject("StaticV3Presentation");
            var plant = (GameObject)PrefabUtility.InstantiatePrefab(model); plant.name = "UserSuppliedTomatoV3";
            plant.transform.SetParent(rig.transform, false); plant.transform.position = new Vector3(50, 0, 0);
            var bounds = new Bounds(); bool first = true;
            foreach (var renderer in plant.GetComponentsInChildren<Renderer>())
            {
                renderer.gameObject.layer = 30;
                renderer.sharedMaterials = renderer.sharedMaterials.Select(m => materials.TryGetValue(m.name, out var replacement) ? replacement : m).ToArray();
                var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                Debug.Log("V3_MATERIALS " + renderer.name + " submeshes=" + mesh.subMeshCount + " " + string.Join(";", renderer.sharedMaterials.Select((m, i) => i + ":" + m.name + ":" + m.GetColor("_BaseColor") + ":tri=" + mesh.GetIndexCount(i) / 3)));
                if (first) { bounds = renderer.bounds; first = false; } else bounds.Encapsulate(renderer.bounds);
            }
            var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(Root + "TomatoPortrait.renderTexture");
            if (rt == null)
            {
                rt = new RenderTexture(768, 960, 24, RenderTextureFormat.ARGB32) { name = "TomatoPortrait", antiAliasing = 4 };
                AssetDatabase.CreateAsset(rt, Root + "TomatoPortrait.renderTexture");
            }
            var camera = new GameObject("V3PortraitCamera", typeof(Camera)).GetComponent<Camera>(); camera.transform.SetParent(rig.transform);
            camera.transform.position = bounds.center + new Vector3(2.4f, .65f, -3.3f); camera.transform.LookAt(bounds.center + new Vector3(0, -.04f, 0));
            camera.orthographic = true; camera.orthographicSize = Math.Max(bounds.extents.y * 1.09f, bounds.extents.x / .8f * 1.07f);
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.clear; camera.cullingMask = 1 << 30;
            camera.targetTexture = rt; camera.allowHDR = false; camera.nearClipPlane = .05f; camera.farClipPlane = 20;
            var cameraData = camera.GetUniversalAdditionalCameraData(); cameraData.renderPostProcessing = false;
            var main = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude).First(c => c != camera);
            main.cullingMask &= ~(1 << 30);
            Light("SoftKey", new Vector3(42, -30, 0), 1.5f, new Color(1, .98f, .94f), rig.transform);
            Light("Fill", new Vector3(20, 145, 0), .5f, new Color(.91f, .95f, 1), rig.transform);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .58f, .54f);
            foreach (var image in view.GetComponentsInChildren<RawImage>(true))
                if (image.name == "TwinViewport" || image.name.StartsWith("V3Plant") || image.name.StartsWith("V3Map"))
                { image.texture = rt; image.color = Color.white; image.raycastTarget = false; }
            Debug.Log($"V3_STATIC_PRESENTATION: supplied model, {plant.GetComponentsInChildren<MeshFilter>().Sum(m => m.sharedMesh.triangles.Length / 3)} triangles, {bounds.size}, no controller mapping.");
        }
        static void Light(string name, Vector3 rotation, float intensity, Color color, Transform parent)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>(); light.transform.SetParent(parent);
            light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(rotation); light.intensity = intensity; light.color = color; light.cullingMask = 1 << 30;
        }
        internal static Dictionary<string, Material> Materials()
        {
            Directory.CreateDirectory(Root + "Materials"); var output = new Dictionary<string, Material>(); string name = null;
            foreach (var line in File.ReadAllLines(Root + "Tomato_Healthy_V3.mtl"))
            {
                var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;
                if (parts[0] == "newmtl") name = parts[1];
                if (parts[0] != "Kd" || name == null) continue;
                var material = AssetDatabase.LoadAssetAtPath<Material>(Root + "Materials/" + name + ".mat");
                if (material == null) { material = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(material, Root + "Materials/" + name + ".mat"); }
                material.SetColor("_BaseColor", new Color(float.Parse(parts[1], CultureInfo.InvariantCulture), float.Parse(parts[2], CultureInfo.InvariantCulture), float.Parse(parts[3], CultureInfo.InvariantCulture)));
                material.SetFloat("_Smoothness", name.Contains("Fruit") ? .24f : .06f); material.SetFloat("_Cull", 0);
                output[name] = material; EditorUtility.SetDirty(material);
            }
            return output;
        }
    }
}
