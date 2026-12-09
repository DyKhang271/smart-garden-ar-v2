using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Unity.InferenceEngine;
using UnityEngine;

namespace SmartGarden.Twin
{
    public sealed class FruitDetectionResult
    {
        public List<FruitMark> Marks;
        public string Backend, FallbackReason;
    }
    // The active single-class fruit model runs locally, independently of leaf diagnosis.
    public static class FruitPhotoDetector
    {
        public const string ModelId = "tomato-tree-kaggle-376045640";
        public const int Edge = 640, Predictions = 8400;
        public const float ScoreThreshold = .425f, NmsIou = .70f;
        public static async Task<List<FruitMark>> DetectAsync(Texture2D photograph, CancellationToken token = default, bool forceCpu = false, Action scheduled = null)
            => (await DetectWithInfoAsync(photograph, token, forceCpu, false, scheduled)).Marks;
        public static async Task<FruitDetectionResult> DetectWithInfoAsync(Texture2D photograph, CancellationToken token = default, bool forceCpu = false, bool requireGpu = false, Action scheduled = null)
            => await DetectModelAsync(photograph, token, forceCpu, requireGpu, scheduled, laboro: false);

        // For comparisons against the frozen Laboro benchmark.
        public static Task<FruitDetectionResult> DetectLaboroAsync(Texture2D photograph, bool forceCpu = false, bool requireGpu = false)
            => DetectModelAsync(photograph, default, forceCpu, requireGpu, null, laboro: true);

        static async Task<FruitDetectionResult> DetectModelAsync(Texture2D photograph, CancellationToken token, bool forceCpu, bool requireGpu, Action scheduled, bool laboro)
        {
            if (forceCpu && requireGpu) throw new ArgumentException("Conflicting inference backend requirements");
            token.ThrowIfCancellationRequested();
            int width = photograph.width, height = photograph.height;
            var pixels = Prepare(photograph);
            // Run a single photograph, not a continuous camera loop. Give the busy UI a frame.
            await Task.Yield(); token.ThrowIfCancellationRequested();
            var asset = Resources.Load<ModelAsset>(laboro ? "FruitDetector/LaboroTomato" : "FruitDetector/TomatoTree");
            if (!asset) throw new InvalidOperationException("Pinned tomato detector resource is missing");
            var model = ModelLoader.Load(asset);
            string fallback = !forceCpu && !SystemInfo.supportsComputeShaders ? "Compute shaders not supported" : null;
            if (requireGpu && !SystemInfo.supportsComputeShaders) throw new NotSupportedException(fallback);
            if (!forceCpu && SystemInfo.supportsComputeShaders)
            {
                try { return new FruitDetectionResult { Marks = await Run(model, pixels, width, height, BackendType.GPUCompute, token, scheduled, laboro), Backend = "GPUCompute" }; }
                catch (Exception e)
                {
                    token.ThrowIfCancellationRequested();
                    if (requireGpu) throw;
                    fallback = e.GetType().Name;
                    Debug.LogWarning("Tomato GPU inference unavailable; using local CPU: " + e.GetType().Name);
                }
            }
            return new FruitDetectionResult { Marks = await Run(model, pixels, width, height, BackendType.CPU, token, scheduled, laboro), Backend = "CPU", FallbackReason = fallback };
        }
        static async Task<List<FruitMark>> Run(Model model, float[] pixels, int width, int height, BackendType backend, CancellationToken token, Action scheduled, bool laboro)
        {
            using var input = new Tensor<float>(new TensorShape(1, 3, Edge, Edge), pixels);
            using var worker = new Worker(model, backend);
            worker.Schedule(input);
            scheduled?.Invoke();
            var output = worker.PeekOutput("output0") as Tensor<float>;
            if (output == null || output.shape.rank != 3 || output.shape[0] != 1 || output.shape[1] != (laboro ? 10 : 5) || output.shape[2] != Predictions) throw new InvalidOperationException("Unexpected tomato detector output shape");
            // Finish the in-flight readback before disposing worker/input, even if the scene was closed.
            using var readable = await output.ReadbackAndCloneAsync();
            token.ThrowIfCancellationRequested();
            return Decode(readable.DownloadToArray(), width, height, laboro ? null : pixels, laboro);
        }
        public static float[] Prepare(Texture2D image)
        {
            if (!image || image.width < 8 || image.height < 8 || image.width > 4096 || image.height > 4096) throw new ArgumentException("Invalid fruit photograph");
            int width = image.width, height = image.height;
            var content = ContentRect(width, height);
            var result = new float[3 * Edge * Edge]; var source = image.GetPixels32(); int plane = Edge * Edge;
            for (int y = 0; y < Edge; y++) for (int x = 0; x < Edge; x++)
            {
                float r = 114f / 255, g = r, b = r;
                if (x >= content.xMin && x < content.xMax && y >= content.yMin && y < content.yMax)
                {
                    float sx = Mathf.Clamp((x - content.xMin + .5f) * width / content.width - .5f, 0, width - 1);
                    float sy = Mathf.Clamp((y - content.yMin + .5f) * height / content.height - .5f, 0, height - 1);
                    int x0 = Mathf.FloorToInt(sx), y0 = Mathf.FloorToInt(sy), x1 = Mathf.Min(width - 1, x0 + 1), y1 = Mathf.Min(height - 1, y0 + 1);
                    // Unity pixels are bottom-up; model tensor coordinates are top-down RGB.
                    Color a = source[(height - 1 - y0) * width + x0], c = source[(height - 1 - y0) * width + x1];
                    Color d = source[(height - 1 - y1) * width + x0], e = source[(height - 1 - y1) * width + x1];
                    Color color = Color.Lerp(Color.Lerp(a, c, sx - x0), Color.Lerp(d, e, sx - x0), sy - y0);
                    r = color.r; g = color.g; b = color.b;
                }
                int i = y * Edge + x; result[i] = r; result[plane + i] = g; result[2 * plane + i] = b;
            }
            return result;
        }
        static RectInt ContentRect(int width, int height)
        {
            float scale = Mathf.Min((float)Edge / width, (float)Edge / height);
            int w = Mathf.Max(1, Mathf.RoundToInt(width * scale));
            int h = Mathf.Max(1, Mathf.RoundToInt(height * scale));
            return new RectInt((Edge - w) / 2, (Edge - h) / 2, w, h);
        }
        struct Detection { public Rect Box, SuppressionBox; public float Score; public int Class; }

        public static List<FruitMark> DecodeTomatoTree(float[] output, int width, int height, float[] input)
            => Decode(output, width, height, input, laboro: false);

        public static List<FruitMark> DecodeLaboro(float[] output, int width, int height)
            => Decode(output, width, height, null, laboro: true);

        static List<FruitMark> Decode(float[] output, int imageWidth, int imageHeight, float[] input, bool laboro)
        {
            int channels = laboro ? 10 : 5;
            if (output == null || output.Length != channels * Predictions || imageWidth <= 0 || imageHeight <= 0 ||
                (!laboro && input?.Length != 3 * Edge * Edge)) throw new ArgumentException("Invalid tomato detector output");
            var content = ContentRect(imageWidth, imageHeight);
            var candidates = new List<Detection>();
            for (int i = 0; i < Predictions; i++)
            {
                float score = 0; int category = -1;
                for (int c = 0; c < channels - 4; c++) if (output[(4 + c) * Predictions + i] > score) { score = output[(4 + c) * Predictions + i]; category = c; }
                if ((laboro ? score < .45f : score <= ScoreThreshold) || score > 1 || float.IsNaN(score)) continue;
                float cx = output[i], cy = output[Predictions + i], width = output[2 * Predictions + i], height = output[3 * Predictions + i];
                if (!Finite(cx) || !Finite(cy) || !Finite(width) || !Finite(height) || width <= 0 || height <= 0) continue;
                // A candidate anchored in the artificial border is not a fruit
                // in the photograph. Compare only the visible part of boxes.
                if ((content.width < Edge && (cx < content.xMin || cx >= content.xMax)) ||
                    (content.height < Edge && (cy < content.yMin || cy >= content.yMax))) continue;
                var sourceBox = new Rect(cx - width * .5f, cy - height * .5f, width, height);
                var box = Rect.MinMaxRect(
                    Mathf.Clamp01((cx - width * .5f - content.xMin) / content.width),
                    Mathf.Clamp01((cy - height * .5f - content.yMin) / content.height),
                    Mathf.Clamp01((cx + width * .5f - content.xMin) / content.width),
                    Mathf.Clamp01((cy + height * .5f - content.yMin) / content.height));
                if (box.width <= 0 || box.height <= 0) continue;
                candidates.Add(new Detection { Box = box, SuppressionBox = laboro ? box : sourceBox, Score = score, Class = category });
            }
            float nms = laboro ? .45f : NmsIou;
            var kept = new List<Detection>();
            foreach (var candidate in candidates.OrderByDescending(c => c.Score))
                if (!kept.Any(previous => Iou(candidate.SuppressionBox, previous.SuppressionBox) > nms)) kept.Add(candidate);
            var result = new List<FruitMark>();
            foreach (var d in kept)
            {
                int color = laboro ? d.Class % 3 : EstimateColor(d.Box, content, input);
                result.Add(new FruitMark { x = d.Box.center.x, y = 1 - d.Box.center.y, radius = Mathf.Max(.005f, d.Box.width * .5f),
                    width = d.Box.width, height = d.Box.height, color = color, small = color == 2, automatic = true, confidence = d.Score, modelClass = d.Class });
            }
            if (result.Count > FruitPhotoStore.MaxMarks) throw new InvalidOperationException("More than 512 fruit candidates; photograph a smaller group");
            return result.OrderByDescending(m => m.y).ThenBy(m => m.x).ToList();
        }
        static int EstimateColor(Rect box, RectInt content, float[] input)
        {
            // Sample the centre of the box so background along the edges weighs less.
            const int plane = Edge * Edge;
            int red = 0, yellow = 0, green = 0;
            for (int row = -2; row <= 2; row++)
            for (int column = -2; column <= 2; column++)
            {
                int x = Mathf.FloorToInt(content.x + (box.center.x + column * .1f * box.width) * content.width);
                int y = Mathf.FloorToInt(content.y + (box.center.y + row * .1f * box.height) * content.height);
                int pixel = y * Edge + x;
                Color.RGBToHSV(new Color(input[pixel], input[plane + pixel], input[2 * plane + pixel]), out float hue, out float saturation, out float value);
                if (saturation < .22f || value < .16f) continue;
                if (hue < .07f || hue > .92f) red++;
                else if (hue < .19f) yellow++;
                else if (hue < .48f) green++;
            }
            if (red > yellow && red > green) return 0;
            if (green > red && green > yellow) return 2;
            return 1;
        }
        static bool Finite(float n) => !float.IsNaN(n) && !float.IsInfinity(n);
        static float Iou(Rect a, Rect b)
        {
            float area = Mathf.Max(0, Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin)) * Mathf.Max(0, Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin));
            float union = a.width * a.height + b.width * b.height - area;
            return union > 0 ? area / union : 0;
        }
    }
}
