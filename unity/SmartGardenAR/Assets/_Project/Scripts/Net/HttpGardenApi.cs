using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Data;
using UnityEngine.Networking;

namespace SmartGarden.Net
{
    public sealed class HttpGardenApi : IGardenApi
    {
        readonly string root, key;
        readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        public HttpGardenApi(string url, string apiKey) { root = url.TrimEnd('/'); key = apiKey; }
        public Task<ApiResult<List<PlantSummary>>> GetPlants(CancellationToken ct) => Get<List<PlantSummary>>("/plants", ct);
        public Task<ApiResult<PlantSummary>> GetPlant(string id, CancellationToken ct) => Get<PlantSummary>("/plants/" + Esc(id), ct);
        public Task<ApiResult<Readings>> GetReadings(string id, DateTimeOffset from, DateTimeOffset to, string bucket, CancellationToken ct) =>
            Get<Readings>($"/plants/{Esc(id)}/readings?from={Esc(from.UtcDateTime.ToString("O"))}&to={Esc(to.UtcDateTime.ToString("O"))}&bucket={Esc(bucket)}", ct);
        public Task<ApiResult<PumpAccepted>> RequestPump(string id, string action, int? duration, CancellationToken ct) =>
            Send<PumpAccepted>("/api/v1/plants/" + Esc(id) + "/pump", "POST", new PumpRequest { Action = action, Duration = action == "on" ? duration : null }, ct);
        public Task<ApiResult<CommandStatus>> GetPumpCommand(string id, CancellationToken ct) => Get<CommandStatus>("/pump-commands/" + Esc(id), ct);
        public Task<ApiResult<List<Diagnosis>>> GetDiagnoses(string id, CancellationToken ct) => Get<List<Diagnosis>>("/plants/" + Esc(id) + "/diagnoses?limit=5", ct);
        public Task<ApiResult<Disease>> GetDisease(string label, CancellationToken ct) => Get<Disease>("/diseases/" + Esc(label), ct);
        public Task<ApiResult<List<Alert>>> GetAlerts(string id, CancellationToken ct) => Get<List<Alert>>("/plants/" + Esc(id) + "/alerts?open=true", ct);
        public Task<ApiResult<HealthResponse>> CheckHealth(CancellationToken ct) => Send<HealthResponse>("/health", "GET", null, ct);
        Task<ApiResult<T>> Get<T>(string path, CancellationToken ct) => Send<T>("/api/v1" + path, "GET", null, ct);
        static string Esc(string s) => Uri.EscapeDataString(s);
        async Task<ApiResult<T>> Send<T>(string path, string method, object body, CancellationToken ct)
        {
            using var request = new UnityWebRequest(root + path, method) { downloadHandler = new DownloadHandlerBuffer() };
            if (body != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(Json.Write(body)));
                request.SetRequestHeader("Content-Type", "application/json");
            }
            return await Execute<T>(request, 10, ct);
        }
        public async Task<ApiResult<Diagnosis>> Diagnose(string id, byte[] jpg, CancellationToken ct)
        {
            if (jpg == null || jpg.Length == 0 || jpg.Length > 5 * 1024 * 1024)
                return ApiResult<Diagnosis>.Fail("FILE_TOO_LARGE", "Chọn ảnh JPEG từ 1 byte đến 5 MB.");
            var form = new List<IMultipartFormSection> { new MultipartFormFileSection("image", jpg, "leaf.jpg", "image/jpeg") };
            using var request = UnityWebRequest.Post(root + "/api/v1/plants/" + Esc(id) + "/diagnose", form);
            return await Execute<Diagnosis>(request, 60, ct);
        }
        async Task<ApiResult<T>> Execute<T>(UnityWebRequest request, int timeout, CancellationToken ct)
        {
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, lifetime.Token);
            request.timeout = timeout;
            request.SetRequestHeader("X-API-Key", key);
            try
            {
                linked.Token.ThrowIfCancellationRequested();
                var operation = request.SendWebRequest();
                // Task.Yield resumes on Unity's synchronization context; Abort runs on main thread too.
                while (!operation.isDone)
                {
                    if (linked.IsCancellationRequested) { request.Abort(); linked.Token.ThrowIfCancellationRequested(); }
                    await Task.Yield();
                }
                linked.Token.ThrowIfCancellationRequested();
                if (request.result == UnityWebRequest.Result.Success)
                    return ApiResult<T>.Success(Json.Read<T>(request.downloadHandler.text));
                ApiError error = null;
                try { error = Json.Read<ErrorEnvelope>(request.downloadHandler.text)?.Error; } catch (Newtonsoft.Json.JsonException) { }
                return error == null
                    ? ApiResult<T>.Fail("NETWORK", "Không kết nối được. Kiểm tra mạng và thử lại.")
                    : ApiResult<T>.Fail(error.Code, error.Message, error.RetryAfter);
            }
            catch (Newtonsoft.Json.JsonException) { return ApiResult<T>.Fail("INVALID_RESPONSE", "Dữ liệu nhận về không hợp lệ. Vui lòng thử lại."); }
            catch (InvalidOperationException) { return ApiResult<T>.Fail("NETWORK", "Không thể gửi yêu cầu. Kiểm tra địa chỉ máy chủ."); }
        }
        public void Dispose() { lifetime.Cancel(); lifetime.Dispose(); }
    }
}
