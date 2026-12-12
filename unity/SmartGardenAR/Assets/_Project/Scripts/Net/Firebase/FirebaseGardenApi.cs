using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using SmartGarden.Data;
using SmartGarden.Twin;
using SmartGarden.Util;
using UnityEngine;

namespace SmartGarden.Net
{
    // IGardenApi over Firebase Realtime Database (ADR-011, docs/contracts/firebase-rtdb.md).
    // The work the backend did (health, alerts, readings buckets, plant IDs) runs here on the phone;
    // pump safety stays in the firmware.
    public sealed class FirebaseGardenApi : IGardenApi, IPlantManagementApi
    {
        const int MarkerLimit = 30; // Markers pot-01..pot-30 are bundled in Resources/Markers/Issued.
        static readonly TimeSpan AlertLookback = TimeSpan.FromHours(12);

        readonly FirebaseRest rest;
        readonly FirebaseAuth auth;
        readonly FirebaseStream stream;
        readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        readonly Dictionary<string, PlantSummary> plants = new Dictionary<string, PlantSummary>();
        readonly Dictionary<string, (string Device, CommandStatus Command)> commands = new Dictionary<string, (string, CommandStatus)>();
        readonly Dictionary<string, SortedDictionary<long, Reading>> history = new Dictionary<string, SortedDictionary<long, Reading>>();
        readonly Dictionary<string, long> historyFrom = new Dictionary<string, long>();
        readonly Dictionary<string, DiagnosisSummary> lastDiagnosis = new Dictionary<string, DiagnosisSummary>();
        readonly HashSet<string> diagnosisLoaded = new HashSet<string>();
        Dictionary<string, Disease> diseases;
        AlertProfile alertProfile;
        JObject devices; // Snapshot of /devices kept current by the stream.

        public event Action<WsEvent> Event;
        public event Action<bool> ConnectionChanged;

        public FirebaseGardenApi(string databaseUrl, string key, FirebaseSettings settings = null, bool persistSession = true)
        {
            settings ??= FirebaseSettings.Bundled;
            databaseUrl = FirebaseSettings.SecureUrl(databaseUrl);
            FirebaseSettings.TryParseCredential(key, out var email, out var password);
            string pref = FirebaseSettings.RefreshTokenPref(databaseUrl, email);
            // Only an email-only login may resume a cached session. Always check an explicit password.
            string cached = password == null ? PlayerPrefs.GetString(pref, "") : "";
            auth = new FirebaseAuth(settings.ApiKey, email, password, cached, settings.AuthEmulator);
            if (persistSession)
                auth.RefreshTokenChanged += token => { PlayerPrefs.SetString(pref, token); PlayerPrefs.Save(); };
            rest = new FirebaseRest(databaseUrl, settings.EmulatorNamespace, auth);
            stream = new FirebaseStream(rest, auth, "devices");
            stream.Changed += OnDevicesChanged;
            stream.ConnectionChanged += connected => ConnectionChanged?.Invoke(connected);
        }

        public void StartStream() => _ = stream.Run(lifetime.Token);
        public void Dispose() { lifetime.Cancel(); lifetime.Dispose(); Event = null; ConnectionChanged = null; }

        // ---------- helpers ----------
        CancellationTokenSource Link(CancellationToken ct) => CancellationTokenSource.CreateLinkedTokenSource(ct, lifetime.Token);

        static ApiResult<T> Fail<T>(RestResponse r) => r.NetworkError
            ? ApiResult<T>.Fail("NETWORK", "Không kết nối được. Kiểm tra mạng và thử lại.")
            : r.Code == 401 || r.Code == 403
                ? ApiResult<T>.Fail("UNAUTHORIZED", "Tài khoản không có quyền với khu vườn này.")
                : ApiResult<T>.Fail("SERVICE_UNAVAILABLE", "Firebase trả lỗi " + r.Code + ".");

        async Task<ApiResult<T>> Guard<T>(CancellationToken ct, Func<CancellationToken, Task<ApiResult<T>>> body)
        {
            using var linked = Link(ct);
            try { return await body(linked.Token); }
            catch (FirebaseAuthException e) { return ApiResult<T>.Fail(e.Code, e.Message); }
            catch (Newtonsoft.Json.JsonException) { return ApiResult<T>.Fail("INVALID_RESPONSE", "Dữ liệu nhận về không hợp lệ. Vui lòng thử lại."); }
            catch (InvalidOperationException) { return ApiResult<T>.Fail("NETWORK", "Không thể gửi yêu cầu. Kiểm tra địa chỉ Firebase."); }
        }

        static JToken Parse(RestResponse r) => string.IsNullOrEmpty(r.Text) ? JValue.CreateNull() : JToken.Parse(r.Text);

        async Task<JObject> Devices(CancellationToken ct)
        {
            if (stream.Connected && devices != null) return devices;
            var r = await rest.Get("devices", ct);
            if ((r.Ok || r.NetworkError) && stream.Connected && devices != null) return devices;
            if (!r.Ok) return null;
            return devices = Parse(r) as JObject ?? new JObject();
        }

        JObject Device(string id) => id == null ? null : devices?[id] as JObject;

        PlantSummary Compose(PlantSummary profile, JObject device, DateTimeOffset now)
        {
            var plant = Json.Clone(profile);
            var latest = FirebaseModel.ToLatest(device?["latest"] as JObject);
            // After a new binding only readings received since device_bound_at belong to this plant.
            if (latest != null && plant.DeviceBoundAt.HasValue && latest.Time < plant.DeviceBoundAt.Value) latest = null;
            plant.Latest = plant.DeviceId == null ? null : latest;
            plant.DeviceOnline = plant.DeviceId != null && FirebaseModel.IsOnline(device?["status"] as JObject, now);
            lastDiagnosis.TryGetValue(plant.Id, out var diagnosis);
            plant.LastDiagnosis = diagnosis;
            plant.Health = HealthIndex.Compute(plant.Latest, now, diagnosis, plant.DeviceOnline);
            return plant;
        }

        async Task LoadLastDiagnosis(string plantId, CancellationToken ct)
        {
            if (diagnosisLoaded.Contains(plantId)) return;
            var r = await rest.Get("diagnoses/" + plantId, ct, FirebaseRest.Query(("orderBy", "\"created_at\""), ("limitToLast", "1")));
            if (!r.Ok) return;
            diagnosisLoaded.Add(plantId);
            var latest = (Parse(r) as JObject)?.Properties().Select(p => p.Value.ToObject<Diagnosis>(Newtonsoft.Json.JsonSerializer.Create(Json.Settings))).OrderByDescending(d => d.CreatedAt).FirstOrDefault();
            if (latest != null) lastDiagnosis[plantId] = latest;
        }

        async Task<Dictionary<string, PlantSummary>> LoadPlants(CancellationToken ct)
        {
            var r = await rest.Get("plants", ct);
            if (!r.Ok) return null;
            var map = new Dictionary<string, PlantSummary>();
            foreach (var p in (Parse(r) as JObject)?.Properties() ?? Enumerable.Empty<JProperty>())
                if (FirebaseModel.ToPlant(p.Name, p.Value as JObject) is PlantSummary plant) map[p.Name] = plant;
            plants.Clear(); foreach (var pair in map) plants[pair.Key] = pair.Value;
            return map;
        }

        // ---------- IGardenApi ----------
        public Task<ApiResult<List<PlantSummary>>> GetPlants(CancellationToken ct) => Guard(ct, async t =>
        {
            var r = await rest.Get("plants", t);
            if (!r.Ok) return Fail<List<PlantSummary>>(r);
            plants.Clear();
            foreach (var p in (Parse(r) as JObject)?.Properties() ?? Enumerable.Empty<JProperty>())
                if (FirebaseModel.ToPlant(p.Name, p.Value as JObject) is PlantSummary plant) plants[p.Name] = plant;
            var snapshot = await Devices(t);
            if (snapshot == null) return ApiResult<List<PlantSummary>>.Fail("NETWORK", "Không tải được trạng thái cảm biến.");
            foreach (var id in plants.Keys.ToArray()) await LoadLastDiagnosis(id, t);
            var now = rest.Now;
            return ApiResult<List<PlantSummary>>.Success(plants.Values.OrderBy(p => p.Id).Select(p => Compose(p, Device(p.DeviceId), now)).ToList());
        });

        public Task<ApiResult<PlantSummary>> GetPlant(string id, CancellationToken ct) => Guard(ct, async t =>
        {
            var list = await GetPlants(t);
            if (!list.Ok) return ApiResult<PlantSummary>.Fail(list.Error.Code, list.Error.Message);
            var plant = list.Value.FirstOrDefault(p => p.Id == id);
            return plant == null ? ApiResult<PlantSummary>.Fail("PLANT_NOT_FOUND", "Không tìm thấy cây.") : ApiResult<PlantSummary>.Success(plant);
        });

        async Task<PlantSummary> Profile(string id, CancellationToken ct)
        {
            if (plants.TryGetValue(id ?? "", out var cached)) return cached;
            var r = await rest.Get("plants/" + id, ct);
            if (!r.Ok) return null;
            var plant = FirebaseModel.ToPlant(id, Parse(r) as JObject);
            if (plant != null) plants[id] = plant;
            return plant;
        }

        // Incremental cache of /history/{device}: the first call loads from `from`, later calls only fetch newer rows.
        async Task<List<Reading>> History(string device, DateTimeOffset from, DateTimeOffset to, CancellationToken ct)
        {
            if (!history.TryGetValue(device, out var rows)) history[device] = rows = new SortedDictionary<long, Reading>();
            long fromMs = from.ToUnixTimeMilliseconds();
            long start = historyFrom.TryGetValue(device, out var cachedFrom) && cachedFrom <= fromMs && rows.Count > 0
                ? rows.Keys.Last() + 1 : fromMs;
            var r = await rest.Get("history/" + device, ct, FirebaseRest.Query(("orderBy", "\"ts\""), ("startAt", start.ToString())));
            if (!r.Ok) throw new InvalidOperationException("history");
            if (start == fromMs) { rows.Clear(); historyFrom[device] = fromMs; }
            foreach (var p in (Parse(r) as JObject)?.Properties() ?? Enumerable.Empty<JProperty>())
                if (FirebaseModel.ToReading(p.Value as JObject) is Reading reading) rows[reading.Time.ToUnixTimeMilliseconds()] = reading;
            long toMs = to.ToUnixTimeMilliseconds();
            return rows.Where(pair => pair.Key >= fromMs && pair.Key <= toMs).Select(pair => pair.Value).ToList();
        }

        public Task<ApiResult<Readings>> GetReadings(string id, DateTimeOffset from, DateTimeOffset to, string bucket, CancellationToken ct) => Guard(ct, async t =>
        {
            var plant = await Profile(id, t);
            if (plant == null) return ApiResult<Readings>.Fail("PLANT_NOT_FOUND", "Không tìm thấy cây.");
            var result = new Readings { PlantId = id, Bucket = bucket, Points = new List<Reading>() };
            if (plant.DeviceId == null) return ApiResult<Readings>.Success(result);
            var start = plant.DeviceBoundAt.HasValue && plant.DeviceBoundAt.Value > from ? plant.DeviceBoundAt.Value : from;
            var rows = await History(plant.DeviceId, start, to, t);
            result.Points = FirebaseModel.Bucket(rows, FirebaseModel.ParseBucket(bucket));
            return ApiResult<Readings>.Success(result);
        });

        public Task<ApiResult<PumpAccepted>> RequestPump(string id, string action, int? duration, CancellationToken ct, PumpBinding expected = null) => Guard(ct, async t =>
        {
            var r = await rest.Get("plants/" + id, t);
            if (!r.Ok) return Fail<PumpAccepted>(r);
            var plant = FirebaseModel.ToPlant(id, Parse(r) as JObject);
            if (plant == null) return ApiResult<PumpAccepted>.Fail("PLANT_NOT_FOUND", "Không tìm thấy cây.");
            plants[id] = plant;
            if (plant.DeviceId == null) return ApiResult<PumpAccepted>.Fail("DEVICE_OFFLINE", "Cây chưa ghép cảm biến.");
            if (action == "on" && expected != null && !expected.Matches(plant))
                return ApiResult<PumpAccepted>.Fail("PLANT_CHANGED", "Cảm biến của cây đã đổi. Hãy mở lại xác nhận tưới.");
            var status = await rest.Get("devices/" + plant.DeviceId + "/status", t);
            if (!status.Ok) return Fail<PumpAccepted>(status);
            if (!FirebaseModel.IsOnline(Parse(status) as JObject, rest.Now))
                return ApiResult<PumpAccepted>.Fail("DEVICE_OFFLINE", "Thiết bị đang ngoại tuyến.");
            string cmdId = Guid.NewGuid().ToString("D");
            var body = new JObject { ["cmd_id"] = cmdId, ["action"] = action, ["plant_id"] = id, ["requested_at"] = new JObject { [".sv"] = "timestamp" } };
            if (action == "on") body["duration_s"] = duration ?? 0;
            var put = await rest.Put("devices/" + plant.DeviceId + "/cmd", body.ToString(Newtonsoft.Json.Formatting.None), t);
            if (!put.Ok) return Fail<PumpAccepted>(put);
            var binding = PumpBinding.From(plant);
            commands[cmdId] = (plant.DeviceId, new CommandStatus
            {
                CommandId = cmdId, PlantId = id, Action = action, Duration = action == "on" ? duration : null, Source = "manual",
                Status = "sent", RequestedAt = DateTimeOffset.UtcNow, Binding = binding
            });
            return ApiResult<PumpAccepted>.Success(new PumpAccepted { CommandId = cmdId, Status = "sent", Binding = binding });
        });

        public Task<ApiResult<CommandStatus>> GetPumpCommand(string id, CancellationToken ct) => Guard(ct, async t =>
        {
            if (!commands.TryGetValue(id ?? "", out var entry)) return ApiResult<CommandStatus>.Fail("COMMAND_NOT_FOUND", "Không tìm thấy lệnh tưới.");
            var r = await rest.Get("devices/" + entry.Device + "/acks/" + id, t);
            if (!r.Ok) return Fail<CommandStatus>(r);
            // An SSE event may have completed the command while the GET was in flight.
            entry = commands[id];
            var updated = FirebaseModel.ApplyAck(entry.Command, Parse(r) as JObject, DateTimeOffset.UtcNow);
            commands[id] = (entry.Device, updated);
            // Polling and the stream can see an ack first; either one announces the change exactly once.
            if (updated.Status != entry.Command.Status) RaisePump(updated);
            return ApiResult<CommandStatus>.Success(Json.Clone(updated));
        });

        public Task<ApiResult<Diagnosis>> Diagnose(string id, byte[] jpg, CancellationToken ct) => Guard(ct, async t =>
        {
            var result = await LocalLeafDiagnosis.Diagnose(id, jpg, t);
            if (!result.Ok) return result;
            var diagnosis = result.Value;
            var post = await rest.Post("diagnoses/" + id, Json.Write(diagnosis), t);
            // The diagnosis ran on the phone; a failed upload only loses the cloud history entry.
            if (!post.Ok) Debug.LogWarning("Firebase: không lưu được lịch sử chẩn đoán (" + post.Code + ").");
            lastDiagnosis[id] = diagnosis;
            Event?.Invoke(new DiagnosisEvent { Type = "diagnosis", PlantId = id, Diagnosis = diagnosis });
            return result;
        });

        public Task<ApiResult<List<Diagnosis>>> GetDiagnoses(string id, CancellationToken ct) => Guard(ct, async t =>
        {
            var r = await rest.Get("diagnoses/" + id, t, FirebaseRest.Query(("orderBy", "\"created_at\""), ("limitToLast", "5")));
            if (!r.Ok) return Fail<List<Diagnosis>>(r);
            var list = ((Parse(r) as JObject)?.Properties() ?? Enumerable.Empty<JProperty>())
                .Select(p => p.Value.ToObject<Diagnosis>(Newtonsoft.Json.JsonSerializer.Create(Json.Settings))).Where(d => d != null)
                .OrderByDescending(d => d.CreatedAt).ToList();
            if (list.Count > 0) lastDiagnosis[id] = list[0];
            diagnosisLoaded.Add(id);
            return ApiResult<List<Diagnosis>>.Success(list);
        });

        public Task<ApiResult<Disease>> GetDisease(string label, CancellationToken ct)
        {
            diseases ??= Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, Disease>>(Resources.Load<TextAsset>("LeafDiagnosis/diseases").text);
            return Task.FromResult(diseases.TryGetValue(label ?? "", out var disease)
                ? ApiResult<Disease>.Success(disease) : ApiResult<Disease>.Fail("DISEASE_NOT_FOUND", "Không tìm thấy nhãn bệnh."));
        }

        public Task<ApiResult<List<Alert>>> GetAlerts(string id, CancellationToken ct) => Guard(ct, async t =>
        {
            var plant = await Profile(id, t);
            if (plant == null) return ApiResult<List<Alert>>.Fail("PLANT_NOT_FOUND", "Không tìm thấy cây.");
            if (plant.DeviceId == null) return ApiResult<List<Alert>>.Success(new List<Alert>());
            var snapshot = await Devices(t);
            if (snapshot == null) return ApiResult<List<Alert>>.Fail("NETWORK", "Không tải được trạng thái cảm biến.");
            var now = rest.Now;
            var from = now - AlertLookback;
            if (plant.DeviceBoundAt.HasValue && plant.DeviceBoundAt.Value > from) from = plant.DeviceBoundAt.Value;
            var rows = await History(plant.DeviceId, from, now, t);
            var latest = FirebaseModel.ToLatest(Device(plant.DeviceId)?["latest"] as JObject);
            if (latest != null && latest.Time >= from) rows.Add(latest);
            alertProfile ??= AlertProfile.LoadTomato();
            bool online = FirebaseModel.IsOnline(Device(plant.DeviceId)?["status"] as JObject, now);
            return ApiResult<List<Alert>>.Success(AlertRules.Evaluate(alertProfile, id, rows, online, now));
        });

        public Task<ApiResult<HealthResponse>> CheckHealth(CancellationToken ct) => Guard(ct, async t =>
        {
            await auth.Token(t);
            var r = await rest.Get("owners/" + auth.Uid, t);
            if (!r.Ok) return Fail<HealthResponse>(r);
            if (Parse(r).Type != JTokenType.Boolean || !(bool)Parse(r))
                return ApiResult<HealthResponse>.Fail("UNAUTHORIZED", "Tài khoản chưa được cấp quyền chủ vườn (/owners).");
            return ApiResult<HealthResponse>.Success(new HealthResponse { Status = "ok", Database = "ok", Mqtt = "firebase" });
        });

        // ---------- IPlantManagementApi ----------
        async Task<string> RequireStopped(PlantSummary plant, CancellationToken ct)
        {
            if (plant?.DeviceId == null) return null;
            var r = await rest.Get("devices/" + plant.DeviceId, ct);
            if (!r.Ok) return "NETWORK";
            return FirebaseModel.PumpMayBeRunning(Parse(r) as JObject) ? "PUMP_NOT_STOPPED" : null;
        }

        async Task<string> DeviceInUse(string device, string exceptPlant, CancellationToken ct)
        {
            if (device == null) return null;
            if (await LoadPlants(ct) == null) return "NETWORK";
            return plants.Values.Any(p => p.DeviceId == device && p.Id != exceptPlant) ? "DEVICE_IN_USE" : null;
        }

        static ApiResult<T> Problem<T>(string code) => code switch
        {
            "PUMP_NOT_STOPPED" => ApiResult<T>.Fail("PUMP_NOT_STOPPED", "Chưa xác nhận bơm đã dừng. Bấm Dừng tưới và chờ xác nhận."),
            "CONFLICT" => ApiResult<T>.Fail("CONFLICT", "Thông tin cây đã đổi. Hãy làm mới vườn rồi thử lại."),
            "DEVICE_IN_USE" => ApiResult<T>.Fail("DEVICE_IN_USE", "Cảm biến này đang gắn với cây khác."),
            _ => ApiResult<T>.Fail("NETWORK", "Không kết nối được. Kiểm tra mạng và thử lại.")
        };

        async Task<ApiResult<int>> AllocateNumber(CancellationToken ct)
        {
            for (int attempt = 0; attempt < 5; attempt++)
            {
                var r = await rest.Get("meta/next_plant", ct, etag: true);
                if (!r.Ok) return Fail<int>(r);
                var token = Parse(r);
                int number = token.Type == JTokenType.Integer ? (int)token : 3;
                if (number > MarkerLimit) return ApiResult<int>.Fail("MARKER_LIMIT", "Đã dùng hết " + MarkerLimit + " mã chậu có sẵn trong ứng dụng.");
                var put = await rest.Put("meta/next_plant", (number + 1).ToString(), ct, ifMatch: r.ETag ?? "null_etag");
                if (put.Ok) return ApiResult<int>.Success(number);
                if (put.Code != 412) return Fail<int>(put);
            }
            return ApiResult<int>.Fail("CONFLICT", "Có thay đổi cùng lúc. Vui lòng thử lại.");
        }

        public Task<ApiResult<PlantSummary>> SavePlant(string id, PlantEdit value, CancellationToken ct) => Guard(ct, async t =>
        {
            string name = value?.Name?.Trim();
            if (string.IsNullOrEmpty(name) || name.Length > 60) return ApiResult<PlantSummary>.Fail("VALIDATION", "Tên cây cần từ 1 đến 60 ký tự.");
            string device = string.IsNullOrEmpty(value.DeviceId) ? null : value.DeviceId;
            var map = new JObject { ["x"] = Math.Clamp(value.Map?.X ?? .5f, 0f, 1f), ["y"] = Math.Clamp(value.Map?.Y ?? .5f, 0f, 1f) };
            string nowIso = FirebaseModel.IsoString(rest.Now);
            JObject body;
            string expectedTag = "null_etag";
            if (id == null)
            {
                // Retrying the same request returns the plant it already created.
                var all = await rest.Get("plants", t);
                if (!all.Ok) return Fail<PlantSummary>(all);
                foreach (var p in (Parse(all) as JObject)?.Properties() ?? Enumerable.Empty<JProperty>())
                    if (value.RequestId != null && (string)p.Value["request_id"] == value.RequestId)
                        return (bool?)p.Value["archived"] == true
                            ? ApiResult<PlantSummary>.Fail("PLANT_ARCHIVED", "Cây này đã bị xóa.")
                            : ApiResult<PlantSummary>.Success(Compose(FirebaseModel.ToPlant(p.Name, p.Value as JObject), Device(device), rest.Now));
                if (await DeviceInUse(device, null, t) is string busy) return Problem<PlantSummary>(busy);
                var number = await AllocateNumber(t);
                if (!number.Ok) return ApiResult<PlantSummary>.Fail(number.Error.Code, number.Error.Message);
                id = $"plant-{number.Value:00}";
                body = new JObject
                {
                    ["name"] = name, ["species"] = "tomato", ["marker_id"] = $"pot-{number.Value:00}", ["map"] = map,
                    ["archived"] = false, ["created_at"] = nowIso
                };
                if (value.RequestId != null) body["request_id"] = value.RequestId;
                if (device != null) { body["device_id"] = device; body["device_bound_at"] = nowIso; }
            }
            else
            {
                var r = await rest.Get("plants/" + id, t, etag: true);
                if (!r.Ok) return Fail<PlantSummary>(r);
                if (string.IsNullOrEmpty(r.ETag)) return Problem<PlantSummary>("NETWORK");
                expectedTag = r.ETag;
                body = Parse(r) as JObject;
                if (body == null || (bool?)body["archived"] == true) return ApiResult<PlantSummary>.Fail("PLANT_NOT_FOUND", "Không tìm thấy cây.");
                var current = FirebaseModel.ToPlant(id, body);
                if (current.DeviceId != device)
                {
                    if (await RequireStopped(current, t) is string running) return Problem<PlantSummary>(running);
                    if (await DeviceInUse(device, id, t) is string busy) return Problem<PlantSummary>(busy);
                    if (device != null) { body["device_id"] = device; body["device_bound_at"] = nowIso; }
                    else { body.Remove("device_id"); body.Remove("device_bound_at"); }
                }
                body["name"] = name; body["map"] = map;
            }
            var write = await rest.Put("plants/" + id, body.ToString(Newtonsoft.Json.Formatting.None), t, ifMatch: expectedTag);
            if (write.Code == 412) return Problem<PlantSummary>("CONFLICT");
            if (!write.Ok) return Fail<PlantSummary>(write);
            var saved = FirebaseModel.ToPlant(id, body);
            plants[id] = saved;
            await Devices(t);
            return ApiResult<PlantSummary>.Success(Compose(saved, Device(saved.DeviceId), rest.Now));
        });

        public Task<ApiResult<ArchivedPlant>> ArchivePlant(string id, CancellationToken ct) => Guard(ct, async t =>
        {
            var r = await rest.Get("plants/" + id, t, etag: true);
            if (!r.Ok) return Fail<ArchivedPlant>(r);
            var body = Parse(r) as JObject;
            var plant = FirebaseModel.ToPlant(id, body);
            if (plant != null)
            {
                if (string.IsNullOrEmpty(r.ETag)) return Problem<ArchivedPlant>("NETWORK");
                if (await RequireStopped(plant, t) is string running) return Problem<ArchivedPlant>(running);
                body["archived"] = true;
                var write = await rest.Put("plants/" + id, Json.Write(body), t, ifMatch: r.ETag);
                if (write.Code == 412) return Problem<ArchivedPlant>("CONFLICT");
                if (!write.Ok) return Fail<ArchivedPlant>(write);
            }
            plants.Remove(id);
            return ApiResult<ArchivedPlant>.Success(new ArchivedPlant { Id = id, Archived = true });
        });

        public Task<ApiResult<List<AvailableDevice>>> AvailableDevices(CancellationToken ct) => Guard(ct, async t =>
        {
            var snapshot = await Devices(t);
            if (snapshot == null || await LoadPlants(t) == null) return ApiResult<List<AvailableDevice>>.Fail("NETWORK", "Không tải được danh sách cảm biến.");
            var bound = new HashSet<string>(plants.Values.Where(p => p.DeviceId != null).Select(p => p.DeviceId));
            return ApiResult<List<AvailableDevice>>.Success(snapshot.Properties().Select(p => p.Name).Where(d => !bound.Contains(d))
                .OrderBy(d => d).Select(d => new AvailableDevice { Id = d }).ToList());
        });

        public Task<ApiResult<byte[]>> Marker(string id, bool pdf, CancellationToken ct) => Guard(ct, async t =>
        {
            var plant = await Profile(id, t);
            if (plant == null) return ApiResult<byte[]>.Fail("PLANT_NOT_FOUND", "Cây đã được xóa. Hãy tải lại vườn.");
            var png = Resources.Load<TextAsset>("Markers/Issued/" + plant.MarkerId)?.bytes;
            if (png == null) return ApiResult<byte[]>.Fail("MARKER_MISSING", "Ứng dụng chưa có ảnh cho mã chậu " + plant.MarkerId + ".");
            if (!pdf) return ApiResult<byte[]>.Success(png);
            try { return ApiResult<byte[]>.Success(MarkerPdf.Create(png, plant.Name, plant.MarkerId, false)); }
            catch (Exception e) when (e is System.IO.InvalidDataException || e is ArgumentException)
            { return ApiResult<byte[]>.Fail("INVALID_MARKER_PDF", "Không tạo được PDF cho mã chậu này."); }
        });

        // ---------- realtime ----------
        void OnDevicesChanged(string kind, string path, JToken data)
        {
            devices = FirebaseModel.ApplyEvent(devices, path, data, kind == "patch") as JObject ?? new JObject();
            var parts = (path ?? "/").Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            var touched = parts.Length == 0 ? devices.Properties().Select(p => p.Name).ToList() : new List<string> { parts[0] };
            var now = rest.Now;
            foreach (var device in touched)
            {
                foreach (var plant in plants.Values.Where(p => p.DeviceId == device).ToList())
                {
                    var composed = Compose(plant, Device(device), now);
                    if (composed.Latest != null)
                        Event?.Invoke(new ReadingEvent { Type = "reading", PlantId = plant.Id, DeviceBoundAt = plant.DeviceBoundAt, Latest = composed.Latest, Health = composed.Health, Online = composed.DeviceOnline });
                    Event?.Invoke(new DeviceEvent { Type = "device_status", PlantId = plant.Id, DeviceId = device, DeviceBoundAt = plant.DeviceBoundAt, Online = composed.DeviceOnline, Time = now });
                }
                if (Device(device)?["acks"] is JObject acks)
                    foreach (var pair in commands.Where(c => c.Value.Device == device).ToList())
                        if (acks[pair.Key] is JObject ack)
                        {
                            var updated = FirebaseModel.ApplyAck(pair.Value.Command, ack, DateTimeOffset.UtcNow);
                            if (updated.Status == pair.Value.Command.Status) continue;
                            commands[pair.Key] = (device, updated);
                            RaisePump(updated);
                        }
            }
        }

        void RaisePump(CommandStatus c) => Event?.Invoke(new PumpEvent
        {
            Type = "pump", PlantId = c.PlantId, CommandId = c.CommandId, Status = c.Status, Reason = c.Reason,
            StopReason = c.StopReason, Binding = c.Binding, AckedAt = c.AckedAt, DoneAt = c.DoneAt
        });
    }
}
