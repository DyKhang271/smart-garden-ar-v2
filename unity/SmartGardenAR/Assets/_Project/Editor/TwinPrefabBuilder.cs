using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using SmartGarden.Twin;
using SmartGarden.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace SmartGarden.Editor
{
    public static class TwinPrefabBuilder
    {
        const string Art = "Assets/_Project/Art/TomatoV3Preview/";
        const string Prefabs = "Assets/_Project/Resources/Twins/";
        [MenuItem("SmartGarden/Twin/Build V3 Prefabs")]
        public static void BuildPrefabs()
        {
            Directory.CreateDirectory(Prefabs);
            var palette = ModelPresentation.Materials();
            foreach (string key in new[] { "DiseaseHalo", "Disease" })
            {
                string path = Art + "Materials/" + key + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, path); }
                mat.SetColor("_BaseColor", key == "DiseaseHalo" ? new Color(.78f, .65f, .31f) : new Color(.41f, .26f, .13f));
                mat.SetFloat("_Cull", 0); palette[key] = mat;
            }
            var metadata = JObject.Parse(File.ReadAllText(Art + "Parts/PartManifest.json"))["parts"];
            var lowMetadata = JObject.Parse(File.ReadAllText(Art + "LOD/Parts/manifest.json"))["anchors"];
            foreach (bool low in new[] { false, true })
            {
                var root = new GameObject(low ? "PlantTwin_LOD" : "PlantTwin");
                var growth = new GameObject("AboveSoil").transform; growth.SetParent(root.transform, false);
                // Pivot at the soil surface; imported mesh coordinates remain intact.
                growth.localPosition = new Vector3(0, .28f, 0);
                var content = new GameObject("V3Parts").transform; content.SetParent(growth, false); content.localPosition = new Vector3(0, -.28f, 0);
                string partsPath = Art + (low ? "LOD/Parts/" : "Parts/");
                Place(partsPath + "Base.obj", root.transform, Vector3.zero, palette);
                Place(partsPath + "Trunk.obj", content, Vector3.zero, palette);
                var pivots = new List<Transform>(); var rays = new List<Vector3>(); var spots = new List<GameObject>();
                for (int i = 0; i < (low ? 11 : 19); i++)
                {
                    string key = "Branch_" + i.ToString("00"); var xyz = low ? lowMetadata[i] : metadata[key]["xyz"];
                    var anchor = new Vector3((float)xyz[0], (float)xyz[1], (float)xyz[2]);
                    var pivot = new GameObject("Pivot_" + key).transform; pivot.SetParent(content, false); pivot.localPosition = anchor;
                    var part = Place(partsPath + key + ".obj", pivot, anchor, palette);
                    var bounds = part.GetComponentsInChildren<Renderer>().First().bounds;
                    foreach (var r in part.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                    var direction = content.InverseTransformPoint(bounds.center) - anchor; direction.y = 0;
                    pivots.Add(pivot); rays.Add(direction.normalized);
                    string lesionPath = Art + "Spots/Spots_" + key + ".obj";
                    if (low)
                    { var lesion = LowLesions(part, pivot, i, palette["Disease"]); spots.Add(lesion); lesion.SetActive(false); }
                    else if (AssetDatabase.LoadAssetAtPath<GameObject>(lesionPath))
                    { var lesion = Place(lesionPath, pivot, anchor, palette); EnlargeLesions(lesion, part, i); spots.Add(lesion); lesion.SetActive(false); }
                }
                if (low) Place(partsPath + "FruitClusters.obj", content, Vector3.zero, palette);
                else { Place(partsPath + "FruitCluster_00.obj", content, Vector3.zero, palette); Place(partsPath + "FruitCluster_01.obj", content, Vector3.zero, palette); }
                Place(partsPath + "TopFlower.obj", content, Vector3.zero, palette);
                var water = new GameObject("IrrigationWaterFX").AddComponent<ParticleSystem>(); water.transform.SetParent(root.transform, false);
                water.transform.localPosition = new Vector3(-.10f, .58f, 0); water.transform.localRotation = Quaternion.Euler(90, 0, 0);
                var main = water.main; main.loop = true; main.playOnAwake = false; main.startLifetime = .55f; main.startSize = .012f; main.startSpeed = .35f; main.gravityModifier = .7f; main.maxParticles = 60; main.startColor = new Color(.20f, .64f, .84f, .8f);
                var emission = water.emission; emission.rateOverTime = 35;
                var shape = water.shape; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 16; shape.radius = .05f;
                string waterPath = Art + "Materials/WaterFX.mat";
                var waterMaterial = AssetDatabase.LoadAssetAtPath<Material>(waterPath);
                if (!waterMaterial) { waterMaterial = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(waterMaterial, waterPath); }
                water.GetComponent<ParticleSystemRenderer>().sharedMaterial = waterMaterial;
                water.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                root.AddComponent<PlantTwinController>().Configure(growth, pivots.ToArray(), rays.ToArray(), root.GetComponentsInChildren<MeshRenderer>(true), water, spots.ToArray());
                PrefabUtility.SaveAsPrefabAsset(root, Prefabs + root.name + ".prefab");
                UnityEngine.Object.DestroyImmediate(root);
            }
            AssetDatabase.SaveAssets();
        }
        static void EnlargeLesions(GameObject lesion, GameObject branchPart, int branch)
        {
            var surface = new List<Vector3>(); var surfaceNormals = new List<Vector3>();
            foreach (var blade in branchPart.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = blade.sharedMesh; var mats = blade.GetComponent<Renderer>().sharedMaterials;
                var points = mesh.vertices; var normals = mesh.normals;
                for (int slot = 0; slot < mats.Length; slot++)
                {
                    string name = mats[slot].name;
                    if (!name.Contains("Leaf") || name.Contains("Underside") || name.Contains("Midrib")) continue;
                    foreach (int v in mesh.GetTriangles(slot).Distinct())
                    { surface.Add(blade.transform.TransformPoint(points[v])); var normal = blade.transform.TransformDirection(normals[v]).normalized; surfaceNormals.Add(normal.y < 0 ? -normal : normal); }
                }
            }
            foreach (var filter in lesion.GetComponentsInChildren<MeshFilter>())
            {
                var original = filter.sharedMesh; var vertices = original.vertices; var triangles = original.triangles;
                var materialSlots = filter.GetComponent<Renderer>().sharedMaterials;
                var parents = Enumerable.Range(0, vertices.Length).ToArray();
                int Find(int x) { while (parents[x] != x) { parents[x] = parents[parents[x]]; x = parents[x]; } return x; }
                for (int j = 0; j < triangles.Length; j += 3)
                { parents[Find(triangles[j + 1])] = Find(triangles[j]); parents[Find(triangles[j + 2])] = Find(triangles[j]); }
                // Retain supplied halo/spot geometry, attach its center to the actual healthy
                // blade and orient its thin axis along the surface normal. Source blemish
                // centers can sit under the healthy variant's curved blade.
                foreach (var group in Enumerable.Range(0, vertices.Length).GroupBy(Find))
                {
                    var indices = group.ToArray(); var center = indices.Aggregate(Vector3.zero, (sum, j) => sum + vertices[j]) / indices.Length;
                    Vector3 worldCenter = filter.transform.TransformPoint(center);
                    int nearest = Enumerable.Range(0, surface.Count).OrderBy(j => (surface[j] - worldCenter).sqrMagnitude).First();
                    Vector3 normal = filter.transform.InverseTransformDirection(surfaceNormals[nearest]).normalized;
                    bool halo = false;
                    for (int slot = 0; slot < original.subMeshCount; slot++)
                        if (original.GetTriangles(slot).Contains(indices[0])) { halo = materialSlots[slot].name.Contains("Halo"); break; }
                    Vector3 attached = filter.transform.InverseTransformPoint(surface[nearest]) + normal * (halo ? .003f : .007f);
                    var orientation = Quaternion.FromToRotation(Vector3.up, normal);
                    foreach (int j in indices) vertices[j] = attached + orientation * ((vertices[j] - center) * 1.8f);
                }
                string path = Art + "Spots/Visible_" + branch.ToString("00") + "_" + filter.name + ".asset";
                var output = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (!output) { output = UnityEngine.Object.Instantiate(original); AssetDatabase.CreateAsset(output, path); }
                output.vertices = vertices; output.RecalculateBounds(); output.RecalculateNormals(); EditorUtility.SetDirty(output); filter.sharedMesh = output;
            }
        }
        static GameObject LowLesions(GameObject part, Transform parent, int index, Material material)
        {
            // Overlay exact triangles from the supplied LOD blade surface, no floating high-LOD decals.
            var vertices = new List<Vector3>(); var triangles = new List<int>();
            foreach (var filter in part.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh; var mats = filter.GetComponent<Renderer>().sharedMaterials;
                for (int slot = 0; slot < mats.Length; slot++)
                {
                    if (!mats[slot].name.Contains("Leaf") || mats[slot].name.Contains("Underside")) continue;
                    var indices = mesh.GetTriangles(slot); var sourceVertices = mesh.vertices; var normals = mesh.normals;
                    for (int face = 9; face + 5 < indices.Length; face += Math.Max(9, indices.Length / 36 / 3 * 3))
                        for (int j = 0; j < 6; j++)
                        {
                            int v = indices[face + j]; var normal = normals[v];
                            if (filter.transform.TransformDirection(normal).y < 0) normal = -normal;
                            triangles.Add(vertices.Count); vertices.Add(parent.InverseTransformPoint(filter.transform.TransformPoint(sourceVertices[v] + normal * .002f)));
                        }
                }
            }
            string path = Art + "LOD/Parts/Lesions_" + index.ToString("00") + ".asset";
            var output = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!output) { output = new Mesh(); AssetDatabase.CreateAsset(output, path); }
            output.Clear(); output.SetVertices(vertices); output.SetTriangles(triangles, 0); output.RecalculateNormals(); output.RecalculateBounds(); EditorUtility.SetDirty(output);
            var go = new GameObject("LOD_DiseaseSpots", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = output; go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }
        static GameObject Place(string path, Transform parent, Vector3 anchor, Dictionary<string, Material> palette)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!source) throw new InvalidOperationException("Missing supplied V3 mesh: " + path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(source); go.transform.SetParent(parent, false); go.transform.localPosition = -anchor;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            { r.sharedMaterials = r.sharedMaterials.Select(m => palette.TryGetValue(m.name, out var replacement) ? replacement : m).ToArray(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            return go;
        }
        public static void CreateStage(GardenAppView view)
        {
            BuildPrefabs();
            var rig = new GameObject("TwinStage"); var stage = rig.AddComponent<TwinStage>(); stage.View = view;
            rig.AddComponent<TwinPerformanceCapture>();
            var cameras = new List<Camera>(); var twins = new List<PlantTwinController>();
            for (int i = 0; i < 2; i++)
            {
                int layer = 30 - i;
                var source = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "PlantTwin.prefab");
                var plant = (GameObject)PrefabUtility.InstantiatePrefab(source); plant.transform.SetParent(rig.transform, false); plant.transform.localPosition = new Vector3(50 + i * 10, 0, 0);
                var controller = plant.GetComponent<PlantTwinController>(); controller.PlantId = "plant-0" + (i + 1); twins.Add(controller);
                foreach (var t in plant.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
                string rtPath = Art + "Twin" + (i + 1) + ".renderTexture";
                var rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(rtPath);
                if (!rt) { rt = new RenderTexture(768, 960, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; AssetDatabase.CreateAsset(rt, rtPath); }
                var camera = new GameObject(i == 0 ? "V3PortraitCamera" : "V3PortraitCamera02", typeof(Camera)).GetComponent<Camera>(); camera.transform.SetParent(rig.transform);
                var center = plant.transform.position + new Vector3(0, .73f, 0);
                camera.transform.position = center + new Vector3(2.4f, .65f, -3.3f); camera.transform.LookAt(center);
                camera.orthographic = true; camera.orthographicSize = .82f; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = Color.clear;
                camera.cullingMask = 1 << layer; camera.targetTexture = rt; camera.allowHDR = false; camera.nearClipPlane = .05f; camera.farClipPlane = 20;
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = false; cameras.Add(camera);
                foreach (var image in view.GetComponentsInChildren<RawImage>(true))
                    if (image.name == "V3Plant" + controller.PlantId || image.name == "V3Map" + controller.PlantId || i == 0 && image.name == "TwinViewport")
                    { image.texture = rt; image.color = Color.white; }
            }
            Camera.main.cullingMask &= ~((1 << 30) | (1 << 29));
            stage.Configure(twins.ToArray(), cameras.ToArray());
            var viewport = view.GetComponentsInChildren<RawImage>(true).Single(r => r.name == "TwinViewport"); viewport.raycastTarget = true;
            viewport.gameObject.AddComponent<TwinViewportInput>().Stage = stage;
            var title = view.GetComponentsInChildren<TMPro.TMP_Text>(true).Single(t => t.name == "DetailTitle"); title.raycastTarget = true;
            title.gameObject.AddComponent<TwinDebugPanel>().Stage = stage;
            Light("SoftKey", new Vector3(42, -30, 0), 1.5f, new Color(1, .98f, .94f), rig.transform);
            Light("Fill", new Vector3(20, 145, 0), .5f, new Color(.91f, .95f, 1), rig.transform);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .58f, .54f);
        }
        static void Light(string name, Vector3 angle, float intensity, Color color, Transform parent)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>(); light.transform.SetParent(parent); light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(angle); light.intensity = intensity; light.color = color; light.cullingMask = (1 << 30) | (1 << 29);
        }
    }
}
