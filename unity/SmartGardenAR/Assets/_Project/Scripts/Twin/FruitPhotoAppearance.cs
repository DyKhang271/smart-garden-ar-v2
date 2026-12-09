using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmartGarden.Twin
{
    [DisallowMultipleComponent] public sealed class FruitPhotoAppearance : MonoBehaviour
    {
        string plantId, garden;
        Renderer[] decorative;
        bool initialized;
        GameObject measured;
        Mesh combined;
        public FruitPhotoSnapshot Snapshot { get; private set; }
        public bool Measured => Snapshot != null;
        public int RenderedCount { get; private set; }
        public string DisplaySummary => Snapshot == null ? null :
            RenderedCount < Snapshot.marks.Count ? Snapshot.Summary + $" · 3D {RenderedCount} quả" : Snapshot.Summary;
        void Awake() => EnsureInitialized();
        void EnsureInitialized()
        {
            if (initialized) return; initialized = true;
            decorative = GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterials.Any(m => m && (m.name.Contains("Fruit") || m.name.Contains("Calyx"))) && !r.name.Contains("Measured")).ToArray();
            foreach (var renderer in decorative) renderer.enabled = false;
            FruitPhotoStore.Changed += Changed;
        }
        public void Bind(string id, string photoNamespace = null) { EnsureInitialized(); plantId = id; garden = photoNamespace; Refresh(); }
        void Changed(string id, string source) { if (id == plantId && source == garden) Refresh(); }
        void Clear()
        {
            if (measured) { measured.SetActive(false); Destroy(measured); } measured = null;
            if (combined) Destroy(combined); combined = null; RenderedCount = 0;
        }
        void Refresh()
        {
            Clear(); Snapshot = null;
            if (!string.IsNullOrEmpty(plantId)) try { Snapshot = FruitPhotoStore.Load(plantId, garden); }
                catch (Exception e) { Debug.LogWarning("Fruit snapshot unavailable: " + e.GetType().Name); }
            // No measured fruit is invented for an unknown or growing plant.
            foreach (var r in decorative) if (r) r.enabled = false;
            if (Snapshot == null || Snapshot.marks.Count == 0) return;
            var model = GetComponentInChildren<RealisticTomatoVisual>();
            if (model && model.FruitSlots?.Length > 0) BuildAuthoredClusters(model);
            else BuildLegacyFruit();
        }

        void BuildAuthoredClusters(RealisticTomatoVisual model)
        {
            var slots = model.FruitSlots;
            int displayCount = Mathf.Min(Snapshot.marks.Count, slots.Length);
            var colors = VisibleColors(Snapshot.marks, displayCount);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uv = new List<Vector2>();
            var triangles = new[] { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
            for (int i = 0; i < displayCount; i++)
            {
                var slot = slots[i];
                var source = slot.mesh;
                int color = colors[i], start = vertices.Count;
                float scale = color == 2 ? .72f : color == 1 ? .89f : 1;
                foreach (var point in source.vertices) vertices.Add(slot.attachment + point * scale);
                normals.AddRange(source.normals);
                uv.AddRange(source.uv);
                foreach (int index in source.GetTriangles(0)) triangles[3].Add(start + index);
                foreach (int index in source.GetTriangles(1)) triangles[color].Add(start + index);
            }
            RenderedCount = displayCount;
            ShowMesh(vertices, normals, uv, triangles, model.FruitSurfaces, model.Growth, Vector3.zero);
        }

        static int[] VisibleColors(List<FruitMark> marks, int count)
        {
            if (count == marks.Count) return marks.OrderBy(m => m.y).ThenBy(m => m.x).Select(m => m.color).ToArray();
            // For a larger photo, choose a proportional sample of the
            // saved colors. The UI still reports the exact source counts.
            var totals = new int[3];
            foreach (var mark in marks) totals[mark.color]++;
            var displayed = new int[3];
            var result = new int[count];
            for (int i = 0; i < count; i++)
            {
                int best = 0;
                for (int color = 1; color < totals.Length; color++)
                    if (totals[color] * (i + 1) - displayed[color] * marks.Count >
                        totals[best] * (i + 1) - displayed[best] * marks.Count) best = color;
                result[i] = best;
                displayed[best]++;
            }
            return result;
        }

        void BuildLegacyFruit()
        {
            var source = Resources.Load<Mesh>("FruitPhoto/V3Fruit");
            if (!source) { Debug.LogError("V3 fruit resource missing; saved count remains available"); return; }
            var vertices = new List<Vector3>(); var normals = new List<Vector3>(); var triangles = new[] { new List<int>(), new List<int>(), new List<int>() };
            var input = source.vertices; var normal = source.normals; var inputTriangles = source.triangles;
            for (int i = 0; i < Snapshot.marks.Count; i++)
            {
                var mark = Snapshot.marks[i];
                float diameter = mark.color == 2 || mark.small ? .037f : mark.color == 1 ? .058f : .078f;
                if (Snapshot.marks.Count > 50) diameter *= Mathf.Pow(50f / Snapshot.marks.Count, 1f / 3);
                var position = FallbackPosition(i);
                int offset = vertices.Count;
                for (int v = 0; v < input.Length; v++) { vertices.Add(position + input[v] * diameter); normals.Add(normal[v]); }
                triangles[mark.color].AddRange(inputTriangles.Select(t => t + offset)); RenderedCount++;
            }
            var stem = GetComponent<PlantTwinController>()?.GrowthRoot ?? transform;
            var surfaces = new[] { Resources.Load<Material>("FruitPhoto/Red"), Resources.Load<Material>("FruitPhoto/Yellow"), Resources.Load<Material>("FruitPhoto/Green") };
            ShowMesh(vertices, normals, null, triangles, surfaces, stem, stem == transform ? Vector3.zero : -stem.localPosition);
        }

        void ShowMesh(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uv, List<int>[] triangles,
            Material[] surfaces, Transform stem, Vector3 offset)
        {
            combined = new Mesh { name = "Measured fruits " + RenderedCount,
                indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            combined.SetVertices(vertices);
            combined.SetNormals(normals);
            if (uv != null) combined.SetUVs(0, uv);
            combined.subMeshCount = triangles.Length;
            for (int sub = 0; sub < triangles.Length; sub++) combined.SetTriangles(triangles[sub], sub, false);
            combined.RecalculateBounds();
            measured = new GameObject("Measured fruits", typeof(MeshFilter), typeof(MeshRenderer));
            measured.transform.SetParent(stem, false);
            measured.transform.localPosition = offset;
            measured.layer = gameObject.layer;
            measured.GetComponent<MeshFilter>().sharedMesh = combined;
            var renderer = measured.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = surfaces;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }
        static Vector3 FallbackPosition(int index)
        {
            float angle = index * 2.399963f, level = (index % 13) / 12f;
            float orbit = .17f + .08f * Mathf.Sin(level * Mathf.PI);
            return new Vector3(Mathf.Cos(angle) * orbit, .44f + level * .43f, Mathf.Sin(angle) * orbit);
        }
        void OnDestroy() { FruitPhotoStore.Changed -= Changed; Clear(); }
    }
}
