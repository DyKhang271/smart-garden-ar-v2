using NUnit.Framework;
using SmartGarden.UI;
using UnityEngine;

namespace SmartGarden.Tests
{
    public sealed class ArPoseSmoothingTests
    {
        [Test]
        public void StationaryMarkerNoiseIsReducedWithoutDrift()
        {
            var filter = new ArPoseSmoothing();
            filter.Follow(new Pose(new Vector3(0, 0, .5f), Quaternion.identity), 1f / 60);
            double rawEnergy = 0, filteredEnergy = 0, rawAngle = 0, filteredAngle = 0;
            for (int i = 0; i < 300; i++)
            {
                float sign = i % 2 == 0 ? 1 : -1;
                var sample = new Pose(new Vector3(sign * .003f, 0, .5f), Quaternion.Euler(0, 0, sign * 2));
                var actual = filter.Follow(sample, 1f / 60);
                if (i < 60) continue;
                rawEnergy += sample.position.x * sample.position.x; filteredEnergy += actual.position.x * actual.position.x;
                rawAngle += Mathf.Pow(Quaternion.Angle(Quaternion.identity, sample.rotation), 2);
                filteredAngle += Mathf.Pow(Quaternion.Angle(Quaternion.identity, actual.rotation), 2);
            }
            Assert.That(filteredEnergy, Is.LessThan(rawEnergy * .2));
            Assert.That(filteredAngle, Is.LessThan(rawAngle * .2));
            Assert.That(Mathf.Abs(filter.Value.position.x), Is.LessThan(.001));
        }

        [Test]
        public void DeliberateMovementSettlesPromptlyAtDifferentFrameRates()
        {
            foreach (int fps in new[] { 30, 60, 120 })
            {
                var filter = new ArPoseSmoothing();
                filter.Follow(new Pose(Vector3.forward * .5f, Quaternion.identity), 1f / fps);
                var moved = new Pose(new Vector3(.12f, .03f, .5f), Quaternion.Euler(0, 35, 15));
                for (int i = 0; i < Mathf.CeilToInt(fps * .3f); i++) filter.Follow(moved, 1f / fps);
                Assert.That(Vector3.Distance(filter.Value.position, moved.position), Is.LessThan(.004f), "fps=" + fps);
                Assert.That(Quaternion.Angle(filter.Value.rotation, moved.rotation), Is.LessThan(2.5f), "fps=" + fps);
            }
        }

        [Test]
        public void EqualElapsedTimeHasEqualSmallMovementResponse()
        {
            Pose Result(int fps)
            {
                var filter = new ArPoseSmoothing(); filter.Follow(new Pose(Vector3.forward, Quaternion.identity), 1f / fps);
                for (int i = 0; i < fps / 10; i++) filter.Follow(new Pose(new Vector3(.004f, 0, 1), Quaternion.Euler(0, 4, 0)), 1f / fps);
                return filter.Value;
            }
            Assert.That(Vector3.Distance(Result(30).position, Result(120).position), Is.LessThan(.00001f));
            Assert.That(Quaternion.Angle(Result(30).rotation, Result(120).rotation), Is.LessThan(.05f));
        }

        [Test]
        public void ResetSnapsToReacquiredMarkerAndInvalidSamplesDoNotPoisonPose()
        {
            var filter = new ArPoseSmoothing();
            var first = new Pose(Vector3.forward, Quaternion.identity); filter.Follow(first, .016f);
            filter.Follow(new Pose(new Vector3(float.NaN, 0, 1), Quaternion.identity), .016f);
            Assert.That(filter.Value.position, Is.EqualTo(first.position));
            filter.Reset();
            var reacquired = new Pose(new Vector3(1, 2, 3), Quaternion.Euler(20, 40, 60));
            var actual = filter.Follow(reacquired, .016f);
            Assert.That(actual.position, Is.EqualTo(reacquired.position));
            Assert.That(Quaternion.Angle(actual.rotation, reacquired.rotation), Is.LessThan(.01f));
        }

        [Test]
        public void MetricContentFiltersRawParentPreservesScaleAndFreezesWhenLost()
        {
            var camera = new GameObject("Test view"); var raw = new GameObject("Raw marker");
            raw.transform.localScale = Vector3.one * .08f;
            var metric = ArMarkerSpace.CreateMetricRoot(raw.transform, .08f);
            try
            {
                var smoother = metric.gameObject.AddComponent<ArAnchorStabilizer>(); smoother.Bind(raw.transform, camera.transform);
                raw.transform.position = new Vector3(0, 0, .5f); smoother.SetTracked(true); smoother.Step(.016f);
                raw.transform.position += Vector3.right * .004f; smoother.Step(.016f);
                Assert.That(metric.position.x, Is.GreaterThan(0).And.LessThan(raw.transform.position.x));
                Assert.That(Vector3.Distance(metric.lossyScale, Vector3.one), Is.LessThan(.00001f));
                var frozen = metric.position; smoother.SetTracked(false);
                raw.transform.SetPositionAndRotation(new Vector3(5, 4, 3), Quaternion.Euler(30, 40, 50)); smoother.Step(.016f);
                Assert.That(Vector3.Distance(metric.position, frozen), Is.LessThan(.00001f));
                Assert.That(raw.transform.position, Is.EqualTo(new Vector3(5, 4, 3)), "Raw SDK pose must not be changed.");
                camera.transform.SetPositionAndRotation(Vector3.up, Quaternion.Euler(0, 20, 0)); smoother.Step(.016f);
                Assert.That(Vector3.Distance(camera.transform.InverseTransformPoint(metric.position), frozen), Is.LessThan(.00001f));
            }
            finally { Object.DestroyImmediate(raw); Object.DestroyImmediate(camera); }
        }
    }
}
