using System;
using NUnit.Framework;
using SmartGarden.Twin;

namespace SmartGarden.Tests
{
    public class JpegPixelLayoutTests
    {
        static byte[] Header(byte orientation, bool little)
        {
            byte[] jpeg = {
                0xff, 0xd8, 0xff, 0xe0, 0, 2,
                0xff, 0xe1, 0, 34, 69, 120, 105, 102, 0, 0,
                77, 77, 0, 42, 0, 0, 0, 8, 0, 1,
                1, 18, 0, 3, 0, 0, 0, 1, 0, orientation, 0, 0,
                0, 0, 0, 0, 0xff, 0xda
            };
            if (little)
            {
                jpeg[16] = jpeg[17] = 73;
                foreach (int start in new[] {18, 24, 26, 28, 34}) Array.Reverse(jpeg, start, 2);
                Array.Reverse(jpeg, 20, 4);
                Array.Reverse(jpeg, 30, 4);
            }
            return jpeg;
        }

        [TestCase(1, "ABCDEF")]
        [TestCase(2, "CBAFED")]
        [TestCase(3, "FEDCBA")]
        [TestCase(4, "DEFABC")]
        [TestCase(5, "ADBECF")]
        [TestCase(6, "DAEBFC")]
        [TestCase(7, "FCEBDA")]
        [TestCase(8, "CFBEAD")]
        public void ReadsUprightPixelsForBothByteOrders(int orientation, string expected)
        {
            foreach (bool little in new[] { true, false })
            {
                var layout = new JpegPixelLayout(3, 2, Header((byte)orientation, little));
                Assert.That(layout.Width, Is.EqualTo(orientation >= 5 ? 2 : 3));
                Assert.That(layout.Height, Is.EqualTo(orientation >= 5 ? 3 : 2));
                for (int i = 0; i < 6; i++)
                    Assert.That("DEFABC"[layout.Index(i % layout.Width, i / layout.Width)], Is.EqualTo(expected[i]));
            }
        }

        [Test]
        public void InvalidOffsetsAndTruncatedExifKeepNormalOrientation()
        {
            var header = Header(6, false);
            for (int n = 0; n < header.Length - 2; n++)
                Assert.That(new JpegPixelLayout(3, 2, header.AsSpan(0, n)).Index(0, 0), Is.EqualTo(3));
            foreach (int index in new[] { 8, 20, 24, 30, 35 })
            {
                var damaged = Header(6, false);
                damaged[index] = 255;
                Assert.That(new JpegPixelLayout(3, 2, damaged).Index(0, 0), Is.EqualTo(3));
            }
        }
    }
}
