using System;
using UnityEngine;

namespace SmartGarden.Twin
{
    internal sealed class LeafPhotoFit
    {
        const int MaxAtlasSize = 384;
        readonly Color32[] pixels;
        readonly int stride, left, right, first, last;
        readonly int[] min, max;
        readonly float petiole;
        internal readonly bool FullFrame;
        internal readonly float Scale, Aspect;

        internal LeafPhotoFit(Texture2D photo)
        {
            pixels = photo.GetPixels32();
            stride = photo.width;
            min = new int[photo.height];
            max = new int[photo.height];
            left = stride;
            right = last = -1;
            first = photo.height;
            int count = 0;
            for (int y = 0; y < photo.height; y++)
            {
                min[y] = stride;
                max[y] = -1;
                for (int x = 0; x < stride; x++)
                {
                    if (pixels[y * stride + x].a < 128) continue;
                    min[y] = Math.Min(min[y], x);
                    max[y] = x;
                    count++;
                }
                if (max[y] < 0) continue;
                left = Math.Min(left, min[y]);
                right = Math.Max(right, max[y]);
                first = Math.Min(first, y);
                last = y;
            }
            if (last <= first || right <= left) throw new ArgumentException("Leaf texture has no usable silhouette");
            int w = right - left + 1, h = last - first + 1;
            // A macro shot with no visible outline only supplies color for the original blade.
            FullFrame = count > w * h * .90f && Math.Min(w, h) >= LeafPhotoExtractor.CaptureEdge * .85f;
            Aspect = (float)w / h;
            // All AR captures share one square frame. This measures framing, not centimeters.
            Scale = Mathf.Lerp(.56f, 1.18f, Mathf.InverseLerp(.25f, .98f, (float)h / LeafPhotoExtractor.CaptureEdge));
            petiole = (.5f * (min[first] + max[first]) - left) / (right - left);
        }

        internal Texture2D ToAtlas()
        {
            int width = Mathf.Min(right - left + 1, MaxAtlasSize), height = Mathf.Min(last - first + 1, MaxAtlasSize);
            var result = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                // The imported UV starts at the tip. Preserve one scale across every row.
                float sourceY = Mathf.Lerp(last, first, (float)y / (height - 1));
                for (int x = 0; x < width; x++)
                {
                    float sourceX = Mathf.Lerp(left, right, (float)x / (width - 1));
                    result[y * width + x] = Bilinear(pixels, stride, min.Length, sourceX, sourceY);
                }
            }
            var fitted = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = "Fitted tomato leaf photo",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear
            };
            fitted.SetPixels32(result);
            fitted.Apply(true, true);
            return fitted;
        }

        // RealisticTomatoImporter batches curved grids and stems in one mesh per branch.
        // Only the grids have a red tone below 255. Both resolutions use tip-to-base row order.
        internal void Shape(Mesh mesh, float rim)
        {
            var v = mesh.vertices;
            var uv = mesh.uv;
            var colors = mesh.colors32;
            for (int start = 0; start < v.Length;)
            {
                if (colors[start].r == 255) { start++; continue; }
                if (start + 1 >= v.Length) throw new InvalidOperationException("Truncated tomato leaflet");
                int cols = uv[start + 1].x > .2f ? 5 : 9;
                int rows = cols == 5 ? 7 : 13;
                int bottom = start + (rows - 1) * cols;
                if (bottom + cols > v.Length || uv[start] != Vector2.zero || uv[bottom + cols - 1] != Vector2.one)
                    throw new InvalidOperationException("Unexpected tomato leaflet grid");
                var anchor = v[bottom + cols / 2];
                float length = Vector3.Distance(anchor, v[start + cols / 2]);
                float width = length * Aspect;
                float bend = Mathf.Max(0, Mathf.Min(length * .45f, anchor.y - rim));
                for (int row = 0; row < rows; row++)
                {
                    int index = start + row * cols;
                    var mid = v[index + cols / 2];
                    var across = (v[index + cols - 1] - v[index]).normalized;
                    // Enclose both adjacent strips so interpolation cannot clip serrations.
                    int y0 = last - Mathf.CeilToInt((last - first) * Mathf.Min(1f, (row + 1f) / (rows - 1)));
                    int y1 = last - Mathf.FloorToInt((last - first) * Mathf.Max(0f, (row - 1f) / (rows - 1)));
                    int lo = right, hi = left;
                    for (int y = y0; y <= y1; y++) { lo = Math.Min(lo, min[y]); hi = Math.Max(hi, max[y]); }
                    float u0 = Mathf.InverseLerp(left, right, lo - 1);
                    float u1 = Mathf.InverseLerp(left, right, hi + 1);
                    for (int i = index; i < index + cols; i++)
                    {
                        float u = Mathf.Lerp(u0, u1, uv[i].x);
                        var camber = Vector3.ProjectOnPlane(v[i] - mid, across);
                        v[i] = anchor + Scale * (mid - anchor + camber + across * ((u - petiole) * width));
                        // Ease low tips toward the pot rim without moving the petiole.
                        if (bend > 0 && v[i].y < rim + bend)
                            v[i].y = rim + bend * Mathf.Exp((v[i].y - rim - bend) / bend);
                        uv[i].x = u;
                    }
                }
                start = bottom + cols;
            }
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        static Color32 Bilinear(Color32[] pixels, int width, int height, float x, float y)
        {
            int x0 = (int)x, y0 = (int)y;
            int x1 = Mathf.Min(width - 1, x0 + 1), y1 = Mathf.Min(height - 1, y0 + 1);
            var a = pixels[y0 * width + x0];
            var b = pixels[y0 * width + x1];
            var c = pixels[y1 * width + x0];
            var d = pixels[y1 * width + x1];
            float u = x - x0, v = y - y0;
            float aw = a.a * (1 - u) * (1 - v), bw = b.a * u * (1 - v);
            float cw = c.a * (1 - u) * v, dw = d.a * u * v;
            float alpha = aw + bw + cw + dw;
            if (alpha < .5f) return default;
            // Transparent pixels in a cutout can contain background RGB.
            // Weight only the visible color so that holes and edges keep it.
            return new Color32(
                (byte)Mathf.RoundToInt((a.r * aw + b.r * bw + c.r * cw + d.r * dw) / alpha),
                (byte)Mathf.RoundToInt((a.g * aw + b.g * bw + c.g * cw + d.g * dw) / alpha),
                (byte)Mathf.RoundToInt((a.b * aw + b.b * bw + c.b * cw + d.b * dw) / alpha),
                (byte)Mathf.RoundToInt(alpha));
        }
    }
}
