using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SmartGarden.Twin;
using SmartGarden.UI;
using UnityEngine;

namespace SmartGarden.Tests
{
    public class FruitPhotoTests
    {
        const string Id = "plant-96";
        Texture2D image;
        [SetUp] public void Setup() { image = new Texture2D(256, 256, TextureFormat.RGB24, false); image.SetPixels(Enumerable.Repeat(Color.gray, 256 * 256).ToArray()); image.Apply(); }
        [TearDown] public void Cleanup() { UnityEngine.Object.DestroyImmediate(image); FruitPhotoStore.Delete(Id); if (Directory.Exists(FruitPhotoStore.PathFor(Id) + ".tmp")) Directory.Delete(FruitPhotoStore.PathFor(Id) + ".tmp"); }
        FruitPhotoSnapshot Snapshot() => new FruitPhotoSnapshot { plantId = Id, capturedUtc = DateTime.UtcNow.ToString("o"), png = Convert.ToBase64String(image.EncodeToPNG()) };
        [Test] public void LetterboxPreservesAspectRgbAndTopDownOrientation()
        {
            image.Reinitialize(16, 32); var colors = new Color[16 * 32];
            for (int y = 0; y < 32; y++) for (int x = 0; x < 16; x++) colors[y * 16 + x] = y < 16 ? Color.blue : Color.red;
            image.SetPixels(colors); image.Apply(); var input = FruitPhotoDetector.Prepare(image); const int plane = 640 * 640;
            Assert.That(input[100 * 640 + 320], Is.EqualTo(1).Within(.001f)); Assert.That(input[plane * 2 + 540 * 640 + 320], Is.EqualTo(1).Within(.001f));
            Assert.That(input[100 * 640 + 20], Is.EqualTo(114f / 255).Within(.001f));
        }
        [Test] public void ClassAgnosticNmsKeepsOneFruitForCompetingRipenessLabels()
        {
            var output = new float[10 * FruitPhotoDetector.Predictions];
            void Box(int i, int category, float score, float x, float y)
            {
                int n = FruitPhotoDetector.Predictions; output[i] = x; output[n + i] = y; output[2 * n + i] = 100; output[3 * n + i] = 100; output[(4 + category) * n + i] = score;
            }
            Box(0, 0, .9f, 200, 200); Box(1, 1, .8f, 201, 201); Box(2, 5, .95f, 450, 450);
            var marks = FruitPhotoDetector.DecodeLaboro(output, 640, 640); Assert.That(marks.Count, Is.EqualTo(2)); Assert.That(marks.Select(m => m.color).OrderBy(c => c), Is.EqualTo(new[] { 0, 2 }));
            Assert.That(marks.Single(m => m.color == 2).small, Is.True); Assert.That(marks.Single(m => m.color == 0).y, Is.EqualTo(1 - 200f / 640).Within(.001f));
        }
        [Test] public void EmptyDetectorOutputIsMeasuredZeroSuggestionWithoutInventingObjects() => Assert.That(FruitPhotoDetector.DecodeLaboro(new float[10 * FruitPhotoDetector.Predictions], 512, 512), Is.Empty);
        [Test] public void PaddingCandidateCannotHideFruitAndVisibleEdgeBoxesMerge()
        {
            var raw = new float[10 * FruitPhotoDetector.Predictions];
            int n = FruitPhotoDetector.Predictions;
            // For a 320 by 640 image, content starts at x=160.
            void Box(int index, float left, float right, float score)
            {
                raw[index] = (left + right) * .5f;
                raw[n + index] = 320;
                raw[2 * n + index] = right - left;
                raw[3 * n + index] = 120;
                raw[4 * n + index] = score;
            }
            Box(0, 0, 290, .99f);   // Center at 145, entirely unsuitable as an anchor.
            Box(1, 155, 295, .89f);
            Box(2, 160, 294, .81f); // Same visible fruit.
            var marks = FruitPhotoDetector.DecodeLaboro(raw, 320, 640);
            Assert.That(marks.Count, Is.EqualTo(1));
            Assert.That(marks[0].confidence, Is.EqualTo(.89f));
            Assert.That(marks[0].x, Is.EqualTo(135f / 640).Within(.0001f));

            Array.Clear(raw, 0, raw.Length);
            Box(0, -400, 210, .93f);
            Box(1, 0, 210, .74f);
            Assert.That(FruitPhotoDetector.DecodeLaboro(raw, 640, 640).Count, Is.EqualTo(1),
                "Off-image box area must not make two identical visible boxes look distinct.");
        }
        [Test] public void TomatoTreeUsesCalibratedThresholdAndEstimatesGreenFromPixels()
        {
            image.SetPixels(Enumerable.Repeat(Color.green, image.width * image.height).ToArray());
            image.Apply();
            int n = FruitPhotoDetector.Predictions;
            var output = new float[5 * n];
            for (int i = 0; i < 3; i++)
            {
                output[i] = i == 2 ? 500 : 200 + i;
                output[n + i] = 200;
                output[2 * n + i] = output[3 * n + i] = 100;
            }
            output[4 * n] = .9f;
            output[4 * n + 1] = .8f;
            output[4 * n + 2] = FruitPhotoDetector.ScoreThreshold;
            var mark = FruitPhotoDetector.DecodeTomatoTree(output, image.width, image.height, FruitPhotoDetector.Prepare(image)).Single();
            Assert.That(mark.color, Is.EqualTo(2));
            Assert.That(mark.small, Is.True);
            Assert.That(mark.modelClass, Is.Zero);
        }

        [Test] public void MeasuredZeroSurvivesReloadAndDeleteRestoresUnknown()
        {
            FruitPhotoStore.Delete(Id); Assert.That(FruitPhotoStore.Load(Id), Is.Null);
            FruitPhotoStore.Save(Snapshot()); Assert.That(FruitPhotoStore.Load(Id).marks.Count, Is.Zero);
            FruitPhotoStore.Delete(Id); Assert.That(FruitPhotoStore.Load(Id), Is.Null);
        }
        [Test] public void SaveFailurePreservesImageAndCountTogether()
        {
            var snapshot = Snapshot(); snapshot.marks.Add(new FruitMark { x = .5f, y = .4f, radius = .05f, color = 1 }); FruitPhotoStore.Save(snapshot);
            var path = FruitPhotoStore.PathFor(Id); var before = File.ReadAllBytes(path); Directory.CreateDirectory(path + ".tmp");
            snapshot.marks.Clear(); Assert.Throws<UnauthorizedAccessException>(() => FruitPhotoStore.Save(snapshot)); Assert.That(File.ReadAllBytes(path), Is.EqualTo(before));
        }
        [Test] public void InvalidMarkersPathAndOversizedCountsAreRejectedWithoutReplacingPriorRecord()
        {
            Assert.Throws<ArgumentException>(() => FruitPhotoStore.PathFor("../../plant-96"));
            var snapshot = Snapshot(); FruitPhotoStore.Save(snapshot);
            snapshot.marks.Add(new FruitMark { x = float.NaN, y = .5f, radius = .03f }); Assert.Throws<IOException>(() => FruitPhotoStore.Save(snapshot));
            snapshot.marks = Enumerable.Range(0, FruitPhotoStore.MaxMarks + 1).Select(i => new FruitMark { x = .4f, y = .5f, radius = .03f }).ToList();
            Assert.Throws<IOException>(() => FruitPhotoStore.Save(snapshot)); Assert.That(FruitPhotoStore.Load(Id).marks, Is.Empty);
        }
        [Test] public void AspectPreservingArFitUsesWidthAndHeightAtNearAndFarDistances()
        {
            var go = new GameObject("AR fit camera", typeof(Camera));
            try
            {
                var camera = go.GetComponent<Camera>(); camera.fieldOfView = 60; camera.aspect = 1080f / 1920;
                foreach (float distance in new[] { .3f, .5f, .8f })
                {
                    float scale = ArTwinPresentation.ViewScale(camera, Vector3.forward * distance);
                    float height = 2 * distance * Mathf.Tan(30 * Mathf.Deg2Rad), width = height * camera.aspect;
                    Assert.That(.852f * scale, Is.LessThanOrEqualTo(height * .801f)); Assert.That(.37f * scale, Is.LessThanOrEqualTo(width * .921f));
                    Assert.That(ArTwinPresentation.Height, Is.EqualTo(.16f), "The control panel is enlarged; the default tree remains modest");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }
        [Test] public void BundledDetectorRetainsPinnedProvenanceAndFullLicenseNotices()
        {
            var provenance = Resources.Load<TextAsset>("FruitDetector/provenance"); Assert.That(provenance, Is.Not.Null);
            Assert.That(provenance.text, Does.Contain("0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a"));
            var notice = Resources.Load<TextAsset>("FruitDetector/NOTICE"); Assert.That(notice.text, Does.Contain("AGPL-3.0").And.Contain("GPLv3").And.Contain("CC BY-NC-SA 4.0"));
            foreach (string license in new[] { "AGPL-3.0", "GPL-3.0", "CC-BY-NC-SA-4.0" }) Assert.That(Resources.Load<TextAsset>("FruitDetector/" + license).text.Length, Is.GreaterThan(15000));
        }
    }
}
