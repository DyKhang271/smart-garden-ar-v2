using NUnit.Framework;
using SmartGarden.UI;
using UnityEngine;

namespace SmartGarden.Tests
{
    public sealed class ArCaptureCropTests
    {
        [Test]
        public void TryClamp_KeepsAnInteriorSquare()
        {
            var input = new Rect(100, 300, 512, 512);
            Assert.That(ArCaptureCrop.TryClamp(input, 1280, 2800, out var actual), Is.True);
            Assert.That(actual, Is.EqualTo(input));
        }

        [Test]
        public void TryClamp_ClipsEveryEdgeToTheScreen()
        {
            Assert.That(ArCaptureCrop.TryClamp(new Rect(-12, 2700, 80, 160), 1280, 2800, out var actual), Is.True);
            Assert.That(actual, Is.EqualTo(new Rect(0, 2700, 68, 100)));
        }

        [Test]
        public void TryClamp_RejectsAnEmptyIntersection()
        {
            Assert.That(ArCaptureCrop.TryClamp(new Rect(-50, 0, 20, 20), 1280, 2800, out _), Is.False);
        }

        [Test]
        public void TryFitSquare_UsesTheGuideCenterAndReturnsTheRequestedPixelSize()
        {
            Assert.That(ArCaptureCrop.TryFitSquare(new Rect(100, 300, 620, 620), 512, 1280, 2800, out var crop), Is.True);
            Assert.That(crop, Is.EqualTo(new Rect(154, 354, 512, 512)));
        }

        [Test]
        public void TryFitSquare_RejectsScreensSmallerThanTheOutputBuffer()
        {
            Assert.That(ArCaptureCrop.TryFitSquare(new Rect(0, 0, 620, 620), 512, 480, 800, out _), Is.False);
        }
    }
}
