using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace SmartGarden.UI
{
    public sealed class MarkerExport : MonoBehaviour
    {
        Action<string> finished;
        string pendingRequest;
#if UNITY_EDITOR
        // The PlayMode fixture drives the same Save call and request-matched completion without a modal OS dialog.
        internal Action<byte[], string, string> EditorSaveOverride { get; set; }
#endif

        internal static string ModeName(bool mock) => mock ? "Dữ liệu mẫu" : "Vườn kết nối";

        internal static string FileName(string markerId, bool mock, bool pdf) =>
            markerId + (mock ? "-vuon-mau" : "-vuon-ket-noi") + (pdf ? ".pdf" : ".png");

        public void Save(byte[] bytes, string filename, Action<string> result)
        {
            if (finished != null) { result("Đang chọn nơi lưu một mã chậu khác."); return; }
            string request = Guid.NewGuid().ToString("N");
            bool pdf = filename.EndsWith(".pdf", StringComparison.Ordinal);
            pendingRequest = request;
            finished = status => result(status switch
            {
                "saved" => pdf ? "Đã lưu PDF. Khi in, chọn 100% để được hình 8 × 8 cm."
                    : "Đã lưu ảnh PNG. Khi in, đặt toàn bộ ảnh rộng 8 cm.",
                "cancelled" => pdf ? "Đã hủy lưu PDF." : "Đã hủy lưu ảnh PNG.",
                "picker_error" => "Không mở được trình lưu tệp. Hãy thử lại.",
                "cleanup_failed" => "Không xác nhận được tệp đã lưu. Nơi lưu có thể còn tệp lỗi. Hãy xóa tệp đó và thử lại.",
                _ => "Không lưu được tệp. Hãy chọn nơi khác."
            });
#if UNITY_ANDROID && !UNITY_EDITOR
            var temporary = Path.Combine(Application.temporaryCachePath, "marker-" + request + ".tmp");
            try
            {
                File.WriteAllBytes(temporary, bytes);
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = new AndroidJavaObject("android.content.Intent");
                intent.Call<AndroidJavaObject>("setClassName", activity.Call<string>("getPackageName"), "com.smartgarden.export.MarkerSaveActivity").Dispose();
                intent.Call<AndroidJavaObject>("putExtra", "path", temporary).Dispose();
                intent.Call<AndroidJavaObject>("putExtra", "filename", filename).Dispose();
                intent.Call<AndroidJavaObject>("putExtra", "receiver", gameObject.name).Dispose();
                intent.Call<AndroidJavaObject>("putExtra", "request", request).Dispose();
                activity.Call("startActivity", intent);
            }
            catch (Exception)
            {
                try { File.Delete(temporary); }
                catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { }
                OnMarkerSaved(request + ":picker_error");
            }
#elif UNITY_EDITOR
            if (EditorSaveOverride != null) { EditorSaveOverride(bytes, filename, request); return; }
            var destination = UnityEditor.EditorUtility.SaveFilePanel("Lưu mã chậu", "", Path.GetFileNameWithoutExtension(filename), Path.GetExtension(filename).TrimStart('.'));
            if (string.IsNullOrEmpty(destination)) { OnMarkerSaved(request + ":cancelled"); return; }
            string status;
            try
            {
                File.WriteAllBytes(destination, bytes);
                status = File.ReadAllBytes(destination).SequenceEqual(bytes) ? "saved" : "cleanup_failed";
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException) { status = "error"; }
            OnMarkerSaved(request + ":" + status);
#else
            finished = null;
            pendingRequest = null;
            result("Trình lưu mã chậu hiện hỗ trợ Android.");
#endif
        }

        [UnityEngine.Scripting.Preserve]
        public void OnMarkerSaved(string message)
        {
            int separator = message?.IndexOf(':') ?? -1;
            if (separator != 32 || message.Substring(0, separator) != pendingRequest) return;
            var callback = finished;
            finished = null;
            pendingRequest = null;
            callback?.Invoke(message.Substring(separator + 1));
        }
    }
}
