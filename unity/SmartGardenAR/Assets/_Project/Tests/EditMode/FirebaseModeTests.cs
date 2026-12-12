using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.Util;
using UnityEngine;

namespace SmartGarden.Tests
{
    // ADR-011: logic the backend used to run now runs on the phone; these mirror the backend tests.
    public class FirebaseModeTests
    {
        static string Root => Environment.GetEnvironmentVariable("SG_TEST_PROJECT_ROOT") ?? Path.Combine(Application.dataPath, "../../..");
        static readonly DateTimeOffset T0 = new DateTimeOffset(2026, 12, 11, 3, 0, 0, TimeSpan.Zero); // 10:00 in Vietnam

        // ---------- health index (docs/contracts/health_vectors.json) ----------
        [Test]
        public void HealthIndexMatchesContractVectors()
        {
            var vectors = JArray.Parse(File.ReadAllText(Path.Combine(Root, "docs/contracts/health_vectors.json")));
            Assert.That(vectors.Count, Is.GreaterThan(0));
            foreach (JObject v in vectors)
            {
                var input = v["input"];
                var latest = new SensorValues { Soil = (float?)input["soil_moisture_pct"], Temperature = (float?)input["temp_c"], Light = (float?)input["light_lux"] };
                var now = DateTimeOffset.Parse((string)v["now"]);
                bool online = !(bool)v["lwt_offline"] && (now - DateTimeOffset.Parse((string)v["last_seen"])).TotalSeconds < FirebaseModel.OnlineWindowSeconds;
                DiagnosisSummary diagnosis = v["last_diagnosis"].Type == JTokenType.Null ? null : new DiagnosisSummary
                {
                    Label = (string)v["last_diagnosis"]["label"], Uncertain = (bool)v["last_diagnosis"]["uncertain"],
                    CreatedAt = DateTimeOffset.Parse((string)v["last_diagnosis"]["created_at"])
                };
                var health = HealthIndex.Compute(latest, DateTimeOffset.Parse((string)v["local_time"]), diagnosis, online);
                var expected = v["expected"];
                string id = "vector " + v["id"];
                Assert.That(health.State, Is.EqualTo((string)expected["state"]), id);
                Assert.That(health.DiseaseCapped, Is.EqualTo((bool)expected["disease_capped"]), id);
                if (expected["value"].Type == JTokenType.Null) Assert.That(health.Value, Is.Null, id);
                else Assert.That(health.Value, Is.EqualTo((float)expected["value"]).Within(1e-3), id);
                foreach (var (name, actual) in new[] { ("soil", health.Components.Soil), ("temp", health.Components.Temperature), ("light", health.Components.Light) })
                {
                    if (expected["components"][name].Type == JTokenType.Null) Assert.That(actual, Is.Null, id + " " + name);
                    else Assert.That(actual, Is.EqualTo((float)expected["components"][name]).Within(1e-3), id + " " + name);
                }
            }
        }

        // ---------- alert rules (backend/tests/test_environment_rules.py) ----------
        static AlertProfile Profile => AlertProfile.Parse(File.ReadAllText(Path.Combine(Root, "backend/app/kb/tomato_conditions.json")));
        static AlertRule Rule(string kind) => Profile.Alerts.Single(r => r.Kind == kind);

        [Test]
        public void BundledRulesMatchBackendKnowledgeBase() =>
            Assert.That(Resources.Load<TextAsset>("Firebase/tomato_conditions").text.Replace("\r\n", "\n"),
                Is.EqualTo(File.ReadAllText(Path.Combine(Root, "backend/app/kb/tomato_conditions.json")).Replace("\r\n", "\n")));

        [TestCase(36f, true)]
        [TestCase(35f, null)]
        [TestCase(34f, null)]
        [TestCase(32.9f, false)]
        public void HeatIsImmediateWithHysteresis(float temp, bool? expected)
        {
            var latest = new Reading { Temperature = temp, Time = T0 };
            var rule = Rule("heat");
            Assert.That(AlertRules.Decide(rule, latest, 13, AlertRules.Sustained(rule, new[] { latest }, T0)), Is.EqualTo(expected));
        }

        [Test]
        public void NightHeatOnlyAtNightAndWindowsMatchBackend()
        {
            Assert.That(AlertRules.InWindow("night", 5) && !AlertRules.InWindow("night", 6) && AlertRules.InWindow("night", 18));
            Assert.That(AlertRules.TriggeredNow(Rule("night_heat"), new Reading { Temperature = 26 }, 14), Is.False);
            Assert.That(AlertRules.TriggeredNow(Rule("low_light"), new Reading { Light = 2000 }, 20), Is.False);
        }

        [Test]
        public void SoilDryNeedsThreeConsecutiveSamples()
        {
            var rule = Rule("soil_dry");
            var rows = new List<Reading> { new Reading { Soil = 25, Time = T0 }, new Reading { Soil = 25, Time = T0.AddMinutes(5) } };
            Assert.That(AlertRules.Sustained(rule, rows, T0.AddMinutes(5)), Is.False);
            rows.Add(new Reading { Soil = 20, Time = T0.AddMinutes(10) });
            Assert.That(AlertRules.Sustained(rule, rows, T0.AddMinutes(10)), Is.True);
            rows[1].Soil = null;
            Assert.That(AlertRules.Sustained(rule, rows, T0.AddMinutes(10)), Is.False);
        }

        [Test]
        public void ColdNeedsThirtyMinutesOfNinetyPercentSamples()
        {
            var rule = Rule("cold");
            var rows = Enumerable.Range(0, 7).Select(i => new Reading { Temperature = 8, Time = T0.AddMinutes(5 * i) }).ToList();
            Assert.That(AlertRules.Sustained(rule, rows.Take(3).ToList(), T0.AddMinutes(10)), Is.False); // only 10 minutes
            Assert.That(AlertRules.Sustained(rule, rows, T0.AddMinutes(30)), Is.True);
            rows[2].Temperature = 15; rows[4].Temperature = 15;
            Assert.That(AlertRules.Sustained(rule, rows, T0.AddMinutes(30)), Is.False); // 5/7 < 90 %
        }

        [Test]
        public void EvaluateReplaysHysteresisAndAddsOffline()
        {
            var rows = new[] { 36f, 34f, 34f }.Select((t, i) => new Reading { Temperature = t, Time = T0.AddMinutes(5 * i) }).ToList();
            var open = AlertRules.Evaluate(Profile, "plant-01", rows, true, T0.AddMinutes(10));
            Assert.That(open.Select(a => a.Kind), Is.EquivalentTo(new[] { "heat" })); // 34 °C stays between off (33) and on (35)
            rows.Add(new Reading { Temperature = 32, Time = T0.AddMinutes(15) });
            Assert.That(AlertRules.Evaluate(Profile, "plant-01", rows, true, T0.AddMinutes(15)), Is.Empty);
            var offline = AlertRules.Evaluate(Profile, "plant-01", rows, false, T0.AddMinutes(15));
            Assert.That(offline.Single().Kind, Is.EqualTo("offline"));
            Assert.That(offline.Single().Message, Is.EqualTo(AlertRules.OfflineMessage));
            var again = AlertRules.Evaluate(Profile, "plant-01", rows.Take(3), true, T0.AddMinutes(10));
            Assert.That(again.Single().Id, Is.EqualTo(open.Single().Id), "stable id across refreshes");
        }

        [Test]
        public void MissingSensorNeverRaises() =>
            Assert.That(AlertRules.Evaluate(Profile, "plant-01", Enumerable.Range(0, 200).Select(i => new Reading { Time = T0.AddMinutes(5 * i) }), true, T0.AddDays(1)), Is.Empty);

        // ---------- Firebase tree mapping ----------
        [Test]
        public void LatestUsesServerTimeAndKeepsNullSensors()
        {
            var latest = FirebaseModel.ToLatest(JObject.Parse("{\"ts\":null,\"seq\":7,\"soil_moisture_pct\":null,\"temp_c\":27.5,\"humidity_pct\":60,\"light_lux\":null,\"light_raw\":558,\"pump_on\":true,\"fw\":\"1.0.0\",\"server_ts\":1765422000000}"));
            Assert.That(latest.Time, Is.EqualTo(DateTimeOffset.FromUnixTimeMilliseconds(1765422000000)));
            Assert.That(latest.ReceivedAt, Is.EqualTo(latest.Time));
            Assert.That(latest.Sequence, Is.EqualTo(7));
            Assert.That(latest.Soil, Is.Null);
            Assert.That(latest.Temperature, Is.EqualTo(27.5f));
            Assert.That(latest.LightRaw, Is.EqualTo(558));
            Assert.That(latest.PumpOn, Is.True);
            Assert.That(FirebaseModel.ToLatest(JObject.Parse("{\"seq\":1}")), Is.Null);
        }

        [Test]
        public void OnlineNeedsRecentLastSeen()
        {
            var status = JObject.Parse("{\"online\":true,\"last_seen\":" + T0.ToUnixTimeMilliseconds() + "}");
            Assert.That(FirebaseModel.IsOnline(status, T0.AddSeconds(29)), Is.True);
            Assert.That(FirebaseModel.IsOnline(status, T0.AddSeconds(30)), Is.False);
            Assert.That(FirebaseModel.IsOnline(status, T0.AddSeconds(-60)), Is.False);
            Assert.That(FirebaseModel.Millis(new JValue(long.MaxValue)), Is.Null);
            status["online"] = false;
            Assert.That(FirebaseModel.IsOnline(status, T0), Is.False);
            Assert.That(FirebaseModel.IsOnline(null, T0), Is.False);
        }

        [Test]
        public void PairingRequiresFreshSoilAndAStoppedChannel()
        {
            long now = T0.ToUnixTimeMilliseconds();
            var device = new JObject
            {
                ["status"] = new JObject { ["online"] = true, ["last_seen"] = now },
                ["latest"] = new JObject { ["server_ts"] = now, ["soil_raw"] = 0, ["pump_on"] = false }
            };
            string Issue() => FirebaseModel.PairingIssue(device, T0);
            Assert.That(FirebaseModel.PairingIssue(null, T0), Is.EqualTo("DEVICE_NOT_FOUND"));
            Assert.That(Issue(), Is.Null, "ADC 0 is a reading");
            foreach (var bad in new JToken[] { null, -1, 4096, 2.5, "0" })
            {
                device["latest"]["soil_raw"] = bad;
                Assert.That(Issue(), Is.EqualTo("NO_SOIL_SIGNAL"));
            }
            device["latest"]["soil_raw"] = 4095;
            Assert.That(Issue(), Is.Null);
            device["latest"]["server_ts"] = now - 30000;
            Assert.That(Issue(), Is.EqualTo("NO_SOIL_SIGNAL"));
            device["latest"]["server_ts"] = now;
            device["status"]["last_seen"] = now - 30000;
            Assert.That(Issue(), Is.EqualTo("DEVICE_OFFLINE"));
            device["status"]["last_seen"] = now;
            device["cmd"] = JObject.Parse(@"{'cmd_id':'c1','action':'on'}");
            Assert.That(Issue(), Is.EqualTo("PUMP_NOT_STOPPED"));
            device["cmd"] = false;
            Assert.That(Issue(), Is.EqualTo("PUMP_NOT_STOPPED"));
            device["cmd"] = null;
            device["latest"]["pump_on"] = true;
            Assert.That(Issue(), Is.EqualTo("PUMP_NOT_STOPPED"));
        }

        [Test]
        public void ChangingPlantRequiresStoppedPumpEvenBeforeNextReading()
        {
            var device = JObject.Parse(@"{'latest':{'pump_on':false},'cmd':{'cmd_id':'c1','action':'on'}}");
            Assert.That(FirebaseModel.PumpMayBeRunning(device), Is.True);
            var ack = JObject.Parse(@"{'cmd_id':'c1','status':'accepted'}");
            device["acks"] = new JObject { ["c1"] = ack };
            Assert.That(FirebaseModel.PumpMayBeRunning(device), Is.True);
            ack["status"] = "done";
            Assert.That(FirebaseModel.PumpMayBeRunning(device), Is.False);
            device["latest"]["pump_on"] = true;
            Assert.That(FirebaseModel.PumpMayBeRunning(device), Is.True, "Offline does not mean stopped");
            device["latest"]["pump_on"] = false;
            ack["status"] = "rejected";
            Assert.That(FirebaseModel.PumpMayBeRunning(device), Is.False);
            device["cmd"]["action"] = "off";
            Assert.That(FirebaseModel.PumpMayBeRunning(device), Is.True, "Rejected stop is not a confirmation");
        }

        [Test]
        public void PlantMappingSkipsArchivedAndParsesBinding()
        {
            var plant = FirebaseModel.ToPlant("plant-03", JObject.Parse("{\"name\":\"Cà chua 3\",\"species\":\"tomato\",\"device_id\":\"esp32-01\",\"device_bound_at\":\"2026-12-11T03:00:00.000Z\",\"marker_id\":\"pot-03\",\"map\":{\"x\":0.2,\"y\":0.8},\"archived\":false}"));
            Assert.That(plant.DeviceBoundAt, Is.EqualTo(T0));
            Assert.That(plant.MarkerId, Is.EqualTo("pot-03"));
            Assert.That(plant.Map.Y, Is.EqualTo(.8f).Within(1e-6));
            Assert.That(FirebaseModel.ToPlant("plant-04", JObject.Parse("{\"name\":\"x\",\"archived\":true}")), Is.Null);
            Assert.That(FirebaseModel.IsoString(T0), Is.EqualTo("2026-12-11T03:00:00.000Z"));
        }

        [Test]
        public void BucketsAverageEachSensorOnAlignedBoundaries()
        {
            var rows = new[]
            {
                new Reading { Time = T0.AddMinutes(1), Soil = 40, Temperature = 20, LightRaw = 100 },
                new Reading { Time = T0.AddMinutes(10), Soil = 50, Temperature = null, LightRaw = 201 },
                new Reading { Time = T0.AddMinutes(16), Soil = 60 },
            };
            var buckets = FirebaseModel.Bucket(rows, FirebaseModel.ParseBucket("15m"));
            Assert.That(buckets.Count, Is.EqualTo(2));
            Assert.That(buckets[0].Time, Is.EqualTo(T0));
            Assert.That(buckets[0].Soil, Is.EqualTo(45f));
            Assert.That(buckets[0].Temperature, Is.EqualTo(20f));
            Assert.That(buckets[0].LightRaw, Is.EqualTo(150)); // 150.5 rounds to even
            Assert.That(buckets[1].Temperature, Is.Null);
            Assert.That(FirebaseModel.ParseBucket("1h"), Is.EqualTo(TimeSpan.FromHours(1)));
        }

        [Test]
        public void AckProgressNeverRegresses()
        {
            var sent = new CommandStatus { CommandId = "0f8fad5b-d9cb-469f-a165-70867728950e", PlantId = "plant-01", Action = "on", Duration = 5, Status = "sent", RequestedAt = T0 };
            var accepted = FirebaseModel.ApplyAck(sent, JObject.Parse("{\"cmd_id\":\"0f8fad5b-d9cb-469f-a165-70867728950e\",\"status\":\"accepted\",\"ts\":0}"), T0.AddSeconds(1));
            Assert.That(accepted.Status, Is.EqualTo("accepted"));
            Assert.That(accepted.AckedAt, Is.EqualTo(T0.AddSeconds(1)));
            var done = FirebaseModel.ApplyAck(accepted, JObject.Parse("{\"cmd_id\":\"0f8fad5b-d9cb-469f-a165-70867728950e\",\"status\":\"done\",\"ran_s\":5,\"stop_reason\":\"completed\",\"ts\":0}"), T0.AddSeconds(7));
            Assert.That(done.Status, Is.EqualTo("done"));
            Assert.That(done.DoneAt, Is.EqualTo(T0.AddSeconds(7)));
            Assert.That(done.AckedAt, Is.EqualTo(T0.AddSeconds(1)));
            Assert.That(done.RanSeconds, Is.EqualTo(5));
            var late = FirebaseModel.ApplyAck(done, JObject.Parse("{\"cmd_id\":\"0f8fad5b-d9cb-469f-a165-70867728950e\",\"status\":\"accepted\",\"ts\":0}"), T0.AddSeconds(8));
            Assert.That(late.Status, Is.EqualTo("done"));
            var other = FirebaseModel.ApplyAck(sent, JObject.Parse("{\"cmd_id\":\"aaaaaaaa-d9cb-469f-a165-70867728950e\",\"status\":\"done\",\"ts\":0}"), T0);
            Assert.That(other.Status, Is.EqualTo("sent"));
            var rejected = FirebaseModel.ApplyAck(sent, JObject.Parse("{\"cmd_id\":\"0f8fad5b-d9cb-469f-a165-70867728950e\",\"status\":\"rejected\",\"reason\":\"cooldown\",\"retry_after_s\":40,\"ts\":0}"), T0);
            Assert.That(rejected.Reason, Is.EqualTo("cooldown"));
        }

        [Test]
        public void StreamEventsUpdateTheLocalTree()
        {
            JToken tree = null;
            tree = FirebaseModel.ApplyEvent(tree, "/", JObject.Parse("{\"esp32-01\":{\"latest\":{\"seq\":1},\"status\":{\"online\":true}}}"), false);
            tree = FirebaseModel.ApplyEvent(tree, "/esp32-01/latest", JObject.Parse("{\"seq\":2,\"temp_c\":30}"), false);
            tree = FirebaseModel.ApplyEvent(tree, "/esp32-01/status", JObject.Parse("{\"rssi\":-60,\"online\":null}"), true);
            tree = FirebaseModel.ApplyEvent(tree, "/esp32-02/acks/x", JObject.Parse("{\"status\":\"done\"}"), false);
            Assert.That((int)tree["esp32-01"]["latest"]["seq"], Is.EqualTo(2));
            Assert.That((int)tree["esp32-01"]["status"]["rssi"], Is.EqualTo(-60));
            Assert.That(tree["esp32-01"]["status"]["online"], Is.Null);
            Assert.That((string)tree["esp32-02"]["acks"]["x"]["status"], Is.EqualTo("done"));
            tree = FirebaseModel.ApplyEvent(tree, "/esp32-02", JValue.CreateNull(), false);
            Assert.That(tree["esp32-02"], Is.Null);
        }

        [Test]
        public void SseParserHandlesSplitChunksAndUtf8()
        {
            var parser = new SseParser();
            var bytes = System.Text.Encoding.UTF8.GetBytes("event: put\ndata: {\"path\":\"/\",\"data\":\"Cà chua\"}\n\nevent: keep-alive\ndata: null\n\n");
            var events = new List<(string Event, string Data)>();
            // Split inside the multi-byte "à" to prove the decoder keeps state across chunks.
            int split = Array.IndexOf(bytes, (byte)0xC3) + 1;
            events.AddRange(parser.Feed(bytes.Take(split).ToArray(), split));
            events.AddRange(parser.Feed(bytes.Skip(split).ToArray(), bytes.Length - split));
            Assert.That(events.Select(e => e.Event), Is.EqualTo(new[] { "put", "keep-alive" }));
            Assert.That((string)JObject.Parse(events[0].Data)["data"], Is.EqualTo("Cà chua"));
        }

        [TestCase("chu@vuon.vn:mat:khau", "chu@vuon.vn", "mat:khau", true)]
        [TestCase("chu@vuon.vn", "chu@vuon.vn", null, true)]
        [TestCase("khong-phai-email:abc", "khong-phai-email", "abc", false)]
        [TestCase("", null, null, false)]
        public void CredentialParsing(string key, string email, string password, bool ok)
        {
            Assert.That(FirebaseSettings.TryParseCredential(key, out var e, out var p), Is.EqualTo(ok));
            if (!ok) return;
            Assert.That(e, Is.EqualTo(email));
            Assert.That(p, Is.EqualTo(password));
            Assert.That(FirebaseSettings.CacheIdentity(key), Is.EqualTo(email));
        }

        [Test]
        public void RecognisesFirebaseDatabaseUrls()
        {
            var none = new FirebaseSettings();
            Assert.That(FirebaseSettings.IsFirebaseUrl("https://smart-garden-default-rtdb.asia-southeast1.firebasedatabase.app", none));
            Assert.That(FirebaseSettings.IsFirebaseUrl("https://smart-garden.firebaseio.com", none));
            Assert.That(FirebaseSettings.IsFirebaseUrl("http://192.168.1.10:8000", none), Is.False);
            Assert.That(FirebaseSettings.IsFirebaseUrl("http://127.0.0.1:9000", none), Is.False);
            Assert.That(FirebaseSettings.IsFirebaseUrl("http://127.0.0.1:9000", new FirebaseSettings { EmulatorNamespace = "demo-garden" }));
        }

        [Test]
        public void EveryBundledMarkerIsAValidPng()
        {
            for (int n = 1; n <= 30; n++)
            {
                var bytes = Resources.Load<TextAsset>($"Markers/Issued/pot-{n:00}")?.bytes;
                Assert.That(MarkerPngProbe.HasSignature(bytes), $"pot-{n:00}");
            }
        }

        static class MarkerPngProbe
        {
            static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
            public static bool HasSignature(byte[] bytes) => bytes != null && bytes.Length > 33 && bytes.Take(8).SequenceEqual(Signature);
        }
    }
}
