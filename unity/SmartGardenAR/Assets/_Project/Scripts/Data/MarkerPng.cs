using System;
using UnityEngine;

namespace SmartGarden.Data
{
    internal static class MarkerPng
    {
        static readonly byte[] signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

        public static bool IsMigratedSeed(string markerId) => markerId == "pot-01" || markerId == "pot-02";

        // Read the issued PNG exactly, including print dimensions. Unity's
        // texture importer is used for previews and can re-encode the file.
        public static byte[] SeedBytes(string markerId) => IsMigratedSeed(markerId)
            ? Resources.Load<TextAsset>("Markers/Issued/" + markerId)?.bytes
            : null;

        public static bool HasSignature(byte[] bytes) => bytes != null && bytes.Length >= 33 &&
            bytes.AsSpan(0, signature.Length).SequenceEqual(signature);

        public static Texture2D Decode(byte[] bytes)
        {
            if (!HasSignature(bytes)) return null;
            var texture = new Texture2D(2, 2, TextureFormat.RGB24, false) { filterMode = FilterMode.Point };
            if (texture.LoadImage(bytes) && texture.width == texture.height && texture.width > 1) return texture;
            UnityEngine.Object.Destroy(texture);
            return null;
        }

        public static bool IsUsable(byte[] bytes)
        {
            var texture = Decode(bytes);
            if (!texture) return false;
            UnityEngine.Object.Destroy(texture);
            return true;
        }
    }
}
