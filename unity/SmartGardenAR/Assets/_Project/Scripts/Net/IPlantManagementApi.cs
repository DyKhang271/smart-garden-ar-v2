using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using SmartGarden.Data;

namespace SmartGarden.Net
{
    public sealed class PlantEdit
    {
        [JsonProperty("name")] public string Name;
        [JsonProperty("device_id")] public string DeviceId;
        [JsonProperty("map")] public MapPosition Map = new MapPosition { X = .5f, Y = .5f };
        [JsonProperty("request_id", NullValueHandling = NullValueHandling.Ignore)] public string RequestId;
        [JsonIgnore] public PlantSummary Original;
    }
    public sealed class AvailableDevice
    {
        // The unsuffixed ID remains channel 1 for every existing board.
        internal static readonly Regex ChannelId = new Regex(@"\Aesp32-([0-9]{2,})(?:-ch([23]))?\z");
        [JsonProperty("id")] public string Id;
        [JsonIgnore] public float? Soil;
        [JsonIgnore] public int? SoilRaw;
        [JsonIgnore] public string DisplayName
        {
            get
            {
                var match = ChannelId.Match(Id ?? "");
                if (!match.Success) return Id ?? "";
                string channel = match.Groups[2].Success ? match.Groups[2].Value : "1";
                return $"ESP32 {match.Groups[1].Value} · Kênh {channel}";
            }
        }
    }
    public sealed class ArchivedPlant { [JsonProperty("id")] public string Id; [JsonProperty("archived")] public bool Archived; }
    public interface IPlantManagementApi
    {
        Task<ApiResult<PlantSummary>> SavePlant(string id, PlantEdit value, CancellationToken ct);
        Task<ApiResult<ArchivedPlant>> ArchivePlant(string id, CancellationToken ct);
        Task<ApiResult<List<AvailableDevice>>> AvailableDevices(CancellationToken ct);
        Task<ApiResult<byte[]>> Marker(string id, bool pdf, CancellationToken ct);
    }
}
