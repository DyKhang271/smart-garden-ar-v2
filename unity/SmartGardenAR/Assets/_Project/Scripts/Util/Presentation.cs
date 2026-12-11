using System;
using System.Globalization;
using SmartGarden.Data;
using SmartGarden.State;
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
        public static bool ReadingIsFresh(Latest latest, DateTimeOffset now) =>
            latest != null && (now - latest.Time).TotalSeconds <= 120;

        public static string Metric(float? value, string unit, string format = "0.#") => value.HasValue ? value.Value.ToString(format, CultureInfo.InvariantCulture) + unit : "—";
        public static string LightMetric(SensorValues reading) => reading?.Light != null
            ? Metric(reading.Light, " lux", "#,0")
            : reading?.LightRaw is int raw && raw >= 0 && raw <= 4095 ? LightEstimate.Format(raw) : "—";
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
    internal static class ConnectionPresentation
    {
        public static string Badge(GardenStore store)
        {
            if (store.Connection == ConnectionMode.Mock) return "Dữ liệu mẫu";
            if (store.Connection == ConnectionMode.Offline) return "Mất kết nối";
            if (store.Connection == ConnectionMode.Connecting) return "Đang kết nối…";
            return store.Readiness == ServiceReadiness.Degraded ? "Kết nối hạn chế" : "Đã kết nối";
        }

        public static string Service(ServiceReadiness readiness) => readiness switch
        {
            ServiceReadiness.Ready => "Máy chủ sẵn sàng.",
            ServiceReadiness.Degraded => "Máy chủ đang gặp sự cố.",
            _ => "Chưa xác minh được máy chủ."
        };

        public static string Settings(GardenStore store)
        {
            if (store.Connection == ConnectionMode.Mock) return "Đang dùng dữ liệu mẫu";
            string link = store.Connection switch
            {
                ConnectionMode.Live when store.RosterSyncFailed => "Đã kết nối · Chưa đồng bộ",
                ConnectionMode.Live or ConnectionMode.Polling => "Đã kết nối",
                ConnectionMode.Connecting => "Đang kết nối…",
                _ => "Chưa kết nối"
            };
            string access = store.Access switch
            {
                GardenAccess.Verified => " · Khóa hợp lệ",
                GardenAccess.Rejected => " · Khóa bị từ chối",
                _ => ""
            };
            return link + access + "\n" + Service(store.Readiness);
        }

        public static string Saved(GardenStore store)
        {
            string summary = store.Connection switch
            {
                ConnectionMode.Mock => "Đang dùng dữ liệu mẫu.",
                ConnectionMode.Live or ConnectionMode.Polling => "Đã kết nối với khu vườn.",
                ConnectionMode.Connecting => "Đang kết nối…",
                _ => "Chưa kết nối được với khu vườn."
            };
            return "Đã lưu. " + summary + (store.Readiness == ServiceReadiness.Degraded
                ? "\n" + Service(store.Readiness) : "");
        }
    }

    public static class Palette
    {
        public static Color Hex(string value) { ColorUtility.TryParseHtmlString("#" + value, out var color); return color; }
        internal const string ThemePreferenceKey = "sg.v2.theme";
        static bool? lightTheme;
        public static bool IsLight => lightTheme ??= PlayerPrefs.GetInt(ThemePreferenceKey, 0) == 1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetThemeCache() => lightTheme = null;

        internal static void SaveTheme(bool light)
        {
            lightTheme = light;
            PlayerPrefs.SetInt(ThemePreferenceKey, light ? 1 : 0);
            PlayerPrefs.Save();
        }

        enum Role { Ink, Muted, Green, OnGreen, Paper, Surface, Raised, Recessed, Chrome, Line,
            Amber, Red, Danger, AmberSurface, DangerSurface, Water, CameraSurface, CameraRaised, OnDanger }

        static readonly (Color Dark, Color Light)[] ThemeColors =
        {
            Pair("F1FAF4", "18352B"), Pair("BAD2C5", "3E5F52"), Pair("B5F2C9", "276147"),
            Pair("102B24", "F9FFFA"), Pair("0B1D18", "EAF3ED"), Pair("1A372FEB", "F5FCF6F0"),
            Pair("26483BF2", "E0F0E7F7"), Pair("132C25", "E2EFE6"), Pair("112921", "E7F2EB"),
            Pair("36594C", "86AA98"), Pair("FFD093", "75450E"), Pair("FFADAD", "852736"),
            Pair("862F39", "8F3442"), Pair("47392C", "F4E8D6"), Pair("492B34", "F5E2E4"),
            Pair("A9E3F3", "25637A"), Pair("102820FA", "F2FAF4FA"), Pair("254439FB", "DBEBE1FB"),
            Pair("FFF4F4", "FFF9F9")
        };
        static (Color Dark, Color Light) Pair(string dark, string light) => (Hex(dark), Hex(light));
        static Color Theme(Role role) => IsLight ? ThemeColors[(int)role].Light : ThemeColors[(int)role].Dark;
        public static Color Ink => Theme(Role.Ink);
        public static Color Muted => Theme(Role.Muted);
        public static Color Green => Theme(Role.Green);
        public static Color OnGreen => Theme(Role.OnGreen);
        public static Color Paper => Theme(Role.Paper);
        public static Color Surface => Theme(Role.Surface);
        public static Color Raised => Theme(Role.Raised);
        public static Color Recessed => Theme(Role.Recessed);
        public static Color Chrome => Theme(Role.Chrome);
        public static Color Line => Theme(Role.Line);
        public static Color Amber => Theme(Role.Amber);
        public static Color Red => Theme(Role.Red);
        public static Color Danger => Theme(Role.Danger);
        public static Color AmberSurface => Theme(Role.AmberSurface);
        public static Color DangerSurface => Theme(Role.DangerSurface);
        public static Color Water => Theme(Role.Water);
        internal static Color CameraSurface => Theme(Role.CameraSurface);
        internal static Color CameraRaised => Theme(Role.CameraRaised);
        internal static Color OnDanger => Theme(Role.OnDanger);
        internal static Color GlassHighlight => IsLight ? Color.white : Green;
        internal static Color GlassEdge => IsLight ? Line : Muted;
        internal static Color Scrim => IsLight ? Hex("3D594BC4") : Hex("081914F2");
        internal static Color ModalScrim => IsLight ? Hex("3D594B99") : new Color(.016f, .045f, .035f, .78f);
        internal static Color AtmosphereJade => IsLight ? Hex("C7E3D1") : Hex("163C32");
        internal static Color AtmosphereSage => IsLight ? Hex("FCF9DF") : Hex("627E4D");
        internal static Color AtmosphereTeal => IsLight ? Hex("A8D7D0") : Hex("225E59");

        internal static Color Retheme(Color color, bool fromLight, bool toLight)
        {
            if (fromLight == toLight) return color;
            Color32 original = color;
            foreach (var pair in ThemeColors)
            {
                var source = fromLight ? pair.Light : pair.Dark;
                Color32 bytes = source;
                if (original.r != bytes.r || original.g != bytes.g || original.b != bytes.b) continue;
                var result = toLight ? pair.Light : pair.Dark;
                result.a = Mathf.Clamp01(result.a * color.a / source.a);
                return result;
            }
            return color;
        }
        // Canvas units at the existing 1080-wide reference (3 units per design unit).
        public const float MobileUnit = 3, MobileGap = 36, MobileNavigationHeight = 168,
            MobileActionHeight = 204, MobileTouchHeight = 144, MobileHeaderHeight = 174;
        public static Color State(string s) => s switch { "healthy" => Green, "warning" => Amber, "critical" => Red, _ => Muted };
    }
}
