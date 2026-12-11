using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace SmartGarden.Twin
{
    [Serializable] public sealed class FruitMark
    {
        public float x, y, radius, width, height, confidence;
        public int modelClass = -1;
        public int color; // 0 red, 1 yellow, 2 green: observed colour, not a biological ripeness measurement.
        public bool small, automatic;
    }
    [Serializable] public sealed class FruitPhotoSnapshot
    {
        public int version = 1;
        public string plantId, capturedUtc, png, method = FruitPhotoDetector.ModelId, inferenceBackend, fallbackReason;
        public List<FruitMark> marks = new List<FruitMark>();
        public string Summary => $"{marks.Count} quả trong ảnh · đỏ {marks.Count(m => m.color == 0)} · vàng {marks.Count(m => m.color == 1)} · xanh {marks.Count(m => m.color == 2)} · nhỏ {marks.Count(m => m.small)}";
    }
    public static class FruitPhotoStore
    {
        public const int MaxMarks = 512;
        public static event Action<string, string> Changed;
        static readonly Dictionary<string, (string Summary, int? Count)> summaries = new Dictionary<string, (string, int?)>();
        public static string Summary(string id, string garden = null) => Stats(id, garden).Summary;
        public static int? Count(string id, string garden = null) => Stats(id, garden).Count;

        static (string Summary, int? Count) Stats(string id, string garden)
        {
            var path = PathFor(id, garden);
            if (!summaries.TryGetValue(path, out var stats))
            {
                try
                {
                    var saved = Load(id, garden);
                    stats = (saved?.Summary, saved?.marks.Count);
                }
                catch { stats = (null, null); }
                summaries[path] = stats;
            }
            return stats;
        }
        public static string PathFor(string id, string garden = null) => GardenPhotoPath.For("fruit-photos-v1", id, ".json", garden);
        public static FruitPhotoSnapshot Load(string id, string garden = null)
        {
            var path = PathFor(id, garden); if (!File.Exists(path)) return null;
            if (new FileInfo(path).Length > 4 * 1024 * 1024) throw new IOException("Fruit snapshot exceeds local limit");
            var result = JsonUtility.FromJson<FruitPhotoSnapshot>(File.ReadAllText(path)); Validate(result, id); return result;
        }
        public static void Validate(FruitPhotoSnapshot value, string id)
        {
            if (value == null || value.version != 1 || value.plantId != id || !DateTimeOffset.TryParse(value.capturedUtc, out _) || value.marks == null || value.marks.Count > MaxMarks)
                throw new IOException("Invalid fruit snapshot");
            foreach (var m in value.marks)
                if (m == null || !Finite(m.x) || !Finite(m.y) || !Finite(m.radius) || !Finite(m.width) || !Finite(m.height) || !Finite(m.confidence) || m.x < 0 || m.x > 1 || m.y < 0 || m.y > 1 || m.radius <= 0 || m.radius > .5f || m.width < 0 || m.width > 1 || m.height < 0 || m.height > 1 || m.confidence < 0 || m.confidence > 1 || m.modelClass < -1 || m.modelClass > 5 || m.color < 0 || m.color > 2 || m.small != (m.color == 2))
                    throw new IOException("Invalid fruit marker");
            var bytes = Convert.FromBase64String(value.png ?? "");
            var signature = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
            if (bytes.Length < 33 || bytes.Length > 3 * 1024 * 1024 || !signature.SequenceEqual(bytes.Take(8)) || bytes[12] != 73 || bytes[13] != 72 || bytes[14] != 68 || bytes[15] != 82) throw new IOException("Invalid fruit image");
            int Dimension(int offset) => (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
            if (Dimension(16) < 8 || Dimension(16) > 1024 || Dimension(20) < 8 || Dimension(20) > 1024) throw new IOException("Invalid fruit image dimensions");
        }
        static bool Finite(float n) => !float.IsNaN(n) && !float.IsInfinity(n);
        public static void Save(FruitPhotoSnapshot value, string garden = null)
        {
            var path = PathFor(value?.plantId, garden); Validate(value, value.plantId);
            string json = JsonUtility.ToJson(value);
            if (Encoding.UTF8.GetByteCount(json) > 4 * 1024 * 1024) throw new IOException("Fruit snapshot exceeds local limit");
            Directory.CreateDirectory(Path.GetDirectoryName(path)); var temp = path + ".tmp";
            try { File.WriteAllText(temp, json); if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            summaries[path] = (value.Summary, value.marks.Count); Changed?.Invoke(value.plantId, garden);
        }
        public static void Delete(string id, string garden = null) { var path = PathFor(id, garden); if (File.Exists(path)) File.Delete(path); summaries.Remove(path); Changed?.Invoke(id, garden); }
        public static Texture2D Image(FruitPhotoSnapshot snapshot)
        {
            Validate(snapshot, snapshot.plantId);
            Texture2D texture = null;
            try
            {
                texture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!texture.LoadImage(Convert.FromBase64String(snapshot.png))) throw new IOException("Invalid fruit PNG");
                var result = texture; texture = null; return result;
            }
            finally { if (texture) UnityEngine.Object.Destroy(texture); }
        }
    }
}
