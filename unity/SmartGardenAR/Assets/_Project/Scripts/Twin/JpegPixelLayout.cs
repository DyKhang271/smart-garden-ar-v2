using System;
using System.Buffers.Binary;

namespace SmartGarden.Twin
{
    // Map an upright, top-down JPEG to Unity's bottom-up GetPixels32 buffer.
    // Strides avoid a second full-resolution texture or a copy of the camera pixels.
    public readonly struct JpegPixelLayout
    {
        public readonly int Width, Height;
        readonly int origin, right, down;

        public JpegPixelLayout(int width, int height, ReadOnlySpan<byte> jpeg)
        {
            int orientation = ReadOrientation(jpeg);
            Width = orientation >= 5 ? height : width;
            Height = orientation >= 5 ? width : height;
            int last = width * height - 1;
            int top = width * (height - 1);
            (origin, right, down) = orientation switch
            {
                2 => (last, -1, -width),
                3 => (width - 1, -1, width),
                4 => (0, 1, width),
                5 => (top, -width, 1),
                6 => (0, width, 1),
                7 => (width - 1, width, -1),
                8 => (last, -width, -1),
                _ => (top, 1, -width)
            };
        }

        public int Index(int x, int y) => origin + x * right + y * down;

        // Read only APP1/Exif IFD0. Ignore absent or broken metadata and leave pixels upright.
        static int ReadOrientation(ReadOnlySpan<byte> jpg)
        {
            if (jpg.Length < 2 || jpg[0] != 0xff || jpg[1] != 0xd8) return 1;
            int p = 2;
            while (p < jpg.Length && jpg[p] == 0xff)
            {
                while (p < jpg.Length && jpg[p] == 0xff) p++;
                if (p == jpg.Length) break;
                int marker = jpg[p++];
                if (marker == 0xda || marker == 0xd9) break; // Start of scan or end of image.
                if (marker == 1 || (marker >= 0xd0 && marker <= 0xd7)) continue;
                if (jpg.Length - p < 2) break;
                int length = BinaryPrimitives.ReadUInt16BigEndian(jpg.Slice(p));
                if (length < 2 || length > jpg.Length - p) break;
                if (marker == 0xe1 && length >= 16 &&
                    BinaryPrimitives.ReadUInt32BigEndian(jpg.Slice(p + 2)) == 0x45786966 &&
                    jpg[p + 6] == 0 && jpg[p + 7] == 0)
                    return TiffOrientation(jpg.Slice(p + 8, length - 8));
                p += length;
            }
            return 1;
        }

        static int TiffOrientation(ReadOnlySpan<byte> tiff)
        {
            bool little = tiff[0] == 'I' && tiff[1] == 'I';
            if (!little && !(tiff[0] == 'M' && tiff[1] == 'M')) return 1;
            ushort Short(ReadOnlySpan<byte> s) => little
                ? BinaryPrimitives.ReadUInt16LittleEndian(s) : BinaryPrimitives.ReadUInt16BigEndian(s);
            uint Long(ReadOnlySpan<byte> s) => little
                ? BinaryPrimitives.ReadUInt32LittleEndian(s) : BinaryPrimitives.ReadUInt32BigEndian(s);
            if (Short(tiff.Slice(2)) != 42) return 1;
            uint offset = Long(tiff.Slice(4));
            if (offset < 8 || offset > tiff.Length - 2) return 1;
            var directory = tiff.Slice((int)offset);
            int count = Short(directory);
            if (count > (directory.Length - 2) / 12) return 1;
            for (int i = 0; i < count; i++)
            {
                var entry = directory.Slice(2 + i * 12, 12);
                if (Short(entry) != 0x0112 || Short(entry.Slice(2)) != 3 || Long(entry.Slice(4)) != 1)
                    continue;
                int value = Short(entry.Slice(8));
                return value >= 1 && value <= 8 ? value : 1;
            }
            return 1;
        }
    }
}
