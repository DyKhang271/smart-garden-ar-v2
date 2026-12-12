using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartGarden.Data;
using SmartGarden.Net;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmartGarden.PlayModeTests
{
    // End-to-end against the Firebase Local Emulator Suite with firebase/tools/sim.py as esp32-01.
    // Run through `firebase/tools/e2e.py`, which seeds the emulator and sets SG_FIREBASE_E2E=1.
    public sealed class FirebaseEmulatorTests
    {
        static readonly FirebaseSettings Emulator = new FirebaseSettings
        {
            ApiKey = "fake-api-key", EmulatorNamespace = "demo-garden", AuthEmulator = "http://127.0.0.1:9099"
        };

        static IEnumerator Await<T>(Task<T> task, Action<T> done, float seconds = 20)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!task.IsCompleted)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "Firebase call timed out");
                yield return null;
            }
            if (task.IsFaulted) throw task.Exception.InnerException;
            done(task.Result);
        }

        static IEnumerator Poll(Func<bool> ready, string message, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!ready())
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), message);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AppTalksToSimulatedDeviceThroughFirebase()
        {
            if (Environment.GetEnvironmentVariable("SG_FIREBASE_E2E") != "1")
            {
                Assert.Ignore("Chạy qua firebase/tools/e2e.py (cần Firebase Emulator và sim.py).");
                yield break;
            }
            PlayerPrefs.DeleteKey(FirebaseSettings.RefreshTokenPref("http://127.0.0.1:9000", "chu@vuon.test"));
            var ct = CancellationToken.None;
            using var api = new FirebaseGardenApi("http://127.0.0.1:9000", "chu@vuon.test:secret123", Emulator);
            var events = new List<WsEvent>();
            bool streaming = false;
            api.Event += events.Add;
            api.ConnectionChanged += connected => streaming = connected;

            // 1. Owner access and live roster.
            ApiResult<HealthResponse> health = null;
            yield return Await(api.CheckHealth(ct), r => health = r);
            Assert.That(health.Ok, health.Error?.Message);
            const string url = "http://127.0.0.1:9000";
            string pref = FirebaseSettings.RefreshTokenPref(url, "chu@vuon.test");
            string savedToken = PlayerPrefs.GetString(pref);
            Assert.That(!string.IsNullOrEmpty(savedToken));
            using (var invalid = new FirebaseGardenApi(url, "chu@vuon.test:wrong-password", Emulator, persistSession: false))
            {
                yield return Await(invalid.CheckHealth(ct), r => health = r);
                Assert.That(health.Error?.Code, Is.EqualTo("UNAUTHORIZED"), "Explicit password must be checked");
            }
            using (var draft = new FirebaseGardenApi(url, "chu@vuon.test:secret123", Emulator, persistSession: false))
            {
                yield return Await(draft.CheckHealth(ct), r => health = r);
                Assert.That(health.Ok, health.Error?.Message);
                Assert.That(PlayerPrefs.GetString(pref) == savedToken, "Draft probe must not replace the saved session");
            }
            api.StartStream();
            yield return Poll(() => streaming, "stream did not connect", 20);

            PlantSummary plant = null;
            float until = Time.realtimeSinceStartup + 30;
            while (plant?.DeviceOnline != true || plant.Latest == null)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(until), "plant-01 never came online with readings");
                ApiResult<List<PlantSummary>> roster = null;
                yield return Await(api.GetPlants(ct), r => roster = r);
                Assert.That(roster.Ok, roster.Error?.Message);
                Assert.That(roster.Value.Select(p => p.Id), Is.EquivalentTo(new[] { "plant-01", "plant-02" }));
                plant = roster.Value.Single(p => p.Id == "plant-01");
                if (plant.DeviceOnline != true || plant.Latest == null) { float wait = Time.realtimeSinceStartup + 1; while (Time.realtimeSinceStartup < wait) yield return null; }
            }
            Assert.That(plant.Health.State, Is.Not.EqualTo("unknown"));
            yield return Poll(() => events.OfType<ReadingEvent>().Any(e => e.PlantId == "plant-01"), "no realtime reading event", 20);

            // 2. Watering round trip: accepted then done, then cooldown rejection from the device.
            ApiResult<PumpAccepted> accepted = null;
            yield return Await(api.RequestPump("plant-01", "on", 3, ct, PumpBinding.From(plant)), r => accepted = r);
            Assert.That(accepted.Ok, accepted.Error?.Message);
            ApiResult<ArchivedPlant> blocked = null;
            yield return Await(api.ArchivePlant("plant-01", ct), r => blocked = r);
            Assert.That(blocked.Error?.Code, Is.EqualTo("PUMP_NOT_STOPPED"));
            CommandStatus status = null;
            until = Time.realtimeSinceStartup + 30;
            while (status?.Status != "done")
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(until), "pump command never finished: " + status?.Status);
                yield return Await(api.GetPumpCommand(accepted.Value.CommandId, ct), r => status = r.Ok ? r.Value : status);
                float wait = Time.realtimeSinceStartup + .5f; while (Time.realtimeSinceStartup < wait) yield return null;
            }
            Assert.That(status.StopReason, Is.EqualTo("completed"));
            Assert.That(status.AckedAt, Is.Not.Null);
            Assert.That(status.RanSeconds, Is.InRange(2, 5));
            yield return Poll(() => events.OfType<PumpEvent>().Any(e => e.CommandId == accepted.Value.CommandId && e.Status == "done"), "no realtime pump event", 10);

            ApiResult<PumpAccepted> again = null;
            yield return Await(api.RequestPump("plant-01", "on", 3, ct, PumpBinding.From(plant)), r => again = r);
            Assert.That(again.Ok, again.Error?.Message);
            until = Time.realtimeSinceStartup + 20; status = null;
            while (status?.Status != "rejected")
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(until), "cooldown was not enforced: " + status?.Status);
                yield return Await(api.GetPumpCommand(again.Value.CommandId, ct), r => status = r.Ok ? r.Value : status);
                float wait = Time.realtimeSinceStartup + .5f; while (Time.realtimeSinceStartup < wait) yield return null;
            }
            Assert.That(status.Reason, Is.EqualTo("cooldown"));

            ApiResult<PumpAccepted> wrongBinding = null;
            yield return Await(api.RequestPump("plant-01", "on", 3, ct, new PumpBinding { DeviceId = "esp32-09" }), r => wrongBinding = r);
            Assert.That(wrongBinding.Error?.Code, Is.EqualTo("PLANT_CHANGED"));
            ApiResult<PumpAccepted> offline = null;
            yield return Await(api.RequestPump("plant-02", "on", 3, ct), r => offline = r);
            Assert.That(offline.Error?.Code, Is.EqualTo("DEVICE_OFFLINE"));

            // 3. History, alerts, knowledge base.
            ApiResult<Readings> readings = null;
            var now = DateTimeOffset.UtcNow;
            yield return Await(api.GetReadings("plant-01", now.AddHours(-24), now.AddMinutes(1), "1m", ct), r => readings = r);
            Assert.That(readings.Ok, readings.Error?.Message);
            Assert.That(readings.Value.Points, Is.Not.Empty);
            Assert.That(readings.Value.Points.All(p => p.Soil.HasValue));
            ApiResult<List<Alert>> alerts = null;
            yield return Await(api.GetAlerts("plant-01", ct), r => alerts = r);
            Assert.That(alerts.Ok, alerts.Error?.Message);
            Assert.That(alerts.Value.Any(a => a.Kind == "offline"), Is.False);
            ApiResult<List<Alert>> idle = null;
            yield return Await(api.GetAlerts("plant-02", ct), r => idle = r);
            Assert.That(idle.Value.Select(a => a.Kind), Is.EqualTo(new[] { "offline" }));
            ApiResult<Disease> disease = null;
            yield return Await(api.GetDisease("tomato_early_blight", ct), r => disease = r);
            Assert.That(disease.Ok && !string.IsNullOrEmpty(disease.Value.LabelVi));
            ApiResult<List<Diagnosis>> diagnoses = null;
            yield return Await(api.GetDiagnoses("plant-01", ct), r => diagnoses = r);
            Assert.That(diagnoses.Ok, diagnoses.Error?.Message);

            // 4. Self-service plants: create (idempotent), marker, edit, device in use, archive.
            string request = Guid.NewGuid().ToString();
            ApiResult<PlantSummary> created = null;
            yield return Await(api.SavePlant(null, new PlantEdit { Name = "Cà chua 3", RequestId = request }, ct), r => created = r);
            Assert.That(created.Ok, created.Error?.Message);
            Assert.That(created.Value.Id, Is.EqualTo("plant-03"));
            Assert.That(created.Value.MarkerId, Is.EqualTo("pot-03"));
            ApiResult<PlantSummary> retried = null;
            yield return Await(api.SavePlant(null, new PlantEdit { Name = "Cà chua 3", RequestId = request }, ct), r => retried = r);
            Assert.That(retried.Value?.Id, Is.EqualTo("plant-03"), "retry with the same request_id must not create a plant");
            ApiResult<byte[]> png = null, pdf = null;
            yield return Await(api.Marker("plant-03", false, ct), r => png = r);
            yield return Await(api.Marker("plant-03", true, ct), r => pdf = r);
            Assert.That(png.Ok && png.Value.Take(4).SequenceEqual(new byte[] { 137, 80, 78, 71 }));
            Assert.That(pdf.Ok && System.Text.Encoding.ASCII.GetString(pdf.Value, 0, 5) == "%PDF-");
            ApiResult<PlantSummary> taken = null;
            yield return Await(api.SavePlant("plant-03", new PlantEdit { Name = "Cà chua 3", DeviceId = "esp32-01" }, ct), r => taken = r);
            Assert.That(taken.Error?.Code, Is.EqualTo("DEVICE_IN_USE"));
            ApiResult<PlantSummary> renamed = null;
            yield return Await(api.SavePlant("plant-03", new PlantEdit { Name = "Cà chua ban công", Map = new MapPosition { X = .1f, Y = .9f } }, ct), r => renamed = r);
            Assert.That(renamed.Ok && renamed.Value.Name == "Cà chua ban công" && renamed.Value.MarkerId == "pot-03", renamed.Error?.Message);
            ApiResult<List<AvailableDevice>> free = null;
            yield return Await(api.AvailableDevices(ct), r => free = r);
            Assert.That(free.Ok, free.Error?.Message);
            Assert.That(free.Value.Select(d => d.Id), Is.EqualTo(new[] { "esp32-01-ch2", "esp32-01-ch3" }));
            Assert.That(free.Value[0].DisplayName, Is.EqualTo("ESP32 01 · Kênh 2"));
            Assert.That(free.Value.All(d => d.Soil.HasValue && d.SoilRaw.HasValue));
            const string channel = "esp32-01-ch2";
            var edit = new PlantEdit { Name = renamed.Value.Name, DeviceId = channel };
            yield return Await(api.SavePlant("plant-03", edit, ct), r => renamed = r);
            Assert.That(renamed.Ok && renamed.Value.DeviceId == channel, renamed.Error?.Message);
            var stale = new PlantEdit { Original = created.Value, Name = "Cũ", DeviceId = null };
            yield return Await(api.SavePlant("plant-03", stale, ct), r => taken = r);
            Assert.That(taken.Error?.Code, Is.EqualTo("CONFLICT"), "A stale rename must not unpair another phone's channel");
            yield return Await(api.AvailableDevices(ct), r => free = r);
            Assert.That(free.Value.Single().Id, Is.EqualTo("esp32-01-ch3"));
            yield return Await(api.SavePlant("plant-02", edit, ct), r => taken = r);
            Assert.That(taken.Error?.Code, Is.EqualTo("DEVICE_IN_USE"));
            yield return Poll(() => events.OfType<ReadingEvent>().Any(e => e.PlantId == "plant-03"), "channel 2 not live", 12);
            yield return Await(api.RequestPump("plant-03", "on", 4, ct, PumpBinding.From(renamed.Value)), r => accepted = r);
            Assert.That(accepted.Ok, accepted.Error?.Message);
            Assert.That(accepted.Value.Binding.DeviceId, Is.EqualTo(channel));
            yield return Await(api.ArchivePlant("plant-03", ct), r => blocked = r);
            Assert.That(blocked.Error?.Code, Is.EqualTo("PUMP_NOT_STOPPED"));
            yield return Poll(() => events.OfType<PumpEvent>().Any(e => e.CommandId == accepted.Value.CommandId &&
                e.PlantId == "plant-03" && e.Status == "done"), "channel 2 command did not finish", 20);
            Assert.That(events.OfType<PumpEvent>().Any(e => e.PlantId != "plant-03" && e.CommandId == accepted.Value.CommandId), Is.False);
            yield return Poll(() => events.OfType<ReadingEvent>().LastOrDefault(e => e.PlantId == "plant-03")?.Latest.PumpOn == false,
                "channel 2 did not report pump off", 10);
            ApiResult<ArchivedPlant> archived = null;
            yield return Await(api.ArchivePlant("plant-03", ct), r => archived = r);
            Assert.That(archived.Ok, archived.Error?.Message);
            yield return Await(api.ArchivePlant("plant-03", ct), r => archived = r);
            Assert.That(archived.Ok, "Archiving twice should be idempotent");
            yield return Await(api.AvailableDevices(ct), r => free = r);
            Assert.That(free.Value.Select(d => d.Id), Does.Contain(channel));
            ApiResult<List<PlantSummary>> final = null;
            yield return Await(api.GetPlants(ct), r => final = r);
            Assert.That(final.Value.Select(p => p.Id), Is.EquivalentTo(new[] { "plant-01", "plant-02" }));
            ApiResult<PlantSummary> next = null;
            yield return Await(api.SavePlant(null, new PlantEdit { Name = "Cà chua 4" }, ct), r => next = r);
            Assert.That(next.Value?.Id, Is.EqualTo("plant-04"), "archived IDs are never reused");
        }
    }
}
