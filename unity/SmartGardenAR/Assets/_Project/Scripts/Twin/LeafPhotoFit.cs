using System;
using UnityEngine;

namespace SmartGarden.Twin
{
    internal static class LeafPhotoFit
    {
        const int MaxAtlasSize = 384;

        sealed class RowBounds
        {
            internal readonly int[] Min, Max;
            internal readonly int First, Last;

            internal RowBounds(Color32[] pixels, int width, int height)
            {
                Min = new int[height];
                Max = new int[height];
                First = height;
                Last = -1;
                for (int y = 0; y < height; y++)
                {
                    Min[y] = width;
                    Max[y] = -1;
                    for (int x = 0; x < width; x++)
                    {
                        if (pixels[y * width + x].a < 128) continue;
                        Min[y] = Mathf.Min(Min[y], x);
                        Max[y] = x;
                    }
                    if (Max[y] < 0) continue;
                    First = Mathf.Min(First, y);
                    Last = y;
                }
                if (Last <= First) throw new ArgumentException("Leaf texture has no usable silhouette");
            }
        }

        internal static Texture2D ToOutline(Texture2D photo, Texture2D outline)
        {
            var photograph = photo.GetPixels32();
            var source = new RowBounds(photograph, photo.width, photo.height);
            var target = new RowBounds(outline.GetPixels32(), outline.width, outline.height);
            int width = Mathf.Min(outline.width, MaxAtlasSize), height = Mathf.Min(outline.height, MaxAtlasSize);
            var result = new Color32[width * height];

            for (int y = 0; y < height; y++)
            {
                int targetY = Mathf.RoundToInt(y * (outline.height - 1f) / (height - 1));
                if (target.Max[targetY] < target.Min[targetY]) continue;
                // The GLB's image starts at the petiole. Saved photos put the
                // petiole at the bottom in Unity's pixel coordinate system.
                float along = Mathf.InverseLerp(target.Last, target.First, targetY);
                float sourceY = Mathf.Lerp(source.First, source.Last, along);
                int row = Mathf.RoundToInt(sourceY);
                if (source.Max[row] < source.Min[row]) continue;
                float left = source.Min[row], right = source.Max[row];
                for (int x = 0; x < width; x++)
                {
                    float targetX = x * (outline.width - 1f) / (width - 1);
                    float across = target.Max[targetY] == target.Min[targetY] ? .5f :
                        Mathf.InverseLerp(target.Min[targetY], target.Max[targetY], targetX);
                    float sourceX = Mathf.Lerp(left, right, across);
                    result[y * width + x] = Bilinear(photograph, photo.width, photo.height, sourceX, sourceY);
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
