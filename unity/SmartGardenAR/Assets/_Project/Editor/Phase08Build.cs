using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SmartGarden.Editor
{
    public static class Phase08Build
    {
        public static void Build()
        {
            SceneBuilder.BuildScenes();
            PlayerSettings.enableFrameTimingStats = true;
            Directory.CreateDirectory("Builds");
            Directory.CreateDirectory(Path.GetFullPath("../evidence/phase08"));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(), locationPathName = "Builds/SmartGarden-v2-phase08.apk", target = BuildTarget.Android, options = BuildOptions.Development });
            File.WriteAllText(Path.GetFullPath("../evidence/phase08/build.json"), JsonUtility.ToJson(new Evidence { unity = Application.unityVersion, result = report.summary.result.ToString(), seconds = report.summary.totalTime.TotalSeconds, errors = report.summary.totalErrors }, true));
            if (report.summary.result != BuildResult.Succeeded) throw new Exception("Phase08 Android build failed");
        }
        [Serializable] class Evidence { public string unity, result; public double seconds; public int errors; }
    }
}
