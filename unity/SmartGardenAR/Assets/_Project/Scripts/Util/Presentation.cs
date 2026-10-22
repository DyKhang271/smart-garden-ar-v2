using System;
using System.Globalization;
using SmartGarden.Data;
using UnityEngine;

namespace SmartGarden.Util
{
    public static class TimeFmt
    {
        public static string Vietnam(DateTimeOffset value) => value.ToOffset(TimeSpan.FromHours(7)).ToString("HH:mm · dd/MM/yyyy", CultureInfo.InvariantCulture);
        public static string Age(DateTimeOffset? value, DateTimeOffset now)
        {
            if (!value.HasValue) return "Chưa có dữ liệu";
            var seconds = Math.Max(0, (now - value.Value).TotalSeconds);
            return seconds < 60 ? $"{(int)seconds} giây trước" : seconds < 3600 ? $"{(int)(seconds / 60)} phút trước" : $"{(int)(seconds / 3600)} giờ trước";
        }
        public static string Metric(float? value, string unit, string format = "0.#") => value.HasValue ? value.Value.ToString(format, CultureInfo.InvariantCulture) + unit : "—";
        // Garden card headline: soil when the pot has a probe, otherwise the air reading it does report.
        public static (string Label, string Value) CardMetric(Latest latest) =>
            latest?.Soil == null && latest?.Temperature != null
                ? (latest.Humidity.HasValue ? "Nhiệt độ · ẩm " + Metric(latest.Humidity, "%", "0") : "Nhiệt độ", Metric(latest.Temperature, "°C"))
                : ("Độ ẩm đất", Metric(latest?.Soil, "%"));
        public static string PinMetric(Latest latest) =>
            latest?.Soil == null && latest?.Temperature != null ? Metric(latest.Temperature, "°C") : Metric(latest?.Soil, "% đất");
    }
    public static class HealthBadge
    {
        public static string Label(string state) => state switch { "healthy" => "Khỏe mạnh", "warning" => "Cần chú ý", "critical" => "Cần chăm sóc", _ => "Thiếu dữ liệu" };
        public static string Shape(string state) => state switch { "healthy" => "+", "warning" => "!", "critical" => "×", _ => "?" };
        public static string Text(Health h) => h?.Value == null ? "—  Thiếu dữ liệu" : $"{h.Value.Value * 100:0} / 100  ·  {Label(h.State)}";
    }
    public static class Palette
    {
        public static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var color); return color; }
        public static readonly Color Ink = Hex("202D26"), Muted = Hex("758078"), Green = Hex("315B3E"), Paper = Hex("F4F5F0"), Surface = Color.white, Line = Hex("E9ECE5"), Amber = Hex("A76813"), Red = Hex("B84939");
        public static Color State(string s) => s switch { "healthy" => Green, "warning" => Amber, "critical" => Red, _ => Muted };
    }
}
