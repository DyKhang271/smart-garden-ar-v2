using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SmartGarden.Data;
using SmartGarden.Net;
using Unity.InferenceEngine;
using UnityEngine;

namespace SmartGarden.Twin
{
    public static class LocalLeafDiagnosis
    {
        const string Root = "LeafDiagnosis/";
        const int Edge = 224;
        static string Text(string name) => Resources.Load<TextAsset>(Root + name).text;

        public static async Task<ApiResult<Diagnosis>> Diagnose(string id, byte[] jpg, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(id) || jpg == null || jpg.Length == 0 || jpg.Length > 5 * 1024 * 1024)
                return ApiResult<Diagnosis>.Fail("INVALID_IMAGE", "Chụp lại một lá cà chua rõ nét.");
            var image = new Texture2D(2, 2, TextureFormat.RGB24, false, true);
            try
            {
                if (!ImageConversion.LoadImage(image, jpg) || Math.Min(image.width, image.height) < 32 || Math.Max(image.width, image.height) > 4096)
                    return ApiResult<Diagnosis>.Fail("INVALID_IMAGE", "Ảnh không hợp lệ.");
                var spec = JObject.Parse(Text("preprocess"));
                var layout = new JpegPixelLayout(image.width, image.height, jpg);
                var pixels = Prepare(image, layout, spec["mean"].ToObject<float[]>(), spec["std"].ToObject<float[]>());
                var release = JObject.Parse(Text("release"));
                var labels = JsonConvert.DeserializeObject<string[]>(Text("labels"));
                var kb = JsonConvert.DeserializeObject<Dictionary<string, Disease>>(Text("diseases"));
                using var input = new Tensor<float>(new TensorShape(1, 3, Edge, Edge), pixels);
                using var worker = new Worker(ModelLoader.Load(Resources.Load<ModelAsset>(Root + "model")), BackendType.CPU);
                var timer = System.Diagnostics.Stopwatch.StartNew(); worker.Schedule(input);
                using var output = await ((Tensor<float>)worker.PeekOutput("logits")).ReadbackAndCloneAsync();
                token.ThrowIfCancellationRequested(); var scores = output.DownloadToArray();
                if (scores.Length != labels.Length || scores.Any(v => float.IsNaN(v) || float.IsInfinity(v))) throw new InvalidOperationException("Invalid leaf model output");
                float max = scores.Max(); var weights = scores.Select(v => Math.Exp((v - max)/(double)release["temperature"])).ToArray(); double sum = weights.Sum();
                var top = Enumerable.Range(0, labels.Length).OrderByDescending(i => weights[i]).Take(3).Select(i => new TopK { Label = labels[i], Probability = (float)(weights[i]/sum) }).ToArray();
                var best = top[0]; bool uncertain = best.Probability < (float)release["confidence_threshold"]; var disease = kb[best.Label];
                return ApiResult<Diagnosis>.Success(new Diagnosis { Id = Guid.NewGuid().ToString(), PlantId = id, CreatedAt = DateTimeOffset.UtcNow, Label = best.Label, LabelVi = disease.LabelVi, Confidence = best.Probability, TopK = top, Uncertain = uncertain, Advice = uncertain ? null : disease, ModelVersion = (string)release["model_version"], InferenceMs = (float)timer.Elapsed.TotalMilliseconds });
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception e) { Debug.LogWarning("Local leaf diagnosis: " + e.GetType().Name); return ApiResult<Diagnosis>.Fail("LOCAL_MODEL_UNAVAILABLE", "Chưa chạy được mô hình trên máy."); }
            finally { if (Application.isPlaying) UnityEngine.Object.Destroy(image); else UnityEngine.Object.DestroyImmediate(image); }
        }

        // Match PIL's RGB bilinear stretch: wider triangular filter when shrinking,
        // byte rounding after each axis, then top-down NCHW normalisation.
        static float[] Prepare(Texture2D image, JpegPixelLayout layout, float[] mean, float[] std)
        {
            int w = layout.Width, h = layout.Height;
            var src = image.GetPixels32();
            var tmp = new Color32[Edge*h];
            var tensor = new float[3*Edge*Edge];
            for (int pass=0; pass<2; pass++) {
                int length=pass==0?w:h, lanes=pass==0?h:Edge; double scale=length/(double)Edge, radius=Math.Max(1.0,scale);
                for (int dst=0; dst<Edge; dst++) {
                    double center=(dst+.5)*scale; int lo=Math.Max(0,(int)Math.Floor(center-radius+.5)), hi=Math.Min(length,(int)Math.Floor(center+radius+.5));
                    for (int lane=0; lane<lanes; lane++) {
                        double r=0,g=0,b=0,total=0;
                        for (int k = lo; k < hi; k++)
                        {
                            double a = Math.Max(0, 1 - Math.Abs(k + .5 - center) / radius);
                            var c = pass == 0 ? src[layout.Index(k, lane)] : tmp[k * Edge + lane];
                            r += a * c.r; g += a * c.g; b += a * c.b; total += a;
                        }
                        var rgb=new Color32((byte)(r/total+.5),(byte)(g/total+.5),(byte)(b/total+.5),255);
                        if(pass==0)tmp[lane*Edge+dst]=rgb;
                        else {int at=dst*Edge+lane; tensor[at]=(rgb.r/255f-mean[0])/std[0];tensor[at+Edge*Edge]=(rgb.g/255f-mean[1])/std[1];tensor[at+2*Edge*Edge]=(rgb.b/255f-mean[2])/std[2];}
                    }
                }
            }
            return tensor;
        }
    }
}
