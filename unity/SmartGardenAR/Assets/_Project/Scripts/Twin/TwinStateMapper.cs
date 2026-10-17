using System;
using SmartGarden.Data;
using UnityEngine;

namespace SmartGarden.Twin
{
    // Null means preserve that visual channel; it never means a failed sensor reads zero.
    public struct TwinVisualState
    {
        public float? Droop, Curl;
        public Color? LeafColor, SoilColor;
        public int SpotLevel;
        public bool Watering, Greyed, IsNight, HoldPose;
    }

    public static class TwinStateMapper
    {
        public static readonly Color Green = new Color(.225f, .426f, .162f);
        public static readonly Color Yellow = new Color(.68f, .58f, .22f);
        public static readonly Color Brown = new Color(.46f, .29f, .16f);
        public static TwinVisualState Map(PlantSummary p, DateTime nowLocal, Diagnosis detail = null)
        {
            bool hold = p == null || !p.DeviceOnline || p.Health?.State == "unknown" || p.Health?.Value == null;
            var state = new TwinVisualState { HoldPose = hold, Greyed = hold, IsNight = nowLocal.Hour >= 18 || nowLocal.Hour < 6 };
            if (hold) return state;
            var c = p.Health.Components;
            if (c?.Soil is float s) state.Droop = 1 - Mathf.Clamp01(s);
            if (p.Health.Value is float h) state.LeafColor = HealthColor(h);
            if (p.Latest?.Temperature is float temp)
            {
                if (temp <= 30) state.Curl = 0;
                else if (c?.Temperature is float t) state.Curl = 1 - Mathf.Clamp01(t);
            }
            if (p.Latest?.Soil is float moisture)
                state.SoilColor = Color.Lerp(new Color(.48f, .33f, .20f), new Color(.25f, .19f, .13f), Mathf.InverseLerp(20, 80, moisture));
            state.Watering = p.Latest?.PumpOn == true;
            var d = p.LastDiagnosis;
            if (d != null && !d.Uncertain && d.Label != "tomato_healthy" && !string.IsNullOrEmpty(d.Label))
            {
                // Summary has no advice. Do not borrow severity from another/older diagnosis.
                if (detail != null && detail.PlantId == p.Id && detail.Label == d.Label && detail.CreatedAt == d.CreatedAt && !detail.Uncertain)
                    state.SpotLevel = detail.Advice?.Severity switch { "low" => 1, "medium" => 2, "high" => 3, _ => 0 };
            }
            return state;
        }
        public static Color HealthColor(float h) => h > .55f
            ? Color.Lerp(Yellow, Green, Mathf.InverseLerp(.55f, 1, h))
            : Color.Lerp(Brown, Yellow, Mathf.InverseLerp(0, .55f, h));
    }
}
