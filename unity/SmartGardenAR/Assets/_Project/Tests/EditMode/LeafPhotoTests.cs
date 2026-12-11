using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SmartGarden.Twin;
using UnityEngine;

namespace SmartGarden.Tests
{
    public class LeafPhotoTests
    {
        static string ProjectFile(string name) => Path.GetFullPath(Path.Combine(
            Environment.GetEnvironmentVariable("SG_TEST_PROJECT_ROOT") ?? Path.Combine(Application.dataPath, "../../.."), name));
        static string Sample(string name) => ProjectFile("ml/artifacts/release/samples/" + name);
        static Texture2D Read(string path) { var t = new Texture2D(2, 2); Assert.That(t.LoadImage(File.ReadAllBytes(path)), Is.True); return t; }
        [TestCase("18_tomato_healthy.jpg")]
        [TestCase("08_tomato_septoria_leaf_spot.jpg")]
        public void RealPhotographsKeepOriginalColorsAndTransparentOutline(string name)
        {
            var source = Read(Sample(name)); Texture2D cutout = null;
            try
            {
                Assert.That(LeafPhotoExtractor.TryExtract(source, out cutout, out string message), Is.True, message);
                var pixels = cutout.GetPixels32();
                Assert.That(pixels.Count(c => c.a == 0), Is.GreaterThan(pixels.Length / 10));
                Assert.That(pixels.Count(c => c.a == 255), Is.GreaterThan(pixels.Length / 4));
                var originals = source.GetPixels32();
                foreach (var pixel in pixels.Where(c => c.a == 255).Where((c, i) => i % 31 == 0))
                    Assert.That(originals.Any(c => c.r == pixel.r && c.g == pixel.g && c.b == pixel.b), Is.True, "No recoloring or disease removal");
            }
            finally { UnityEngine.Object.DestroyImmediate(source); if (cutout) UnityEngine.Object.DestroyImmediate(cutout); }
        }
        [Test]
        public void HistoricalClutteredScreenPhotographIsRejected()
        {
            var source = Read(ProjectFile("unity/evidence/phase09/phone/raw/leaf-user-21oct.jpg"));
            try { Assert.That(LeafPhotoExtractor.TryExtract(source, out var cutout, out _), Is.False); Assert.That(cutout, Is.Null); }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }
        [Test]
        public void BlankBackgroundAndClippedObjectsAreRejected()
        {
            var t = new Texture2D(256, 256); var pixels = Enumerable.Repeat(new Color32(230, 230, 230, 255), 256 * 256).ToArray();
            t.SetPixels32(pixels); t.Apply();
            try
            {
                Assert.That(LeafPhotoExtractor.TryExtract(t, out _, out _), Is.False);
                for (int y = 0; y < 220; y++) for (int x = 80; x < 180; x++) pixels[y * 256 + x] = new Color32(80, 40, 20, 255);
                t.SetPixels32(pixels); t.Apply(); Assert.That(LeafPhotoExtractor.TryExtract(t, out _, out _), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(t); }
        }
        [Test]
        public void BrownLeafShapeDoesNotRequireGreenPixels()
        {
            var source = new Texture2D(256, 256); var pixels = Enumerable.Repeat(new Color32(230, 230, 230, 255), 256 * 256).ToArray();
            for (int y = 24; y < 232; y++) for (int x = 60; x < 196; x++)
                if (Mathf.Pow((x - 128) / 62f, 2) + Mathf.Pow((y - 128) / 100f, 2) < 1) pixels[y * 256 + x] = new Color32(112, 66, 27, 255);
            source.SetPixels32(pixels); source.Apply(); Texture2D cutout = null;
            try { Assert.That(LeafPhotoExtractor.TryExtract(source, out cutout, out var message), Is.True, message); Assert.That(cutout.GetPixels32().Any(c => c.a == 255 && c.r > c.g), Is.True); }
            finally { UnityEngine.Object.DestroyImmediate(source); if (cutout) UnityEngine.Object.DestroyImmediate(cutout); }
        }
        [Test]
        public void CurvedMeshHasDepthAndPhotoCoordinates()
        {
            var mesh = LeafPhotoAppearance.CreateMesh(.55f);
            try { Assert.That(mesh.bounds.size.z, Is.GreaterThan(.1f)); Assert.That(mesh.vertexCount, Is.EqualTo(91)); Assert.That(mesh.uv.Min(p => p.y), Is.EqualTo(0)); Assert.That(mesh.uv.Max(p => p.y), Is.EqualTo(1)); }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }
        [Test]
        public void FittedLeafEdgesIgnoreRgbFromTransparentBackground()
        {
            var fit = typeof(LeafPhotoAppearance).Assembly.GetType("SmartGarden.Twin.LeafPhotoFit");
            var sample = fit.GetMethod("Bilinear", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var leaf = new Color32(40, 150, 70, 255);
            var pixels = new[] { leaf, new Color32(255, 0, 255, 0), leaf, new Color32(250, 250, 250, 0) };
            var boundary = (Color32)sample.Invoke(null, new object[] { pixels, 2, 2, .5f, .5f });
            Assert.That(boundary, Is.EqualTo(new Color32(40, 150, 70, 128)));
            var hole = (Color32)sample.Invoke(null, new object[] { pixels, 2, 2, 1f, .5f });
            Assert.That(hole.a, Is.Zero);
        }
        [TestCase("../plant-01")][TestCase("plant-01/other")][TestCase("plant-0")][TestCase("plant-01\n")]
        public void LocalStoreRejectsPathTraversal(string id) => Assert.Throws<ArgumentException>(() => LeafPhotoStore.Has(id));
    }
}
