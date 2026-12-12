using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace SmartGarden.Twin
{
    [Serializable] public sealed class LeafPhotoLayout { public LeafPhotoSlot[] slots; }
    [Serializable] public sealed class LeafPhotoSlot { public string parent; public Vector3 origin, axis, normal; public float length; }

    // Each instance owns its texture/material/mesh. V3 stem/pot/branches remain intact.
    public sealed class LeafPhotoAppearance : MonoBehaviour
    {
        readonly Dictionary<Renderer, Material[]> originals = new Dictionary<Renderer, Material[]>();
        readonly List<GameObject> leaves = new List<GameObject>();
        Texture2D texture; Material material, hidden; Mesh mesh;
        RealisticTomatoVisual realistic;
        string plantId, garden;
        public event Action AppearanceChanged;
        public bool Active => realistic ? realistic.HasPhoto : texture != null;
        public int LeafCount => realistic ? (Active ? realistic.LeafletCount : 0) : leaves.Count;
        void Awake()
        {
            realistic = GetComponentInChildren<RealisticTomatoVisual>();
            LeafPhotoStore.Changed += Changed;
        }
        public void Bind(string id, string photoNamespace = null)
        {
            if (id == plantId && garden == photoNamespace) return;
            plantId = id; garden = photoNamespace; Reload();
        }
        void Changed(string id, string source) { if (id == plantId && source == garden) Reload(); }
        public void Reload()
        {
            try { ReloadCore(); }
            catch (Exception e) { Clear(); Debug.LogWarning("Leaf appearance unavailable: " + e.GetType().Name); }
            finally { AppearanceChanged?.Invoke(); }
        }
        void ReloadCore()
        {
            Clear(); if (string.IsNullOrEmpty(plantId)) return;
            try { texture = LeafPhotoStore.Load(plantId, garden); }
            catch (Exception e) { Debug.LogWarning("Saved leaf unavailable: " + e.GetType().Name); return; }
            if (!texture) return;
            if (realistic)
            {
                realistic.ApplyPhoto(texture);
                return;
            }
            var template = Resources.Load<Material>("LeafPhoto/PhotoLeaf");
            var layout = Resources.Load<TextAsset>("LeafPhoto/" + (GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("Pivot_Branch_")) > 11 ? "Dashboard" : "LOD"));
            if (!template || !layout) { Clear(); return; }
            var slots = JsonUtility.FromJson<LeafPhotoLayout>(layout.text)?.slots;
            var parents = GetComponentsInChildren<Transform>(true);
            if (slots == null || slots.Length < 20 || slots.Any(s => s == null || s.length <= 0 || s.length > 1 || s.axis.sqrMagnitude < .9f || s.normal.sqrMagnitude < .9f || !parents.Any(t => t.name == s.parent)))
                throw new InvalidOperationException("Invalid V3 leaf layout");
            material = new Material(template) { name = "Photo leaf instance" }; material.SetTexture("_BaseMap", texture);
            hidden = new Material(template) { name = "Photo leaf hidden instance" }; hidden.SetFloat("_Visible", 0);
            var fit = new LeafPhotoFit(texture);
            mesh = CreateMesh(fit.Aspect);
            foreach (var slot in slots)
            {
                var parent = GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == slot.parent);
                if (!parent) continue;
                var go = new GameObject("Photographed leaf", typeof(MeshFilter), typeof(MeshRenderer));
                go.layer = parent.gameObject.layer; go.transform.SetParent(parent, false);
                go.transform.localPosition = slot.origin;
                go.transform.localRotation = Quaternion.LookRotation(slot.normal, slot.axis);
                go.transform.localScale = Vector3.one * (slot.length * fit.Scale);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
                leaves.Add(go);
            }
            // Commit only after every attachment has been built successfully.
            foreach (var r in GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = r.sharedMaterials;
                if (leaves.Any(go => go.GetComponent<Renderer>() == r) || !materials.Any(IsBlade)) continue;
                originals.Add(r, materials);
                r.sharedMaterials = materials.Select(m => IsBlade(m) ? hidden : m).ToArray();
            }
        }
        static bool IsBlade(Material m) => m && (m.name.Contains("Leaf") || m.name.Contains("Vein"));
        public static Mesh CreateMesh(float aspect)
        {
            const int rows = 12, cols = 6;
            var vertices = new Vector3[(rows + 1) * (cols + 1)]; var uv = new Vector2[vertices.Length];
            var triangles = new List<int>();
            for (int y = 0; y <= rows; y++) for (int x = 0; x <= cols; x++)
            {
                float u = (float)x / cols, v = (float)y / rows;
                int i = y * (cols + 1) + x;
                vertices[i] = new Vector3((u - .5f) * aspect, v, .10f * Mathf.Sin(v * Mathf.PI) + .07f * Mathf.Pow((u - .5f) * 2, 2)); uv[i] = new Vector2(u, v);
                if (x < cols && y < rows) { int j = i + cols + 1; triangles.AddRange(new[] { i, j, i + 1, i + 1, j, j + 1 }); }
            }
            var result = new Mesh { name = "Curved photographic blade" }; result.vertices = vertices; result.uv = uv; result.triangles = triangles.ToArray(); result.RecalculateNormals(); result.RecalculateBounds(); return result;
        }
        void Clear()
        {
            if (realistic) realistic.ClearPhoto();
            foreach (var pair in originals) if (pair.Key) pair.Key.sharedMaterials = pair.Value;
            originals.Clear(); foreach (var go in leaves) if (go) { go.SetActive(false); Destroy(go); } leaves.Clear();
            if (mesh) Destroy(mesh); if (material) Destroy(material); if (hidden) Destroy(hidden); if (texture) Destroy(texture);
            mesh = null; material = hidden = null; texture = null;
        }
        void OnDestroy() { LeafPhotoStore.Changed -= Changed; Clear(); }
    }
}
