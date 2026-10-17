using System;
using System.Collections.Generic;
using System.Linq;
using SmartGarden.Data;

namespace SmartGarden.State
{
    public enum ConnectionMode { Connecting, Mock, Live, Polling, Offline }
    // Only the main thread owns this store. UI never keeps a second copy of plant/network state.
    public sealed class GardenStore
    {
        readonly Dictionary<string, PlantSummary> plants = new Dictionary<string, PlantSummary>();
        readonly Dictionary<string, CommandStatus> commands = new Dictionary<string, CommandStatus>();
        readonly Dictionary<string, List<Diagnosis>> diagnoses = new Dictionary<string, List<Diagnosis>>();
        readonly Dictionary<string, List<Alert>> alerts = new Dictionary<string, List<Alert>>();
        readonly Dictionary<string, Readings> readings = new Dictionary<string, Readings>();
        readonly Dictionary<string, DateTimeOffset> pumpHolds = new Dictionary<string, DateTimeOffset>();
        readonly HashSet<string> pendingOn = new HashSet<string>();
        readonly HashSet<string> pendingOff = new HashSet<string>();
        readonly Dictionary<string, string> pumpErrors = new Dictionary<string, string>();
        readonly HashSet<string> uncertainPumps = new HashSet<string>();
        public event Action<string> OnPlantUpdated, OnDeviceStatus, OnDiagnosis, OnAlert;
        public event Action<CommandStatus> OnPumpEvent;
        public event Action OnConnectionChanged;
        public ConnectionMode Connection { get; private set; }
        public bool IsLive => Connection == ConnectionMode.Live;
        public IEnumerable<PlantSummary> Plants => plants.Values.OrderBy(p => p.Id);
        public PlantSummary Plant(string id) => id != null && plants.TryGetValue(id, out var p) ? p : null;
        public PlantSummary ByMarker(string id) => plants.Values.FirstOrDefault(p => p.MarkerId == id);
        public IReadOnlyList<Diagnosis> Diagnoses(string id) => diagnoses.TryGetValue(id, out var list) ? list : Array.Empty<Diagnosis>();
        public IReadOnlyList<Alert> Alerts(string id) => alerts.TryGetValue(id, out var list) ? list : Array.Empty<Alert>();
        public Readings Readings(string id) => readings.TryGetValue(id, out var r) ? r : null;
        public CommandStatus LastCommand(string id) => commands.Values.Where(c => c.PlantId == id).OrderByDescending(c => c.RequestedAt).FirstOrDefault();
        public bool Busy(string id) => commands.Values.Any(c => c.PlantId == id && c.Action == "on" && (c.Status == "sent" || c.Status == "accepted"));
        public bool PumpUncertain(string id) => uncertainPumps.Contains(id);
        public bool CanStartPump(string id) => !PumpUncertain(id) && !pendingOn.Contains(id) && !Busy(id) && RetryAfter(id) == 0 && Plant(id)?.Latest?.PumpOn != true;
        public int RetryAfter(string id) => pumpHolds.TryGetValue(id, out var until) ? Math.Max(0, (int)Math.Ceiling((until - DateTimeOffset.UtcNow).TotalSeconds)) : 0;
        public bool PumpPending(string id, string action) => (action == "on" ? pendingOn : pendingOff).Contains(id);
        public string PumpError(string id) => pumpErrors.TryGetValue(id, out var message) ? message : null;
        public void SetPumpError(string id, string message) => pumpErrors[id] = message;
        public bool TryBeginPump(string id) { if (!CanStartPump(id)) return false; pendingOn.Add(id); pumpErrors.Remove(id); return true; }
        public bool TryBeginOff(string id) { if (!pendingOff.Add(id)) return false; pumpErrors.Remove(id); return true; }
        public void EndPumpRequest(string id, string action = "on") => (action == "on" ? pendingOn : pendingOff).Remove(id);
        public void HoldPump(string id, double seconds, bool uncertain = false)
        {
            if (uncertain) uncertainPumps.Add(id);
            var until = DateTimeOffset.UtcNow.AddSeconds(seconds);
            if (!pumpHolds.TryGetValue(id, out var old) || until > old) pumpHolds[id] = until;
        }
        public void SetConnection(ConnectionMode mode) { if (Connection == mode) return; Connection = mode; OnConnectionChanged?.Invoke(); }
        public void ReplacePlants(List<PlantSummary> list)
        {
            var ids = new HashSet<string>(list.Select(p => p.Id));
            foreach (var id in plants.Keys.Where(id => !ids.Contains(id)).ToArray()) plants.Remove(id);
            foreach (var p in list) { plants[p.Id] = p; OnPlantUpdated?.Invoke(p.Id); }
        }
        public void SetDetail(string id, Readings series, List<Diagnosis> history, List<Alert> warnings)
        {
            if (series != null) readings[id] = series;
            if (history != null) diagnoses[id] = history;
            if (warnings != null) alerts[id] = warnings;
            OnPlantUpdated?.Invoke(id);
        }
        public void Apply(CommandStatus value)
        {
            if (commands.TryGetValue(value.CommandId, out var old))
            {
                if (old.Status == "done" || old.Status == "rejected") return;
                if (old.Status == "timeout" && value.Status != "done") return;
                if (old.Status == "accepted" && value.Status == "sent") return;
                if (old.Status == value.Status && old.Reason == value.Reason && old.StopReason == value.StopReason) { commands[value.CommandId] = value; return; }
            }
            commands[value.CommandId] = value;
            pumpErrors.Remove(value.PlantId);
            if (value.Status == "timeout") uncertainPumps.Add(value.PlantId);
            if (value.Status == "done") uncertainPumps.Remove(value.PlantId);
            if (value.Action == "on")
            {
                if (value.Status == "done")
                {
                    var until = (value.DoneAt ?? DateTimeOffset.UtcNow).AddSeconds(60);
                    if (!pumpHolds.TryGetValue(value.PlantId, out var oldHold) || until > oldHold) pumpHolds[value.PlantId] = until;
                }
                if (value.Status == "timeout")
                {
                    var until = value.AckedAt.HasValue ? value.AckedAt.Value.AddSeconds((value.Duration ?? 30) + 10 + 60) : value.RequestedAt.AddSeconds(5 + 30 + 60);
                    if (!pumpHolds.TryGetValue(value.PlantId, out var oldHold) || until > oldHold) pumpHolds[value.PlantId] = until;
                }
            }
            var plant = Plant(value.PlantId);
            if (plant?.Latest != null)
            {
                bool? running = value.Action == "on" && value.Status == "accepted" ? true : value.Status == "done" ? false : (bool?)null;
                if (running.HasValue) { plant.Latest.PumpOn = running.Value; OnPlantUpdated?.Invoke(plant.Id); }
            }
            OnPumpEvent?.Invoke(value);
        }
        public void Apply(WsEvent e)
        {
            if (e == null) return;
            var p = Plant(e.PlantId);
            switch (e)
            {
                case ReadingEvent r when p != null:
                    if (p.Latest != null && r.Latest != null && r.Latest.Time < p.Latest.Time) return;
                    p.Latest = r.Latest; p.Health = r.Health; p.DeviceOnline = r.Online; OnPlantUpdated?.Invoke(p.Id); break;
                case DeviceEvent d when p != null:
                    p.DeviceOnline = d.Online;
                    if (!d.Online) p.Health = new Health { State = "unknown", Components = p.Health?.Components };
                    OnDeviceStatus?.Invoke(p.Id); OnPlantUpdated?.Invoke(p.Id); break;
                case PumpEvent pump:
                    if (commands.TryGetValue(pump.CommandId, out var cmd) && cmd.PlantId == pump.PlantId)
                    {
                        var copy = Json.Clone(cmd); copy.Status = pump.Status; copy.Reason = pump.Reason; copy.StopReason = pump.StopReason;
                        if (pump.Status == "accepted" && !copy.AckedAt.HasValue) copy.AckedAt = DateTimeOffset.UtcNow;
                        if (pump.Status == "done" && !copy.DoneAt.HasValue) copy.DoneAt = DateTimeOffset.UtcNow;
                        Apply(copy);
                    }
                    break;
                case DiagnosisEvent d:
                    if (!diagnoses.ContainsKey(e.PlantId)) diagnoses[e.PlantId] = new List<Diagnosis>();
                    var list = diagnoses[e.PlantId]; list.RemoveAll(item => item.Id == d.Diagnosis.Id); list.Insert(0, d.Diagnosis);
                    if (list.Count > 5) list.RemoveRange(5, list.Count - 5);
                    if (p != null) p.LastDiagnosis = d.Diagnosis;
                    OnDiagnosis?.Invoke(e.PlantId); OnPlantUpdated?.Invoke(e.PlantId); break;
                case AlertEvent a:
                    if (!alerts.ContainsKey(e.PlantId)) alerts[e.PlantId] = new List<Alert>();
                    alerts[e.PlantId].RemoveAll(item => item.Kind == a.Kind);
                    alerts[e.PlantId].Add(new Alert { PlantId = a.PlantId, Kind = a.Kind, Message = a.Message, CreatedAt = a.Time });
                    OnAlert?.Invoke(e.PlantId); OnPlantUpdated?.Invoke(e.PlantId); break;
            }
        }
    }
}
