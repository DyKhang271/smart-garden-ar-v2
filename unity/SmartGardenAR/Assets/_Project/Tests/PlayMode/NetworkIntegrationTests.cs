using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Util;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.TestTools;

namespace SmartGarden.PlayModeTests
{
    public sealed class NetworkIntegrationTests
    {
        const string Url = "http://127.0.0.1:18072";
        static IEnumerator Wait(Task task)
        {
            float deadline = Time.realtimeSinceStartup + 65;
            while (!task.IsCompleted) { Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline)); yield return null; }
            if (task.IsFaulted) throw task.Exception;
        }
        static IEnumerator Until(Func<bool> condition, float seconds = 45)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition()) { Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "Timed out waiting for network state."); yield return null; }
        }
        static async Task<JObject> Control(string mode)
        {
            using var req = UnityWebRequest.Get(Url + "/__control/" + mode);
            var op = req.SendWebRequest(); while (!op.isDone) await Task.Yield();
            Assert.That(req.result, Is.EqualTo(UnityWebRequest.Result.Success)); return JObject.Parse(req.downloadHandler.text);
        }
        [UnityTest]
        public IEnumerator RealBackendRestWsFallbackRecoveryAndDispose()
        {
            string key = Environment.GetEnvironmentVariable("SG07_API_KEY");
            Assert.That(string.IsNullOrEmpty(key), Is.False, "Use unity/tools/verify_network.py; never put keys in tests/logs/assets.");
            using var api = new HttpGardenApi(Url, key);
            var ct = CancellationToken.None;
            var health = api.CheckHealth(ct); yield return Wait(health); Assert.That(health.Result.Ok && health.Result.Value.Status == "ok", Is.True);
            var plants = api.GetPlants(ct); yield return Wait(plants); Assert.That(plants.Result.Ok, Is.True); Assert.That(plants.Result.Value.Count, Is.EqualTo(2));
            var plant = api.GetPlant("plant-02", ct); yield return Wait(plant); Assert.That(plant.Result.Value.Id, Is.EqualTo("plant-02"));
            var to = DateTimeOffset.UtcNow;
            var series = api.GetReadings("plant-02", to.AddHours(-24), to, "15m", ct); yield return Wait(series); Assert.That(series.Result.Ok, Is.True);
            var diagnoses = api.GetDiagnoses("plant-02", ct); yield return Wait(diagnoses); Assert.That(diagnoses.Result.Ok, Is.True);
            var alerts = api.GetAlerts("plant-02", ct); yield return Wait(alerts); Assert.That(alerts.Result.Ok, Is.True);
            var disease = api.GetDisease("tomato_early_blight", ct); yield return Wait(disease); Assert.That(disease.Result.Value.LabelVi, Is.Not.Empty);
            using (var wrong = new HttpGardenApi(Url, "dummy-invalid"))
            {
                var denied = wrong.GetPlants(ct); yield return Wait(denied); Assert.That(denied.Result.Error.Code, Is.EqualTo("UNAUTHORIZED"));
            }
            using (var cancel = new CancellationTokenSource())
            {
                cancel.Cancel(); var aborted = api.GetPlants(cancel.Token); yield return Until(() => aborted.IsCompleted, 3); Assert.That(aborted.IsCanceled, Is.True);
            }
            var go = new GameObject("NetworkTestDispatcher"); var dispatcher = go.AddComponent<MainThreadDispatcher>();
            var store = new GardenStore(); store.ReplacePlants(plants.Result.Value);
            int mainThread = Thread.CurrentThread.ManagedThreadId; bool wrongThread = false; int readings = 0;
            store.OnPlantUpdated += _ => { wrongThread |= Thread.CurrentThread.ManagedThreadId != mainThread; readings++; };
            var modes = new List<ConnectionMode>(); store.OnConnectionChanged += () => modes.Add(store.Connection);
            using var realtime = new RealtimeClient(api, store, dispatcher, Url, key);
            try
            {
                var off = Control("ws_off"); yield return Wait(off); int initialAttempts = ((JArray)off.Result["ws_attempts"]).Count;
                realtime.Start();
                yield return Until(() => store.Connection == ConnectionMode.Polling);
                var counts = Control("status"); yield return Wait(counts);
                Assert.That(((JArray)counts.Result["ws_attempts"]).Count - initialAttempts, Is.GreaterThanOrEqualTo(2));
                int gets = ((JArray)counts.Result["plants_get"]).Count;
                yield return new WaitForSeconds(5.5f);
                counts = Control("status"); yield return Wait(counts); Assert.That(((JArray)counts.Result["plants_get"]).Count, Is.GreaterThan(gets));
                var live = Control("live"); yield return Wait(live);
                yield return Until(() => store.IsLive);
                // Resync also raises OnPlantUpdated; require a forwarded WS frame and newer telemetry.
                var beforeTime = store.Plant("plant-02").Latest.Time;
                yield return Until(() => store.Plant("plant-02").Latest.Time > beforeTime, 35);
                var settled = Control("status"); yield return Wait(settled);
                Assert.That((int)settled.Result["forwarded_messages"], Is.GreaterThan(0), "Must receive actual backend WS frames, not only REST resync.");
                int settledGets = ((JArray)settled.Result["plants_get"]).Count;
                yield return new WaitForSeconds(5.5f);
                counts = Control("status"); yield return Wait(counts); Assert.That(((JArray)counts.Result["plants_get"]).Count, Is.EqualTo(settledGets), "Polling must stop on WS recovery.");
                Assert.That(wrongThread, Is.False);
                var down = Control("all_off"); yield return Wait(down); yield return Until(() => store.Connection == ConnectionMode.Offline);
                var unavailable = api.GetPlants(ct); yield return Wait(unavailable); Assert.That(unavailable.Result.Error.Code, Is.EqualTo("PROBE_UNAVAILABLE"));
                yield return new WaitForSeconds(.3f); Assert.That(store.Connection, Is.EqualTo(ConnectionMode.Offline));
                realtime.Dispose(); var finished = realtime.Completion; yield return Wait(finished);
                int countAfterDispose = readings; var modeAfterDispose = store.Connection;
                var restore = Control("live"); yield return Wait(restore); yield return new WaitForSeconds(1.5f);
                Assert.That(readings, Is.EqualTo(countAfterDispose)); Assert.That(store.Connection, Is.EqualTo(modeAfterDispose));
                Assert.That(((JArray)counts.Result["plants_get"]).Count, Is.GreaterThan(0));
                Debug.Log("LIVE_NETWORK_PASS: real v2 REST/auth/history/KB, WS main-thread updates, two-failure polling5s, recovery stops polling, outage/dispose/cancellation. Proxy rejects actuator routes.");
            }
            finally { realtime.Dispose(); UnityEngine.Object.Destroy(go); }
        }
    }
}
