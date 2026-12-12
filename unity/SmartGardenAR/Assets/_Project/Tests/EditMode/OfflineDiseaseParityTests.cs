using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using SmartGarden.Twin;
namespace SmartGarden.Tests
{
    public class OfflineDiseaseParityTests
    {
        [UnityTest] public IEnumerator CapturesMatchReleasedServerModel()
        {
            var dir=Path.GetFullPath(Path.Combine(Application.dataPath,"../../../ml/artifacts/disease-mobile-a"));
            var refs=Newtonsoft.Json.Linq.JArray.Parse(File.ReadAllText(Path.Combine(dir,"fixture-parity.json")));
            var labels=Newtonsoft.Json.Linq.JArray.Parse(File.ReadAllText(Path.Combine(dir,"labels.json")));
            foreach(var row in refs){var bytes=File.ReadAllBytes(Path.Combine(dir,(string)row["file"]));var task=LocalLeafDiagnosis.Diagnose("plant-01",bytes,default);while(!task.IsCompleted)yield return null;
                Assert.That(task.Result.Ok,Is.True,task.Result.Error?.Code);var d=task.Result.Value;
                Assert.That(d.Label,Is.EqualTo((string)labels[(int)row["ort_argmax"]]));Assert.That(d.Confidence,Is.EqualTo((float)row["ort_confidence"]).Within(.005f));Assert.That(d.Uncertain,Is.EqualTo(d.Confidence<.6f)); Assert.That(d.PlantId,Is.EqualTo("plant-01"));}
        }
    }
}
