using System.Collections.Generic;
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
    }
    public sealed class AvailableDevice { [JsonProperty("id")] public string Id; }
    public sealed class ArchivedPlant { [JsonProperty("id")] public string Id; [JsonProperty("archived")] public bool Archived; }
    public interface IPlantManagementApi
    {
        Task<ApiResult<PlantSummary>> SavePlant(string id, PlantEdit value, CancellationToken ct);
        Task<ApiResult<ArchivedPlant>> ArchivePlant(string id, CancellationToken ct);
        Task<ApiResult<List<AvailableDevice>>> AvailableDevices(CancellationToken ct);
        Task<ApiResult<byte[]>> Marker(string id, bool pdf, CancellationToken ct);
    }
}
