using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using SmartGarden.Data;

namespace SmartGarden.Net
{
    // Pure mapping between the Firebase tree (docs/contracts/firebase-rtdb.md) and the app's v1 contract types.
    public static class FirebaseModel
    {
        public const double OnlineWindowSeconds = 30; // device writes status every 5 s

        public static DateTimeOffset? Millis(JToken value)
        {
            if (value == null || (value.Type != JTokenType.Integer && value.Type != JTokenType.Float)) return null;
            double ms = (double)value;
            return ms >= 0 && ms <= DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()
                ? DateTimeOffset.FromUnixTimeMilliseconds((long)ms) : (DateTimeOffset?)null;
        }

        public static DateTimeOffset? Iso(JToken value)
        {
            if (value == null || value.Type == JTokenType.Null) return null;
            if (value.Type == JTokenType.Date) return value.ToObject<DateTimeOffset>();
            return DateTimeOffset.TryParse((string)value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed) ? parsed : (DateTimeOffset?)null;
        }

        public static string IsoString(DateTimeOffset value) => value.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

        static float? F(JToken token) => token == null || token.Type == JTokenType.Null ? (float?)null : (float)token;
        static int? I(JToken token) => token == null || token.Type == JTokenType.Null ? (int?)null : (int)Math.Round((double)token);

        static void Fill(SensorValues target, JObject source)
        {
            target.Soil = F(source["soil_moisture_pct"]); target.Temperature = F(source["temp_c"]);
            target.Humidity = F(source["humidity_pct"]); target.Light = F(source["light_lux"]); target.LightRaw = I(source["light_raw"]);
        }

        public static Latest ToLatest(JObject latest)
        {
            var at = Millis(latest?["server_ts"]);
            if (latest == null || at == null) return null;
            var result = new Latest { Time = at.Value, ReceivedAt = at, Sequence = (long?)latest["seq"], PumpOn = (bool?)latest["pump_on"] ?? false };
            Fill(result, latest);
            return result;
        }

        public static Reading ToReading(JObject row)
        {
            var at = Millis(row?["ts"]);
            if (at == null) return null;
            var result = new Reading { Time = at.Value };
            Fill(result, row);
            return result;
        }

        static bool Fresh(JToken timestamp, DateTimeOffset serverNow) =>
            Millis(timestamp) is DateTimeOffset seen && (serverNow - seen).TotalSeconds is >= -5 and < OnlineWindowSeconds;

        public static bool IsOnline(JObject status, DateTimeOffset serverNow) =>
            status?["online"]?.Type == JTokenType.Boolean && (bool)status["online"] && Fresh(status["last_seen"], serverNow);

        public static string PairingIssue(JObject device, DateTimeOffset serverNow)
        {
            if (device == null) return "DEVICE_NOT_FOUND";
            if (!IsOnline(device["status"] as JObject, serverNow)) return "DEVICE_OFFLINE";
            // ADC zero is a measurement. A fresh sample is not proof the analog probe is wired.
            if (!(device["latest"] is JObject latest) || !Fresh(latest["server_ts"], serverNow) ||
                latest["soil_raw"]?.Type != JTokenType.Integer || (double)latest["soil_raw"] is < 0 or > 4095)
                return "NO_SOIL_SIGNAL";
            return PumpMayBeRunning(device) ? "PUMP_NOT_STOPPED" : null;
        }

        public static bool PumpMayBeRunning(JObject device)
        {
            if (device?["latest"] is JObject latest &&
                (latest["pump_on"]?.Type != JTokenType.Boolean || (bool)latest["pump_on"])) return true;
            if (device?["cmd"] == null || device["cmd"].Type == JTokenType.Null) return false;
            if (!(device["cmd"] is JObject cmd) || cmd["cmd_id"]?.Type != JTokenType.String) return true;
            // A new command can arrive before the next telemetry sample. Offline is not proof of a stop.
            var id = (string)cmd["cmd_id"];
            var ack = id == null ? null : (device["acks"] as JObject)?[id] as JObject;
            if (ack?["cmd_id"]?.Type != JTokenType.String || (string)ack["cmd_id"] != id ||
                ack["status"]?.Type != JTokenType.String || cmd["action"]?.Type != JTokenType.String) return true;
            return (string)ack["status"] != "done" &&
                !((string)cmd["action"] == "on" && (string)ack["status"] == "rejected");
        }

        public static PlantSummary ToPlant(string id, JObject plant)
        {
            if (plant == null || (bool?)plant["archived"] == true) return null;
            var map = plant["map"] as JObject;
            return new PlantSummary
            {
                Id = id, Name = (string)plant["name"], Species = (string)plant["species"] ?? "tomato",
                DeviceId = (string)plant["device_id"], DeviceBoundAt = Iso(plant["device_bound_at"]),
                MarkerId = (string)plant["marker_id"],
                Map = new MapPosition { X = (float?)map?["x"] ?? .5f, Y = (float?)map?["y"] ?? .5f }
            };
        }

        // Average each sensor over fixed buckets aligned to the Unix epoch, like the backend time_bucket.
        public static List<Reading> Bucket(IEnumerable<Reading> rows, TimeSpan size)
        {
            long ticks = size.Ticks;
            return rows.Where(r => r != null).GroupBy(r => r.Time.UtcTicks / ticks).OrderBy(g => g.Key).Select(g =>
            {
                float? Avg(Func<Reading, float?> pick) { var v = g.Select(pick).Where(x => x.HasValue).ToList(); return v.Count == 0 ? (float?)null : v.Average(x => x.Value); }
                var raw = g.Select(r => r.LightRaw).Where(x => x.HasValue).ToList();
                return new Reading
                {
                    Time = new DateTimeOffset(g.Key * ticks, TimeSpan.Zero),
                    Soil = Avg(r => r.Soil), Temperature = Avg(r => r.Temperature), Humidity = Avg(r => r.Humidity), Light = Avg(r => r.Light),
                    LightRaw = raw.Count == 0 ? (int?)null : (int)Math.Round(raw.Average(x => x.Value))
                };
            }).ToList();
        }

        public static TimeSpan ParseBucket(string bucket)
        {
            if (string.IsNullOrEmpty(bucket) || bucket.Length < 2 || !int.TryParse(bucket.Substring(0, bucket.Length - 1), out var n) || n <= 0) return TimeSpan.FromMinutes(15);
            return bucket[bucket.Length - 1] switch { 'm' => TimeSpan.FromMinutes(n), 'h' => TimeSpan.FromHours(n), 'd' => TimeSpan.FromDays(n), _ => TimeSpan.FromMinutes(15) };
        }

        // Ack timestamps are receipt times on the phone (ADR-003: firmware ts may be 0 before NTP).
        public static CommandStatus ApplyAck(CommandStatus command, JObject ack, DateTimeOffset receivedAt)
        {
            var copy = Json.Clone(command);
            string status = (string)ack?["status"];
            if (status == null || (string)ack["cmd_id"] != command.CommandId) return copy;
            if (Rank(status) == 0 || Rank(status) < Rank(copy.Status) ||
                copy.Status == "done" || copy.Status == "rejected" || (copy.Status == "timeout" && status != "done")) return copy;
            copy.Status = status;
            if (status == "accepted" || status == "done") copy.AckedAt ??= receivedAt;
            if (status == "done") { copy.DoneAt ??= receivedAt; copy.RanSeconds = (int?)ack["ran_s"]; copy.StopReason = (string)ack["stop_reason"]; }
            if (status == "rejected") { copy.Reason = (string)ack["reason"]; copy.DoneAt ??= receivedAt; }
            return copy;
        }

        static int Rank(string status) => status switch { "sent" => 0, "accepted" => 1, "rejected" => 2, "done" => 2, "timeout" => 2, _ => 0 };

        // Apply a streaming "put"/"patch" at path into a local copy of the subtree.
        public static JToken ApplyEvent(JToken root, string path, JToken data, bool patch)
        {
            var parts = (path ?? "/").Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                if (!patch) return data?.Type == JTokenType.Null ? null : data?.DeepClone();
                var merged = root as JObject ?? new JObject();
                foreach (var p in (data as JObject)?.Properties() ?? Enumerable.Empty<JProperty>())
                    if (p.Value.Type == JTokenType.Null) merged.Remove(p.Name); else merged[p.Name] = p.Value.DeepClone();
                return merged;
            }
            var obj = root as JObject ?? new JObject();
            var child = obj[parts[0]];
            var updated = ApplyEvent(child, string.Join("/", parts.Skip(1)), data, patch);
            if (updated == null || updated.Type == JTokenType.Null) obj.Remove(parts[0]); else obj[parts[0]] = updated;
            return obj;
        }
    }

    // Incremental text/event-stream parser (event + data lines, blank line ends an event).
    public sealed class SseParser
    {
        readonly StringBuilder line = new StringBuilder();
        readonly Decoder decoder = new UTF8Encoding(false).GetDecoder();
        string eventName; readonly StringBuilder data = new StringBuilder();

        public List<(string Event, string Data)> Feed(byte[] bytes, int count)
        {
            var chars = new char[decoder.GetCharCount(bytes, 0, count)];
            decoder.GetChars(bytes, 0, count, chars, 0);
            return Feed(new string(chars));
        }

        public List<(string Event, string Data)> Feed(string text)
        {
            var events = new List<(string, string)>();
            foreach (char c in text)
            {
                if (c == '\r') continue;
                if (c != '\n') { line.Append(c); continue; }
                string current = line.ToString(); line.Clear();
                if (current.Length == 0)
                {
                    if (eventName != null || data.Length > 0) events.Add((eventName ?? "message", data.ToString()));
                    eventName = null; data.Clear();
                }
                else if (current.StartsWith("event:", StringComparison.Ordinal)) eventName = current.Substring(6).Trim();
                else if (current.StartsWith("data:", StringComparison.Ordinal))
                {
                    if (data.Length > 0) data.Append('\n');
                    data.Append(current.Substring(5).TrimStart());
                }
            }
            return events;
        }
    }
}
