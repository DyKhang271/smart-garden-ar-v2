using System;
using System.Collections.Generic;
using System.Linq;
using SmartGarden.Data;
using SmartGarden.Util;

namespace SmartGarden.State
{
    public enum ConnectionMode { Connecting, Mock, Live, Polling, Offline }
    public enum GardenAccess { Unverified, Verified, Rejected }
    public enum RosterStatus { Pending, Unavailable, Stale, Synchronized }
    public enum ServiceReadiness { Unverified, Ready, Degraded }
    // Only the main thread owns this store. UI never keeps a second copy of plant/network state.
    public sealed class GardenStore
    {
        public string PhotoNamespace { get; }
        public GardenStore(string photoNamespace = null) => PhotoNamespace = photoNamespace;

        readonly Dictionary<string, PlantSummary> plants = new Dictionary<string, PlantSummary>();
        readonly Dictionary<string, CommandStatus> commands = new Dictionary<string, CommandStatus>();
        readonly Dictionary<string, List<Diagnosis>> diagnoses = new Dictionary<string, List<Diagnosis>>();
        readonly Dictionary<string, List<Alert>> alerts = new Dictionary<string, List<Alert>>();
        readonly Dictionary<string, Readings> readings = new Dictionary<string, Readings>();
        readonly Dictionary<string, (DateTimeOffset Time, bool On)> pumpStates = new Dictionary<string, (DateTimeOffset, bool)>();
        readonly Dictionary<string, DateTimeOffset> pumpHolds = new Dictionary<string, DateTimeOffset>();
        readonly HashSet<string> pendingOn = new HashSet<string>();
        readonly HashSet<string> pendingOff = new HashSet<string>();
        readonly Dictionary<string, string> pumpErrors = new Dictionary<string, string>();
        readonly Dictionary<string, HashSet<string>> uncertainPumps = new Dictionary<string, HashSet<string>>();
        long revision, requestOrder, appliedPlantsOrder;
        readonly Dictionary<string, long> liveRevisions = new Dictionary<string, long>();
        readonly Dictionary<string, long> appliedAlertOrders = new Dictionary<string, long>();
        readonly Dictionary<string, long> appliedSeriesOrders = new Dictionary<string, long>();
        readonly Dictionary<string, Dictionary<string, long>> alertRevisions = new Dictionary<string, Dictionary<string, long>>();
        public readonly struct RefreshStamp
        {
            internal readonly long Revision, Order;
            internal RefreshStamp(long revision, long order) { Revision = revision; Order = order; }
        }
        // Capture before starting a GET, on the store's owning main thread.
        public RefreshStamp BeginRefresh() => new RefreshStamp(revision, ++requestOrder);
        public event Action<string> OnPlantUpdated, OnDeviceStatus, OnDiagnosis, OnAlert;
        public event Action<CommandStatus> OnPumpEvent;
        public event Action OnConnectionChanged;
        bool realtimeConnected;
        bool? rosterAvailable;
        bool hasSynchronizedRoster, confirmedEmptyRoster;
        long rosterConnectionOrder;
        public ConnectionMode Connection { get; private set; }
        public GardenAccess Access { get; private set; }
        public bool RosterSyncFailed => rosterAvailable == false;
        public RosterStatus Roster
        {
            get
            {
                if (rosterAvailable == true)
                    return plants.Count != 0 || confirmedEmptyRoster ? RosterStatus.Synchronized : RosterStatus.Pending;
                if (hasSynchronizedRoster || plants.Count != 0) return RosterStatus.Stale;
                return RosterSyncFailed ? RosterStatus.Unavailable : RosterStatus.Pending;
            }
        }
        public ServiceReadiness Readiness { get; private set; }
        public bool IsLive => Connection == ConnectionMode.Live;
        public IEnumerable<PlantSummary> Plants => plants.Values.OrderBy(p => p.Id);
        public PlantSummary Plant(string id) => id != null && plants.TryGetValue(id, out var p) ? p : null;
        public PlantSummary ByMarker(string id) => plants.Values.FirstOrDefault(p => p.MarkerId == id);
        public IReadOnlyList<Diagnosis> Diagnoses(string id) => id != null && diagnoses.TryGetValue(id, out var list) ? list : Array.Empty<Diagnosis>();
        public IReadOnlyList<Alert> Alerts(string id) => id != null && alerts.TryGetValue(id, out var list) ? list : Array.Empty<Alert>();
        readonly LightEstimate light = new LightEstimate();
        public string LightMetric(PlantSummary plant) => light.Display(plant);
        public IReadOnlyList<Alert> CareAlerts(string id)
        {
            var current = Alerts(id);
            var warning = IsLive || Connection == ConnectionMode.Polling ? light.Warning(Plant(id), DateTimeOffset.UtcNow) : null;
            return warning == null ? current : current.Append(warning).ToArray();
        }
        public Readings Readings(string id) => id != null && readings.TryGetValue(id, out var r) ? r : null;
        public CommandStatus LastCommand(string id) => commands.Values.Where(c => c.PlantId == id).OrderByDescending(c => c.RequestedAt).FirstOrDefault();
        public bool Busy(string id) => commands.Values.Any(c => c.PlantId == id && c.Action == "on" && (c.Status == "sent" || c.Status == "accepted"));
        public bool PumpUncertain(string id) => id != null && uncertainPumps.ContainsKey(id);
        public bool AwaitingStop(string id) => commands.Values.Any(c => c.PlantId == id && c.Action == "off" &&
            (c.Status == "sent" || c.Status == "accepted"));
        public bool CanStartPump(string id) => !PumpUncertain(id) && !pendingOn.Contains(id) && !pendingOff.Contains(id) &&
            !Busy(id) && !AwaitingStop(id) && RetryAfter(id) == 0 && Plant(id)?.Latest?.PumpOn != true;
        public int RetryAfter(string id) => id != null && pumpHolds.TryGetValue(id, out var until) ? Math.Max(0, (int)Math.Ceiling((until - DateTimeOffset.UtcNow).TotalSeconds)) : 0;
        public bool PumpPending(string id, string action) => (action == "on" ? pendingOn : pendingOff).Contains(id);
        public string PumpError(string id) => id != null && pumpErrors.TryGetValue(id, out var message) ? message : null;
        public void SetPumpError(string id, string message) => pumpErrors[id] = message;
        public bool TryBeginPump(string id) { if (!CanStartPump(id)) return false; pendingOn.Add(id); pumpErrors.Remove(id); return true; }
        public bool TryBeginOff(string id) { if (!pendingOff.Add(id)) return false; pumpErrors.Remove(id); return true; }
        public void EndPumpRequest(string id, string action = "on") => (action == "on" ? pendingOn : pendingOff).Remove(id);
        public bool MatchesPumpBinding(string id, PumpBinding binding) => binding?.Matches(Plant(id)) == true;
        void ResetPumpState(string id)
        {
            foreach (var cmd in commands.Values.Where(c => c.PlantId == id).ToArray()) commands.Remove(cmd.CommandId);
            pumpStates.Remove(id);
            pumpHolds.Remove(id); pendingOn.Remove(id); pendingOff.Remove(id);
            pumpErrors.Remove(id); uncertainPumps.Remove(id);
        }
        public void HoldPump(string id, double seconds, bool uncertain = false)
        {
            if (uncertain) MarkPumpUncertain(id);
            var until = DateTimeOffset.UtcNow.AddSeconds(seconds);
            if (!pumpHolds.TryGetValue(id, out var old) || until > old) pumpHolds[id] = until;
        }
        void MarkPumpUncertain(string id, CommandStatus timedOut = null)
        {
            if (!uncertainPumps.TryGetValue(id, out var blocked)) uncertainPumps[id] = blocked = new HashSet<string>();
            // Commands already known before an uncertain send cannot resolve its outcome.
            // When the timed-out command is known, its own later DONE can still resolve it.
            blocked.UnionWith(commands.Values.Where(c => c.PlantId == id &&
                (timedOut == null || c.CommandId != timedOut.CommandId && c.RequestedAt <= timedOut.RequestedAt)).Select(c => c.CommandId));
        }
        public void SetConnection(ConnectionMode mode) { if (Connection == mode) return; Connection = mode; OnConnectionChanged?.Invoke(); }

        internal void ReportRealtimeConnection(bool connected)
        {
            realtimeConnected = connected;
            if (UpdateLiveConnection()) OnConnectionChanged?.Invoke();
        }

        internal bool ApplyRosterResult(RefreshStamp request, List<PlantSummary> roster, bool rejected)
        {
            // A completed newer GET or local plant mutation owns the current roster.
            if (request.Order <= rosterConnectionOrder || request.Order < appliedPlantsOrder) return false;
            rosterConnectionOrder = request.Order;
            var previousRoster = Roster;
            bool available = roster != null;
            var access = available ? GardenAccess.Verified : rejected ? GardenAccess.Rejected : GardenAccess.Unverified;
            bool changed = rosterAvailable != available;
            rosterAvailable = available;
            hasSynchronizedRoster |= available;
            if (Connection != ConnectionMode.Mock)
            {
                changed |= Access != access;
                Access = access;
                if (access == GardenAccess.Unverified && Readiness == ServiceReadiness.Ready)
                {
                    Readiness = ServiceReadiness.Unverified;
                    changed = true;
                }
            }
            changed |= UpdateLiveConnection();
            if (available) ReplacePlantsSnapshot(roster, request, confirmedRoster: true);
            // A synchronized empty roster has no plant events of its own.
            if (changed || previousRoster != Roster) OnConnectionChanged?.Invoke();
            return true;
        }

        bool UpdateLiveConnection()
        {
            if (Connection == ConnectionMode.Mock) return false;
            var next = Access == GardenAccess.Rejected ? ConnectionMode.Offline
                : realtimeConnected ? ConnectionMode.Live
                : rosterAvailable == true ? ConnectionMode.Polling
                : rosterAvailable == false ? ConnectionMode.Offline
                : ConnectionMode.Connecting;
            if (Connection == next) return false;
            Connection = next;
            return true;
        }

        internal void ReportServiceReadiness(ServiceReadiness readiness)
        {
            // Preserve a known service problem until the server confirms recovery.
            if (readiness == ServiceReadiness.Unverified && Readiness == ServiceReadiness.Degraded) return;
            if (Readiness == readiness) return;
            Readiness = readiness;
            OnConnectionChanged?.Invoke();
        }
        static bool NewerReading(Latest candidate, Latest previous)
        {
            if (candidate == null) return false;
            if (previous == null) return true;
            if (candidate.ReceivedAt.HasValue || previous.ReceivedAt.HasValue)
                return candidate.ReceivedAt.HasValue && (!previous.ReceivedAt.HasValue || candidate.ReceivedAt > previous.ReceivedAt);
            return candidate.Time > previous.Time;
        }
        // ACKs and telemetry share the server receipt clock. Keep a running report on ties.
        bool CanUpdatePumpState(string id, DateTimeOffset time, bool on) =>
            !pumpStates.TryGetValue(id, out var current) || time > current.Time ||
            time == current.Time && (on || !current.On);

        void ObservePumpReading(string id, Latest latest)
        {
            if (latest?.ReceivedAt is DateTimeOffset time && CanUpdatePumpState(id, time, latest.PumpOn))
                pumpStates[id] = (time, latest.PumpOn);
        }

        Latest ApplyPumpState(string id, Latest latest)
        {
            if (latest == null || !pumpStates.TryGetValue(id, out var state) || latest.PumpOn == state.On) return latest;
            var merged = Json.Clone(latest);
            merged.PumpOn = state.On;
            return merged;
        }

        public void ReplacePlants(List<PlantSummary> list, RefreshStamp request = default) =>
            ReplacePlantsSnapshot(list, request, confirmedRoster: false);

        void ReplacePlantsSnapshot(List<PlantSummary> list, RefreshStamp request, bool confirmedRoster)
        {
            if (request.Order != 0 && request.Order < appliedPlantsOrder) return;
            if (request.Order != 0) appliedPlantsOrder = request.Order;
            confirmedEmptyRoster = confirmedRoster && list.Count == 0;
            var ids = new HashSet<string>(list.Select(p => p.Id));
            var removed = plants.Keys.Where(id => !ids.Contains(id)).ToArray();
            foreach (var id in removed)
            {
                light.Forget(id);
                plants.Remove(id); readings.Remove(id); diagnoses.Remove(id); alerts.Remove(id);
                ResetPumpState(id);
                liveRevisions.Remove(id); alertRevisions.Remove(id);
                appliedAlertOrders.Remove(id); appliedSeriesOrders.Remove(id);
            }
            foreach (var p in list)
            {
                if (plants.TryGetValue(p.Id, out var previous) && (p.DeviceId != previous.DeviceId || p.DeviceBoundAt != previous.DeviceBoundAt))
                {
                    // A later request can still return an older binding. Server binding tokens only advance.
                    if (request.Order != 0 && previous.DeviceBoundAt.HasValue &&
                        (!p.DeviceBoundAt.HasValue || p.DeviceBoundAt <= previous.DeviceBoundAt)) continue;
                    readings.Remove(p.Id); liveRevisions.Remove(p.Id); alerts.Remove(p.Id); alertRevisions.Remove(p.Id);
                    ResetPumpState(p.Id);
                    // Every alert request already in flight belongs to an earlier binding.
                    appliedAlertOrders[p.Id] = requestOrder + 1;
                }
                if (p.DeviceId != null) ObservePumpReading(p.Id, p.Latest);
                if (plants.TryGetValue(p.Id, out var old) && p.DeviceId == old.DeviceId && p.DeviceBoundAt == old.DeviceBoundAt)
                {
                    bool liveChanged = request.Order != 0 && liveRevisions.TryGetValue(p.Id, out var changed) && changed > request.Revision;
                    bool receivedNewerSnapshot = p.Latest?.ReceivedAt != null && NewerReading(p.Latest, old.Latest);
                    if (NewerReading(old.Latest, p.Latest) || liveChanged && !receivedNewerSnapshot)
                    { p.Latest = old.Latest; p.Health = old.Health; p.DeviceOnline = old.DeviceOnline; }
                    else if (liveChanged)
                    {
                        p.DeviceOnline = old.DeviceOnline;
                        if (!p.DeviceOnline) p.Health = old.Health;
                    }
                    if (old.LastDiagnosis != null && (p.LastDiagnosis == null || old.LastDiagnosis.CreatedAt > p.LastDiagnosis.CreatedAt)) p.LastDiagnosis = old.LastDiagnosis;
                }
                p.Latest = ApplyPumpState(p.Id, p.Latest);
                ApplyKnownDisease(p);
                plants[p.Id] = p;
                light.Observe(p);
            }
            // Publish only after the complete replacement; removed IDs must invalidate bound twins too.
            foreach (var id in removed) OnPlantUpdated?.Invoke(id);
            foreach (var p in list) OnPlantUpdated?.Invoke(p.Id);
        }
        public void SetDetail(string id, Readings series, List<Diagnosis> history, List<Alert> warnings, RefreshStamp request = default)
        {
            if (Plant(id) == null) return;
            if (series != null && (request.Order == 0 || !appliedSeriesOrders.TryGetValue(id, out var applied) || request.Order >= applied))
            { readings[id] = series; if (request.Order != 0) appliedSeriesOrders[id] = request.Order; }
            if (history != null) MergeDiagnoses(id, history);
            if (warnings != null) SetAlerts(id, warnings, request);
            OnPlantUpdated?.Invoke(id);
        }
        void MergeDiagnoses(string id, IEnumerable<Diagnosis> history)
        {
            diagnoses[id] = history.Concat(Diagnoses(id)).OrderByDescending(d => d.CreatedAt)
                .GroupBy(d => d.Id).Select(group => group.First()).Take(5).ToList();
            var latest = diagnoses[id].FirstOrDefault(); var plant = Plant(id);
            if (latest != null && plant != null && (plant.LastDiagnosis == null || latest.CreatedAt > plant.LastDiagnosis.CreatedAt)) plant.LastDiagnosis = latest;
            ApplyKnownDisease(plant);
        }
        // A local diagnosis and an older roster response can arrive before the next sensor sample.
        void ApplyKnownDisease(PlantSummary plant)
        {
            if (plant?.Health == null || plant.Health.DiseaseCapped) return;
            var now = DateTimeOffset.UtcNow;
            if (HealthIndex.CapsHealth(plant.LastDiagnosis, now) || Diagnoses(plant.Id).Any(d => HealthIndex.CapsHealth(d, now)))
                HealthIndex.ApplyDiseaseCap(plant.Health);
        }
        public void SetAlerts(string id, List<Alert> warnings, RefreshStamp request)
        {
            var plant = Plant(id);
            if (plant?.DeviceId == null || request.Order != 0 && appliedAlertOrders.TryGetValue(id, out var applied) && request.Order < applied) return;
            if (request.Order != 0) appliedAlertOrders[id] = request.Order;
            // Alert WS only announces creation. A GET clears resolved alerts, while an event
            // received after that GET began must survive its potentially older response.
            var concurrent = Alerts(id).Where(a => request.Order != 0 && alertRevisions.TryGetValue(id, out var kinds)
                && kinds.TryGetValue(a.Kind, out var changed) && changed > request.Revision);
            alerts[id] = concurrent.Concat(warnings.Where(a => !a.ResolvedAt.HasValue && (!plant.DeviceBoundAt.HasValue || a.CreatedAt >= plant.DeviceBoundAt.Value)))
                .GroupBy(a => a.Kind).Select(group => group.First()).ToList();
            OnAlert?.Invoke(id); OnPlantUpdated?.Invoke(id);
        }
        public void Apply(CommandStatus value)
        {
            if (string.IsNullOrEmpty(value?.CommandId)) return;
            commands.TryGetValue(value.CommandId, out var old);
            // A status without a token can only advance a command whose binding is already known.
            if (value.Binding == null && old != null && old.PlantId == value.PlantId)
            {
                value = Json.Clone(value); value.Binding = old.Binding;
            }
            var plant = Plant(value.PlantId);
            if (value.Binding?.Matches(plant) != true || value.Status == "done" && !value.DoneAt.HasValue) return;
            if (old != null)
            {
                if (old.Status == "done" || old.Status == "rejected") return;
                if (old.Status == "timeout" && value.Status != "done") return;
                if (old.Status == "accepted" && value.Status == "sent") return;
                if (old.Status == value.Status && old.Reason == value.Reason && old.StopReason == value.StopReason && old.AckedAt == value.AckedAt) { commands[value.CommandId] = value; return; }
            }
            commands[value.CommandId] = value;
            pumpErrors.Remove(value.PlantId);
            if (value.Status == "timeout") MarkPumpUncertain(value.PlantId, value);
            bool newerCommand = commands.Values.Any(c => c.PlantId == value.PlantId && c.RequestedAt > value.RequestedAt &&
                (c.Status == "sent" || c.Status == "accepted" || c.Status == "timeout"));
            bool reportsRunning = value.Action == "on" && value.Status == "accepted";
            var statusTime = value.Status == "done" ? value.DoneAt : reportsRunning ? value.AckedAt : null;
            bool predatesUncertainSend = value.Status == "done" && uncertainPumps.TryGetValue(value.PlantId, out var blocked) && blocked.Contains(value.CommandId);
            bool legacyReadingWithoutServerOrder = plant.Latest != null && !plant.Latest.ReceivedAt.HasValue && !pumpStates.ContainsKey(plant.Id);
            bool reliableState = statusTime.HasValue && !newerCommand && !predatesUncertainSend && !pendingOn.Contains(value.PlantId) &&
                !legacyReadingWithoutServerOrder && CanUpdatePumpState(value.PlantId, statusTime.Value, reportsRunning);
            if (value.Status == "done" && reliableState) uncertainPumps.Remove(value.PlantId);
            if (value.Action == "on")
            {
                if (value.Status == "done")
                {
                    var until = value.DoneAt.Value.AddSeconds(60);
                    if (!pumpHolds.TryGetValue(value.PlantId, out var oldHold) || until > oldHold) pumpHolds[value.PlantId] = until;
                }
                if (value.Status == "timeout")
                {
                    var until = value.AckedAt.HasValue ? value.AckedAt.Value.AddSeconds((value.Duration ?? 30) + 10 + 60) : value.RequestedAt.AddSeconds(5 + 30 + 60);
                    if (!pumpHolds.TryGetValue(value.PlantId, out var oldHold) || until > oldHold) pumpHolds[value.PlantId] = until;
                }
            }
            if (reliableState)
            {
                pumpStates[plant.Id] = (statusTime.Value, reportsRunning);
                plant.Latest = ApplyPumpState(plant.Id, plant.Latest);
                OnPlantUpdated?.Invoke(plant.Id);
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
                    if (p.DeviceId == null || p.DeviceBoundAt != r.DeviceBoundAt) return;
                    if (NewerReading(p.Latest, r.Latest)) return;
                    liveRevisions[p.Id] = ++revision;
                    ObservePumpReading(p.Id, r.Latest);
                    p.Latest = ApplyPumpState(p.Id, r.Latest); p.Health = r.Health; p.DeviceOnline = r.Online;
                    ApplyKnownDisease(p);
                    light.Observe(p);
                    OnPlantUpdated?.Invoke(p.Id); break;
                case DeviceEvent d when p != null:
                    if (p.DeviceId == null || p.DeviceBoundAt != d.DeviceBoundAt || d.DeviceId != null && d.DeviceId != p.DeviceId) return;
                    liveRevisions[p.Id] = ++revision;
                    p.DeviceOnline = d.Online;
                    if (!d.Online) p.Health = new Health { State = "unknown", Components = p.Health?.Components };
                    OnDeviceStatus?.Invoke(p.Id); OnPlantUpdated?.Invoke(p.Id); break;
                case PumpEvent pump when !string.IsNullOrEmpty(pump.CommandId):
                    if (commands.TryGetValue(pump.CommandId, out var cmd) && cmd.PlantId == pump.PlantId)
                    {
                        var copy = Json.Clone(cmd); copy.Status = pump.Status; copy.Reason = pump.Reason; copy.StopReason = pump.StopReason;
                        if (pump.Binding != null) copy.Binding = pump.Binding;
                        copy.AckedAt = pump.AckedAt ?? copy.AckedAt;
                        copy.DoneAt = pump.DoneAt ?? copy.DoneAt;
                        Apply(copy);
                    }
                    break;
                case DiagnosisEvent d:
                    if (p == null || d.Diagnosis == null) return;
                    MergeDiagnoses(e.PlantId, new[] { d.Diagnosis });
                    OnDiagnosis?.Invoke(e.PlantId); OnPlantUpdated?.Invoke(e.PlantId); break;
                case AlertEvent a:
                    if (p?.DeviceId == null || p.DeviceBoundAt.HasValue && a.Time < p.DeviceBoundAt.Value || Alerts(a.PlantId).Any(item => item.Kind == a.Kind && item.CreatedAt > a.Time)) return;
                    if (!alerts.ContainsKey(e.PlantId)) alerts[e.PlantId] = new List<Alert>();
                    if (!alertRevisions.ContainsKey(e.PlantId)) alertRevisions[e.PlantId] = new Dictionary<string, long>();
                    alertRevisions[e.PlantId][a.Kind] = ++revision;
                    alerts[e.PlantId].RemoveAll(item => item.Kind == a.Kind);
                    alerts[e.PlantId].Add(new Alert { PlantId = a.PlantId, Kind = a.Kind, Message = a.Message, CreatedAt = a.Time });
                    OnAlert?.Invoke(e.PlantId); OnPlantUpdated?.Invoke(e.PlantId); break;
            }
        }
    }
}
