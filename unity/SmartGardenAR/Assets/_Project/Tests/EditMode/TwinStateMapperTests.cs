using System;
using System.Collections.Generic;
using NUnit.Framework;
using SmartGarden.Data;
using SmartGarden.Twin;
using UnityEngine;

namespace SmartGarden.Tests
{
    public class TwinStateMapperTests
    {
        static readonly DateTime Day = new DateTime(2026, 10, 18, 12, 0, 0);
        static T Fixture<T>(string name) => Json.Read<T>(Resources.Load<TextAsset>("Fixtures/" + name).text);
        static PlantSummary Plant() => Fixture<PlantSummary>("plant_summary.online");
        static void ColorNear(Color? actual, Color expected) { Assert.That(actual.HasValue, Is.True); Assert.That(Vector4.Distance(actual.Value, expected), Is.LessThan(.01f)); }
        [Test] public void HealthyFixtureHasOpenGreenLeavesAndMoistSoil()
        {
            var p = Plant(); var v = TwinStateMapper.Map(p, Day);
            Assert.That(v.Droop, Is.EqualTo(0).Within(.01)); Assert.That(v.Curl, Is.EqualTo(0));
            ColorNear(v.LeafColor, TwinStateMapper.Green); Assert.That(v.Greyed || v.HoldPose || v.IsNight, Is.False);
        }
        [Test] public void WarningDemoUsesServerComponentsNotRawSensorHealthCalculation()
        {
            var p = Fixture<List<PlantSummary>>("plant_list.demo")[1]; var v = TwinStateMapper.Map(p, Day);
            Assert.That(v.Droop, Is.EqualTo(.75).Within(.01)); ColorNear(v.LeafColor, Color.Lerp(TwinStateMapper.Yellow, TwinStateMapper.Green, (.625f - .55f) / .45f));
            p.Latest.Soil = 80; Assert.That(TwinStateMapper.Map(p, Day).Droop, Is.EqualTo(.75));
        }
        [Test] public void CriticalHotSnapshotCurlsAndUsesServerHealth()
        {
            var p = Plant(); p.Health.Value = .35f; p.Health.State = "critical"; p.Health.Components.Soil = 0; p.Health.Components.Temperature = .5f; p.Latest.Temperature = 34;
            var v = TwinStateMapper.Map(p, Day); Assert.That(v.Droop, Is.EqualTo(1)); Assert.That(v.Curl, Is.EqualTo(.5)); ColorNear(v.LeafColor, TwinStateMapper.HealthColor(.35f));
        }
        [TestCase("plant_summary.no_data")]
        [TestCase("plant_summary.offline_all_null")]
        [TestCase("plant_summary.online_all_null")]
        public void UnknownFixtureHoldsEveryPoseChannel(string name)
        {
            var v = TwinStateMapper.Map(Fixture<PlantSummary>(name), Day);
            Assert.That(v.HoldPose && v.Greyed, Is.True); Assert.That(v.Droop, Is.Null); Assert.That(v.Curl, Is.Null); Assert.That(v.LeafColor, Is.Null); Assert.That(v.SoilColor, Is.Null); Assert.That(v.Watering, Is.False);
        }
        [Test] public void PartialComponentsStayNullAndMissingLightDoesNotMatter()
        {
            var p = Plant(); p.Health.Components.Soil = null; p.Health.Components.Temperature = null; p.Health.Components.Light = null; p.Latest.Soil = null; p.Latest.Temperature = 35;
            var v = TwinStateMapper.Map(p, Day.AddHours(10)); Assert.That(v.IsNight, Is.True); Assert.That(v.HoldPose, Is.False); Assert.That(v.Droop, Is.Null); Assert.That(v.Curl, Is.Null); Assert.That(v.SoilColor, Is.Null);
        }
        [TestCase(5, true)][TestCase(6, false)][TestCase(17, false)][TestCase(18, true)]
        public void NightBoundaryIsDecorationOnly(int hour, bool night)
        {
            var p = Plant(); var v = TwinStateMapper.Map(p, Day.Date.AddHours(hour)); Assert.That(v.IsNight, Is.EqualTo(night)); Assert.That(v.Droop, Is.EqualTo(0)); ColorNear(v.LeafColor, TwinStateMapper.Green);
        }
        [TestCase("low", 1)][TestCase("medium", 2)][TestCase("high", 3)][TestCase("none", 0)][TestCase(null, 0)]
        public void DiseaseSeverityRequiresMatchingDetail(string severity, int level)
        {
            var p = Plant(); var d = Fixture<Diagnosis>("diagnosis.early_blight"); d.PlantId = p.Id; if (severity == null) d.Advice = null; else d.Advice.Severity = severity;
            p.LastDiagnosis = d; Assert.That(TwinStateMapper.Map(p, Day, d).SpotLevel, Is.EqualTo(level));
            Assert.That(TwinStateMapper.Map(p, Day).SpotLevel, Is.Zero);
            d.Uncertain = true; Assert.That(TwinStateMapper.Map(p, Day, d).SpotLevel, Is.Zero);
        }
        [Test] public void WrongPlantOrStaleAdviceCannotCreateSpots()
        {
            var p = Plant(); var d = Fixture<Diagnosis>("diagnosis.early_blight"); d.PlantId = p.Id; p.LastDiagnosis = Json.Clone<DiagnosisSummary>(d);
            d.PlantId = "plant-02"; Assert.That(TwinStateMapper.Map(p, Day, d).SpotLevel, Is.Zero);
            d.PlantId = p.Id; d.CreatedAt = d.CreatedAt.AddSeconds(-1); Assert.That(TwinStateMapper.Map(p, Day, d).SpotLevel, Is.Zero);
        }
        [Test] public void WaterRequiresOnlineKnownTelemetry()
        {
            var p = Plant(); p.Latest.PumpOn = true; Assert.That(TwinStateMapper.Map(p, Day).Watering, Is.True);
            p.DeviceOnline = false; Assert.That(TwinStateMapper.Map(p, Day).Watering, Is.False);
        }
        [Test] public void MoistureEndpointsClampWithoutChangingHealth()
        {
            var p = Plant(); p.Latest.Soil = 0; ColorNear(TwinStateMapper.Map(p, Day).SoilColor, new Color(.48f, .33f, .20f));
            p.Latest.Soil = 100; ColorNear(TwinStateMapper.Map(p, Day).SoilColor, new Color(.25f, .19f, .13f));
        }
    }
}
