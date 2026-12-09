using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmartGarden.Twin
{
    [Serializable]
    public struct TomatoFruitSlot
    {
        public Vector3 attachment;
        public Mesh mesh;
    }

    [DisallowMultipleComponent]
    public sealed class RealisticTomatoVisual : MonoBehaviour
    {
        [SerializeField] Transform growth;
        [SerializeField] Transform[] branches;
        [SerializeField] int leafletCount;
        [SerializeField] TomatoFruitSlot[] fruitSlots;
        [SerializeField] Material[] fruitSurfaces;
        readonly Dictionary<Texture2D, Texture2D> fitted = new Dictionary<Texture2D, Texture2D>();

        public Transform Growth => growth;
        public Transform[] Branches => branches;
        public int LeafletCount => leafletCount;
        public bool HasPhoto => fitted.Count != 0;
        internal TomatoFruitSlot[] FruitSlots => fruitSlots;
        internal Material[] FruitSurfaces => fruitSurfaces;

        public void Configure(Transform stem, Transform[] pivots, int blades, TomatoFruitSlot[] slots, Material[] surfaces)
        {
            growth = stem;
            branches = pivots;
            leafletCount = blades;
            fruitSlots = slots;
            fruitSurfaces = surfaces;
        }

        internal void ApplyPhoto(Texture2D photo)
        {
            ClearPhoto();
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            foreach (var material in renderer.sharedMaterials)
            {
                if (!material.HasProperty("_HasPhoto") || material.mainTexture is not Texture2D outline ||
                    fitted.ContainsKey(outline)) continue;
                fitted.Add(outline, LeafPhotoFit.ToOutline(photo, outline));
            }
        }

        internal void ClearPhoto()
        {
            foreach (var texture in fitted.Values) Destroy(texture);
            fitted.Clear();
        }

        internal void WriteLeafProperties(MaterialPropertyBlock block, Texture2D outline, Color tint, float fade, int lesions)
        {
            bool photographed = outline && fitted.TryGetValue(outline, out _);
            block.SetColor("_BaseColor", photographed ? Color.white : tint);
            block.SetFloat("_Grey", photographed ? 0 : fade);
            block.SetFloat("_Lesions", photographed ? 0 : lesions);
            block.SetFloat("_HasPhoto", photographed ? 1 : 0);
            if (photographed) block.SetTexture("_PhotoMap", fitted[outline]);
        }

        void OnDestroy() => ClearPhoto();
    }
}
