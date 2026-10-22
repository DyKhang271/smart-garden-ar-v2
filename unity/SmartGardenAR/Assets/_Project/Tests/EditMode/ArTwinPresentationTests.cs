using System;
using NUnit.Framework;
using SmartGarden.Data;
using SmartGarden.Twin;
using SmartGarden.UI;
using UnityEngine;

namespace SmartGarden.Tests
{
    public sealed class ArTwinPresentationTests
    {
        static readonly DateTime Now = new DateTime(2026, 10, 21, 22, 0, 0);
        static T Fixture<T>(string name) => Json.Read<T>(Resources.Load<TextAsset>("Fixtures/" + name).text);
        static Diagnosis Diagnosis(PlantSummary p, string fixture = "diagnosis.early_blight")
        {
            var d = Fixture<Diagnosis>(fixture); d.PlantId = p.Id;
            d.CreatedAt = new DateTimeOffset(2026, 10, 21, 15, 0, 0, TimeSpan.Zero); p.LastDiagnosis = d; return d;
        }
        static PlantSummary Offline()
        {
            var p = Fixture<PlantSummary>("plant_summary.online"); p.DeviceOnline = false;
            p.Health = new Health { State = "unknown" }; p.LastDiagnosis = null; return p;
        }

        [Test]
        public void OfflineSensorDoesNotHideFreshPhotoDiseaseOrInventSensorValues()
        {
            var p = Offline(); var d = Diagnosis(p); d.Advice.Severity = "medium";
            var actual = ArTwinPresentation.Map(p, Now, d);
            Assert.That(actual.HoldPose || actual.Greyed || actual.Watering, Is.False);
            Assert.That(actual.SpotLevel, Is.EqualTo(2)); Assert.That(actual.LeafColor, Is.EqualTo(TwinStateMapper.Yellow));
            Assert.That(actual.Droop, Is.Null); Assert.That(actual.Curl, Is.Null); Assert.That(actual.SoilColor, Is.Null);
            Assert.That(p.DeviceOnline, Is.False); Assert.That(p.Health.Value, Is.Null);
            Assert.That(TwinStateMapper.Map(p, Now, d).HoldPose, Is.True, "Default dashboard policy stays unchanged.");
        }

        [Test]
        public void UncertainOrExpiredPhotosDoNotCreateDiseaseAppearance()
        {
            var p = Offline(); var d = Diagnosis(p); d.Uncertain = true;
            var actual = ArTwinPresentation.Map(p, Now, d);
            Assert.That(actual.Greyed, Is.True); Assert.That(actual.LeafColor, Is.Null); Assert.That(actual.SpotLevel, Is.Zero);
            d.Uncertain = false; d.CreatedAt = d.CreatedAt.AddDays(-2);
            actual = ArTwinPresentation.Map(p, Now, d);
            Assert.That(actual.Greyed, Is.True); Assert.That(actual.SpotLevel, Is.Zero);
        }

        [Test]
        public void HealthyPhotoClearsLesionsWhileSensorDroopRemainsIndependent()
        {
            var p = Offline(); var d = Diagnosis(p, "diagnosis.healthy");
            var actual = ArTwinPresentation.Map(p, Now, d);
            Assert.That(actual.LeafColor, Is.EqualTo(TwinStateMapper.Green)); Assert.That(actual.SpotLevel, Is.Zero);
            p.DeviceOnline = true; p.Health = new Health { Value = .3f, State = "critical", Components = new HealthComponents { Soil = .1f } };
            actual = ArTwinPresentation.Map(p, Now, d);
            Assert.That(actual.Droop, Is.EqualTo(.9f).Within(.0001f));
            Assert.That(actual.LeafColor, Is.EqualTo(TwinStateMapper.HealthColor(.3f)), "Healthy photo must not erase sensor stress.");
        }

        [Test]
        public void AdviceFromAnotherPlantCannotSetLesionSeverity()
        {
            var p = Offline(); var d = Diagnosis(p); p.LastDiagnosis = Json.Clone<DiagnosisSummary>(d); d.PlantId = "plant-02";
            Assert.That(ArTwinPresentation.Map(p, Now, d).SpotLevel, Is.Zero);
        }
    }
}
