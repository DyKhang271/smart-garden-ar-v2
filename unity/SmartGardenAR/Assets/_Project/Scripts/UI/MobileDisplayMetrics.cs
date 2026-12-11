using System.Collections.Generic;
using UnityEngine;

namespace SmartGarden.UI
{
    internal readonly struct MobileDisplayMetrics
    {
        internal float Density { get; }
        internal float FontScale { get; }

        MobileDisplayMetrics(float density, float fontScale)
        {
            Density = density;
            FontScale = fontScale;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        static readonly Dictionary<float, float> AndroidTextPixels = new Dictionary<float, float>();
        static MobileDisplayMetrics lastAndroidMetrics;

        static AndroidJavaObject Resources()
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            return activity?.Call<AndroidJavaObject>("getResources");
        }
#endif

        internal static MobileDisplayMetrics Read()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            using var resources = Resources();
            if (resources == null) return new MobileDisplayMetrics(3, 1);
            using var metrics = resources.Call<AndroidJavaObject>("getDisplayMetrics");
            using var config = resources.Call<AndroidJavaObject>("getConfiguration");
            var current = new MobileDisplayMetrics(metrics.Get<float>("density"), config.Get<float>("fontScale"));
            if (current.Density > 0 && current.FontScale > 0)
            {
                if (current.Density != lastAndroidMetrics.Density || current.FontScale != lastAndroidMetrics.FontScale)
                    AndroidTextPixels.Clear();
                lastAndroidMetrics = current;
                return current;
            }
#endif
            return new MobileDisplayMetrics(3, 1);
        }

        internal float TextPixels(float sp)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (AndroidTextPixels.TryGetValue(sp, out float pixels)) return pixels;
            using var resources = Resources();
            if (resources != null)
            {
                using var metrics = resources.Call<AndroidJavaObject>("getDisplayMetrics");
                using var typedValue = new AndroidJavaClass("android.util.TypedValue");
                const int complexUnitSp = 2;
                pixels = typedValue.CallStatic<float>("applyDimension", complexUnitSp, sp, metrics);
                AndroidTextPixels[sp] = pixels;
                return pixels;
            }
#endif
            return sp * Density * FontScale;
        }
    }
}
