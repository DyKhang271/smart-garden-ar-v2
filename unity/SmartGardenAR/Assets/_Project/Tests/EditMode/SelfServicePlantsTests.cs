using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Twin;
using UnityEngine;

namespace SmartGarden.Tests
{
    public sealed class SelfServicePlantsTests
    {
        [Test] public void BindingChangeClearsPreviousDevicesReadingsAndHealth()
        {
            var store = new GardenStore();
            var p = Json.Read<PlantSummary>(Resources.Load<TextAsset>("Fixtures/plant_summary.online").text);
            store.ReplacePlants(new List<PlantSummary> { p });
            store.SetDetail(p.Id, new Readings { Points = new List<Reading>() }, null, null);
            var edited = Json.Clone(p); edited.DeviceId = null; edited.DeviceBoundAt = DateTimeOffset.UtcNow; edited.Latest = null; edited.DeviceOnline = false; edited.Health = new Health { State = "unknown" };
            store.ReplacePlants(new List<PlantSummary> { edited });
            Assert.That(store.Readings(p.Id), Is.Null); Assert.That(store.Plant(p.Id).Latest, Is.Null); Assert.That(store.Plant(p.Id).Health.State, Is.EqualTo("unknown"));
            store.Apply(new ReadingEvent { PlantId = p.Id, Latest = p.Latest, Online = true });
            store.Apply(new DeviceEvent { PlantId = p.Id, DeviceId = p.DeviceId, Online = true, Time = DateTimeOffset.UtcNow });
            Assert.That(store.Plant(p.Id).Latest, Is.Null); Assert.That(store.Plant(p.Id).DeviceOnline, Is.False);
        }
        [Test] public void PumpBindingJsonUsesUtcZAndExplicitNullForSeed()
        {
            var time = DateTimeOffset.Parse("2026-11-11T10:00:01.123456+07:00");
            var request = new PumpRequest { Action = "on", Duration = 10, ExpectedBinding = new PumpBinding { DeviceId = "sensor-a", DeviceBoundAt = time } };
            string dated = Json.Write(request);
            Assert.That(dated, Is.EqualTo("{\"action\":\"on\",\"duration_s\":10,\"expected_binding\":{\"device_id\":\"sensor-a\",\"device_bound_at\":\"2026-11-11T03:00:01.123456Z\"}}"));
            Assert.That(Json.Read<PumpRequest>(dated).ExpectedBinding.DeviceBoundAt, Is.EqualTo(time));
            var command = (PumpEvent)Json.Read<WsEvent>("{\"type\":\"pump\",\"plant_id\":\"plant-03\",\"binding\":{\"device_id\":\"sensor-a\",\"device_bound_at\":\"2026-11-11T03:00:01.123456Z\"}}");
            Assert.That(command.Binding.DeviceBoundAt, Is.EqualTo(time));
            request.ExpectedBinding.DeviceBoundAt = null;
            string seed = Json.Write(request);
            Assert.That(seed, Does.Contain("\"device_bound_at\":null"));
            Assert.That(Json.Read<PumpRequest>(seed).ExpectedBinding.DeviceBoundAt, Is.Null);
            string off = Json.Write(new PumpRequest { Action = "off" });
            Assert.That(off, Is.EqualTo("{\"action\":\"off\"}"));
            TestContext.WriteLine(dated + "\n" + seed + "\n" + off);
        }
        [TestCase("sensor-b")]
        [TestCase("sensor-a")]
        public void EarlierPumpStatusesCannotAlterNewBindingOrItsStop(string newDevice)
        {
            const string id = "plant-03";
            var initial = DateTimeOffset.Parse("2026-11-11T03:00:01.123456Z");
            PlantSummary Profile(string device, DateTimeOffset? boundAt, bool pumpOn) => new PlantSummary
            { Id = id, DeviceId = device, DeviceBoundAt = boundAt, Latest = new Latest { Time = initial, ReceivedAt = initial, PumpOn = pumpOn } };
            var store = new GardenStore();
            var a = Profile("sensor-a", null, false);
            store.ReplacePlants(new List<PlantSummary> { a });
            var old = new CommandStatus { CommandId = "stop-a", PlantId = id, Action = "off", Status = "sent", Binding = PumpBinding.From(a) };
            store.Apply(old);
            Assert.That(store.LastCommand(id).CommandId, Is.EqualTo("stop-a"), "An explicit seed binding is known even with a null timestamp");
            store.HoldPump(id, 95, true); Assert.That(store.TryBeginOff(id), Is.True);
            store.ReplacePlants(new List<PlantSummary> { Profile(null, initial, false) });
            var current = Profile(newDevice, initial.AddSeconds(1), true);
            store.ReplacePlants(new List<PlantSummary> { current });
            Assert.That(store.LastCommand(id), Is.Null);
            Assert.That(store.PumpUncertain(id), Is.False);
            Assert.That(store.PumpPending(id, "off"), Is.False);
            store.HoldPump(id, 95, true); Assert.That(store.TryBeginOff(id), Is.True);

            old.Status = "done"; old.DoneAt = initial.AddMinutes(5); store.Apply(old);
            store.Apply(new PumpEvent { PlantId = id, CommandId = old.CommandId, Status = "done", Binding = old.Binding });
            old.Binding = null; store.Apply(old);
            Assert.That(current.Latest.PumpOn, Is.True);
            Assert.That(store.PumpUncertain(id), Is.True);
            Assert.That(store.PumpPending(id, "off"), Is.True);
            Assert.That(store.CanStartPump(id), Is.False);

            var stop = new CommandStatus { CommandId = "stop-new", PlantId = id, Action = "off", Status = "sent", Binding = PumpBinding.From(current) };
            store.Apply(stop);
            store.Apply(new PumpEvent { PlantId = id, CommandId = stop.CommandId, Status = "done", DoneAt = initial.AddSeconds(2), Binding = PumpBinding.From(current) });
            Assert.That(current.Latest.PumpOn, Is.False);
            Assert.That(store.PumpUncertain(id), Is.False);
        }
        [Test] public void PumpDoneNeedsServerTimeAndMustFollowNewerTelemetry()
        {
            const string id = "plant-03";
            var time = DateTimeOffset.Parse("2026-11-11T03:00:01.123456Z");
            var plant = new PlantSummary { Id = id, DeviceId = "sensor-a", DeviceBoundAt = time,
                Latest = new Latest { Time = time.AddHours(-2), ReceivedAt = time.AddSeconds(10), PumpOn = true } };
            var store = new GardenStore(); store.ReplacePlants(new List<PlantSummary> { plant });
            var binding = PumpBinding.From(plant);
            var old = new CommandStatus { CommandId = "first-off", PlantId = id, Action = "off", Status = "sent", Binding = binding };
            store.HoldPump(id, 95, true); store.Apply(old);
            store.Apply(new PumpEvent { PlantId = id, CommandId = old.CommandId, Status = "done", Binding = binding });
            Assert.That(store.LastCommand(id).Status, Is.EqualTo("sent"), "A WS DONE without server time must leave polling able to resolve it");
            Assert.That(plant.Latest.PumpOn, Is.True); Assert.That(store.PumpUncertain(id), Is.True);
            var oldDone = Json.Clone(old); oldDone.Status = "done"; oldDone.DoneAt = time.AddSeconds(9);
            store.Apply(oldDone);
            Assert.That(plant.Latest.PumpOn, Is.True); Assert.That(store.PumpUncertain(id), Is.True);
            Assert.That(store.CanStartPump(id), Is.False); Assert.That(store.TryBeginOff(id), Is.True);
            var current = new CommandStatus { CommandId = "second-off", PlantId = id, Action = "off", Status = "sent", Binding = binding, RequestedAt = time.AddSeconds(11) };
            store.Apply(current);
            store.Apply(new PumpEvent { PlantId = id, CommandId = current.CommandId, Status = "done", Binding = binding, DoneAt = time.AddSeconds(12) });
            Assert.That(plant.Latest.PumpOn, Is.False); Assert.That(store.PumpUncertain(id), Is.False);
        }
        [Test] public void EarlierStopCannotResolveLaterUncertainOnEvenWithNewerDoneTime()
        {
            const string id = "plant-03";
            var time = DateTimeOffset.Parse("2026-11-11T03:00:01.123456Z");
            var plant = new PlantSummary { Id = id, DeviceId = "sensor-a", DeviceBoundAt = time,
                Latest = new Latest { Time = time, ReceivedAt = time, PumpOn = true } };
            var store = new GardenStore(); store.ReplacePlants(new List<PlantSummary> { plant });
            var binding = PumpBinding.From(plant);
            var earlierStop = new CommandStatus { CommandId = "earlier-stop", PlantId = id, Action = "off", Status = "sent", Binding = binding, RequestedAt = time.AddSeconds(1) };
            store.Apply(earlierStop);
            store.HoldPump(id, 95, true);
            store.Apply(new PumpEvent { PlantId = id, CommandId = earlierStop.CommandId, Status = "done", Binding = binding, DoneAt = time.AddSeconds(2) });
            Assert.That(plant.Latest.PumpOn, Is.True);
            Assert.That(store.PumpUncertain(id), Is.True);
            Assert.That(store.TryBeginOff(id), Is.True);
            var newStop = new CommandStatus { CommandId = "new-stop", PlantId = id, Action = "off", Status = "done", Binding = binding, RequestedAt = time.AddSeconds(3), DoneAt = time.AddSeconds(4) };
            store.Apply(newStop);
            Assert.That(plant.Latest.PumpOn, Is.False);
            Assert.That(store.PumpUncertain(id), Is.False);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void ReadingAndAckOrderUsesServerTimeForPumpOnly(bool snapshot, bool ackReportsRunning)
        {
            var binding = DateTimeOffset.Parse("2026-11-11T03:00:00Z");
            var ackTime = binding.AddSeconds(20);
            var plant = PumpProfile(binding, binding.AddSeconds(10), !ackReportsRunning);
            var store = new GardenStore();
            store.ReplacePlants(new List<PlantSummary> { plant });
            var pendingRefresh = store.BeginRefresh();
            var command = PumpStatus(plant, "pump-ack", ackReportsRunning ? "on" : "off", ackTime);
            if (ackReportsRunning)
            {
                var sent = Json.Clone(command);
                sent.Status = "sent";
                sent.AckedAt = null;
                store.Apply(sent);
                store.Apply(new PumpEvent { PlantId = plant.Id, CommandId = sent.CommandId, Status = "accepted", AckedAt = ackTime });
            }
            else store.Apply(command);
            Assert.That(store.Plant(plant.Id).Latest.PumpOn, Is.EqualTo(ackReportsRunning));

            var delayed = PumpProfile(binding, ackTime.AddSeconds(-1), !ackReportsRunning);
            delayed.Latest.Time = ackTime.AddHours(1);
            delayed.Latest.Soil = 42;
            delayed.Health = new Health { State = "warning" };
            DeliverPumpReading(store, delayed, snapshot, pendingRefresh);
            Assert.That(store.Plant(plant.Id).Latest.PumpOn, Is.EqualTo(ackReportsRunning));
            Assert.That(store.Plant(plant.Id).Latest.ReceivedAt, Is.EqualTo(delayed.Latest.ReceivedAt));
            Assert.That(store.Plant(plant.Id).Latest.Soil, Is.EqualTo(42));
            Assert.That(store.Plant(plant.Id).Health.State, Is.EqualTo("warning"));

            var fresh = PumpProfile(binding, ackTime.AddSeconds(1), !ackReportsRunning);
            fresh.Latest.Time = ackTime.AddHours(-1);
            DeliverPumpReading(store, fresh, snapshot, store.BeginRefresh());
            Assert.That(store.Plant(plant.Id).Latest.PumpOn, Is.EqualTo(!ackReportsRunning));
            DeliverPumpReading(store, delayed, snapshot, store.BeginRefresh());
            Assert.That(store.Plant(plant.Id).Latest.ReceivedAt, Is.EqualTo(fresh.Latest.ReceivedAt));
            Assert.That(store.Plant(plant.Id).Latest.PumpOn, Is.EqualTo(!ackReportsRunning));
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void StopBeforeFirstSampleFencesLegacyReadingsAndKeepsRunningOnTies(bool snapshot, bool equalReceipt)
        {
            var ackTime = DateTimeOffset.Parse("2026-11-11T03:00:20Z");
            var plant = PumpProfile(null, null, true);
            plant.Latest = null;
            var store = new GardenStore();
            store.ReplacePlants(new List<PlantSummary> { plant });
            store.Apply(PumpStatus(plant, "stop-first", "off", ackTime));
            Assert.That(store.Plant(plant.Id).Latest, Is.Null);

            var incoming = PumpProfile(null, equalReceipt ? ackTime : (DateTimeOffset?)null, true);
            incoming.Latest.Time = ackTime.AddMinutes(5);
            DeliverPumpReading(store, incoming, snapshot, store.BeginRefresh());
            Assert.That(store.Plant(plant.Id).Latest.PumpOn, Is.EqualTo(equalReceipt));
            if (equalReceipt)
            {
                var equalStop = PumpStatus(plant, "equal-stop", "off", ackTime);
                store.Apply(equalStop);
                Assert.That(store.CanStartPump(plant.Id), Is.False);
                Assert.That(store.TryBeginOff(plant.Id), Is.True);
            }
        }

        [Test] public void OlderCommandCannotOverrideNewerAckWithoutNewTelemetry()
        {
            var binding = DateTimeOffset.Parse("2026-11-11T03:00:00Z");
            var plant = PumpProfile(binding, binding.AddSeconds(10), true);
            var store = new GardenStore();
            store.ReplacePlants(new List<PlantSummary> { plant });
            store.Apply(PumpStatus(plant, "new-stop", "off", binding.AddSeconds(20)));
            store.Apply(PumpStatus(plant, "older-on", "on", binding.AddSeconds(19)));
            Assert.That(store.Plant(plant.Id).Latest.PumpOn, Is.False);
            Assert.That(store.TryBeginOff(plant.Id), Is.True);
        }

        [Test] public void RebindingSameSensorClearsOldAckAndRejectsLatePreviousBinding()
        {
            var binding = DateTimeOffset.Parse("2026-11-11T03:00:00Z");
            var old = PumpProfile(binding, binding.AddSeconds(10), true);
            var store = new GardenStore();
            store.ReplacePlants(new List<PlantSummary> { old }, store.BeginRefresh());
            var stop = PumpStatus(old, "old-stop", "off", binding.AddSeconds(20));
            var oldAck = PumpStatus(old, "late-stop", "off", binding.AddSeconds(21));
            store.Apply(stop);
            var unbound = new PlantSummary { Id = old.Id, DeviceBoundAt = binding.AddSeconds(13) };
            store.ReplacePlants(new List<PlantSummary> { unbound }, store.BeginRefresh());
            var current = PumpProfile(binding.AddSeconds(14), binding.AddSeconds(15), true);
            store.ReplacePlants(new List<PlantSummary> { current }, store.BeginRefresh());
            DeliverPumpReading(store, old, true, store.BeginRefresh());
            DeliverPumpReading(store, PumpProfile(binding, binding.AddSeconds(22), false), false, default);
            store.Apply(oldAck);

            Assert.That(store.Plant(current.Id).DeviceBoundAt, Is.EqualTo(current.DeviceBoundAt));
            Assert.That(store.Plant(current.Id).Latest.PumpOn, Is.True);
            Assert.That(store.LastCommand(current.Id), Is.Null);
            store.Apply(PumpStatus(current, "current-stop", "off", binding.AddSeconds(16)));
            Assert.That(store.Plant(current.Id).Latest.PumpOn, Is.False);
        }

        static PlantSummary PumpProfile(DateTimeOffset? binding, DateTimeOffset? receipt, bool running) => new PlantSummary
        {
            Id = "plant-03", DeviceId = "sensor-a", DeviceBoundAt = binding, DeviceOnline = true,
            Latest = new Latest { Time = receipt ?? DateTimeOffset.MinValue, ReceivedAt = receipt, PumpOn = running }
        };

        static CommandStatus PumpStatus(PlantSummary plant, string commandId, string action, DateTimeOffset receipt) => new CommandStatus
        {
            PlantId = plant.Id, CommandId = commandId, Action = action, Binding = PumpBinding.From(plant),
            RequestedAt = receipt.AddSeconds(-3), Status = action == "on" ? "accepted" : "done",
            AckedAt = action == "on" ? receipt : (DateTimeOffset?)null,
            DoneAt = action == "off" ? receipt : (DateTimeOffset?)null
        };

        static void DeliverPumpReading(GardenStore store, PlantSummary profile, bool snapshot, GardenStore.RefreshStamp request)
        {
            if (snapshot) store.ReplacePlants(new List<PlantSummary> { profile }, request);
            else store.Apply(new ReadingEvent
            {
                PlantId = profile.Id, DeviceBoundAt = profile.DeviceBoundAt, Latest = profile.Latest,
                Health = profile.Health, Online = profile.DeviceOnline
            });
        }

        [Test] public void RealtimeUsesBindingTokenInsteadOfSensorClockAcrossUnbindAndRebind()
        {
            var initial = DateTimeOffset.Parse("2026-11-09T00:00:00Z");
            var oldBinding = new PlantSummary { Id = "plant-03", DeviceId = "sensor-a", DeviceBoundAt = initial };
            var unbound = new PlantSummary { Id = oldBinding.Id, DeviceBoundAt = initial.AddSeconds(1) };
            var current = new PlantSummary { Id = oldBinding.Id, DeviceId = oldBinding.DeviceId, DeviceBoundAt = initial.AddSeconds(2) };
            var store = new GardenStore();
            store.ReplacePlants(new List<PlantSummary> { oldBinding });
            store.ReplacePlants(new List<PlantSummary> { unbound });
            store.Apply(new DeviceEvent { PlantId = current.Id, DeviceBoundAt = unbound.DeviceBoundAt, Online = true });
            Assert.That(unbound.DeviceOnline, Is.False);
            store.ReplacePlants(new List<PlantSummary> { current });

            var late = Json.Read<WsEvent>("{\"type\":\"reading\",\"plant_id\":\"plant-03\",\"device_bound_at\":\"2026-11-09T00:00:00Z\",\"latest\":{\"time\":\"2026-11-09T00:04:00Z\"},\"device_online\":true}");
            Assert.That(((ReadingEvent)late).DeviceBoundAt, Is.EqualTo(initial));
            store.Apply(late);
            store.Apply(new ReadingEvent { PlantId = current.Id, Latest = new Latest { Time = initial.AddMinutes(4) }, Online = true });
            store.Apply(new DeviceEvent { PlantId = current.Id, DeviceId = current.DeviceId, DeviceBoundAt = oldBinding.DeviceBoundAt, Online = true, Time = initial.AddMinutes(4) });
            store.Apply(new DeviceEvent { PlantId = current.Id, DeviceId = current.DeviceId, Online = true, Time = initial.AddMinutes(4) });
            Assert.That(current.Latest, Is.Null);
            Assert.That(current.DeviceOnline, Is.False);

            var sample = new Latest { Time = initial.AddMinutes(-2), Soil = 67 };
            store.Apply(new ReadingEvent { PlantId = current.Id, DeviceBoundAt = current.DeviceBoundAt, Latest = sample, Online = true });
            Assert.That(current.Latest, Is.SameAs(sample));
            Assert.That(current.DeviceOnline, Is.True);
            var status = Json.Read<WsEvent>("{\"type\":\"device_status\",\"plant_id\":\"plant-03\",\"device_id\":\"sensor-a\",\"device_bound_at\":\"2026-11-09T00:00:02Z\",\"time\":\"2026-11-09T00:00:03Z\",\"online\":false}");
            Assert.That(((DeviceEvent)status).DeviceBoundAt, Is.EqualTo(current.DeviceBoundAt));
            store.Apply(status);
            Assert.That(current.DeviceOnline, Is.False);
        }
        [Test] public void NewestServerReceiptWinsForRealtimeAndDelayedSnapshotsWithinOneBinding()
        {
            var binding = DateTimeOffset.Parse("2026-11-09T00:00:00Z");
            var first = new PlantSummary { Id = "plant-03", DeviceId = "sensor-a", DeviceBoundAt = binding,
                Latest = new Latest { Time = binding.AddMinutes(4), Soil = 8 } };
            var store = new GardenStore();
            store.ReplacePlants(new List<PlantSummary> { first });
            var stale = Json.Clone(first);
            var pending = store.BeginRefresh();
            var updated = (ReadingEvent)Json.Read<WsEvent>("{\"type\":\"reading\",\"plant_id\":\"plant-03\",\"device_bound_at\":\"2026-11-09T00:00:00Z\",\"latest\":{\"time\":\"2026-11-08T23:58:00Z\",\"received_at\":\"2026-11-09T00:00:30Z\"},\"device_online\":true}");
            Assert.That(updated.Latest.ReceivedAt, Is.EqualTo(binding.AddSeconds(30)));
            store.Apply(updated);
            Assert.That(store.Plant(first.Id).Latest.Time, Is.EqualTo(binding.AddMinutes(-2)));

            stale.Latest.ReceivedAt = binding.AddSeconds(10);
            var delayedEvent = new ReadingEvent { PlantId = first.Id, DeviceBoundAt = binding, Latest = stale.Latest };
            store.Apply(delayedEvent);
            store.ReplacePlants(new List<PlantSummary> { stale }, pending);
            Assert.That(store.Plant(first.Id).Latest, Is.SameAs(updated.Latest));

            var fresh = Json.Clone(stale);
            var freshSample = new Latest { Time = binding.AddMinutes(-3), ReceivedAt = binding.AddSeconds(60), Soil = 76 };
            fresh.Latest = freshSample; fresh.DeviceOnline = true;
            var freshRequest = store.BeginRefresh();
            store.Apply(new DeviceEvent { PlantId = first.Id, DeviceId = first.DeviceId, DeviceBoundAt = binding, Online = false });
            store.ReplacePlants(new List<PlantSummary> { fresh }, freshRequest);
            Assert.That(store.Plant(first.Id).Latest, Is.SameAs(freshSample));
            Assert.That(store.Plant(first.Id).DeviceOnline, Is.False, "A known newer sample must not undo the concurrent offline event");
            delayedEvent.Latest = new Latest { Time = binding.AddMinutes(5), Soil = 8 };
            store.Apply(delayedEvent);
            Assert.That(store.Plant(first.Id).Latest.Soil, Is.EqualTo(76));
        }
        [Test] public void EmptyCacheAndCredentialsRemainSeparate()
        {
            string server = "test-selfserve-" + Guid.NewGuid();
            var a = new GardenCache(server, "a", false); var b = new GardenCache(server, "b", false);
            a.Save(new List<PlantSummary> { new PlantSummary { Id = "plant-100", MarkerId = "pot-100" } });
            Assert.That(b.Plants(), Is.Empty); Assert.That(a.Plants().Count, Is.EqualTo(1));
            a.Save(new List<PlantSummary>()); Assert.That(new GardenCache(server, "a", false).Plants(), Is.Empty);
        }
        [Test] public void CanonicalPlant100PhotoRoundtripKeepsTraversalRejected()
        {
            string path = Path.Combine(Application.persistentDataPath, "leaf-photos-v1/plant-100.png");
            byte[] original = File.Exists(path) ? File.ReadAllBytes(path) : null;
            var image = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            try
            {
                LeafPhotoStore.Save("plant-100", image); var restored = LeafPhotoStore.Load("plant-100");
                Assert.That(restored.width, Is.EqualTo(8)); UnityEngine.Object.DestroyImmediate(restored);
                Assert.Throws<ArgumentException>(() => LeafPhotoStore.Has("../plant-100"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(image);
                if (original == null) LeafPhotoStore.Delete("plant-100"); else File.WriteAllBytes(path, original);
            }
        }
        [Test] public void MockEmptyGardenAndSequencePersistAcrossRecreation()
        {
            string path = Path.Combine(Application.temporaryCachePath, "self-service-profile-" + Guid.NewGuid() + ".json");
            var token = System.Threading.CancellationToken.None;
            using (var mock = new MockGardenApi(path))
                foreach (var plant in mock.GetPlants(token).Result.Value) Assert.That(mock.ArchivePlant(plant.Id, token).Result.Ok, Is.True);
            string id;
            using (var mock = new MockGardenApi(path))
            {
                Assert.That(mock.GetPlants(token).Result.Value, Is.Empty);
                var value = new PlantEdit { Name = "Cây không cảm biến", RequestId = Guid.NewGuid().ToString(), Map = new MapPosition { X = .3f, Y = .4f } };
                var saved = mock.SavePlant(null, value, token).Result.Value; id = saved.Id;
                Assert.That(saved.DeviceId, Is.Null); Assert.That(saved.Latest, Is.Null); Assert.That(saved.DeviceOnline, Is.False);
                Assert.That(mock.RequestPump(id, "on", 5, token).Result.Ok, Is.False);
                Assert.That(mock.ArchivePlant(id, token).Result.Ok, Is.True);
            }
            using (var mock = new MockGardenApi(path))
            {
                var next = mock.SavePlant(null, new PlantEdit { Name = "Cây kế tiếp", RequestId = Guid.NewGuid().ToString(), Map = new MapPosition() }, token).Result.Value;
                Assert.That(next.Id, Is.Not.EqualTo(id));
            }
        }
        [TestCase(true)]
        [TestCase(false)]
        public void MockCreateRetryCommitsOnlyAfterWriteAndRenameSucceed(bool blockWrite)
        {
            var root = Path.Combine(Application.temporaryCachePath, "mock-profile-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            var parent = Path.Combine(root, "garden");
            var path = Path.Combine(parent, "profiles.json");
            var token = CancellationToken.None;
            if (blockWrite) File.WriteAllText(parent, "blocks creation of the parent directory");
            else Directory.CreateDirectory(path);
            try
            {
                var request = new PlantEdit { Name = "Cây thử", RequestId = Guid.NewGuid().ToString(), Map = new MapPosition() };
                using (var mock = new MockGardenApi(path))
                {
                    Assert.That(mock.SavePlant(null, request, token).Result.Error.Code, Is.EqualTo("LOCAL_STORAGE"));
                    Assert.That(mock.SavePlant(null, request, token).Result.Error.Code, Is.EqualTo("LOCAL_STORAGE"));
                    Assert.That(mock.GetPlants(token).Result.Value.Select(p => p.Id), Is.EqualTo(new[] { "plant-01", "plant-02" }));
                    if (blockWrite) File.Delete(parent); else Directory.Delete(path);
                    Assert.That(mock.SavePlant(null, request, token).Result.Value.Id, Is.EqualTo("plant-03"));
                }
                using var restarted = new MockGardenApi(path);
                Assert.That(restarted.SavePlant(null, request, token).Result.Value.Id, Is.EqualTo("plant-03"));
                Assert.That(restarted.GetPlants(token).Result.Value.Count, Is.EqualTo(3));
            }
            finally { Directory.Delete(root, true); }
        }
        [Test, Platform(Include = "Win")]
        public void MockReplaceFailurePreservesExistingProfileAndArchiveRetries()
        {
            var path = Path.Combine(Application.temporaryCachePath, "mock-profile-" + Guid.NewGuid().ToString("N") + ".json");
            var token = CancellationToken.None;
            var request = new PlantEdit { Name = "Cây giữ lại", RequestId = Guid.NewGuid().ToString(), Map = new MapPosition() };
            try
            {
                using var mock = new MockGardenApi(path);
                var plant = mock.SavePlant(null, request, token).Result.Value;
                var saved = File.ReadAllBytes(path);
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    Assert.That(mock.ArchivePlant(plant.Id, token).Result.Error.Code, Is.EqualTo("LOCAL_STORAGE"));
                    Assert.That(mock.SavePlant(plant.Id, new PlantEdit { Name = "Thử đổi tên", Map = plant.Map }, token).Result.Error.Code, Is.EqualTo("LOCAL_STORAGE"));
                    Assert.That(mock.GetPlant(plant.Id, token).Result.Value.Name, Is.EqualTo(request.Name));
                    Assert.That(File.ReadAllBytes(path), Is.EqualTo(saved));
                }
                Assert.That(mock.ArchivePlant(plant.Id, token).Result.Ok, Is.True);
                using var restarted = new MockGardenApi(path);
                Assert.That(restarted.GetPlant(plant.Id, token).Result.Value, Is.Null);
                Assert.That(restarted.SavePlant(null, request, token).Result.Error.Code, Is.EqualTo("PLANT_ARCHIVED"));
                request.RequestId = Guid.NewGuid().ToString();
                Assert.That(restarted.SavePlant(null, request, token).Result.Value.Id, Is.EqualTo("plant-04"));
            }
            finally { File.Delete(path); }
        }
        [Test] public void NewPlantPhotosAreIsolatedAcrossMockAndTwoLiveGardens()
        {
            string id = "plant-" + BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0);
            string server = "test-photo-" + Guid.NewGuid();
            string mock = new GardenCache(server, "a", true).PhotoNamespace;
            string first = new GardenCache(server, "a", false).PhotoNamespace;
            string second = new GardenCache(server + "-other", "a", false).PhotoNamespace;
            Assert.That(new GardenCache(server, "a", false).PhotoNamespace, Is.EqualTo(first));
            var image = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            try
            {
                LeafPhotoStore.Save(id, image, mock);
                var fruit = new FruitPhotoSnapshot { plantId = id, capturedUtc = DateTime.UtcNow.ToString("o"), png = Convert.ToBase64String(image.EncodeToPNG()) };
                FruitPhotoStore.Save(fruit, mock);
                Assert.That(FruitPhotoStore.Summary(id, mock), Does.StartWith("0 "));
                Assert.That(FruitPhotoStore.Summary(id, first), Is.Null);
                Assert.That(LeafPhotoStore.Has(id, first), Is.False);
                fruit.marks.Add(new FruitMark { x = .5f, y = .5f, radius = .1f });
                FruitPhotoStore.Save(fruit, first); LeafPhotoStore.Save(id, image, first);
                Assert.That(FruitPhotoStore.Summary(id, first), Does.StartWith("1 "));
                Assert.That(FruitPhotoStore.Summary(id, mock), Does.StartWith("0 "));
                Assert.That(FruitPhotoStore.Load(id, second), Is.Null);
                Assert.That(LeafPhotoStore.Has(id, second), Is.False);
                LeafPhotoStore.Delete(id, mock); FruitPhotoStore.Delete(id, mock);
                Assert.That(LeafPhotoStore.Has(id, first), Is.True);
                Assert.That(FruitPhotoStore.Load(id, first).marks.Count, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(image);
                LeafPhotoStore.Delete(id, mock); LeafPhotoStore.Delete(id, first);
                FruitPhotoStore.Delete(id, mock); FruitPhotoStore.Delete(id, first);
            }
        }
        [Test] public void SeedPhotosBelongToOneSourceAndLegacyBytesStayInPlace()
        {
            const string id = "plant-02", ownerKey = "sg.v2.legacy-photo-garden";
            string server = "test-legacy-" + Guid.NewGuid();
            string owner = new GardenCache(server, "a", false).PhotoNamespace;
            string other = new GardenCache(server + "-other", "a", false).PhotoNamespace;
            string mock = new GardenCache(server, "a", true).PhotoNamespace;
            string legacy = FruitPhotoStore.PathFor(id);
            bool hadOwner = PlayerPrefs.HasKey(ownerKey), hadLegacy = File.Exists(legacy);
            string previousOwner = PlayerPrefs.GetString(ownerKey);
            try
            {
                if (!hadLegacy)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(legacy));
                    File.WriteAllText(legacy, "Unscoped pre-upgrade fixture");
                }
                var original = File.ReadAllBytes(legacy);
                var assign = typeof(LeafPhotoStore).Assembly.GetType("SmartGarden.Twin.GardenPhotoPath").GetMethod("AssignLegacyOwner");
                PlayerPrefs.DeleteKey(ownerKey);
                assign.Invoke(null, new object[] { owner });
                assign.Invoke(null, new object[] { mock });
                assign.Invoke(null, new object[] { other });

                Assert.That(FruitPhotoStore.PathFor(id, owner), Is.EqualTo(legacy));
                Assert.That(FruitPhotoStore.PathFor(id, mock), Is.Not.EqualTo(legacy));
                Assert.That(FruitPhotoStore.PathFor(id, other), Is.Not.EqualTo(legacy));
                Assert.That(FruitPhotoStore.PathFor(id, mock), Is.Not.EqualTo(FruitPhotoStore.PathFor(id, other)));
                Assert.That(LeafPhotoStore.Has(id, other), Is.False);
                FruitPhotoStore.Delete(id, other);
                LeafPhotoStore.Delete(id, other);
                Assert.That(File.ReadAllBytes(legacy), Is.EqualTo(original));
            }
            finally
            {
                if (!hadLegacy) File.Delete(legacy);
                if (hadOwner) PlayerPrefs.SetString(ownerKey, previousOwner); else PlayerPrefs.DeleteKey(ownerKey);
                PlayerPrefs.Save();
            }
        }
        [Test] public void MockNewTargetsAreDeterministicDistinctAndMonochrome()
        {
            var first = MockGardenApi.MockMarker("pot-03", true); var repeated = MockGardenApi.MockMarker("pot-03", true);
            var other = MockGardenApi.MockMarker("pot-04", true); var original = MockGardenApi.MockMarker("pot-03");
            try
            {
                var pixels = first.GetPixels32();
                Assert.That(pixels.All(p => p.r == p.g && p.g == p.b && (p.r == 0 || p.r == 255)), Is.True);
                Assert.That(pixels.Count(p => p.r == 0), Is.InRange(pixels.Length / 10, pixels.Length / 2));
                Assert.That(repeated.EncodeToPNG(), Is.EqualTo(first.EncodeToPNG()));
                Assert.That(pixels.Zip(other.GetPixels32(), (a, b) => a.r != b.r).Count(diff => diff), Is.GreaterThan(pixels.Length / 10));
                Assert.That(original.GetPixels32().Any(p => p.r != p.g || p.g != p.b), Is.True);
            }
            finally
            {
                foreach (var texture in new[] { first, repeated, other, original }) UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }
}
