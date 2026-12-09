using System;
using System.IO;

namespace SmartGarden.PlayModeTests
{
    // Tests produce a new run artifact; accepted phase evidence must remain immutable.
    internal static class TestEvidence
    {
        static readonly string root = CreateRoot();
        static string CreateRoot()
        {
            var configured = Environment.GetEnvironmentVariable("SG_TEST_EVIDENCE_DIR");
            var directory = Path.GetFullPath(string.IsNullOrWhiteSpace(configured)
                ? "../evidence/test-runs/" + DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ") + "-" + Guid.NewGuid().ToString("N")
                : configured);
            Directory.CreateDirectory(directory);
            UnityEngine.Debug.Log("TEST_EVIDENCE_DIRECTORY " + directory);
            return directory;
        }
        public static string PathFor(string relativePath)
        {
            var path = Path.Combine(root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            return path;
        }
    }
}
