using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using UnityEngine;

namespace SmartGarden.Data
{
    internal static class MarkerPdf
    {
        const double PointsPerMm = 72.0 / 25.4;
        const double PageWidth = 210 * PointsPerMm, PageHeight = 297 * PointsPerMm;
        const double TargetSize = 80 * PointsPerMm, TargetLeft = (PageWidth - TargetSize) / 2, TargetBottom = 345;
        const string Heading = "Tên cây: ", MarkerLabel = "Mã chậu: ";
        const string Print = "In ở 100% (kích thước thực) · 8 × 8 cm";
        const string Cut = "Cắt theo dấu góc, dán phẳng.";
        internal const string UnsupportedNameMessage = "PDF chưa hỗ trợ một ký tự trong tên cây. Bạn vẫn có thể lưu PNG.";

        internal sealed class UnsupportedCharacterException : IOException
        {
            public UnsupportedCharacterException(string code) : base("Marker print font cannot display character U+" + code) { }
        }

        public static byte[] Create(byte[] png, string plantName, string markerId, bool mock)
        {
            var texture = MarkerPng.Decode(png);
            try { return Create(texture, plantName, markerId, mock); }
            finally { if (texture) UnityEngine.Object.Destroy(texture); }
        }

        public static byte[] Create(Texture2D marker, string plantName, string markerId, bool mock)
        {
            if (!marker || marker.width != marker.height || string.IsNullOrWhiteSpace(plantName) || string.IsNullOrWhiteSpace(markerId))
                throw new InvalidDataException("Incomplete marker print document");
            var resource = Resources.Load<TextAsset>("Markers/NotoSansPrint");
            if (!resource) throw new InvalidDataException("Marker print font is missing");
            var fontBytes = resource.bytes;
            var font = new PrintFont(fontBytes);
            string heading = Heading + plantName;
            var page = new StringBuilder();

            double y = 754;
            foreach (var line in font.Wrap(heading, 19, PageWidth - 100))
            {
                DrawText(page, line, 19, y);
                y -= 26;
            }
            DrawText(page, font.Line(MarkerLabel + markerId, 15), 15, y - 4);
            DrawText(page, font.Line(mock ? "Dữ liệu mẫu" : "Vườn kết nối", 12), 12, y - 25);

            page.Append(FormattableString.Invariant($"q {TargetSize:F8} 0 0 {TargetSize:F8} {TargetLeft:F8} {TargetBottom:F8} cm /Target Do Q\nq 0 G 0.5 w\n"));
            foreach (int dx in new[] { -1, 1 })
            foreach (int dy in new[] { -1, 1 })
            {
                double x = TargetLeft + (dx == 1 ? TargetSize : 0), by = TargetBottom + (dy == 1 ? TargetSize : 0);
                page.Append(FormattableString.Invariant($"{x + dx * 3:F8} {by:F8} m {x + dx * 11:F8} {by:F8} l S\n"));
                page.Append(FormattableString.Invariant($"{x:F8} {by + dy * 3:F8} m {x:F8} {by + dy * 11:F8} l S\n"));
            }
            page.Append("Q\n");
            DrawText(page, font.Line(Print, 13), 13, TargetBottom - 44);
            DrawText(page, font.Line(Cut, 12), 12, TargetBottom - 64);

            return Document(
                Ascii("<< /Type /Catalog /Pages 2 0 R /ViewerPreferences << /PrintScaling /None >> >>"),
                Ascii("<< /Type /Pages /Kids [3 0 R] /Count 1 >>"),
                Ascii(FormattableString.Invariant($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageWidth:F8} {PageHeight:F8}] ") +
                    "/Resources << /XObject << /Target 4 0 R >> /Font << /F1 6 0 R >> >> /Contents 5 0 R >>"),
                Stream(Deflate(TopDownRgb(marker)), FormattableString.Invariant($"/Type /XObject /Subtype /Image /Width {marker.width} /Height {marker.height} ") +
                    "/ColorSpace /DeviceRGB /BitsPerComponent 8 /Interpolate false /Filter /FlateDecode"),
                Stream(Ascii(page.ToString())),
                Ascii("<< /Type /Font /Subtype /Type0 /BaseFont /NotoSans-Regular /Encoding /Identity-H /DescendantFonts [7 0 R] /ToUnicode 10 0 R >>"),
                Ascii("<< /Type /Font /Subtype /CIDFontType2 /BaseFont /NotoSans-Regular /CIDSystemInfo << /Registry (Adobe) /Ordering (Identity) /Supplement 0 >> " +
                    "/FontDescriptor 8 0 R /CIDToGIDMap 11 0 R /W [1 [" + font.Widths + "]] >>"),
                Ascii("<< /Type /FontDescriptor /FontName /NotoSans-Regular /Flags 32 /ItalicAngle 0 /StemV 80 " + font.Metrics + " /FontFile2 9 0 R >>"),
                Stream(Deflate(fontBytes), "/Filter /FlateDecode /Length1 " + fontBytes.Length.ToString(CultureInfo.InvariantCulture)),
                Stream(Ascii(font.ToUnicode())),
                Stream(font.CidMap()));
        }

        static void DrawText(StringBuilder page, (string Codes, double Width) line, int size, double y)
        {
            double x = (PageWidth - line.Width) / 2;
            page.Append(FormattableString.Invariant($"BT /F1 {size} Tf 1 0 0 1 {x:F5} {y:F5} Tm <{line.Codes}> Tj ET\n"));
        }

        static byte[] TopDownRgb(Texture2D texture)
        {
            var pixels = texture.GetPixels32();
            int width = texture.width;
            var bytes = new byte[pixels.Length * 3];
            int i = 0;
            // Unity stores rows bottom-up. Preserve every RGB pixel including the printed border.
            for (int y = texture.height - 1; y >= 0; --y)
                for (int x = 0; x < width; ++x)
                {
                    var pixel = pixels[y * width + x];
                    bytes[i++] = pixel.r;
                    bytes[i++] = pixel.g;
                    bytes[i++] = pixel.b;
                }
            return bytes;
        }

        static byte[] Deflate(byte[] bytes)
        {
            using var output = new MemoryStream();
            output.WriteByte(0x78);
            output.WriteByte(0x9c);
            using (var stream = new DeflateStream(output, System.IO.Compression.CompressionLevel.Optimal, true)) stream.Write(bytes, 0, bytes.Length);
            // PDF FlateDecode expects RFC 1950 framing around the raw DeflateStream.
            uint a = 1, b = 0;
            foreach (byte value in bytes) { a = (a + value) % 65521; b = (b + a) % 65521; }
            foreach (uint value in new[] { b >> 8, b, a >> 8, a }) output.WriteByte((byte)value);
            return output.ToArray();
        }

        static byte[] Ascii(string value) => Encoding.ASCII.GetBytes(value);
        static string Hex(int value) => value.ToString("X4", CultureInfo.InvariantCulture);
        static string UnicodeHex(string value) => BitConverter.ToString(Encoding.BigEndianUnicode.GetBytes(value)).Replace("-", "");
        static void Write(MemoryStream output, byte[] bytes) => output.Write(bytes, 0, bytes.Length);

        static byte[] Stream(byte[] data, string attributes = "")
        {
            using var output = new MemoryStream();
            Write(output, Ascii(FormattableString.Invariant($"<< {attributes} /Length {data.Length} >>\nstream\n")));
            Write(output, data);
            Write(output, Ascii("\nendstream"));
            return output.ToArray();
        }

        static byte[] Document(params byte[][] objects)
        {
            using var output = new MemoryStream();
            Write(output, Ascii("%PDF-1.7\n%"));
            Write(output, new byte[] { 0xe2, 0xe3, 0xcf, 0xd3, 10 });
            var offsets = new StringBuilder("0000000000 65535 f \n");
            for (int i = 0; i < objects.Length; ++i)
            {
                offsets.Append(FormattableString.Invariant($"{output.Position:0000000000} 00000 n \n"));
                Write(output, Ascii(FormattableString.Invariant($"{i + 1} 0 obj\n")));
                Write(output, objects[i]);
                Write(output, Ascii("\nendobj\n"));
            }
            long xref = output.Position;
            Write(output, Ascii(FormattableString.Invariant($"xref\n0 {objects.Length + 1}\n{offsets}trailer\n<< /Size {objects.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n")));
            return output.ToArray();
        }

        // Metrics and BMP glyph lookup for the bundled TrueType face. PDF CIDs are allocated
        // per original text element. A composed display glyph can map back to the original
        // decomposed Vietnamese letters and accents without changing the copied name.
        sealed class PrintFont
        {
            readonly byte[] bytes;
            readonly int head, hhea, hmtx, cmap, unitsPerEm;
            readonly Dictionary<string, int> cids = new Dictionary<string, int>(StringComparer.Ordinal);
            readonly List<(string Original, int Glyph, int Width)> used = new List<(string, int, int)>();

            public PrintFont(byte[] bytes)
            {
                this.bytes = bytes;
                var tables = new Dictionary<string, int>();
                for (int i = 0; i < U16(4); ++i)
                {
                    int record = 12 + 16 * i;
                    tables[Encoding.ASCII.GetString(bytes, record, 4)] = U32(record + 8);
                }
                head = tables["head"]; hhea = tables["hhea"]; hmtx = tables["hmtx"];
                unitsPerEm = U16(head + 18);
                int table = tables["cmap"];
                for (int i = 0; i < U16(table + 2); ++i)
                {
                    int record = table + 4 + 8 * i, subtable = table + U32(record + 4);
                    if ((U16(record) == 0 || (U16(record) == 3 && U16(record + 2) == 1)) && U16(subtable) == 4)
                    { cmap = subtable; break; }
                }
                if (cmap == 0) throw new InvalidDataException("Marker print font has no Unicode cmap");
            }

            int U16(int p) => (bytes[p] << 8) | bytes[p + 1];
            int U32(int p) => (U16(p) << 16) | U16(p + 2);
            int Metric(int value) => (int)Math.Round(value * 1000.0 / unitsPerEm);
            int SignedMetric(int p) => Metric((short)U16(p));
            int Glyph(char character)
            {
                int segments = U16(cmap + 6) / 2, endCodes = cmap + 14;
                int startCodes = endCodes + 2 * segments + 2, deltas = startCodes + 2 * segments, ranges = deltas + 2 * segments;
                for (int i = 0; i < segments; ++i)
                {
                    int offset = 2 * i;
                    if (character > U16(endCodes + offset)) continue;
                    int start = U16(startCodes + offset);
                    if (character < start) break;
                    int range = U16(ranges + offset), delta = U16(deltas + offset);
                    int entry = range == 0 ? character : U16(ranges + offset + range + 2 * (character - start));
                    int glyph = entry == 0 ? 0 : (entry + delta) & 0xffff;
                    if (glyph != 0) return glyph;
                    break;
                }
                throw new UnsupportedCharacterException(Hex(character));
            }

            int Register(string original, char character)
            {
                if (cids.TryGetValue(original, out int cid)) return cid;
                int glyph = Glyph(character);
                int metrics = Math.Min(glyph, U16(hhea + 34) - 1);
                used.Add((original, glyph, Metric(U16(hmtx + metrics * 4))));
                return cids[original] = used.Count;
            }

            IEnumerable<int> Codes(string value)
            {
                var elements = StringInfo.GetTextElementEnumerator(value);
                while (elements.MoveNext())
                {
                    string original = elements.GetTextElement();
                    string normalized = original.Normalize();
                    if (normalized.Length != 1) throw new UnsupportedCharacterException(Hex(original[0]));
                    yield return Register(original, normalized[0]);
                }
            }

            public string Metrics => FormattableString.Invariant($"/Ascent {SignedMetric(hhea + 4)} /Descent {SignedMetric(hhea + 6)} ") +
                FormattableString.Invariant($"/CapHeight 714 /FontBBox [{SignedMetric(head + 36)} {SignedMetric(head + 38)} {SignedMetric(head + 40)} {SignedMetric(head + 42)}]");
            public string Widths => string.Join(" ", used.Select(entry => entry.Width.ToString(CultureInfo.InvariantCulture)));

            (string Codes, double Width) Line(IEnumerable<int> codes, int size) =>
                (string.Concat(codes.Select(Hex)), codes.Sum(cid => used[cid - 1].Width) * size / 1000.0);

            public (string Codes, double Width) Line(string value, int size) => Line(Codes(value).ToArray(), size);

            public IEnumerable<(string Codes, double Width)> Wrap(string value, int size, double maxWidth)
            {
                var codes = Codes(value).ToList();
                int start = 0;
                while (start < codes.Count)
                {
                    int lastSpace = -1, end = start;
                    double width = 0;
                    while (end < codes.Count)
                    {
                        var glyph = used[codes[end] - 1];
                        width += glyph.Width * size / 1000.0;
                        if (width > maxWidth && end > start) break;
                        if (char.IsWhiteSpace(glyph.Original[0])) lastSpace = end;
                        ++end;
                    }
                    if (end < codes.Count && lastSpace >= start) end = lastSpace + 1;
                    yield return Line(codes.GetRange(start, end - start), size);
                    start = end;
                }
            }

            public byte[] CidMap()
            {
                var mapping = new byte[(used.Count + 1) * 2];
                for (int i = 0; i < used.Count; ++i)
                {
                    mapping[(i + 1) * 2] = (byte)(used[i].Glyph >> 8);
                    mapping[(i + 1) * 2 + 1] = (byte)used[i].Glyph;
                }
                return mapping;
            }

            public string ToUnicode()
            {
                var cmap = new StringBuilder("/CIDInit /ProcSet findresource begin\n12 dict begin\nbegincmap\n" +
                    "/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def\n" +
                    "/CMapName /MarkerPrintUnicode def\n/CMapType 2 def\n1 begincodespacerange\n<0000> <FFFF>\nendcodespacerange\n");
                for (int start = 0; start < used.Count; start += 100)
                {
                    int count = Math.Min(100, used.Count - start);
                    cmap.Append(count.ToString(CultureInfo.InvariantCulture)).Append(" beginbfchar\n");
                    for (int i = start; i < start + count; ++i)
                        cmap.Append('<').Append(Hex(i + 1)).Append("> <").Append(UnicodeHex(used[i].Original)).Append(">\n");
                    cmap.Append("endbfchar\n");
                }
                return cmap.Append("endcmap\nCMapName currentdict /CMap defineresource pop\nend\nend\n").ToString();
            }
        }
    }
}
