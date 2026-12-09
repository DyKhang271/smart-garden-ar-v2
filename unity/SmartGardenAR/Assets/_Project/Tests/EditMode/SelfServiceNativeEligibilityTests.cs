using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace SmartGarden.Tests
{
    public sealed class SelfServiceNativeEligibilityTests
    {
        [Test] public void ExistingLicenseWindowsEligibilityWithoutChangingSettingsOrStartingCamera()
        {
            string output = Path.GetFullPath(Environment.GetEnvironmentVariable("SG_TEST_EVIDENCE_DIR") ?? "../evidence/selfserve-plants-20261106/native-eligibility");
            Directory.CreateDirectory(output);
            var licenseFile = Path.GetFullPath("../../../resources/private/easyar-license-v2.txt");
            if (!File.Exists(licenseFile)) licenseFile = Path.GetFullPath("../../../resources/private/easyar-license.txt");
            bool exists = File.Exists(licenseFile), matches = false;
            if (exists)
            {
                var assembly = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetType("easyar.Engine") != null);
                var engine = assembly.GetType("easyar.Engine"); var os = assembly.GetType("easyar.EngineOperatingSystem");
                var variant = assembly.GetType("easyar.SenseLibrary").GetProperty("Variant", BindingFlags.Public | BindingFlags.Static).GetValue(null);
                matches = (bool)engine.GetMethod("isLicenseKeyMatched", BindingFlags.Public | BindingFlags.Static).Invoke(null,
                    new[] { File.ReadAllText(licenseFile).Trim(), Application.identifier, variant, Enum.Parse(os, "Windows") });
            }
            File.WriteAllText(Path.Combine(output, "windows-native-eligibility.json"), "{\"private_license_exists\":" + exists.ToString().ToLowerInvariant() + ",\"windows_license_matches\":" + matches.ToString().ToLowerInvariant() + ",\"camera_started\":false,\"native_target_load_verified\":false}");
            if (!matches) Assert.Ignore("Existing private license does not authorize this Windows runtime. Native data/tracker load and physical recognition remain unverified; no bypass or camera start.");
        }
    }
}
