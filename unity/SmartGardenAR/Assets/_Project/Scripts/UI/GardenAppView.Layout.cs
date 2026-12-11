using SmartGarden.Util;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed partial class GardenAppView
    {
        void ModelImage(Transform p, string name, float x, float y, float w, float h)
        {
            var rt = Node(p, name, x, y, w, h); var image = rt.gameObject.AddComponent<RawImage>(); image.color = Color.clear; image.raycastTarget = false;
            var effectRect = Node(rt, name + "Water", 0, 0, w, h); Stretch(effectRect);
            var fx = effectRect.gameObject.AddComponent<WateringEffect>(); fx.raycastTarget = false;
        }
        void BuildSettings(RectTransform p)
        {
            Label(p, "SettingsTitle", "Cài đặt", 48, 14, 984, 74, 44, Palette.Ink, true);
            var demo = Box(p, "ModeCard", 48, 130, 984, 150, Color.white, 18);
            Label(demo, "ModeTitle", "Dữ liệu mẫu", 25, 22, 720, 46, 30, Palette.Ink, true);
            Label(demo, "ModeNote", "Dùng thử với hai cây mô phỏng", 25, 85, 720, 40, 24, Palette.Muted);
            var toggleRoot = Box(demo, "MockToggle", 819, 37, 120, 76, Palette.Green, 38);
            var toggle = toggleRoot.gameObject.AddComponent<Toggle>(); toggle.targetGraphic = toggleRoot.GetComponent<Graphic>();
            var check = Box(toggleRoot, "ToggleCheck", 60, 13, 50, 50, Color.white, 25); toggle.graphic = null; toggle.isOn = true;
            Label(p, "URLLabel", "Địa chỉ máy chủ", 48, 335, 984, 43, 26, Palette.Ink, true);
            Input(p, "URLInput", "http://192.168.1.10:8002", 48, 396, 984, 94, false);
            Label(p, "URLHelp", "Kết nối điện thoại và máy chủ vào cùng Wi-Fi.", 48, 510, 984, 58, 24, Palette.Muted);
            Label(p, "KeyLabel", "Khóa truy cập", 48, 623, 984, 43, 26, Palette.Ink, true);
            Input(p, "KeyInput", "Nhập khóa truy cập", 48, 684, 984, 94, true);
            Label(p, "KeyHelp", "Khóa được lưu trên thiết bị này.", 48, 798, 984, 57, 24, Palette.Muted);
            Button(p, "TestHealth", "Kiểm tra kết nối", 48, 912, 984, 94, Color.white, Palette.Green, 28);
            Button(p, "SaveSettings", "Lưu thay đổi", 48, 1030, 984, 94, Palette.Green, Color.white, 28);
            Label(p, "SettingsResult", "", 48, 1150, 984, 120, 26, Palette.Muted);
            p.sizeDelta = new Vector2(0, 1350);
        }
        void BuildGarden(RectTransform p)
        {
            Label(p, "GardenTitle", "Khu vườn", 48, 14, 700, 72, 44, Palette.Ink, true);
            Label(p, "GardenCount", "", 750, 31, 280, 43, 25, Palette.Muted, false, TextAlignmentOptions.Right);
            Label(p, "AttentionCount", "", 48, 100, 984, 50, 28, Palette.Muted);
            Button(p, "AddPlant", "+  Thêm cây", 48, 164, 984, 144, Palette.Green, Color.white, 36);
            Node(p, "PlantRoster", 48, 340, 984, 100);
            p.sizeDelta = new Vector2(0, 1100);
        }
        void BuildDetail(RectTransform p)
        {
            Label(p, "DetailTitle", "Cà chua 1", 48, 12, 750, 76, 49, Palette.Ink, true);
            Button(p, "Refresh", "Làm mới", 812, 16, 220, 70, Color.white, Palette.Green, 25);
            Label(p, "UpdateAge", "Chưa có dữ liệu", 48, 94, 980, 50, 34, Palette.Muted);
            var hero = Node(p, "PlantHero", 48, 166, 984, 700);
            ModelImage(hero, "TwinViewport", 248, 0, 488, 610);
            Label(hero, "TwinOfflineBadge", "?  Thiếu dữ liệu · Giữ hình gần nhất", 0, 568, 984, 50, 34, Palette.Muted, false, TextAlignmentOptions.Center);
            var health = Box(hero, "HealthCard", 0, 625, 984, 70, Color.clear, 0);
            Label(health, "HealthEyebrow", "Sức khỏe", 0, 10, 300, 43, 34, Palette.Muted);
            Label(health, "HealthValue", "—  Thiếu dữ liệu", 344, 8, 640, 50, 37, Palette.Ink, true, TextAlignmentOptions.TopRight);
            Box(health, "HealthDivider", 0, 68, 984, 1, Palette.Line, 0);
            Label(hero, "DiseaseCap", "", 0, 699, 984, 51, 34, Palette.Amber);
            Label(p, "SectionMetrics", "Điều kiện hiện tại", 48, 911, 984, 57, 35, Palette.Ink, true);
            string[] keys = { "Soil", "Temperature", "Humidity", "Light" }; string[] labels = { "Độ ẩm đất", "Nhiệt độ", "Độ ẩm không khí", "Ánh sáng" };
            IconKind[] icons = { IconKind.Drop, IconKind.Thermometer, IconKind.Air, IconKind.Sun };
            for (int i = 0; i < 4; i++)
            {
                var card = Box(p, keys[i] + "Card", 48 + i % 2 * 504, 991 + i / 2 * 156, 480, 136, Color.white, 10);
                Icon(card, keys[i] + "Icon", 25, 23, 29, 29, icons[i], Palette.Green);
                Label(card, keys[i] + "Label", labels[i], 73, 18, 380, 49, 34, Palette.Muted);
                Label(card, keys[i] + "Value", "—", 25, 68, 427, 62, 43, Palette.Ink, true);
            }
            var alerts = Box(p, "AlertsCard", 48, 1320, 984, 84, Palette.Hex("E9EDE4"), 8);
            Label(alerts, "AlertsText", "Chưa có cảnh báo", 24, 13, 936, 60, 34, Palette.Muted);
            var charts = Box(p, "ChartCard", 48, 1428, 984, 338, Color.white, 10);
            Label(charts, "ChartTitle", "24 giờ qua", 26, 21, 900, 52, 33, Palette.Ink, true);
            Label(charts, "ChartLegend", "Độ ẩm đất (%)", 26, 85, 430, 50, 34, Palette.Green);
            Label(charts, "TempLegend", "Nhiệt độ (°C)", 516, 85, 430, 50, 34, Palette.Amber);
            Node(charts, "SoilChart", 26, 145, 430, 110).gameObject.AddComponent<SparklineGraphic>().color = Palette.Green;
            Node(charts, "TempChart", 516, 145, 430, 110).gameObject.AddComponent<SparklineGraphic>().color = Palette.Amber;
            Label(charts, "ChartEmpty", "Chưa có dữ liệu", 28, 164, 925, 54, 34, Palette.Muted, false, TextAlignmentOptions.Center);
            Label(charts, "ChartHours", "24h trước               Hiện tại", 26, 285, 920, 48, 34, Palette.Muted);
            var pump = Box(p, "PumpCard", 48, 1790, 984, 468, Color.white, 10);
            Label(pump, "PumpTitle", "Tưới nước", 26, 22, 900, 55, 35, Palette.Ink, true);
            Label(pump, "PumpDuration", "Thời lượng  5 giây", 26, 90, 900, 44, 34, Palette.Muted);
            var sliderRoot = Node(pump, "DurationSlider", 26, 151, 932, 66);
            var slider = sliderRoot.gameObject.AddComponent<Slider>(); slider.minValue = 1; slider.maxValue = 30; slider.wholeNumbers = true; slider.value = 5;
            Box(sliderRoot, "SliderTrack", 0, 27, 932, 10, Palette.Line, 5);
            var area = Node(sliderRoot, "HandleArea", 20, 0, 892, 66);
            var handle = Box(area, "SliderHandle", 0, 0, 42, 42, Palette.Green, 21);
            handle.pivot = new Vector2(.5f, .5f); handle.anchorMin = Vector2.zero; handle.anchorMax = new Vector2(0, 1); handle.sizeDelta = new Vector2(42, -24); handle.anchoredPosition = Vector2.zero;
            slider.handleRect = handle; slider.targetGraphic = handle.GetComponent<Graphic>();
            Button(pump, "PumpOn", "Bắt đầu tưới", 26, 238, 584, 90, Palette.Green, Color.white, 28);
            Button(pump, "PumpOff", "Dừng bơm", 632, 238, 326, 90, Palette.Hex("F6ECE8"), Palette.Red, 28);
            Label(pump, "PumpStatus", "Chọn thời lượng và xác nhận để bắt đầu.", 26, 348, 932, 101, 34, Palette.Muted);
            Label(p, "HistoryTitle", "Lịch sử kiểm tra lá", 48, 2296, 984, 59, 35, Palette.Ink, true);
            Label(p, "HistoryNote", "Kết quả tham khảo · cần xác nhận lại trên cây", 48, 2364, 984, 47, 34, Palette.Muted);
            Label(p, "HistoryEmpty", "Chưa có lần kiểm tra nào.", 48, 2436, 984, 65, 34, Palette.Muted);
            for (int i = 0; i < 5; i++)
            {
                var row = Button(p, "Diagnosis" + i, "", 48, 2436 + i * 124, 984, 108, Color.white, Palette.Ink);
                Label(row, "DiagnosisName" + i, "", 24, 13, 935, 43, 37, Palette.Ink, true);
                Label(row, "DiagnosisMeta" + i, "", 24, 62, 935, 44, 34, Palette.Muted);
            }
            p.sizeDelta = new Vector2(0, 3040);
        }
    }
}
