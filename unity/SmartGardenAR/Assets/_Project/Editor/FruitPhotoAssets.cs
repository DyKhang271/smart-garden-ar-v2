using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace SmartGarden.Editor
{
    public static class FruitPhotoAssets
    {
        public static void Build()
        {
            const string folder = "Assets/_Project/Resources/FruitPhoto";
            System.IO.Directory.CreateDirectory(folder);
            var source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/TomatoV3Preview/Parts/FruitCluster_00.obj");
            foreach (var filter in source.GetComponentsInChildren<MeshFilter>())
            {
                var materials = filter.GetComponent<Renderer>().sharedMaterials;
                for (int sub = 0; sub < materials.Length; sub++)
                {
                    if (!materials[sub].name.Contains("UnripeFruit")) continue;
                    var input = filter.sharedMesh; var triangles = input.GetTriangles(sub); var vertices = input.vertices;
                    // The V3 cluster has one unripe fruit surface. Preserve the actual supplied mesh.
                    var indices = triangles.Distinct().ToArray(); var map = indices.Select((v, i) => (v, i)).ToDictionary(p => p.v, p => p.i);
                    var bounds = new Bounds(vertices[indices[0]], Vector3.zero); foreach (var i in indices) bounds.Encapsulate(vertices[i]);
                    var mesh = new Mesh { name = "V3 measured fruit surface" };
                    float diameter = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                    mesh.vertices = indices.Select(i => (vertices[i] - bounds.center) / diameter).ToArray();
                    mesh.triangles = triangles.Select(i => map[i]).ToArray(); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                    string path = folder + "/V3Fruit.asset";
                    var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                    if (old) { EditorUtility.CopySerialized(mesh, old); UnityEngine.Object.DestroyImmediate(mesh); }
                    else AssetDatabase.CreateAsset(mesh, path);
                    foreach (var item in new[] { ("Red", "RipeFruit"), ("Yellow", "OrangeFruit"), ("Green", "UnripeFruit") })
                    {
                        var original = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/TomatoV3Preview/Materials/" + item.Item2 + ".mat");
                        var material = new Material(original) { name = "Observed " + item.Item1 };
                        material.SetColor("_BaseColor", item.Item1 == "Red" ? new Color(.86f, .065f, .025f) : item.Item1 == "Yellow" ? new Color(1, .65f, .04f) : new Color(.31f, .64f, .10f));
                        path = folder + "/" + item.Item1 + ".mat"; var previous = AssetDatabase.LoadAssetAtPath<Material>(path);
                        if (previous) { EditorUtility.CopySerialized(material, previous); UnityEngine.Object.DestroyImmediate(material); } else AssetDatabase.CreateAsset(material, path);
                    }
                    AssetDatabase.SaveAssets(); AssetDatabase.Refresh(); Debug.Log("FRUIT_V3_MESH vertices=" + indices.Length); return;
                }
            }
            throw new InvalidOperationException("Supplied V3 fruit surface missing");
        }
    }
}
