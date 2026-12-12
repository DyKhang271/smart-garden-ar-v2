using System;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;

namespace SmartGarden.Data
{
    [Preserve] public class MapPosition { [JsonProperty("x")] public float X; [JsonProperty("y")] public float Y; }
    [Preserve] public class SensorValues
    {
        [JsonProperty("soil_moisture_pct")] public float? Soil;
        [JsonProperty("temp_c")] public float? Temperature;
        [JsonProperty("humidity_pct")] public float? Humidity;
        [JsonProperty("light_lux")] public float? Light;
        [JsonProperty("light_raw")] public int? LightRaw;
    }
    [Preserve] public class Reading : SensorValues { [JsonProperty("time")] public DateTimeOffset Time; }
    [Preserve] public class Latest : Reading
    {
        [JsonProperty("received_at")] public DateTimeOffset? ReceivedAt;
        [JsonProperty("seq")] public long? Sequence;
        [JsonProperty("pump_on")] public bool PumpOn;
    }
    [Preserve] public class HealthComponents
    {
        [JsonProperty("soil")] public float? Soil;
        [JsonProperty("temp")] public float? Temperature;
        [JsonProperty("light")] public float? Light;
    }
    [Preserve] public class Health
    {
        [JsonProperty("value")] public float? Value;
        [JsonProperty("state")] public string State;
        [JsonProperty("components")] public HealthComponents Components;
        [JsonProperty("disease_capped")] public bool DiseaseCapped;
    }
    [Preserve] public class DiagnosisSummary
    {
        [JsonProperty("label")] public string Label;
        [JsonProperty("label_vi")] public string LabelVi;
        [JsonProperty("confidence")] public float Confidence;
        [JsonProperty("uncertain")] public bool Uncertain;
        [JsonProperty("created_at")] public DateTimeOffset CreatedAt;
    }
    [Preserve] public class PlantSummary
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("species")] public string Species;
        [JsonProperty("device_id")] public string DeviceId;
        [JsonProperty("device_bound_at")] public DateTimeOffset? DeviceBoundAt;
        [JsonProperty("marker_id")] public string MarkerId;
        [JsonProperty("map")] public MapPosition Map;
        [JsonProperty("device_online")] public bool DeviceOnline;
        [JsonProperty("latest")] public Latest Latest;
        [JsonProperty("health")] public Health Health;
        [JsonProperty("last_diagnosis")] public DiagnosisSummary LastDiagnosis;
    }
    [Preserve] public class Readings
    {
        [JsonProperty("plant_id")] public string PlantId;
        [JsonProperty("bucket")] public string Bucket;
        [JsonProperty("points")] public List<Reading> Points;
    }
    [Preserve] public sealed class PumpBinding
    {
        [JsonProperty("device_id")] public string DeviceId;
        [JsonProperty("device_bound_at")]
        [JsonConverter(typeof(PumpBindingTimestampConverter))]
        public DateTimeOffset? DeviceBoundAt;
        public static PumpBinding From(PlantSummary plant) => string.IsNullOrEmpty(plant?.DeviceId) ? null :
            new PumpBinding { DeviceId = plant.DeviceId, DeviceBoundAt = plant.DeviceBoundAt };
        public bool Matches(PlantSummary plant) => plant != null && !string.IsNullOrEmpty(DeviceId) &&
            DeviceId == plant.DeviceId && DeviceBoundAt == plant.DeviceBoundAt;
    }
    [Preserve] public sealed class PumpBindingTimestampConverter : JsonConverter<DateTimeOffset?>
    {
        public override void WriteJson(JsonWriter writer, DateTimeOffset? value, JsonSerializer serializer) => writer.WriteValue(value?.UtcDateTime);
        public override DateTimeOffset? ReadJson(JsonReader reader, Type type, DateTimeOffset? existing, bool hasExisting, JsonSerializer serializer) => reader.Value switch
        {
            null when reader.TokenType == JsonToken.Null => null,
            DateTimeOffset offset => offset,
            DateTime instant => new DateTimeOffset(instant),
            string timestamp => DateTimeOffset.Parse(timestamp, CultureInfo.InvariantCulture),
            _ => throw new JsonSerializationException("Invalid pump binding timestamp")
        };
    }
    [Preserve] public class PumpRequest
    {
        [JsonProperty("action")] public string Action;
        [JsonProperty("duration_s", NullValueHandling = NullValueHandling.Ignore)] public int? Duration;
        [JsonProperty("expected_binding", NullValueHandling = NullValueHandling.Ignore)] public PumpBinding ExpectedBinding;
    }
    [Preserve] public class PumpAccepted
    {
        [JsonProperty("cmd_id")] public string CommandId;
        [JsonProperty("status")] public string Status;
        [JsonProperty("binding")] public PumpBinding Binding;
    }
    [Preserve] public class CommandStatus : PumpAccepted
    {
        [JsonProperty("plant_id")] public string PlantId;
        [JsonProperty("action")] public string Action;
        [JsonProperty("duration_s")] public int? Duration;
        [JsonProperty("source")] public string Source;
        [JsonProperty("reason")] public string Reason;
        [JsonProperty("stop_reason")] public string StopReason;
        [JsonProperty("ran_s")] public int? RanSeconds;
        [JsonProperty("requested_at")] public DateTimeOffset RequestedAt;
        [JsonProperty("acked_at")] public DateTimeOffset? AckedAt;
        [JsonProperty("done_at")] public DateTimeOffset? DoneAt;
    }
    [Preserve] public class SourceLink { [JsonProperty("title")] public string Title; [JsonProperty("url")] public string Url; }
    [Preserve] public class Advice
    {
        [JsonProperty("summary")] public string Summary;
        [JsonProperty("actions")] public string[] Actions;
        [JsonProperty("prevention")] public string[] Prevention;
        [JsonProperty("severity")] public string Severity;
        [JsonProperty("sources")] public SourceLink[] Sources;
    }
    [Preserve] public class Disease : Advice
    {
        [JsonProperty("label_vi")] public string LabelVi;
        [JsonProperty("symptoms")] public string[] Symptoms;
    }
    [Preserve] public class TopK { [JsonProperty("label")] public string Label; [JsonProperty("p")] public float Probability; }
    [Preserve] public class Prediction
    {
        [JsonProperty("label")] public string Label;
        [JsonProperty("confidence")] public float Confidence;
        [JsonProperty("top_k")] public TopK[] TopK;
        [JsonProperty("model_version")] public string ModelVersion;
        [JsonProperty("inference_ms")] public float InferenceMs;
    }
    [Preserve] public class Diagnosis : DiagnosisSummary
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("plant_id")] public string PlantId;
        [JsonProperty("top_k")] public TopK[] TopK;
        [JsonProperty("model_version")] public string ModelVersion;
        [JsonProperty("inference_ms")] public float InferenceMs;
        [JsonProperty("advice")] public Advice Advice;
    }
    [Preserve] public class Alert
    {
        [JsonProperty("id")] public long Id;
        [JsonProperty("plant_id")] public string PlantId;
        [JsonProperty("kind")] public string Kind;
        [JsonProperty("message")] public string Message;
        [JsonProperty("created_at")] public DateTimeOffset CreatedAt;
        [JsonProperty("resolved_at")] public DateTimeOffset? ResolvedAt;
    }
    [Preserve] public class ApiError
    {
        [JsonProperty("code")] public string Code;
        [JsonProperty("message")] public string Message;
        [JsonProperty("retry_after_s")] public int? RetryAfter;
    }
    [Preserve] public class ErrorEnvelope { [JsonProperty("error")] public ApiError Error; }
    [Preserve] public class HealthResponse
    {
        [JsonProperty("status")] public string Status;
        [JsonProperty("db")] public string Database;
        [JsonProperty("mqtt")] public string Mqtt;
    }
    // Typed transport fixtures retained for contract tests; app never connects to MQTT/model directly.
    [Preserve] public class Telemetry : SensorValues
    {
        [JsonProperty("ts")] public JToken Timestamp;
        [JsonProperty("seq")] public long Sequence;
        [JsonProperty("soil_raw")] public int? SoilRaw;
        [JsonProperty("pump_on")] public bool PumpOn;
        [JsonProperty("fw")] public string Firmware;
    }
    [Preserve] public class DeviceStatus
    {
        [JsonProperty("online")] public bool Online;
        [JsonProperty("ip")] public string Ip;
        [JsonProperty("rssi")] public int? Rssi;
        [JsonProperty("fw")] public string Firmware;
    }
    [Preserve] public class PumpCommand : PumpRequest { [JsonProperty("cmd_id")] public string CommandId; }
    [Preserve] public class PumpAck : PumpAccepted
    {
        [JsonProperty("ts")] public long Timestamp;
        [JsonProperty("reason")] public string Reason;
        [JsonProperty("retry_after_s")] public int? RetryAfter;
        [JsonProperty("ran_s")] public int? RanSeconds;
        [JsonProperty("stop_reason")] public string StopReason;
    }
    [Preserve] public class Preprocess
    {
        [JsonProperty("resize")] public int Resize;
        [JsonProperty("center_crop")] public int CenterCrop;
        [JsonProperty("color")] public string Color;
        [JsonProperty("mean")] public float[] Mean;
        [JsonProperty("std")] public float[] Std;
        [JsonProperty("layout")] public string Layout;
    }
    [Preserve] public class ModelInfo
    {
        [JsonProperty("model_version")] public string ModelVersion;
        [JsonProperty("labels")] public string[] Labels;
        [JsonProperty("input_size")] public int InputSize;
        [JsonProperty("preprocess")] public Preprocess Preprocess;
        [JsonProperty("dummy")] public bool Dummy;
    }
    [Preserve] public class WsEvent { [JsonProperty("type")] public string Type; [JsonProperty("plant_id")] public string PlantId; }
    [Preserve] public class ReadingEvent : WsEvent
    {
        [JsonProperty("device_bound_at")] public DateTimeOffset? DeviceBoundAt;
        [JsonProperty("latest")] public Latest Latest;
        [JsonProperty("health")] public Health Health;
        [JsonProperty("device_online")] public bool Online;
    }
    [Preserve] public class DeviceEvent : WsEvent
    {
        [JsonProperty("device_id")] public string DeviceId;
        [JsonProperty("device_bound_at")] public DateTimeOffset? DeviceBoundAt;
        [JsonProperty("online")] public bool Online;
        [JsonProperty("time")] public DateTimeOffset Time;
    }
    [Preserve] public class PumpEvent : WsEvent
    {
        [JsonProperty("cmd_id")] public string CommandId;
        [JsonProperty("status")] public string Status;
        [JsonProperty("reason")] public string Reason;
        [JsonProperty("stop_reason")] public string StopReason;
        [JsonProperty("binding")] public PumpBinding Binding;
        [JsonProperty("acked_at")] public DateTimeOffset? AckedAt;
        [JsonProperty("done_at")] public DateTimeOffset? DoneAt;
    }
    [Preserve] public class DiagnosisEvent : WsEvent { [JsonProperty("diagnosis")] public Diagnosis Diagnosis; }
    [Preserve] public class AlertEvent : WsEvent
    {
        [JsonProperty("kind")] public string Kind;
        [JsonProperty("message")] public string Message;
        [JsonProperty("time")] public DateTimeOffset Time;
    }
    public sealed class WsEventConverter : JsonConverter
    {
        public override bool CanConvert(Type type) => type == typeof(WsEvent);
        public override bool CanWrite => false;
        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer) => throw new NotSupportedException();
        public override object ReadJson(JsonReader reader, Type type, object existing, JsonSerializer serializer)
        {
            var obj = JObject.Load(reader);
            WsEvent e = (string)obj["type"] switch
            {
                "reading" => new ReadingEvent(), "device_status" => new DeviceEvent(),
                "pump" => new PumpEvent(), "diagnosis" => new DiagnosisEvent(),
                "alert" => new AlertEvent(), "ping" => new WsEvent(), _ => null
            };
            if (e != null) serializer.Populate(obj.CreateReader(), e);
            // Unknown events are deliberately ignored; no raw payload/URL/key is logged.
            return e;
        }
    }
    public static class Json
    {
        public static readonly JsonSerializerSettings Settings = new JsonSerializerSettings
        {
            DateParseHandling = DateParseHandling.DateTimeOffset,
            Converters = new List<JsonConverter> { new WsEventConverter() }
        };
        public static T Read<T>(string value) => JsonConvert.DeserializeObject<T>(value, Settings);
        public static string Write(object value) => JsonConvert.SerializeObject(value, Settings);
        public static T Clone<T>(T value) => Read<T>(Write(value));
    }
}
