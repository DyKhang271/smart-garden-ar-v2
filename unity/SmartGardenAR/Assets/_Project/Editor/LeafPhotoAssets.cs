using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SmartGarden.Twin;
using UnityEditor;
using UnityEngine;

namespace SmartGarden.Editor
{
    public static class LeafPhotoAssets
    {
        // Bake positions from imported V3 blades, avoiding readable meshes on Android.
        public static void Build()
        {
            const string folder = "Assets/_Project/Resources/LeafPhoto";
            Directory.CreateDirectory(folder);
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/PhotoLeaf.shader");
            var material = AssetDatabase.LoadAssetAtPath<Material>(folder + "/PhotoLeaf.mat");
            if (!material) { material = new Material(shader); AssetDatabase.CreateAsset(material, folder + "/PhotoLeaf.mat"); }
            foreach (bool low in new[] { false, true })
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Resources/Twins/PlantTwin" + (low ? "_LOD" : "") + ".prefab");
                var root = UnityEngine.Object.Instantiate(prefab);
                try
                {
                    var slots = new List<LeafPhotoSlot>();
                    foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var pivot = filter.GetComponentsInParent<Transform>().FirstOrDefault(t => t.name.StartsWith("Pivot_Branch_"));
                        if (!pivot) continue;
                        var mesh = filter.sharedMesh; var mats = filter.GetComponent<Renderer>().sharedMaterials;
                        var vertices = mesh.vertices;
                        for (int sub = 0; sub < mats.Length; sub++)
                        {
                            string name = mats[sub].name;
                            if (!name.Contains("Leaf") || name.Contains("Underside") || name.Contains("Midrib")) continue;
                            var tris = mesh.GetTriangles(sub); var parents = Enumerable.Range(0, vertices.Length).ToArray();
                            int Find(int x) { while (parents[x] != x) { parents[x] = parents[parents[x]]; x = parents[x]; } return x; }
                            var welded = new Dictionary<Vector3, int>();
                            foreach (int i in tris.Distinct())
                            { if (welded.TryGetValue(vertices[i], out int previous)) parents[Find(i)] = Find(previous); else welded.Add(vertices[i], i); }
                            for (int i = 0; i < tris.Length; i += 3) { parents[Find(tris[i + 1])] = Find(tris[i]); parents[Find(tris[i + 2])] = Find(tris[i]); }
                            foreach (var component in tris.Distinct().GroupBy(Find))
                            {
                                var points = component.Select(i => pivot.InverseTransformPoint(filter.transform.TransformPoint(vertices[i]))).Distinct().ToArray();
                                if (points.Length < 6) continue;
                                Vector3 a = points[0], b = a; float longest = 0;
                                foreach (var p in points) foreach (var q in points) if ((p - q).sqrMagnitude > longest) { longest = (p - q).sqrMagnitude; a = p; b = q; }
                                if (longest < .0004f) continue;
                                if (b.sqrMagnitude < a.sqrMagnitude) { var swap = a; a = b; b = swap; }
                                var axis = (b - a).normalized;
                                var normal = Vector3.ProjectOnPlane(Vector3.up, axis).normalized;
                                if (normal.sqrMagnitude < .1f) normal = Vector3.ProjectOnPlane(Vector3.forward, axis).normalized;
                                slots.Add(new LeafPhotoSlot { parent = pivot.name, origin = a, axis = axis, normal = normal, length = Mathf.Sqrt(longest) });
                            }
                        }
                    }
                    if (slots.Count < 20) throw new InvalidOperationException("V3 blade extraction produced insufficient slots: " + slots.Count);
                    File.WriteAllText(folder + "/" + (low ? "LOD" : "Dashboard") + ".json", JsonUtility.ToJson(new LeafPhotoLayout { slots = slots.ToArray() }, true));
                    Debug.Log("LEAF_PHOTO_LAYOUT " + (low ? "LOD" : "Dashboard") + " blades=" + slots.Count);
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            AssetDatabase.Refresh(); AssetDatabase.SaveAssets();
        }
    }
}
