using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Data;
using UnityEngine;

namespace SmartGarden.Net
{
    public sealed partial class MockGardenApi : IPlantManagementApi
    {
        sealed class Profiles
        {
            public int Next = 3;
            public List<PlantSummary> Plants;
            public Dictionary<string, string> Requests = new Dictionary<string, string>();
            public HashSet<string> MonochromeMarkers = new HashSet<string>();
        }
        Profiles profiles;
        string profilePath;
        void LoadProfiles(string path)
        {
            profilePath = Path.GetFullPath(path ?? Path.Combine(Application.persistentDataPath, "mock-garden-v1.json"));
            try { profiles = Json.Read<Profiles>(File.ReadAllText(profilePath)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is Newtonsoft.Json.JsonException) { }
            if (profiles?.Plants == null) profiles = new Profiles { Plants = plants };
            else { plants.Clear(); plants.AddRange(profiles.Plants); profiles.Plants = plants; }
        }
        Profiles CopyProfiles() => new Profiles
        {
            Next = profiles.Next, Plants = new List<PlantSummary>(plants),
            Requests = new Dictionary<string, string>(profiles.Requests), MonochromeMarkers = new HashSet<string>(profiles.MonochromeMarkers)
        };
        bool CommitProfiles(Profiles proposed)
        {
            string temporary = profilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(profilePath));
                File.WriteAllText(temporary, Json.Write(proposed));
                if (File.Exists(profilePath)) File.Replace(temporary, profilePath, null);
                else File.Move(temporary, profilePath);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
            finally
            {
                try { File.Delete(temporary); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
            plants.Clear(); plants.AddRange(proposed.Plants); proposed.Plants = plants; profiles = proposed;
            return true;
        }
        bool PumpNotStopped(PlantSummary p) => p.Latest?.PumpOn == true || pump.Commands.Any(c => c.PlantId == p.Id &&
            (c.Status == "sent" || c.Status == "accepted" || c.Status == "timeout"));
        public Task<ApiResult<PlantSummary>> SavePlant(string id, PlantEdit value, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var name = value.Name?.Trim();
            if (string.IsNullOrWhiteSpace(name) || name.Length > 80 || name.Any(char.IsControl))
                return Task.FromResult(ApiResult<PlantSummary>.Fail("VALIDATION", "Tên cây cần từ 1 đến 80 ký tự."));
            if (id == null && string.IsNullOrWhiteSpace(value.RequestId))
                return Task.FromResult(ApiResult<PlantSummary>.Fail("VALIDATION", "Hãy mở lại form thêm cây."));
            if (id == null && profiles.Requests.TryGetValue(value.RequestId, out var previous))
            {
                var existing = plants.Find(p => p.Id == previous);
                return existing == null ? Task.FromResult(ApiResult<PlantSummary>.Fail("PLANT_ARCHIVED", "Cây đã được xóa. Hãy mở form thêm mới.")) : Done(Json.Clone(existing), ct);
            }
            var plant = id == null ? null : plants.Find(p => p.Id == id);
            if (id != null && plant == null) return Task.FromResult(ApiResult<PlantSummary>.Fail("PLANT_NOT_FOUND", "Cây đã được xóa."));
            if (value.DeviceId != null && value.DeviceId != plant?.DeviceId)
                return Task.FromResult(ApiResult<PlantSummary>.Fail("DEVICE_UNKNOWN", "Chế độ mẫu không đăng ký cảm biến thật."));
            if (plant != null && plant.DeviceId != value.DeviceId && PumpNotStopped(plant))
                return Task.FromResult(ApiResult<PlantSummary>.Fail("PUMP_NOT_STOPPED", "Hãy dừng bơm và chờ xác nhận rồi đổi cảm biến."));
            var proposed = CopyProfiles();
            if (plant == null)
            {
                var number = proposed.Next++;
                plant = new PlantSummary { Id = "plant-" + number.ToString("00"), MarkerId = "pot-" + number.ToString("00"), Species = "tomato", Health = new Health { State = "unknown", Components = new HealthComponents() } };
                proposed.Plants.Add(plant); proposed.Requests[value.RequestId] = plant.Id;
                proposed.MonochromeMarkers.Add(plant.MarkerId);
            }
            else
            {
                int index = proposed.Plants.IndexOf(plant);
                plant = Json.Clone(plant); proposed.Plants[index] = plant;
            }
            plant.Name = name; plant.Map = Json.Clone(value.Map);
            if (plant.DeviceId != value.DeviceId) { plant.DeviceId = value.DeviceId; plant.DeviceBoundAt = DateTimeOffset.UtcNow; plant.Latest = null; plant.DeviceOnline = false; plant.Health = new Health { State = "unknown", Components = new HealthComponents() }; }
            if (!CommitProfiles(proposed)) return Task.FromResult(ApiResult<PlantSummary>.Fail("LOCAL_STORAGE", "Không lưu được vườn mẫu trên máy. Hãy thử lại."));
            return Done(Json.Clone(plant), ct);
        }
        public Task<ApiResult<ArchivedPlant>> ArchivePlant(string id, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested(); var p = plants.Find(v => v.Id == id);
            if (p != null && PumpNotStopped(p))
                return Task.FromResult(ApiResult<ArchivedPlant>.Fail("PUMP_NOT_STOPPED", "Hãy dừng bơm và chờ xác nhận rồi xóa cây."));
            if (p != null)
            {
                var proposed = CopyProfiles(); proposed.Plants.Remove(p);
                if (!CommitProfiles(proposed)) return Task.FromResult(ApiResult<ArchivedPlant>.Fail("LOCAL_STORAGE", "Không lưu được vườn mẫu trên máy. Hãy thử xóa lại."));
            }
            return Done(new ArchivedPlant { Id = id, Archived = true }, ct);
        }
        public Task<ApiResult<List<AvailableDevice>>> AvailableDevices(CancellationToken ct) => Done(new List<AvailableDevice>(), ct);
        public Task<ApiResult<byte[]>> Marker(string id, bool pdf, CancellationToken ct)
        {
            var p = plants.Find(v => v.Id == id);
            if (p == null) return Task.FromResult(ApiResult<byte[]>.Fail("PLANT_NOT_FOUND", "Cây đã được xóa."));
            if (pdf) return Task.FromResult(ApiResult<byte[]>.Fail("MOCK_PNG", "Chế độ mẫu xuất PNG. PDF có tên cây khả dụng khi kết nối máy chủ."));
            var original = Resources.Load<Texture2D>("Markers/" + p.MarkerId);
            if (original) return Done(original.EncodeToPNG(), ct);
            var image = MockMarker(p.MarkerId, profiles.MonochromeMarkers.Contains(p.MarkerId));
            var bytes = image.EncodeToPNG(); UnityEngine.Object.Destroy(image); return Done(bytes, ct);
        }
        public static Texture2D MockMarker(string marker, bool monochrome = false)
        {
            // Mock-only texture, separated cache and clearly labeled in the UI.
            using var hash = System.Security.Cryptography.SHA256.Create();
            var seed = hash.ComputeHash(System.Text.Encoding.UTF8.GetBytes((monochrome ? "mock-v2:" : "mock-v1:") + marker));
            var random = new System.Random(BitConverter.ToInt32(seed, 0)); const int edge = 512;
            if (monochrome) return MonochromeMockMarker(random, edge);
            var pixels = Enumerable.Repeat(new Color32(247, 242, 220, 255), edge * edge).ToArray();
            for (int shape = 0; shape < 240; shape++)
            {
                int cx = random.Next(edge), cy = random.Next(edge), radius = random.Next(6, 75);
                var color = new Color32((byte)random.Next(10, 180), (byte)random.Next(15, 140), (byte)random.Next(10, 155), 255);
                for (int y = Math.Max(0, cy-radius); y < Math.Min(edge, cy+radius); y++)
                for (int x = Math.Max(0, cx-radius); x < Math.Min(edge, cx+radius); x++)
                    if ((x-cx)*(x-cx)+(y-cy)*(y-cy) < radius*radius && x-cx < (y-cy)*.7f+radius/2) pixels[y*edge+x] = color;
            }
            var texture = new Texture2D(edge, edge, TextureFormat.RGB24, false); texture.SetPixels32(pixels); texture.Apply(); return texture;
        }
        static Texture2D MonochromeMockMarker(System.Random random, int edge)
        {
            var white = new Color32(255, 255, 255, 255); var black = new Color32(0, 0, 0, 255);
            var pixels = Enumerable.Repeat(white, edge * edge).ToArray();
            for (int row = 0; row < 7; row++)
            for (int col = 0; col < 7; col++)
            {
                int cx = 46 + 70 * col + random.Next(-10, 11), cy = 46 + 70 * row + random.Next(-10, 11);
                int radius = random.Next(10, 31), form = random.Next(4), direction = random.Next(2) == 0 ? 1 : -1;
                for (int y = cy - radius; y <= cy + radius; y++)
                for (int x = cx - radius; x <= cx + radius; x++)
                {
                    int dx = (x - cx) * direction, dy = y - cy;
                    bool ink = form switch
                    {
                        0 => dx < dy / 2 + radius / 3 && dy > -radius / 2,
                        1 => dx < -radius / 3 || dy < -radius / 3,
                        2 => Math.Abs(dx) + Math.Abs(dy) < radius && (dx < radius / 4 || dy > 0),
                        _ => dx * dx + dy * dy < radius * radius && (dx < 0 || dy < 0)
                    };
                    if (ink) pixels[y * edge + x] = black;
                }
            }
            var texture = new Texture2D(edge, edge, TextureFormat.RGB24, false);
            texture.SetPixels32(pixels); texture.Apply(); return texture;
        }
    }
}
