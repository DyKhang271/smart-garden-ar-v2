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
        Texture2D fitted;
        readonly List<(MeshFilter filter, Mesh original, Mesh copy)> shaped = new();

        public Transform Growth => growth;
        public Transform[] Branches => branches;
        public int LeafletCount => leafletCount;
        public bool HasPhoto => fitted != null;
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
            var fit = new LeafPhotoFit(photo);
            fitted = fit.ToAtlas();
            if (fit.FullFrame) return;
            foreach (var branch in branches)
            {
                var filter = branch.GetComponent<MeshFilter>();
                var copy = Instantiate(filter.sharedMesh);
                shaped.Add((filter, filter.sharedMesh, copy));
                fit.Shape(copy, .025f - branch.localPosition.y);
                filter.sharedMesh = copy;
            }
        }

        internal void ClearPhoto()
        {
            foreach (var (filter, original, copy) in shaped)
            {
                if (filter && filter.sharedMesh == copy) filter.sharedMesh = original;
                if (copy) Destroy(copy);
            }
            shaped.Clear();
            if (fitted) Destroy(fitted);
            fitted = null;
        }

        internal void WriteLeafProperties(MaterialPropertyBlock block, Texture2D outline, Color tint, float fade, int lesions)
        {
            bool photographed = outline && fitted;
            block.SetColor("_BaseColor", photographed ? Color.white : tint);
            block.SetFloat("_Grey", photographed ? 0 : fade);
            block.SetFloat("_Lesions", photographed ? 0 : lesions);
            block.SetFloat("_HasPhoto", photographed ? 1 : 0);
            block.SetFloat("_PhotoOutline", photographed && shaped.Count > 0 ? 1 : 0);
            if (photographed) block.SetTexture("_PhotoMap", fitted);
        }

        void OnDestroy() => ClearPhoto();
    }
}
