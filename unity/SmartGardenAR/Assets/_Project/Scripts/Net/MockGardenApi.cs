using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Data;
using UnityEngine;

namespace SmartGarden.Net
{
    public sealed class MockPumpEngine
    {
        readonly Func<DateTimeOffset> clock;
        readonly Dictionary<string, CommandStatus> commands = new Dictionary<string, CommandStatus>();
        readonly Dictionary<string, DateTimeOffset> cooldowns = new Dictionary<string, DateTimeOffset>();
        public event Action<CommandStatus> Changed;
        public MockPumpEngine(Func<DateTimeOffset> clock) { this.clock = clock; }
        public CommandStatus Get(string id) => commands.TryGetValue(id, out var c) ? Json.Clone(c) : null;
        public IEnumerable<CommandStatus> Commands => commands.Values;
        public void Tick()
        {
            foreach (var c in commands.Values.ToArray())
            {
                if (c.Status != "sent" && c.Status != "accepted") continue;
                var elapsed = (clock() - c.RequestedAt).TotalSeconds;
                if (elapsed >= c.Duration + 0.25) Complete(c, "completed");
                else if (elapsed >= 0.25 && c.Status == "sent") { c.Status = "accepted"; c.AckedAt = clock(); Changed?.Invoke(Json.Clone(c)); }
            }
        }
        void Complete(CommandStatus c, string reason)
        {
            c.Status = "done"; c.DoneAt = clock(); c.StopReason = reason;
            c.RanSeconds = Math.Min(30, Math.Max(0, (int)(clock() - c.RequestedAt).TotalSeconds));
            cooldowns[c.PlantId] = clock().AddSeconds(60); Changed?.Invoke(Json.Clone(c));
        }
        public ApiResult<PumpAccepted> Request(string plantId, bool online, string action, int? seconds, PumpBinding binding = null)
        {
            Tick();
            if (!online) return ApiResult<PumpAccepted>.Fail("DEVICE_OFFLINE", "Thiết bị đang ngoại tuyến.");
            if (action != "on" && action != "off" || action == "on" && (!seconds.HasValue || seconds < 1 || seconds > 30))
                return ApiResult<PumpAccepted>.Fail("VALIDATION", "Thời lượng tưới phải từ 1 đến 30 giây.");
            if (action == "on")
            {
                if (commands.Values.Any(c => c.PlantId == plantId && (c.Status == "sent" || c.Status == "accepted")))
                    return ApiResult<PumpAccepted>.Fail("PUMP_BUSY", "Đang có lệnh tưới. Bạn vẫn có thể dừng bơm.", 1);
                if (cooldowns.TryGetValue(plantId, out var until) && until > clock())
                    return ApiResult<PumpAccepted>.Fail("PUMP_COOLDOWN", "Bơm đang nghỉ.", (int)Math.Ceiling((until - clock()).TotalSeconds));
            }
            else foreach (var c in commands.Values.Where(c => c.PlantId == plantId && (c.Status == "sent" || c.Status == "accepted")).ToArray()) Complete(c, "off_cmd");
            var cmd = new CommandStatus { CommandId = Guid.NewGuid().ToString(), PlantId = plantId, Action = action, Duration = action == "on" ? seconds : null, Source = "app", Status = action == "on" ? "sent" : "done", RequestedAt = clock(), Binding = binding };
            if (action == "off") { cmd.DoneAt = clock(); cmd.RanSeconds = 0; cmd.StopReason = "off_cmd"; }
            commands[cmd.CommandId] = cmd;
            return ApiResult<PumpAccepted>.Success(new PumpAccepted { CommandId = cmd.CommandId, Status = "sent", Binding = binding });
        }
    }
    public sealed partial class MockGardenApi : IGardenApi
    {
        readonly Dictionary<string, string> fixtures;
        readonly List<PlantSummary> plants;
        readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        readonly MockPumpEngine pump = new MockPumpEngine(() => DateTimeOffset.UtcNow);
        readonly List<Diagnosis> history = new List<Diagnosis>();
        int diagnosisIndex, tick;
        float mockMoisture = 55;
        public event Action<WsEvent> Event;
        public event Action<CommandStatus> CommandChanged;
        public Task Completion { get; private set; }
        public MockGardenApi(string profileFile = null)
        {
            fixtures = Resources.LoadAll<TextAsset>("Fixtures").ToDictionary(f => f.name, f => f.text);
            plants = Load<List<PlantSummary>>("plant_list.demo");
            foreach (var p in plants) p.Latest.ReceivedAt = p.Latest.Time = DateTimeOffset.UtcNow;
            var demoTwin = plants.Find(p => p.Id == "plant-02");
            demoTwin.Latest.Soil = mockMoisture;
            demoTwin.Health = Load<PlantSummary>("plant_summary.online").Health;
            LoadProfiles(profileFile);
            pump.Changed += PumpChanged;
        }
        T Load<T>(string name) => Json.Read<T>(fixtures[name]);
        public void Start() => Completion = Run(lifetime.Token);
        void PumpChanged(CommandStatus c)
        {
            var p = plants.Find(p => p.Id == c.PlantId);
            if (p?.Latest != null && c.Binding?.Matches(p) == true) p.Latest.PumpOn = c.Status == "accepted";
            CommandChanged?.Invoke(c);
        }
        async Task Run(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    await Task.Delay(250, ct); pump.Tick();
                    if (++tick % 8 != 0) continue;
                    foreach (var p in plants)
                    {
                        if (p.Latest == null || p.DeviceId == null) continue;
                        p.Latest.ReceivedAt = p.Latest.Time = DateTimeOffset.UtcNow; p.Latest.Sequence++;
                        if (p.Id == "plant-02")
                        {
                            mockMoisture = Mathf.Clamp(mockMoisture + (p.Latest.PumpOn ? 14 : -2), 25, 68);
                            p.Latest.Soil = mockMoisture;
                            // Mock chooses already-authored backend fixture states, never calculates health.
                            p.Health = Load<PlantSummary>("plant_summary.online").Health;
                            if (p.Latest.Soil <= 40) p.Health = Load<List<PlantSummary>>("plant_list.demo")[1].Health;
                        }
                        Event?.Invoke(new ReadingEvent { Type = "reading", PlantId = p.Id, DeviceBoundAt = p.DeviceBoundAt, Latest = Json.Clone(p.Latest), Health = Json.Clone(p.Health), Online = p.DeviceOnline });
                    }
                }
            }
            catch (OperationCanceledException) { }
        }
        public Task<ApiResult<List<PlantSummary>>> GetPlants(CancellationToken ct) => Done(Json.Clone(plants), ct);
        public Task<ApiResult<PlantSummary>> GetPlant(string id, CancellationToken ct) => Done(Json.Clone(plants.Find(p => p.Id == id)), ct);
        public Task<ApiResult<Readings>> GetReadings(string id, DateTimeOffset from, DateTimeOffset to, string bucket, CancellationToken ct)
        {
            if (plants.Find(p => p.Id == id)?.DeviceId == null) return Done(new Readings { PlantId = id, Bucket = bucket, Points = new List<Reading>() }, ct);
            var r = Load<Readings>("readings.24h_15m"); r.PlantId = id; r.Bucket = bucket;
            for (int i = 0; i < r.Points.Count; i++)
            {
                r.Points[i].Time = to.AddMinutes(-15 * (r.Points.Count - 1 - i));
                r.Points[i].Soil = (id == "plant-02" ? 46 : 56) + 6 * (float)Math.Sin(i * 0.11);
                r.Points[i].Temperature = 25 + 2 * (float)Math.Sin(i * 0.09);
            }
            return Done(r, ct);
        }
        public Task<ApiResult<PumpAccepted>> RequestPump(string id, string action, int? duration, CancellationToken ct, PumpBinding expected = null)
        {
            ct.ThrowIfCancellationRequested(); var plant = plants.Find(p => p.Id == id);
            if (action == "on" && expected != null && !expected.Matches(plant))
                return Task.FromResult(ApiResult<PumpAccepted>.Fail("PLANT_CHANGED", "Cảm biến của cây đã đổi. Hãy mở lại xác nhận tưới."));
            return Task.FromResult(pump.Request(id, plant?.DeviceOnline == true, action, duration, PumpBinding.From(plant)));
        }
        public Task<ApiResult<CommandStatus>> GetPumpCommand(string id, CancellationToken ct) => Done(pump.Get(id), ct);
        public Task<ApiResult<Diagnosis>> Diagnose(string id, byte[] jpg, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var names = new[] { "diagnosis.early_blight", "diagnosis.uncertain", "diagnosis.healthy" };
            var d = Load<Diagnosis>(names[diagnosisIndex++ % names.Length]); d.PlantId = id; d.Id = Guid.NewGuid().ToString(); d.CreatedAt = DateTimeOffset.UtcNow;
            history.Insert(0, d); Event?.Invoke(new DiagnosisEvent { Type = "diagnosis", PlantId = id, Diagnosis = d });
            return Done(Json.Clone(d), ct);
        }
        public Task<ApiResult<List<Diagnosis>>> GetDiagnoses(string id, CancellationToken ct)
        {
            var list = history.Where(d => d.PlantId == id).Take(5).ToList();
            if (list.Count == 0 && (id == "plant-01" || id == "plant-02"))
            {
                var d = Load<Diagnosis>("diagnosis.uncertain"); d.PlantId = id; d.CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-18); list.Add(d);
            }
            return Done(Json.Clone(list), ct);
        }
        public Task<ApiResult<Disease>> GetDisease(string label, CancellationToken ct) => Done(Load<Disease>("disease_kb_entry.early_blight"), ct);
        public Task<ApiResult<List<Alert>>> GetAlerts(string id, CancellationToken ct) => Done(new List<Alert>(), ct);
        public Task<ApiResult<HealthResponse>> CheckHealth(CancellationToken ct) => Done(Load<HealthResponse>("health_response.ok"), ct);
        static Task<ApiResult<T>> Done<T>(T value, CancellationToken ct) { ct.ThrowIfCancellationRequested(); return Task.FromResult(ApiResult<T>.Success(value)); }
        public void Dispose() { lifetime.Cancel(); pump.Changed -= PumpChanged; lifetime.Dispose(); Event = null; CommandChanged = null; }
    }
}
