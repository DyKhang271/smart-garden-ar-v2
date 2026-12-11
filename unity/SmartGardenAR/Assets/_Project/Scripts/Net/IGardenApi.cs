using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Data;

namespace SmartGarden.Net
{
    public sealed class ApiResult<T>
    {
        public T Value { get; private set; }
        public ApiError Error { get; private set; }
        public bool Ok => Error == null;
        public static ApiResult<T> Success(T value) => new ApiResult<T> { Value = value };
        public static ApiResult<T> Fail(string code, string message, int? retry = null) => new ApiResult<T> { Error = new ApiError { Code = code, Message = message, RetryAfter = retry } };
    }
    public interface IGardenApi : IDisposable
    {
        Task<ApiResult<List<PlantSummary>>> GetPlants(CancellationToken ct);
        Task<ApiResult<PlantSummary>> GetPlant(string id, CancellationToken ct);
        Task<ApiResult<Readings>> GetReadings(string id, DateTimeOffset from, DateTimeOffset to, string bucket, CancellationToken ct);
        Task<ApiResult<PumpAccepted>> RequestPump(string id, string action, int? duration, CancellationToken ct, PumpBinding expected = null);
        Task<ApiResult<CommandStatus>> GetPumpCommand(string id, CancellationToken ct);
        Task<ApiResult<Diagnosis>> Diagnose(string id, byte[] jpg, CancellationToken ct);
        Task<ApiResult<List<Diagnosis>>> GetDiagnoses(string id, CancellationToken ct);
        Task<ApiResult<Disease>> GetDisease(string label, CancellationToken ct);
        Task<ApiResult<List<Alert>>> GetAlerts(string id, CancellationToken ct);
        Task<ApiResult<HealthResponse>> CheckHealth(CancellationToken ct);
    }
}
