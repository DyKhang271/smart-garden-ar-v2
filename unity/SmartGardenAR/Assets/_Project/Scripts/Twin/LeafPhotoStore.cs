using System;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace SmartGarden.Twin
{
    static class GardenPhotoPath
    {
        const string LegacyOwner = "sg.v2.legacy-photo-garden";

        public static void AssignLegacyOwner(string garden)
        {
            if (PlayerPrefs.HasKey(LegacyOwner)) return;
            foreach (var id in new[] { "plant-01", "plant-02" })
            {
                if (!LeafPhotoStore.Has(id) && !File.Exists(FruitPhotoStore.PathFor(id))) continue;
                // Old releases stored no source identity. Keep these files with the source
                // already selected at startup, and never give another source access to them.
                PlayerPrefs.SetString(LegacyOwner, garden);
                PlayerPrefs.Save();
                return;
            }
        }

        public static string For(string directory, string id, string extension, string garden)
        {
            if (id == null || !Regex.IsMatch(id, @"\Aplant-[0-9]{2,}\z")) throw new ArgumentException("Invalid plant ID");
            if (garden != null && garden != "mock" && !Regex.IsMatch(garden, @"\A[A-F0-9]{24}\z")) throw new ArgumentException("Invalid garden namespace");
            var root = Path.Combine(Application.persistentDataPath, directory);
            bool ownsLegacyPath = (id == "plant-01" || id == "plant-02") && garden == PlayerPrefs.GetString(LegacyOwner);
            if (garden != null && !ownsLegacyPath) root = Path.Combine(root, garden);
            return Path.Combine(root, id + extension);
        }
    }
    public static class LeafPhotoStore
    {
        public static event Action<string, string> Changed;
        static string PathFor(string id, string garden) => GardenPhotoPath.For("leaf-photos-v1", id, ".png", garden);
        public static bool Has(string id, string garden = null) => File.Exists(PathFor(id, garden));
        public static Texture2D Load(string id, string garden = null)
        {
            var path = PathFor(id, garden); if (!File.Exists(path)) return null;
            var file = new FileInfo(path); if (file.Length > 5 * 1024 * 1024) throw new IOException("Leaf photo exceeds local limit");
            var bytes = File.ReadAllBytes(path);
            int Dimension(int offset) => (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
            var signature = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
            if (bytes.Length < 33) throw new IOException("Invalid saved leaf photo");
            for (int i = 0; i < signature.Length; i++) if (bytes[i] != signature[i]) throw new IOException("Invalid PNG signature");
            if (bytes[12] != 73 || bytes[13] != 72 || bytes[14] != 68 || bytes[15] != 82 || Dimension(16) < 8 || Dimension(16) > 1024 || Dimension(20) < 8 || Dimension(20) > 1024)
                throw new IOException("Invalid PNG dimensions");
            Texture2D texture = null;
            try
            {
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false) { name = "Leaf photo " + id, wrapMode = TextureWrapMode.Clamp };
                if (!texture.LoadImage(bytes)) throw new IOException("Invalid saved leaf photo");
                var loaded = texture; texture = null; return loaded;
            }
            finally { if (texture) UnityEngine.Object.Destroy(texture); }
        }
        public static void Save(string id, Texture2D cutout, string garden = null)
        {
            if (!cutout || cutout.width > 1024 || cutout.height > 1024) throw new ArgumentException("Invalid cutout");
            var path = PathFor(id, garden); Directory.CreateDirectory(Path.GetDirectoryName(path));
            var temp = path + ".tmp";
            try
            {
                File.WriteAllBytes(temp, cutout.EncodeToPNG());
                // Rename on the same filesystem. A failed write/replace preserves the prior photo.
                if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            Changed?.Invoke(id, garden);
        }
        public static void Delete(string id, string garden = null)
        {
            var path = PathFor(id, garden); if (File.Exists(path)) File.Delete(path);
            Changed?.Invoke(id, garden);
        }
    }
}
