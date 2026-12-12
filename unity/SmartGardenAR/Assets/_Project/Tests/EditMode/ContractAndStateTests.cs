using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using NUnit.Framework;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Util;
using UnityEngine;

namespace SmartGarden.Tests
{
    public class ContractAndStateTests
    {
        [TestCase("{\"light_raw\":558}", "558 ADC")]
        [TestCase("{\"light_raw\":4016}", "4016 ADC")]
        [TestCase("{\"light_raw\":0}", "0 ADC")]
        [TestCase("{\"light_lux\":80,\"light_raw\":558}", "80 lux")]
        [TestCase("{}", "—")]
        public void DisplaysMeasuredLightInItsOwnUnit(string json, string expected) =>
            Assert.That(TimeFmt.LightMetric(JsonConvert.DeserializeObject<Latest>(json)), Is.EqualTo(expected));

        [TestCase(3790, "Yếu", "low_light")]
        [TestCase(1861, "Mạnh", "high_light")]
        [TestCase(2700, "Vừa", null)]
        public void LightAdvisoryUsesDistinctDaytimeSamples(int adc, string label, string kind)
        {
            var sensor = new LightEstimate();
            var plant = new PlantSummary { Id = "plant-01", DeviceId = "esp32-01", DeviceOnline = true };
            var start = new DateTimeOffset(2026, 12, 12, 15, 0, 0, TimeSpan.FromHours(7));
            void Record(int seconds, int raw)
            {
                plant.Latest = new Latest { LightRaw = raw, Time = start.AddSeconds(seconds) };
                sensor.Observe(plant);
            }
            Record(0, adc); Record(0, adc); Record(5, adc);
            Assert.That(sensor.Display(plant), Is.EqualTo("Đang đo"));
            Record(10, adc);
            Assert.That(sensor.Display(plant), Is.EqualTo(label));
            Assert.That(sensor.Warning(plant, plant.Latest.Time)?.Kind, Is.EqualTo(kind));
            Record(15, 4095 - adc);
            Assert.That(sensor.Display(plant), Is.EqualTo(label), "Ignore an isolated spike");
            Assert.That(sensor.Warning(plant, start.AddMinutes(1)), Is.Null);
            plant.DeviceBoundAt = start.AddSeconds(16);
            Record(20, adc);
            Assert.That(sensor.Warning(plant, plant.Latest.Time), Is.Null);
            Record(10800, adc); Record(10805, adc); Record(10810, adc);
            Assert.That(sensor.Warning(plant, plant.Latest.Time), Is.Null, "Quiet after 18:00 in Vietnam");
            plant.Latest.Light = 160;
            sensor.Observe(plant);
            Assert.That(sensor.Display(plant), Is.EqualTo("160 lux"));
        }

        static readonly Dictionary<string, Type> Types = new Dictionary<string, Type>
        {
            ["alerts"] = typeof(List<Alert>), ["diagnosis"] = typeof(Diagnosis), ["disease_kb_entry"] = typeof(Disease),
            ["error"] = typeof(ErrorEnvelope), ["health_response"] = typeof(HealthResponse), ["model_info"] = typeof(ModelInfo),
            ["plant_list"] = typeof(List<PlantSummary>), ["plant_summary"] = typeof(PlantSummary), ["predict_response"] = typeof(Prediction),
            ["preprocess"] = typeof(Preprocess), ["pump_accepted"] = typeof(PumpAccepted), ["pump_ack"] = typeof(PumpAck),
            ["pump_command_status"] = typeof(CommandStatus), ["pump_command"] = typeof(PumpCommand), ["pump_request"] = typeof(PumpRequest),
            ["readings"] = typeof(Readings), ["status"] = typeof(DeviceStatus), ["telemetry"] = typeof(Telemetry), ["ws_event"] = typeof(WsEvent)
        };
        static IEnumerable<TestCaseData> Fixtures() => Resources.LoadAll<TextAsset>("Fixtures").OrderBy(f => f.name).Select(f => new TestCaseData(f.name).SetName("Parse_" + f.name));
        static T Fixture<T>(string name) => Json.Read<T>(Resources.Load<TextAsset>("Fixtures/" + name).text);
        [TestCaseSource(nameof(Fixtures))]
        public void EveryValidFixtureMapsToTypedFields(string name)
        {
            var text = Resources.Load<TextAsset>("Fixtures/" + name).text;
            var settings = new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error, DateParseHandling = DateParseHandling.DateTimeOffset };
            settings.Converters.Add(new WsEventConverter());
            var result = JsonConvert.DeserializeObject(text, Types[name.Split('.')[0]], settings);
            Assert.That(result, Is.Not.Null, name);
            if (result is PlantSummary p) { Assert.That(p.Id, Does.StartWith("plant-")); Assert.That(p.Health.State, Is.Not.Empty); }
            if (result is Diagnosis d) { Assert.That(d.TopK.Length, Is.EqualTo(3)); if (d.Uncertain) Assert.That(d.Advice, Is.Null); }
            if (result is Readings readings) Assert.That(readings.Points.Count, Is.EqualTo(96));
            if (result is PumpAccepted accepted) Assert.That(Guid.TryParse(accepted.CommandId, out _), Is.True);
        }
        [Test] public void EnvironmentAlertKindsParseAndKeepMessages()
        {
            var alerts = Fixture<List<Alert>>("alerts.environment");
            Assert.That(alerts.Select(a => a.Kind), Is.EquivalentTo(new[] { "night_heat", "cold", "chill", "humid", "blight_risk", "dry_air", "soil_wet", "low_light" }));
            Assert.That(alerts.All(a => !string.IsNullOrEmpty(a.Message) && a.Message.Length <= 90), Is.True);
        }
        [Test] public void FixtureInventoryIncludesAllFiftyAndNoInvalid()
        {
            // 51 since contract v1.2 (ADR-005) added alerts.environment.json.
            Assert.That(Resources.LoadAll<TextAsset>("Fixtures").Length, Is.EqualTo(51));
            Assert.That(Resources.Load<TextAsset>("Fixtures/invalid/health.invalid"), Is.Null);
        }
        [TestCase("plant_summary.no_data")]
        [TestCase("plant_summary.offline_all_null")]
        [TestCase("plant_summary.online_all_null")]
        public void NullIsNotZero(string name)
        {
            var p = Fixture<PlantSummary>(name); Assert.That(p.Health.Value, Is.Null);
            Assert.That(HealthBadge.Text(p.Health), Does.Contain("Thiếu dữ liệu"));
            Assert.That(TimeFmt.Metric(p.Latest?.Soil, "%"), Is.EqualTo("—"));
        }
        [TestCase("healthy", "Khỏe mạnh", "+")]
        [TestCase("warning", "Cần chú ý", "!")]
        [TestCase("critical", "Cần chăm sóc", "×")]
        [TestCase("unknown", "Thiếu dữ liệu", "?")]
        public void HealthHasTextAndShape(string state, string label, string shape)
        { Assert.That(HealthBadge.Label(state), Is.EqualTo(label)); Assert.That(HealthBadge.Shape(state), Is.EqualTo(shape)); }
        [Test] public void CardFallsBackToAirWhenNoSoilProbe()
        {
            Assert.That(TimeFmt.CardMetric(new Latest { Soil = 52.8f, Temperature = 23.4f, Humidity = 59 }), Is.EqualTo(("Độ ẩm đất", "52.8%")));
            Assert.That(TimeFmt.CardMetric(new Latest { Temperature = 23.4f, Humidity = 59 }), Is.EqualTo(("Nhiệt độ · ẩm 59%", "23.4°C")));
            Assert.That(TimeFmt.CardMetric(new Latest { Temperature = 23.4f }), Is.EqualTo(("Nhiệt độ", "23.4°C")));
            Assert.That(TimeFmt.CardMetric(null), Is.EqualTo(("Độ ẩm đất", "—")));
            Assert.That(TimeFmt.PinMetric(new Latest { Temperature = 23.4f }), Is.EqualTo("23.4°C"));
            Assert.That(TimeFmt.PinMetric(new Latest { Soil = 40, Temperature = 23.4f }), Is.EqualTo("40% đất"));
        }
        [Test] public void VietnamDateRollover()
        { Assert.That(TimeFmt.Vietnam(DateTimeOffset.Parse("2026-10-16T20:35:00Z")), Is.EqualTo("03:35 · 17/10/2026")); }
        [Test] public void MissingAndFutureAge()
        { Assert.That(TimeFmt.Age(null, DateTimeOffset.UtcNow), Is.EqualTo("Chưa có dữ liệu")); Assert.That(TimeFmt.Age(DateTimeOffset.UtcNow.AddDays(1), DateTimeOffset.UtcNow), Is.EqualTo("0 giây trước")); }
        [Test] public void WsDispatchAndUnknown()
        {
            Assert.That(Fixture<WsEvent>("ws_event.reading"), Is.TypeOf<ReadingEvent>());
            Assert.That(Fixture<WsEvent>("ws_event.pump"), Is.TypeOf<PumpEvent>());
            Assert.That(Json.Read<WsEvent>("{\"type\":\"future\",\"other\":1}"), Is.Null);
        }
        [Test] public void OffOmitsDurationAndUsesUuidV4()
        {
            Assert.That(Json.Write(new PumpRequest { Action = "off" }), Is.EqualTo("{\"action\":\"off\"}"));
            var now = DateTimeOffset.UtcNow; var engine = new MockPumpEngine(() => now);
            var result = engine.Request("plant-02", true, "on", 1);
            Assert.That(Guid.Parse(result.Value.CommandId).ToString()[14], Is.EqualTo('4'));
        }
        [Test] public void PumpBoundsOfflineBusyCooldownAndOffBypass()
        {
            var now = DateTimeOffset.UtcNow; var engine = new MockPumpEngine(() => now);
            Assert.That(engine.Request("plant-02", false, "on", 5).Error.Code, Is.EqualTo("DEVICE_OFFLINE"));
            foreach (int duration in new[] { -1, 0, 31 }) Assert.That(engine.Request("plant-02", true, "on", duration).Error.Code, Is.EqualTo("VALIDATION"));
            var on = engine.Request("plant-02", true, "on", 30); Assert.That(on.Ok, Is.True);
            Assert.That(engine.Request("plant-02", true, "on", 1).Error.Code, Is.EqualTo("PUMP_BUSY"));
            now = now.AddSeconds(1); engine.Tick(); Assert.That(engine.Get(on.Value.CommandId).Status, Is.EqualTo("accepted"));
            var off = engine.Request("plant-02", true, "off", null); Assert.That(off.Ok, Is.True);
            Assert.That(engine.Get(on.Value.CommandId).StopReason, Is.EqualTo("off_cmd"));
            Assert.That(engine.Request("plant-02", true, "on", 1).Error.RetryAfter, Is.EqualTo(60));
            Assert.That(engine.Request("plant-02", true, "off", null).Ok, Is.True);
            now = now.AddSeconds(60); Assert.That(engine.Request("plant-02", true, "on", 1).Ok, Is.True);
        }
        [Test] public void IdleOffDoesNotCreateCooldownAndCompletionDoes()
        {
            var now = DateTimeOffset.UtcNow; var engine = new MockPumpEngine(() => now);
            Assert.That(engine.Request("plant-02", true, "off", null).Ok, Is.True);
            var on = engine.Request("plant-02", true, "on", 1); Assert.That(on.Ok, Is.True);
            now = now.AddSeconds(2); engine.Tick(); Assert.That(engine.Get(on.Value.CommandId).Status, Is.EqualTo("done"));
            Assert.That(engine.Request("plant-02", true, "on", 1).Error.Code, Is.EqualTo("PUMP_COOLDOWN"));
        }
        [Test] public void StoreRejectsRegressionAndDuplicateButAcceptsLateDone()
        {
            var store = new GardenStore(); int events = 0; store.OnPumpEvent += _ => events++;
            store.ReplacePlants(Fixture<List<PlantSummary>>("plant_list.demo"));
            CommandStatus C(string status) => new CommandStatus { CommandId = "id", PlantId = "plant-02", Action = "on", Status = status, Binding = PumpBinding.From(store.Plant("plant-02")), DoneAt = status == "done" ? DateTimeOffset.UtcNow : null };
            store.Apply(C("sent")); store.Apply(C("accepted")); store.Apply(C("sent")); store.Apply(C("accepted"));
            Assert.That(events, Is.EqualTo(2));
            store.Apply(C("timeout")); store.Apply(C("accepted")); Assert.That(store.LastCommand("plant-02").Status, Is.EqualTo("timeout"));
            store.Apply(C("done")); store.Apply(C("rejected")); Assert.That(store.LastCommand("plant-02").Status, Is.EqualTo("done"));
        }
        [Test] public void StoreMarkerDeviceOfflineAndStaleReading()
        {
            var store = new GardenStore(); store.ReplacePlants(Fixture<List<PlantSummary>>("plant_list.demo"));
            Assert.That(store.ByMarker("pot-02").Id, Is.EqualTo("plant-02"));
            store.Apply(new DeviceEvent { PlantId = "plant-02", Online = false });
            Assert.That(store.Plant("plant-02").Health.Value, Is.Null);
            var latest = store.Plant("plant-02").Latest;
            store.Apply(new ReadingEvent { PlantId = "plant-02", Latest = new Latest { Time = latest.Time.AddHours(-1) }, Online = true });
            Assert.That(store.Plant("plant-02").Latest.Time, Is.EqualTo(latest.Time));
        }
        [Test] public void PumpDisplayIsIsolatedAndTimeoutDoesNotClaimOff()
        {
            var store = new GardenStore(); store.ReplacePlants(Fixture<List<PlantSummary>>("plant_list.demo"));
            store.Plant("plant-02").Latest.ReceivedAt = DateTimeOffset.UtcNow;
            store.Apply(new CommandStatus { CommandId = "isolated", PlantId = "plant-02", Action = "on", Status = "accepted", Binding = PumpBinding.From(store.Plant("plant-02")), AckedAt = DateTimeOffset.UtcNow });
            Assert.That(store.Plant("plant-02").Latest.PumpOn, Is.True);
            Assert.That(store.Plant("plant-01").Latest.PumpOn, Is.False);
            store.Apply(new CommandStatus { CommandId = "isolated", PlantId = "plant-02", Action = "on", Status = "timeout" });
            Assert.That(store.Plant("plant-02").Latest.PumpOn, Is.True);
            store.Apply(new CommandStatus { CommandId = "isolated", PlantId = "plant-02", Action = "on", Status = "done", DoneAt = DateTimeOffset.UtcNow });
            Assert.That(store.Plant("plant-02").Latest.PumpOn, Is.False);
        }
        [Test] public void PumpHoldsAndPendingArePerPlantAndSurviveUiLifetime()
        {
            var store = new GardenStore(); store.ReplacePlants(Fixture<List<PlantSummary>>("plant_list.demo"));
            Assert.That(store.TryBeginPump("plant-02"), Is.True); Assert.That(store.TryBeginPump("plant-02"), Is.False);
            Assert.That(store.CanStartPump("plant-01"), Is.True);
            store.EndPumpRequest("plant-02"); store.HoldPump("plant-02", 95);
            Assert.That(store.CanStartPump("plant-02"), Is.False); Assert.That(store.RetryAfter("plant-02"), Is.InRange(94, 95));
            store.HoldPump("plant-02", 2); Assert.That(store.RetryAfter("plant-02"), Is.GreaterThan(90));
        }
        [Test] public void WsCommandCannotChangeDifferentPlantAndLateDonePreservesStop()
        {
            var store = new GardenStore(); store.ReplacePlants(Fixture<List<PlantSummary>>("plant_list.demo"));
            store.Plant("plant-02").Latest.ReceivedAt = DateTimeOffset.UtcNow;
            store.Apply(new CommandStatus { CommandId = "correlation", PlantId = "plant-02", Action = "on", Status = "sent", RequestedAt = DateTimeOffset.UtcNow, Duration = 30, Binding = PumpBinding.From(store.Plant("plant-02")) });
            store.Apply(new PumpEvent { PlantId = "plant-01", CommandId = "correlation", Status = "accepted" });
            Assert.That(store.LastCommand("plant-02").Status, Is.EqualTo("sent"));
            store.Apply(new PumpEvent { PlantId = "plant-02", CommandId = "correlation", Status = "accepted", AckedAt = DateTimeOffset.UtcNow });
            Assert.That(store.LastCommand("plant-02").AckedAt, Is.Not.Null);
            store.Apply(new PumpEvent { PlantId = "plant-02", CommandId = "correlation", Status = "done", DoneAt = DateTimeOffset.UtcNow });
            Assert.That(store.Plant("plant-02").Latest.PumpOn, Is.False); Assert.That(store.RetryAfter("plant-02"), Is.InRange(59, 60));
        }
        [TestCase(1, 1000)] [TestCase(2, 2000)] [TestCase(3, 4000)] [TestCase(10, 30000)]
        public void BackoffCapsAtThirtySeconds(int failures, int ms) => Assert.That(RealtimeClient.BackoffMilliseconds(failures), Is.EqualTo(ms));
        [TestCase("http://192.168.1.2:8002", true)] [TestCase("https://garden.example.org", true)]
        [TestCase("http://host/api/v1", false)] [TestCase("http://user:password@host", false)]
        [TestCase("http://host?key=secret", false)] [TestCase("file:///data", false)]
        public void SettingsUrlDoesNotEmbedSecretsOrWrongBase(string url, bool valid) => Assert.That(AppConfig.ValidUrl(url), Is.EqualTo(valid));

        [Test]
        public void FirebaseConfigScrubsPasswordsEvenInMockMode()
        {
            const string url = "sg.v2.url", key = "sg.v2.key", mock = "sg.v2.mock";
            var before = new[] { url, key, mock }.Where(PlayerPrefs.HasKey).ToArray();
            string oldUrl = PlayerPrefs.GetString(url), oldKey = PlayerPrefs.GetString(key);
            int oldMock = PlayerPrefs.GetInt(mock);
            var config = ScriptableObject.CreateInstance<AppConfig>();
            try
            {
                PlayerPrefs.SetString(url, "http://test.firebaseio.com");
                PlayerPrefs.SetString(key, "garden@example.org:sample");
                PlayerPrefs.SetInt(mock, 1);
                config.Load();
                Assert.That(config.apiBaseUrl, Is.EqualTo("https://test.firebaseio.com"));
                Assert.That(config.apiKey, Is.EqualTo("garden@example.org"));
                Assert.That(PlayerPrefs.GetString(key), Is.EqualTo("garden@example.org"));
                config.Save(config.apiBaseUrl, "garden@example.org:other", false);
                Assert.That(PlayerPrefs.GetString(key), Is.EqualTo("garden@example.org"));
                Assert.That(FirebaseSettings.SecureUrl("http://127.0.0.1:9000"), Is.EqualTo("http://127.0.0.1:9000"));
            }
            finally
            {
                if (before.Contains(url)) PlayerPrefs.SetString(url, oldUrl); else PlayerPrefs.DeleteKey(url);
                if (before.Contains(key)) PlayerPrefs.SetString(key, oldKey); else PlayerPrefs.DeleteKey(key);
                if (before.Contains(mock)) PlayerPrefs.SetInt(mock, oldMock); else PlayerPrefs.DeleteKey(mock);
                PlayerPrefs.Save();
                UnityEngine.Object.DestroyImmediate(config);
            }
        }
    }
}
