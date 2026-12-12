using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmartGarden.Twin
{
    // Local color segmentation for the 3D texture. Diagnosis always uses the untouched JPEG.
    public static class LeafPhotoExtractor
    {
        internal const int CaptureEdge = 512;
        const int CropPadding = 3;

        public static bool TryExtract(Texture2D source, out Texture2D cutout, out string message)
        {
            cutout = null;
            message = "Chụp lại một lá rõ nét ở giữa khung.";
            if (!source || source.width < 128 || source.height < 128 || source.width > 1024 || source.height > 1024) return false;
            int w = source.width, h = source.height;
            var pixels = source.GetPixels32();
            if (TryPlainBackground(pixels, w, h, out cutout, ref message, out bool shadow)) return true;
            if (TryFoliage(pixels, w, h, false, shadow, out cutout))
            {
                message = "Đã tự tách nền từ ảnh lá.";
                return true;
            }
            // A close-up may include leaf colors along the border, or a cast shadow on paper.
            if (!TryFoliage(pixels, w, h, true, true, out cutout)) return false;
            message = "Đã tách lá chụp gần. Chừa viền quanh lá để thấy rõ dáng lá.";
            return true;
        }

        static bool TryPlainBackground(Color32[] pixels, int w, int h, out Texture2D cutout, ref string message, out bool shadow)
        {
            cutout = null;
            shadow = false;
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
            shadow = true; // On fallback require texture, not just a flat colored patch.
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
                : "Đã tự tách nền từ ảnh lá.";
            return true;
        }

        // On textured backgrounds a single color plane cannot represent the border.
        // Look for a distinct green/yellow blade near the middle of the framing guide.
        static bool TryFoliage(Color32[] pixels, int w, int h, bool closeUp, bool requireTexture, out Texture2D cutout)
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
                // Green veins and brown/yellow patches can form a single blade even at its edge.
                int blueGap = c.g - c.b;
                bool green = c.g - c.r >= 6 && blueGap >= 4;
                bool warm = blueGap >= (c.g < 120 ? 7 : 12) && c.r - c.g <= 2 * blueGap;
                mask[i] = c.g >= 22 && (green || warm) && (closeUp || border[Bin(c)] * 500 < samples);
            }
            var queue = new int[pixels.Length];
            if (!TryDominantLeaf(mask, w, h, queue, foliageOnly: true, out var best, out var bounds, closeUp)) return false;
            int center = 0, strong = 0;
            long sum = 0, squares = 0;
            Array.Clear(mask, 0, mask.Length);
            foreach (int i in best)
            {
                mask[i] = true;
                var c = pixels[i];
                sum += c.g;
                squares += c.g * c.g;
                if (c.g - c.b >= 16 && (c.g - c.r >= 6 || c.g - c.b >= 32 && c.r <= c.g + 8)) strong++;
                if (Math.Abs(i % w - w / 2) < w / 10 && Math.Abs(i / w - h / 2) < h / 10) center++;
            }
            if (strong < best.Count * .15f || center < pixels.Length * .012f) return false;
            if (requireTexture)
            {
                double mean = (double)sum / best.Count;
                double variance = (double)squares / best.Count - mean * mean;
                if (variance < 100 || closeUp && center < pixels.Length * .016f) return false;
            }

            // Dark necrotic tissue may connect to the exterior through a narrow gap.
            // Only bridge dark pixels flanked by leaf on both axes, away from border colors.
            int gap = Math.Min(bounds.width, bounds.height) / 7;
            int pending = 0;
            for (int y = bounds.yMin + 1; y < bounds.yMax - 1; y++)
            for (int x = bounds.xMin + 1; x < bounds.xMax - 1; x++)
            {
                int i = y * w + x;
                if (mask[i] || pixels[i].g > 110 || border[Bin(pixels[i])] * 500 >= samples) continue;
                bool Near(int step, int limit)
                {
                    limit = Math.Min(gap, limit);
                    for (int n = 1; n <= limit; n++)
                        if (mask[i + n * step]) return true;
                    return false;
                }
                if (!Near(-1, x) || !Near(1, w - x - 1)) continue;
                bool above = Near(w, h - y - 1), below = Near(-w, y);
                bool interior = Math.Abs(x - bounds.center.x) < bounds.width * .28f &&
                                Math.Abs(y - bounds.center.y) < bounds.height * .28f;
                if (above && below || interior && (above || below))
                    queue[pending++] = i;
            }
            for (int j = 0; j < pending; j++) mask[queue[j]] = true;

            // Keep enclosed veins and discolored tissue in their original colors. A large
            // opening or a region matching the surrounding background stays transparent.
            var seen = new bool[pixels.Length];
            for (int start = 0; start < pixels.Length; start++)
            {
                if (seen[start] || mask[start]) continue;
                int count = Flood(mask, start, w, h, queue, seen);
                if (start == 0 || count > best.Count / 6) continue;
                int background = 0;
                bool exterior = false;
                for (int j = 0; j < count; j++)
                {
                    int i = queue[j];
                    if (i < w || i >= pixels.Length - w || i % w == 0 || i % w == w - 1) { exterior = true; break; }
                    if (border[Bin(pixels[i])] * 500 >= samples) background++;
                }
                if (exterior || background * 2 > count && count > pixels.Length / 4096) continue;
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
            out List<int> best, out RectInt bounds, bool closeUp = false)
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
            if (best.Count < mask.Length * .035f || (!closeUp && best.Count > mask.Length * .70f) ||
                best.Count < foreground * minimumShare) return false;
            int left = w, right = 0, bottom = h, top = 0;
            foreach (int i in best) { left = Math.Min(left, i % w); right = Math.Max(right, i % w); bottom = Math.Min(bottom, i / w); top = Math.Max(top, i / w); }
            bounds = new RectInt(left, bottom, right - left + 1, top - bottom + 1);
            if (best.Count < mask.Length * .08f &&
                (Math.Abs(left + right - w) > w * .35f || Math.Abs(top + bottom - h) > h * .35f ||
                 Math.Max(bounds.width, bounds.height) < Math.Min(w, h) * .25f)) return false;
            if (Math.Max(bounds.width, bounds.height) + 2 * CropPadding > 1024) return false;
            // Keep a margin on the plain-background pass: shadows can extend into
            // the border used to estimate its color. Only the foliage pass can go closer.
            float margin = closeUp ? 0 : foliageOnly ? 1f / 128 : .025f;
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
            // For a frame filled by one textured leaf, LeafPhotoFit supplies the 3D blade outline.
            if (closeUp && best.Count >= mask.Length * .8f) return true;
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
                // A pale lesion matching the background is inherently ambiguous.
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
