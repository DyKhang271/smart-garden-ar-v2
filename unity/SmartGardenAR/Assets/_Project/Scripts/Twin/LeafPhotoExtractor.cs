using System;
using System.Collections.Generic;
using UnityEngine;

namespace SmartGarden.Twin
{
    // Color separation on a plain background, never a species/disease classifier.
    public static class LeafPhotoExtractor
    {
        public const int MaxOutlinePoints = 48;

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
            var seen = new bool[mask.Length]; var queue = new int[mask.Length];
            List<int> best = null; int foreground = 0;
            for (int start = 0; start < mask.Length; start++)
            {
                if (!mask[start] || seen[start]) continue;
                int head = 0, tail = 0; queue[tail++] = start; seen[start] = true;
                var component = new List<int>();
                while (head < tail)
                {
                    int i = queue[head++]; component.Add(i);
                    int x = i % w, y = i / w;
                    void Visit(int n) { if (mask[n] && !seen[n]) { seen[n] = true; queue[tail++] = n; } }
                    if (x > 0) Visit(i - 1); if (x + 1 < w) Visit(i + 1);
                    if (y > 0) Visit(i - w); if (y + 1 < h) Visit(i + w);
                }
                foreground += component.Count;
                if (best == null || component.Count > best.Count) best = component;
            }
            if (best == null || best.Count < pixels.Length * .08f || best.Count > pixels.Length * .70f || best.Count < foreground * .88f) return false;
            int left = w, right = 0, bottom = h, top = 0;
            foreach (int i in best) { left = Math.Min(left, i % w); right = Math.Max(right, i % w); bottom = Math.Min(bottom, i / w); top = Math.Max(top, i / w); }
            if (left < w * .025f || bottom < h * .025f || right > w * .975f || top > h * .975f) return false;
            int bw = right - left + 1, bh = top - bottom + 1;
            float ratio = (float)bh / bw, solidity = (float)best.Count / (bw * bh);
            if (ratio < .85f || ratio > 4.5f || solidity < .25f || solidity > .9f) return false;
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
            var exterior = Outside(keep); Array.Clear(seen, 0, seen.Length);
            int holeLimit = Math.Max(1, pixels.Length / 4096);
            for (int start = 0; start < keep.Length; start++)
            {
                if (keep[start] || exterior[start] || seen[start]) continue;
                int head = 0, tail = 0; queue[tail++] = start; seen[start] = true;
                while (head < tail)
                {
                    int i = queue[head++], x = i % w, y = i / w;
                    void Visit(int n) { if (!keep[n] && !exterior[n] && !seen[n]) { seen[n] = true; queue[tail++] = n; } }
                    if (x > 0) Visit(i - 1); if (x + 1 < w) Visit(i + 1); if (y > 0) Visit(i - w); if (y + 1 < h) Visit(i + w);
                }
                if (tail <= holeLimit) for (int j = 0; j < tail; j++) keep[queue[j]] = true;
            }
            const int pad = 3; int ow = bw + pad * 2, oh = bh + pad * 2;
            var output = new Color32[ow * oh];
            for (int y = 0; y < bh; y++) for (int x = 0; x < bw; x++)
            {
                int i = (y + bottom) * w + x + left;
                // Background-colored enclosed regions above the micro-repair bound stay transparent.
                // A pale lesion matching the background is inherently ambiguous; inspect the preview.
                // Retain source RGB even at alpha0 so an explicit user-selected closed region can
                // be restored without inventing colors. Padding outside this crop remains clear.
                var c = pixels[i]; c.a = keep[i] ? (byte)255 : (byte)0;
                output[(y + pad) * ow + x + pad] = c;
            }
            cutout = new Texture2D(ow, oh, TextureFormat.RGBA32, false, false) { name = "Photographed leaf", wrapMode = TextureWrapMode.Clamp };
            cutout.SetPixels32(output); cutout.Apply(false, false);
            message = weakEdge > best.Count * .05f
                ? "Có vùng tối/gần màu nền: kiểm kỹ bóng đổ, viền và lỗ/vết nhạt. Nếu chưa rõ, đổi nền và chụp lại."
                : "Kiểm tra viền, lỗ/vết nhạt và màu lá; để cuống xuống. Vùng gần màu nền có thể bị tách nhầm.";
            return true;
        }
    }
}
