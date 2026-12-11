using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using SmartGarden.Data;

namespace SmartGarden.Util
{
    // Port of the pure decisions in backend/app/alerts.py (ADR-005). Without a server there is no stored
    // alert table, so the open/resolved state is rebuilt by replaying the readings in time order.
    public sealed class AlertRule
    {
        [JsonProperty("kind")] public string Kind;
        [JsonProperty("metric")] public string Metric;
        [JsonProperty("op")] public string Op;
        [JsonProperty("on")] public double On;
        [JsonProperty("off")] public double Off;
        [JsonProperty("minutes")] public int Minutes;
        [JsonProperty("samples")] public int? Samples;
        [JsonProperty("window")] public string Window;
        [JsonProperty("temp_range")] public double[] TempRange;
        [JsonProperty("message")] public string Message;
    }

    public sealed class AlertProfile
    {
        [JsonProperty("alerts")] public List<AlertRule> Alerts;
        public static AlertProfile Parse(string json) => JsonConvert.DeserializeObject<AlertProfile>(json);
        public static AlertProfile LoadTomato() =>
            Parse(UnityEngine.Resources.Load<UnityEngine.TextAsset>("Firebase/tomato_conditions").text);
    }

    public static class AlertRules
    {
        public const string OfflineMessage = "Thiết bị đang ngoại tuyến.";
        const double SustainFraction = .9;
        static readonly TimeSpan Local = TimeSpan.FromHours(7);

        public static double? Metric(SensorValues v, string metric) => metric switch
        {
            "temp_c" => v?.Temperature, "humidity_pct" => v?.Humidity,
            "soil_moisture_pct" => v?.Soil, "light_lux" => v?.Light, _ => null
        };

        public static bool InWindow(string window, int hour) => window switch
        {
            null => true,
            "night" => !(hour >= 6 && hour < 18),
            "day" => hour >= 6 && hour < 18,
            "day_core" => hour >= 9 && hour < 15,
            _ => false
        };

        static bool Beyond(string op, double value, double threshold) => op == "gt" ? value > threshold : value < threshold;

        public static bool TriggeredNow(AlertRule rule, SensorValues latest, int hour)
        {
            var value = Metric(latest, rule.Metric);
            if (value == null || !InWindow(rule.Window, hour) || !Beyond(rule.Op, value.Value, rule.On)) return false;
            if (rule.TempRange == null) return true;
            var temp = latest.Temperature;
            return temp.HasValue && rule.TempRange[0] <= temp.Value && temp.Value <= rule.TempRange[1];
        }

        static bool Condition(AlertRule rule, Reading row)
        {
            var value = Metric(row, rule.Metric);
            if (value == null || !Beyond(rule.Op, value.Value, rule.On)) return false;
            if (rule.TempRange == null) return true;
            var temp = row.Temperature;
            return temp.HasValue && rule.TempRange[0] <= temp.Value && temp.Value <= rule.TempRange[1];
        }

        // history: oldest-first, the evaluated reading last. Mirrors sustained() + window_stats().
        public static bool Sustained(AlertRule rule, IReadOnlyList<Reading> history, DateTimeOffset now)
        {
            if (rule.Samples is int samples)
            {
                if (history.Count < samples) return false;
                for (int i = history.Count - samples; i < history.Count; i++)
                {
                    var value = Metric(history[i], rule.Metric);
                    if (value == null || !Beyond(rule.Op, value.Value, rule.On)) return false;
                }
                return true;
            }
            if (rule.Minutes <= 0) return true;
            var start = now.AddMinutes(-rule.Minutes);
            int total = 0, ok = 0; DateTimeOffset? oldest = null;
            foreach (var row in history)
            {
                if (row.Time < start || row.Time > now || Metric(row, rule.Metric) == null) continue;
                total++; if (Condition(rule, row)) ok++;
                if (oldest == null || row.Time < oldest) oldest = row.Time;
            }
            double age = oldest.HasValue ? (now - oldest.Value).TotalSeconds : 0;
            return total >= 3 && ok >= SustainFraction * total && age >= SustainFraction * rule.Minutes * 60;
        }

        // true = raise, false = resolve, null = keep the current state.
        public static bool? Decide(AlertRule rule, SensorValues latest, int hour, bool held)
        {
            var value = Metric(latest, rule.Metric);
            if (value == null) return null;
            if (held && TriggeredNow(rule, latest, hour)) return true;
            if (Beyond(rule.Op == "gt" ? "lt" : "gt", value.Value, rule.Off)) return false;
            return null;
        }

        // readings: any order, already limited to the current device binding. Returns open alerts.
        public static List<Alert> Evaluate(AlertProfile profile, string plantId, IEnumerable<Reading> readings, bool online, DateTimeOffset now)
        {
            var rows = readings.Where(r => r != null && r.Time <= now).OrderBy(r => r.Time).ToList();
            var open = new Dictionary<string, DateTimeOffset>();
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i]; int hour = row.Time.ToOffset(Local).Hour;
                var past = rows.GetRange(0, i + 1);
                foreach (var rule in profile.Alerts)
                {
                    bool held = TriggeredNow(rule, row, hour) && Sustained(rule, past, row.Time);
                    var decision = Decide(rule, row, hour, held);
                    if (decision == true && !open.ContainsKey(rule.Kind)) open[rule.Kind] = row.Time;
                    else if (decision == false) open.Remove(rule.Kind);
                }
            }
            var result = new List<Alert>();
            // Like the backend, an offline device keeps earlier alerts open (decision = keep) and adds "offline".
            foreach (var rule in profile.Alerts)
                    if (open.TryGetValue(rule.Kind, out var created)) result.Add(Make(plantId, rule.Kind, rule.Message, created));
            if (!online) result.Add(Make(plantId, "offline", OfflineMessage, rows.Count > 0 ? rows[rows.Count - 1].Time : now));
            return result;
        }

        static Alert Make(string plantId, string kind, string message, DateTimeOffset created) => new Alert
        {
            // Stable per plant/kind/start so the UI does not see a new alert on every refresh.
            Id = StableId(plantId + "|" + kind + "|" + created.ToUnixTimeSeconds()),
            PlantId = plantId, Kind = kind, Message = message, CreatedAt = created.ToUniversalTime(), ResolvedAt = null
        };

        static long StableId(string value)
        {
            unchecked
            {
                ulong hash = 14695981039346656037UL;
                foreach (char c in value) { hash ^= c; hash *= 1099511628211UL; }
                return (long)(hash & 0x7FFFFFFFFFFFFFFF);
            }
        }
    }
}
