// Editor-only probe: copy into a temporary Editor folder, run Begin, then remove.
// Attaches to an already installed development player; never builds or enters Play Mode.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

public static class Phase09PhoneProfiler
{
    [Serializable] class Counter { public string name; public long value; public bool available; }
    [Serializable] class Sample { public double elapsed; public int frame; public string connection; public List<Counter> counters = new List<Counter>(); }
    [Serializable] class Capture { public string beganUtc, endedUtc, unity, result, connection, error; public bool editorPlaying; public string[] driverMethods; public List<Sample> samples = new List<Sample>(); }
    static Capture data;
    static string output;
    static double began, next;
    static int last = -1;
    static readonly string[] names = { "GC Used Memory", "GC Reserved Memory", "Total Used Memory", "Total Reserved Memory", "Texture Memory", "Texture Count", "Render Texture Memory", "Render Textures Count", "Draw Calls Count", "Triangles Count" };

    public static void Begin()
    {
        output = Path.GetFullPath(Path.Combine(Application.dataPath, "../../evidence/phase09/phone/unity-profiler-21oct.json"));
        if (File.Exists(output)) { EditorApplication.Exit(2); return; }
        data = new Capture { beganUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion, editorPlaying = EditorApplication.isPlaying, result = "connecting" };
        data.driverMethods = typeof(ProfilerDriver).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .Where(m => m.Name.Contains("Area") || m.Name.Contains("Connection") || m.Name.Contains("Connect"))
            .Select(m => m.ToString()).Distinct().ToArray();
        began = EditorApplication.timeSinceStartup;
        try
        {
            // This exact device:// connection API is used by the installed Input System editor.
            ProfilerDriver.DirectURLConnect("device://AN6B024B07001307");
            ProfilerDriver.profileEditor = false;
            var setArea = typeof(ProfilerDriver).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                .FirstOrDefault(m => m.Name == "SetAreaEnabled" && m.GetParameters().Length == 2);
            if (setArea != null)
            {
                var areaType = setArea.GetParameters()[0].ParameterType;
                foreach (var area in new[] { "CPU", "Memory", "Rendering" })
                    if (Enum.IsDefined(areaType, area)) setArea.Invoke(null, new[] { Enum.Parse(areaType, area), (object)true });
            }
            ProfilerDriver.enabled = true;
            EditorApplication.update += Update;
        }
        catch (Exception ex) { data.error = ex.GetType().Name + ": " + ex.Message; Finish("connection_failed"); }
    }

    static void Update()
    {
        double now = EditorApplication.timeSinceStartup;
        if (now - began > 110) { Finish(data.samples.Count > 0 ? "captured" : "no_player_frames"); return; }
        if (now < next) return;
        next = now + 1;
        try
        {
            int frameIndex = ProfilerDriver.lastFrameIndex;
            data.connection = ProfilerDriver.GetConnectionIdentifier(ProfilerDriver.connectedProfiler);
            if (frameIndex < 0 || frameIndex == last || string.IsNullOrEmpty(data.connection) ||
                data.connection.IndexOf("Android", StringComparison.OrdinalIgnoreCase) < 0) return;
            using (var frame = ProfilerDriver.GetRawFrameDataView(frameIndex, 0))
            {
                if (!frame.valid) return;
                var sample = new Sample { elapsed = now - began, frame = frameIndex, connection = data.connection };
                foreach (string name in names)
                {
                    int id = frame.GetMarkerId(name);
                    sample.counters.Add(new Counter { name = name, available = id >= 0, value = id >= 0 ? frame.GetCounterValueAsLong(id) : -1 });
                }
                data.samples.Add(sample); last = frameIndex;
                File.WriteAllText(output, JsonUtility.ToJson(data, true));
            }
        }
        catch (Exception ex) { data.error = ex.GetType().Name + ": " + ex.Message; Finish("capture_failed"); }
    }

    static void Finish(string result)
    {
        EditorApplication.update -= Update;
        ProfilerDriver.enabled = false;
        data.result = result; data.endedUtc = DateTime.UtcNow.ToString("O");
        File.WriteAllText(output, JsonUtility.ToJson(data, true));
        EditorApplication.Exit(result == "captured" ? 0 : 1);
    }
}
