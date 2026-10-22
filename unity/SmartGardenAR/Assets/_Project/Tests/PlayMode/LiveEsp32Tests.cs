using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Util;
using UnityEngine;
using UnityEngine.TestTools;

namespace SmartGarden.PlayModeTests
{
    // Opt-in hardware check: needs the local Docker stack and the real ESP32 online.
    // Run with SG_LIVE_API_KEY set in the Unity process env (value of infra/.env API_KEY); never in assets/logs.
    public sealed class LiveEsp32Tests
    {
        const string Url = "http://127.0.0.1:8002";

        [UnityTest]
        public IEnumerator RealEsp32TemperatureStreamsToStore()
        {
            string key = Environment.GetEnvironmentVariable("SG_LIVE_API_KEY");
            if (string.IsNullOrEmpty(key)) Assert.Ignore("SG_LIVE_API_KEY not set; live ESP32 check skipped.");
            using var api = new HttpGardenApi(Url, key);
            var plants = api.GetPlants(CancellationToken.None);
            while (!plants.IsCompleted) yield return null;
            Assert.That(plants.Result.Ok, Is.True);
            var store = new GardenStore(); store.ReplacePlants(plants.Result.Value);
            Assume.That(store.Plant("plant-01")?.DeviceOnline, Is.True, "ESP32 esp32-01 must be online.");
            var go = new GameObject("LiveEsp32Dispatcher"); var dispatcher = go.AddComponent<MainThreadDispatcher>();
            var seen = new List<(long seq, float temp, DateTimeOffset time)>();
            store.OnPlantUpdated += id =>
            {
                var latest = store.Plant(id)?.Latest;
                if (id == "plant-01" && store.IsLive && latest?.Sequence != null && latest.Temperature.HasValue &&
                    (seen.Count == 0 || latest.Sequence.Value != seen[seen.Count - 1].seq))
                    seen.Add((latest.Sequence.Value, latest.Temperature.Value, latest.Time));
            };
            using var realtime = new RealtimeClient(api, store, dispatcher, Url, key);
            try
            {
                realtime.Start();
                float deadline = Time.realtimeSinceStartup + 45;
                // ESP32 telemetry is every 10 s: three fresh frames prove a continuous stream, not one REST snapshot.
                while (seen.Count < 3) { Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "No continuous ESP32 frames."); yield return null; }
                for (int i = 1; i < seen.Count; i++) Assert.That(seen[i].time, Is.GreaterThan(seen[i - 1].time));
                Debug.Log("LIVE_ESP32_STREAM_PASS " + string.Join(" | ", seen.ConvertAll(s => $"seq={s.seq} temp={s.temp:0.0} at={s.time:HH:mm:ss}Z")));
            }
            finally { realtime.Dispose(); UnityEngine.Object.Destroy(go); }
        }
    }
}
