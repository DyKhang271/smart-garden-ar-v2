using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using easyar;
using UnityEditor;
using UnityEngine;

namespace SmartGarden.Editor
{
    // Read-only native diagnostics. Never stores the license or alters package,
    // SDK settings, validation rules, or installed applications.
    public static class EasyARLicenseAudit
    {
        public static void Audit()
        {
            var license = File.ReadAllText(Path.GetFullPath("../../../resources/private/easyar-license.txt")).Trim();
            var assembly = typeof(EasyARSettings).Assembly;
            var engine = assembly.GetType("easyar.Engine", true);
            var osType = assembly.GetType("easyar.EngineOperatingSystem", true);
            object Call(string name, params object[] args) => engine.GetMethod(name, BindingFlags.Public | BindingFlags.Static).Invoke(null, args);
            var evidence = new Evidence
            {
                unity = Application.unityVersion, wrapper = UnityPackage.Version,
                nativeVersion = SenseLibrary.Version, nativeName = SenseLibrary.Name,
                nativeVariant = SenseLibrary.Variant, nativeSchema = (int)Call("schemaHash"),
                wrapperExpectedSchema = 21320620,
                configuredPackage = PlayerSettings.GetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android)
            };
            var rows = new List<Match>();
            void Check(string stage)
            {
                foreach (var package in new[] { evidence.configuredPackage, "com.smartgarden.ar", "" })
                    foreach (var os in new[] { "Android", "Windows" })
                        rows.Add(new Match { stage = stage, package = package, platform = os,
                            matched = (bool)Call("isLicenseKeyMatched", license, package, evidence.nativeVariant, Enum.Parse(osType, os)) });
            }
            Check("beforeInitialize");
            evidence.nativeInitializeOnWindows = (bool)Call("initialize", license);
            evidence.nativeValidationState = Call("validationState").ToString();
            var error = (string)Call("errorMessage");
            // Native error strings are metadata, but redact defensively before
            // writing them: no whole key, partial prefix/suffix, or encoded blob.
            if (!string.IsNullOrEmpty(license))
            {
                error = error.Replace(license, "[redacted]");
                if (license.Length > 10) error = error.Replace(license.Substring(0, 5), "[redacted]").Replace(license.Substring(license.Length - 5), "[redacted]");
            }
            evidence.nativeError = Regex.Replace(error, @"[A-Za-z0-9+/=]{40,}", "[encoded data redacted]");
            Check("afterInitialize");
            evidence.matches = rows.ToArray();
            var path = Path.GetFullPath("../evidence/phase09-license-audit.json");
            File.WriteAllText(path, JsonUtility.ToJson(evidence, true));
            Debug.Log("EASYAR_LICENSE_AUDIT_COMPLETE: evidence contains only version/schema, package/platform results and redacted native error; no settings or app were changed.");
        }

        [Serializable] sealed class Evidence
        {
            public string unity, wrapper, nativeVersion, nativeName, nativeVariant, configuredPackage, nativeValidationState, nativeError;
            public int nativeSchema, wrapperExpectedSchema;
            public bool nativeInitializeOnWindows;
            public Match[] matches;
        }
        [Serializable] sealed class Match { public string stage, package, platform; public bool matched; }
    }
}
