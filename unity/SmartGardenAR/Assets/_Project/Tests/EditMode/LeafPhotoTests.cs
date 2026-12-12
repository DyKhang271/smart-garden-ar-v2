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
        [TestCase("10_tomato_spider_mites.jpg")]
        [TestCase("00_tomato_bacterial_spot.jpg")]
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
            string path = ProjectFile("unity/evidence/phase09/phone/raw/leaf-user-21oct.jpg");
            if (!File.Exists(path)) Assert.Ignore("Optional private phone capture unavailable: " + path);
            var source = Read(path);
            try { Assert.That(LeafPhotoExtractor.TryExtract(source, out var cutout, out _), Is.False); Assert.That(cutout, Is.Null); }
            finally { UnityEngine.Object.DestroyImmediate(source); }
        }
        [Test]
        public void ClippedLeafOnClutteredScreenIsRejected()
        {
            var source = new Texture2D(256, 256, TextureFormat.RGB24, false);
            try
            {
                var pixels = new Color32[256 * 256];
                for (int y = 0; y < 256; y++)
                for (int x = 0; x < 256; x++)
                {
                    // A window title bar, alternating desktop tiles and a leaf cut off at the left.
                    bool leaf = Mathf.Pow((x - 28) / 108f, 2) + Mathf.Pow((y - 112) / 77f, 2) < 1;
                    pixels[y * 256 + x] = leaf ? new Color32(55, 132, 36, 255)
                        : y >= 230 ? new Color32(37, 41, 49, 255)
                        : (x / 31 + y / 43) % 2 == 0 ? new Color32(206, 217, 233, 255)
                        : new Color32(163, 174, 191, 255);
                }
                source.SetPixels32(pixels);
                source.Apply();
                Assert.That(LeafPhotoExtractor.TryExtract(source, out var cutout, out _), Is.False);
                Assert.That(cutout, Is.Null);
            }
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
        public void BusyBackgroundKeepsLeafAndLesionWithoutOutline()
        {
            var source = new Texture2D(256, 256, TextureFormat.RGB24, false);
            var pixels = new Color32[256 * 256];
            var leaf = new Color32(60, 135, 42, 255);
            var lesion = new Color32(117, 65, 26, 255);
            var paper = new Color32(245, 210, 175, 255);
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                bool inside = Mathf.Abs(x - 128) / 71f + Mathf.Abs(y - 128) / 106f < 1;
                bool spot = x >= 107 && x < 120 && y >= 112 && y < 148;
                bool hole = x >= 138 && x < 156 && y >= 118 && y < 136;
                pixels[y * 256 + x] = hole ? paper : spot ? lesion : inside ? leaf :
                    (x / 12 + y / 12) % 2 == 0 ? paper : new Color32(31, 49, 80, 255);
            }
            source.SetPixels32(pixels);
            source.Apply();
            Texture2D cutout = null;
            try
            {
                Assert.That(LeafPhotoExtractor.TryExtract(source, out cutout, out var message), Is.True, message);
                var visible = cutout.GetPixels32().Where(c => c.a == 255).ToArray();
                Assert.That(visible.Count(c => c.Equals(leaf)), Is.EqualTo(pixels.Count(c => c.Equals(leaf))));
                Assert.That(visible.Count(c => c.Equals(lesion)), Is.EqualTo(13 * 36));
                Assert.That(visible.All(c => c.Equals(leaf) || c.Equals(lesion)), Is.True);
            }
            finally { UnityEngine.Object.DestroyImmediate(source); if (cutout) UnityEngine.Object.DestroyImmediate(cutout); }
        }

        [TestCase(8, true)]
        [TestCase(72, false)]
        public void OnlyNarrowPetioleCanReachBottomEdge(int width, bool accepted)
        {
            var source = new Texture2D(256, 256, TextureFormat.RGB24, false);
            var pixels = new Color32[256 * 256];
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                bool blade = Mathf.Pow((x - 128) / 68f, 2) + Mathf.Pow((y - 136) / 97f, 2) < 1;
                bool baseOfLeaf = y < 64 && x >= 128 - width / 2 && x < 128 + width / 2;
                pixels[y * 256 + x] = blade || baseOfLeaf ? new Color32(58, 125, 35, 255) : new Color32(230, 230, 230, 255);
            }
            source.SetPixels32(pixels);
            source.Apply();
            Texture2D cutout = null;
            try
            {
                Assert.That(LeafPhotoExtractor.TryExtract(source, out cutout, out _), Is.EqualTo(accepted));
                if (accepted) Assert.That(cutout.GetPixel(cutout.width / 2, 3).a, Is.EqualTo(1f));
            }
            finally { UnityEngine.Object.DestroyImmediate(source); if (cutout) UnityEngine.Object.DestroyImmediate(cutout); }
        }

        [TestCase("sideways")]
        [TestCase("blue-object")]
        [TestCase("clipped")]
        [TestCase("two")]
        [TestCase("background")]
        public void AutoExtractionRequiresOneCompleteLeaf(string scene)
        {
            var source = new Texture2D(256, 256, TextureFormat.RGB24, false);
            var pixels = new Color32[256 * 256];
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                float dx = scene == "two" ? Mathf.Abs(x - 128) - 62 : x - (scene == "clipped" ? 50 : 128);
                bool inside = scene != "background" && Mathf.Pow(dx / (scene == "two" ? 48 : 100f), 2)
                    + Mathf.Pow((y - 128) / 56f, 2) < 1;
                if (scene == "blue-object")
                    pixels[y * 256 + x] = inside ? new Color32(40, 70, 210, 255) : new Color32(230, 230, 230, 255);
                else pixels[y * 256 + x] = inside ? new Color32(56, 125, 42, 255) :
                    x % 25 < 12 ? new Color32(222, 214, 215, 255) : new Color32(36, 40, 70, 255);
            }
            source.SetPixels32(pixels);
            source.Apply();
            Texture2D cutout = null;
            try
            {
                Assert.That(LeafPhotoExtractor.TryExtract(source, out cutout, out _), Is.EqualTo(scene == "sideways"));
                if (scene == "sideways") Assert.That(cutout.height, Is.GreaterThan(cutout.width));
                else Assert.That(cutout, Is.Null);
            }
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
