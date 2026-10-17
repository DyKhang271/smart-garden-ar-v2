using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Profiling;
using UnityEngine;

namespace SmartGarden.Twin
{
    // Opt-in development measurement, requested by a local marker. No product UI or network data.
    public sealed class TwinPerformanceCapture : MonoBehaviour
    {
        [Serializable] class Sample { public double elapsed, frameMs, cpuMainMs, cpuRenderMs, gpuMs; public long drawCalls, triangles; }
        [Serializable] class Capture { public string unity, device, gpu, graphics, note; public bool development, drawCounterValid, mainCounterValid, renderCounterValid; public int width, height; public List<Sample> samples = new List<Sample>(); }
        IEnumerator Start()
        {
            if (!Debug.isDebugBuild || !File.Exists(Path.Combine(Application.persistentDataPath, "phase08-profile.request"))) yield break;
            File.Delete(Path.Combine(Application.persistentDataPath, "phase08-profile.request"));
            yield return new WaitForSecondsRealtime(10);
            var capture = new Capture { unity = Application.unityVersion, device = SystemInfo.deviceModel, gpu = SystemInfo.graphicsDeviceName, graphics = SystemInfo.graphicsDeviceType.ToString(), development = Debug.isDebugBuild, width = Screen.width, height = Screen.height, note = "10s warmup, 60s frame samples; CPU ProfilerRecorder ns; GPU FrameTimingManager ms (zero=unavailable). No deep profiling." };
            using var draw = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count", 1);
            using var tri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count", 1);
            using var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 1);
            using var render = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Render Thread", 1);
            capture.drawCounterValid = draw.Valid; capture.mainCounterValid = main.Valid; capture.renderCounterValid = render.Valid;
            var timings = new FrameTiming[1]; float began = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - began < 60)
            {
                FrameTimingManager.CaptureFrameTimings(); yield return new WaitForEndOfFrame();
                uint count = FrameTimingManager.GetLatestTimings(1, timings);
                capture.samples.Add(new Sample { elapsed = Time.realtimeSinceStartup - began, frameMs = Time.unscaledDeltaTime * 1000, cpuMainMs = main.Valid ? main.LastValue / 1000000.0 : 0, cpuRenderMs = render.Valid ? render.LastValue / 1000000.0 : 0, gpuMs = count > 0 ? timings[0].gpuFrameTime : 0, drawCalls = draw.Valid ? draw.LastValue : -1, triangles = tri.Valid ? tri.LastValue : -1 });
            }
            File.WriteAllText(Path.Combine(Application.persistentDataPath, "phase08-profile.json"), JsonUtility.ToJson(capture));
            Debug.Log("PHASE08_PROFILE_SAVED");
        }
    }
}
