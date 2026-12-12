using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmartGarden.Twin
{
    // Local color segmentation for the 3D texture. Diagnosis always uses the untouched JPEG.
    public static class LeafPhotoExtractor
    {
        public const int MaxOutlinePoints = 48;
        const int CropPadding = 3;

        // User-drawn outline, in bottom-up normalized photo coordinates.
        public static bool TryCutOutline(Texture2D source, IReadOnlyList<Vector2> points, out Texture2D cutout)
        {
            cutout = null;
            if (!source || source.width < 128 || source.height < 128 || source.width > 1024 || source.height > 1024 ||
                points == null || points.Count < 3 || points.Count > MaxOutlinePoints) return false;

            var minimum = Vector2.one;
            var maximum = Vector2.zero;
            foreach (var point in points)
            {
                if (!(point.x >= 0 && point.x <= 1 && point.y >= 0 && point.y <= 1)) return false;
                minimum = Vector2.Min(minimum, point);
                maximum = Vector2.Max(maximum, point);
            }
            int left = Mathf.FloorToInt(minimum.x * source.width);
            int bottom = Mathf.FloorToInt(minimum.y * source.height);
            int width = Mathf.CeilToInt(maximum.x * source.width) - left;
            int height = Mathf.CeilToInt(maximum.y * source.height) - bottom;
            if (width < 16 || height < 16) return false;

            const int padding = 3;
            int outputWidth = Math.Min(1024, width + 2 * padding);
            int outputHeight = Math.Min(1024, height + 2 * padding);
            int insetX = (outputWidth - width) / 2, insetY = (outputHeight - height) / 2;
            var sourcePixels = source.GetPixels32();
            var result = new Color32[outputWidth * outputHeight];
            var intersections = new List<float>(points.Count);
            int kept = 0;
            for (int y = 0; y < height; y++)
            {
                float sampleY = (bottom + y + .5f) / source.height;
                intersections.Clear();
                for (int i = 0; i < points.Count; i++)
                {
                    var p = points[i];
                    var q = points[(i + 1) % points.Count];
                    if ((p.y > sampleY) == (q.y > sampleY)) continue;
                    intersections.Add(Mathf.LerpUnclamped(p.x, q.x, (sampleY - p.y) / (q.y - p.y)) * source.width - left);
                }
                intersections.Sort();
                for (int i = 1; i < intersections.Count; i += 2)
                {
                    int start = Mathf.Clamp(Mathf.CeilToInt(intersections[i - 1] - .5f), 0, width);
                    int end = Mathf.Clamp(Mathf.CeilToInt(intersections[i] - .5f), 0, width);
                    for (int x = start; x < end; x++)
                    {
                        var color = sourcePixels[(bottom + y) * source.width + left + x];
                        color.a = 255;
                        result[(y + insetY) * outputWidth + x + insetX] = color;
                        kept++;
                    }
                }
            }
            if (kept < Math.Max(128, source.width * source.height / 100)) return false;
            cutout = new Texture2D(outputWidth, outputHeight, TextureFormat.RGBA32, false, false)
                { name = "Photographed leaf outline", wrapMode = TextureWrapMode.Clamp };
            cutout.SetPixels32(result);
            cutout.Apply(false, false);
            return true;
        }

        public static bool TryExtract(Texture2D source, out Texture2D cutout, out string message)
        {
            cutout = null;
            message = "Đặt một lá nguyên vẹn trên nền trơn sáng, cuống hướng xuống; chụp lại.";
            if (!source || source.width < 128 || source.height < 128 || source.width > 1024 || source.height > 1024) return false;
            int w = source.width, h = source.height;
            var pixels = source.GetPixels32();
            if (TryPlainBackground(pixels, w, h, out cutout, ref message, out bool tryFoliage)) return true;
            if (!tryFoliage || !TryFoliage(pixels, w, h, out cutout)) return false;
            message = "Đã tự tách lá theo màu. Vùng gần màu nền có thể bị tách nhầm.";
            return true;
        }

        static bool TryPlainBackground(Color32[] pixels, int w, int h, out Texture2D cutout, ref string message, out bool tryFoliage)
        {
            cutout = null;
            tryFoliage = true;
            var border = new List<Color32>();
            var positions = new List<Vector2>();
            for (int y = 0; y < h; y += 3)
                for (int x = 0; x < w; x += 3)
                    if (x < w / 20 || x >= w - w / 20 || y < h / 20 || y >= h - h / 20)
                    { border.Add(pixels[y * w + x]); positions.Add(new Vector2((float)x / w, (float)y / h)); }
            // Fit a smooth RGB background plane to tolerate ordinary lighting gradients.
            Vector3 mean = Vector3.zero; Vector2 center = Vector2.zero;
            Vector3 RGB(Color32 c) => new Vector3(c.r, c.g, c.b);
            for (int i = 0; i < border.Count; i++) { mean += RGB(border[i]); center += positions[i]; }
            mean /= border.Count; center /= border.Count;
            float xx = 0, yy = 0, xy = 0; Vector3 rx = Vector3.zero, ry = Vector3.zero;
            for (int i = 0; i < border.Count; i++)
            { var p = positions[i] - center; xx += p.x * p.x; yy += p.y * p.y; xy += p.x * p.y; rx += p.x * (RGB(border[i]) - mean); ry += p.y * (RGB(border[i]) - mean); }
            float determinant = xx * yy - xy * xy;
            var slopeX = (rx * yy - ry * xy) / determinant; var slopeY = (ry * xx - rx * xy) / determinant;
            Vector3 Background(Vector2 p) => mean + slopeX * (p.x - center.x) + slopeY * (p.y - center.y);
            int clean = 0; for (int i = 0; i < border.Count; i++) if ((RGB(border[i]) - Background(positions[i])).magnitude < 55) clean++;
            if (clean < border.Count * .90f) { message = "Nền còn nhiều chi tiết hoặc lá chạm khung. Dùng nền trơn sáng và để khoảng trống quanh lá."; return false; }
            var mask = new bool[pixels.Length];
            var chromatic = new bool[pixels.Length];
            var support = new bool[pixels.Length];
            for (int i = 0; i < mask.Length; i++)
            {
                var residual = RGB(pixels[i]) - Background(new Vector2((float)(i % w) / w, (float)(i / w) / h));
                float luminance = (residual.x + residual.y + residual.z) / 3;
                // Any hue can differ from the background; brightness noise alone is less reliable.
                float chroma = (residual - Vector3.one * luminance).magnitude;
                chromatic[i] = chroma > 14;
                // Hysteresis support is half the existing foreground threshold. It is a continuity
                // barrier only: it never adds pixels to the original foreground mask.
                support[i] = chroma > 7;
                mask[i] = chromatic[i] || residual.magnitude > 85;
            }
            var queue = new int[mask.Length];
            if (!TryDominantLeaf(mask, w, h, queue, foliageOnly: false, out var best, out var bounds)) return false;
            tryFoliage = false; // Never trim an ambiguous grey leaf edge just to pass the shadow check.
            // Auto-save must not replace a plant's texture with an unrelated high-contrast object.
            // Keep brown, yellow and damaged leaves eligible without filtering individual spots.
            int plantPixels = 0;
            foreach (int i in best)
            {
                var c = pixels[i];
                bool green = c.g - c.r >= 6 && c.g >= c.b - 6;
                bool yellowOrBrown = c.g - c.b >= 8 && c.r - c.g <= 2 * (c.g - c.b);
                if (green || yellowOrBrown) plantPixels++;
            }
            if (plantPixels < best.Count * .15f) return false;
            // A large achromatic extension can be an attached cast shadow or a grey/dry edge.
            // They cannot be separated reliably by color: reject, rather than erase tissue or keep paper.
            // Enclosed dark lesions remain foreground and retain their original RGB.
            var keep = new bool[pixels.Length]; foreach (int i in best) keep[i] = true;
            bool[] Outside(bool[] barrier)
            {
                var reached = new bool[pixels.Length]; int qh = 0, qt = 0;
                void Flood(int i) { if (!barrier[i] && !reached[i]) { reached[i] = true; queue[qt++] = i; } }
                for (int x = 0; x < w; x++) { Flood(x); Flood((h - 1) * w + x); }
                for (int y = 0; y < h; y++) { Flood(y * w); Flood(y * w + w - 1); }
                while (qh < qt)
                {
                    int i = queue[qh++], x = i % w, y = i / w;
                    if (x > 0) Flood(i - 1); if (x + 1 < w) Flood(i + 1); if (y > 0) Flood(i - w); if (y + 1 < h) Flood(i + w);
                }
                return reached;
            }
            var outside = Outside(support); var strongOutside = Outside(chromatic);
            int ambiguousEdge = 0, weakEdge = 0;
            foreach (int i in best) { if (outside[i]) ambiguousEdge++; if (strongOutside[i]) weakEdge++; }
            if (ambiguousEdge > best.Count * .05f)
            { message = "Bóng đổ hoặc viền lá thiếu tương phản nên chưa tách chắc chắn. Dùng nền khác, ánh sáng tản đều rồi chụp lại."; return false; }
            // Repair only tiny enclosed sampling/noise holes, without changing the outer outline.
            // At256² the bound is16 pixels; at512² it is64. Larger pale regions stay ambiguous.
            // Small real perforations can also be filled; this is not a semantic hole classifier.
            var seen = new bool[keep.Length];
            Flood(keep, 0, w, h, queue, seen); // Padding around the entire leaf connects the exterior.
            int holeLimit = Math.Max(1, pixels.Length / 4096);
            for (int start = 0; start < keep.Length; start++)
            {
                if (keep[start] || seen[start]) continue;
                int tail = Flood(keep, start, w, h, queue, seen);
                if (tail <= holeLimit) for (int j = 0; j < tail; j++) keep[queue[j]] = true;
            }
            cutout = Crop(pixels, w, keep, bounds);
            message = weakEdge > best.Count * .05f
                ? "Có vùng tối/gần màu nền: kiểm kỹ bóng đổ, lỗ và vết nhạt nếu cần."
                : "Lá 3D dùng ảnh vừa chụp. Vùng gần màu nền có thể bị tách nhầm.";
            return true;
        }

        // On textured backgrounds a single color plane cannot represent the border.
        // Look for a distinct green/yellow blade near the middle of the framing guide.
        static bool TryFoliage(Color32[] pixels, int w, int h, out Texture2D cutout)
        {
            cutout = null;
            int Bin(Color32 c) => (c.r >> 4) * 256 + (c.g >> 4) * 16 + (c.b >> 4);
            var border = new int[4096];
            int samples = 0;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                if (x >= w / 32 && x < w - w / 32 && y >= h / 32 && y < h - h / 32) continue;
                border[Bin(pixels[y * w + x])]++;
                samples++;
            }

            var mask = new bool[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                var c = pixels[i];
                // Accept olive/yellow edges and dark greens, suppress grey shadows and sky.
                mask[i] = c.g >= 24 && c.g - c.b >= 7 && c.r - c.g <= (c.g - c.b) / 2
                    && border[Bin(c)] * 500 < samples;
            }
            var queue = new int[pixels.Length];
            if (!TryDominantLeaf(mask, w, h, queue, foliageOnly: true, out var best, out var bounds)) return false;
            int center = 0, strong = 0;
            Array.Clear(mask, 0, mask.Length);
            foreach (int i in best)
            {
                mask[i] = true;
                var c = pixels[i];
                if (c.g - c.b >= 18 && c.g - c.r >= 6) strong++;
                if (Math.Abs(i % w - w / 2) < w / 10 && Math.Abs(i / w - h / 2) < h / 10) center++;
            }
            if (strong < best.Count * .15f || center < pixels.Length * .012f) return false;

            // Keep enclosed veins and discolored tissue in their original colors. A large
            // opening or a region matching the surrounding background stays transparent.
            var seen = new bool[pixels.Length];
            for (int start = 0; start < pixels.Length; start++)
            {
                if (seen[start] || mask[start]) continue;
                int count = Flood(mask, start, w, h, queue, seen);
                if (start == 0 || count > best.Count / 6) continue;
                int background = 0;
                for (int j = 0; j < count; j++)
                    if (border[Bin(pixels[queue[j]])] * 500 >= samples) background++;
                if (background * 2 > count && count > pixels.Length / 4096) continue;
                for (int j = 0; j < count; j++) mask[queue[j]] = true;
            }
            cutout = Crop(pixels, w, mask, bounds);
            return true;
        }

        // Reuse the same queue for foreground components and enclosed regions.
        static int Flood(bool[] mask, int start, int w, int h, int[] queue, bool[] seen)
        {
            int head = 0, tail = 0;
            void Visit(int i)
            {
                if (seen[i] || mask[i] != mask[start]) return;
                seen[i] = true;
                queue[tail++] = i;
            }
            Visit(start);
            while (head < tail)
            {
                int i = queue[head++], x = i % w;
                if (x > 0) Visit(i - 1);
                if (x + 1 < w) Visit(i + 1);
                if (i >= w) Visit(i - w);
                if (i + w < w * h) Visit(i + w);
            }
            return tail;
        }

        static bool TryDominantLeaf(bool[] mask, int w, int h, int[] queue, bool foliageOnly,
            out List<int> best, out RectInt bounds)
        {
            best = new List<int>();
            bounds = default;
            var seen = new bool[mask.Length];
            int foreground = 0;
            for (int start = 0; start < mask.Length; start++)
            {
                if (!mask[start] || seen[start]) continue;
                int count = Flood(mask, start, w, h, queue, seen);
                foreground += count;
                if (count <= best.Count) continue;
                best.Clear();
                for (int j = 0; j < count; j++) best.Add(queue[j]);
            }
            float minimumShare = foliageOnly ? .62f : .88f;
            if (best.Count < mask.Length * .08f || best.Count > mask.Length * .70f || best.Count < foreground * minimumShare) return false;
            int left = w, right = 0, bottom = h, top = 0;
            foreach (int i in best) { left = Math.Min(left, i % w); right = Math.Max(right, i % w); bottom = Math.Min(bottom, i / w); top = Math.Max(top, i / w); }
            bounds = new RectInt(left, bottom, right - left + 1, top - bottom + 1);
            if (Math.Max(bounds.width, bounds.height) + 2 * CropPadding > 1024) return false;
            // Keep a margin on the plain-background pass: shadows can extend into
            // the border used to estimate its color. Only the foliage pass can go closer.
            float margin = foliageOnly ? 1f / 128 : .025f;
            if (left < w * margin || right > w * (1 - margin) || top > h * (1 - margin)) return false;
            // A close-up may include the whole blade but run out of room for its petiole.
            if (bottom < h * margin)
            {
                int stemLeft = w, stemRight = 0;
                foreach (int i in best)
                {
                    if (i / w >= h / 32) continue;
                    stemLeft = Math.Min(stemLeft, i % w);
                    stemRight = Math.Max(stemRight, i % w);
                }
                if (bounds.height < bounds.width || stemRight - stemLeft + 1 > bounds.width * .15f) return false;
            }
            float ratio = (float)bounds.height / bounds.width, solidity = (float)best.Count / (bounds.width * bounds.height);
            return ratio >= 1f / 4.5f && ratio <= 4.5f && solidity >= .25f && solidity <= .9f;
        }

        static Texture2D Crop(Color32[] pixels, int w, bool[] keep, RectInt bounds)
        {
            // The renderer fits rows from petiole to tip. Turn a sideways blade upright.
            bool sideways = bounds.height < bounds.width * .85f;
            const int pad = CropPadding;
            int ow = (sideways ? bounds.height : bounds.width) + pad * 2;
            int oh = (sideways ? bounds.width : bounds.height) + pad * 2;
            var output = new Color32[ow * oh];
            for (int y = 0; y < bounds.height; y++) for (int x = 0; x < bounds.width; x++)
            {
                int i = (y + bounds.y) * w + x + bounds.x;
                // Background-colored enclosed regions above the micro-repair bound stay transparent.
                // A pale lesion matching the background is inherently ambiguous; inspect the preview.
                // Retain source RGB even at alpha0 so an explicit user-selected closed region can
                // be restored without inventing colors. Padding outside this crop remains clear.
                var c = pixels[i]; c.a = keep[i] ? (byte)255 : (byte)0;
                int ox = sideways ? bounds.height - 1 - y : x;
                int oy = sideways ? x : y;
                output[(oy + pad) * ow + ox + pad] = c;
            }
            var cutout = new Texture2D(ow, oh, TextureFormat.RGBA32, false, false) { name = "Photographed leaf", wrapMode = TextureWrapMode.Clamp };
            cutout.SetPixels32(output); cutout.Apply(false, false);
            return cutout;
        }
    }
}
