using System;
using System.IO;
using UnityEngine;

namespace SmartGarden.UI
{
    public sealed class MarkerExport : MonoBehaviour
    {
        Action<string> finished;
        public void Save(byte[] bytes, string filename, Action<string> result)
        {
            if (finished != null) { result("Đang chọn nơi lưu một marker khác."); return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                var temporary = Path.Combine(Application.temporaryCachePath, filename);
                File.WriteAllBytes(temporary, bytes); finished = result;
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = new AndroidJavaObject("android.content.Intent");
                intent.Call<AndroidJavaObject>("setClassName", activity.Call<string>("getPackageName"), "com.smartgarden.export.MarkerSaveActivity").Dispose();
                intent.Call<AndroidJavaObject>("putExtra", "path", temporary).Dispose();
                intent.Call<AndroidJavaObject>("putExtra", "filename", filename).Dispose();
                intent.Call<AndroidJavaObject>("putExtra", "receiver", gameObject.name).Dispose();
                activity.Call("startActivity", intent);
            }
            catch (Exception) { finished = null; result("Không mở được trình lưu tệp. Hãy thử lại."); }
#elif UNITY_EDITOR
            var destination = UnityEditor.EditorUtility.SaveFilePanel("Lưu marker · in 8 × 8 cm", "", filename, Path.GetExtension(filename).TrimStart('.'));
            if (string.IsNullOrEmpty(destination)) { result("Đã hủy lưu marker."); return; }
            try { File.WriteAllBytes(destination, bytes); result("Đã lưu marker. In 100%, hình vuông 8 × 8 cm."); }
            catch (IOException) { result("Không ghi được tệp. Hãy chọn nơi khác."); }
#else
            result("Trình lưu marker hiện hỗ trợ Android.");
#endif
        }
        public void OnMarkerSaved(string status)
        {
            var callback = finished; finished = null;
            callback?.Invoke(status switch
            {
                "saved" => "Đã lưu marker. In 100%, hình vuông 8 × 8 cm.",
                "cancelled" => "Đã hủy lưu marker.",
                "cleanup_failed" => "Không lưu được marker. Nơi lưu có thể còn tệp dở. Hãy xóa tệp đó và thử lại.",
                _ => "Không ghi được tệp. Hãy chọn nơi khác."
            });
        }
    }
}
