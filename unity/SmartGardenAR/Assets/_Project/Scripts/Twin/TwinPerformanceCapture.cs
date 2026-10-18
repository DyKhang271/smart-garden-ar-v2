using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

namespace SmartGarden.Twin
{
    // Opt-in development measurement, requested by a local marker. No product UI or network data.
    public sealed class TwinPerformanceCapture : MonoBehaviour
    {
        [Serializable] class Sample { public double elapsed, frameMs, engineFrameMs, cpuMainMs, cpuRenderMs, gpuMs, timingCpuMainMs, timingCpuRenderMs; public long drawCalls, triangles; public long[] renderCounterValues; }
        [Serializable] class Counter { public string name, unit; public bool valid; }
        [Serializable] class Capture { public string unity, device, gpu, graphics, note; public bool development, drawCounterValid, mainCounterValid, renderCounterValid; public int width, height; public List<Counter> renderCounterDefinitions = new List<Counter>(); public List<Sample> samples = new List<Sample>(); }
        IEnumerator Start()
        {
            if (!Debug.isDebugBuild || !File.Exists(Path.Combine(Application.persistentDataPath, "phase08-profile.request"))) yield break;
            File.Delete(Path.Combine(Application.persistentDataPath, "phase08-profile.request"));
            yield return new WaitForSecondsRealtime(10);
            var capture = new Capture { unity = Application.unityVersion, device = SystemInfo.deviceModel, gpu = SystemInfo.graphicsDeviceName, graphics = SystemInfo.graphicsDeviceType.ToString(), development = Debug.isDebugBuild, width = Screen.width, height = Screen.height, note = "10s warmup, 60s capture; frameMs=monotonic realtime between end-of-frame callbacks (engineFrameMs retained separately); CPU ProfilerRecorder ns and FrameTimingManager CPU/GPU ms. Enumerated device draw/batch/SetPass counters are reported by exact name, never inferred from meshes. Zero/missing counters are unavailable. No deep profiling." };
            using var draw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
            using var tri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 1);
            using var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            using var render = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread", 1);
            capture.drawCounterValid = draw.Valid; capture.mainCounterValid = main.Valid; capture.renderCounterValid = render.Valid;
            var handles = new List<ProfilerRecorderHandle>(); ProfilerRecorderHandle.GetAvailable(handles);
            var counters = new List<ProfilerRecorder>(); var names = new HashSet<string>();
            foreach (var handle in handles)
            {
                var description = ProfilerRecorderHandle.GetDescription(handle); string name = description.Name;
                if (description.Category.Name != ProfilerCategory.Render.Name || !names.Add(name)) continue;
                if (name.IndexOf("Draw", StringComparison.OrdinalIgnoreCase) < 0 && name.IndexOf("Batch", StringComparison.OrdinalIgnoreCase) < 0 && name.IndexOf("SetPass", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var recorder = ProfilerRecorder.StartNew(description.Category, name, 1);
                counters.Add(recorder); capture.renderCounterDefinitions.Add(new Counter { name = name, unit = description.UnitType.ToString(), valid = recorder.Valid });
            }
            try
            {
                var timings = new FrameTiming[1]; double began = Time.realtimeSinceStartupAsDouble, previous = began;
                while (Time.realtimeSinceStartupAsDouble - began < 60)
                {
                    FrameTimingManager.CaptureFrameTimings(); yield return new WaitForEndOfFrame();
                    double now = Time.realtimeSinceStartupAsDouble; uint count = FrameTimingManager.GetLatestTimings(1, timings);
                    var values = new long[counters.Count]; for (int i = 0; i < values.Length; i++) values[i] = counters[i].Valid ? counters[i].LastValue : -1;
                    capture.samples.Add(new Sample { elapsed = now - began, frameMs = (now - previous) * 1000, engineFrameMs = Time.unscaledDeltaTime * 1000, cpuMainMs = main.Valid ? main.LastValue / 1000000.0 : 0, cpuRenderMs = render.Valid ? render.LastValue / 1000000.0 : 0, gpuMs = count > 0 ? timings[0].gpuFrameTime : 0, timingCpuMainMs = count > 0 ? timings[0].cpuMainThreadFrameTime : 0, timingCpuRenderMs = count > 0 ? timings[0].cpuRenderThreadFrameTime : 0, drawCalls = draw.Valid ? draw.LastValue : -1, triangles = tri.Valid ? tri.LastValue : -1, renderCounterValues = values });
                    previous = now;
                }
            }
            finally { foreach (var recorder in counters) recorder.Dispose(); }
            File.WriteAllText(Path.Combine(Application.persistentDataPath, "phase08-profile.json"), JsonUtility.ToJson(capture));
            Debug.Log("PHASE08_PROFILE_SAVED");
        }
    }
}
