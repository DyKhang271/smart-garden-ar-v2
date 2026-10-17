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
            var fx = Node(rt, name + "Water", 0, 0, w, h).gameObject.AddComponent<WateringEffect>(); fx.raycastTarget = false;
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
            Label(p, "GardenTitle", "Cây của bạn", 48, 14, 700, 72, 44, Palette.Ink, true);
            Label(p, "GardenCount", "02 cây · Cà chua", 750, 31, 280, 43, 25, Palette.Muted, false, TextAlignmentOptions.Right);
            Box(p, "FilterUnderline", 48, 118, 150, 4, Palette.Green, 2);
            Label(p, "GardenFilter", "Tất cả", 48, 83, 230, 42, 27, Palette.Green, true);
            Label(p, "AttentionCount", "1 cây cần chú ý", 257, 83, 600, 42, 26, Palette.Muted);
            for (int i = 0; i < 2; i++)
            {
                string id = "plant-0" + (i + 1); float x = 48 + i * 504;
                var card = Button(p, "PlantCard" + id, "", x, 164, 480, 756, Color.white, Palette.Ink);
                Label(card, "CardName" + id, "Cà chua " + (i + 1), 28, 25, 420, 55, 34, Palette.Ink, true);
                var badge = Box(card, "CardBadge" + id, 28, 92, 265, 48, Palette.Hex("E9F0E7"), 5);
                Label(badge, "CardStatus" + id, "Thiếu dữ liệu", 12, 5, 242, 40, 23, Palette.Muted);
                ModelImage(card, "V3Plant" + id, 32, 154, 416, 430);
                Box(card, "CardDivider" + id, 28, 594, 424, 1, Palette.Line, 0);
                Label(card, "CardSoilLabel" + id, "Độ ẩm đất", 28, 621, 340, 41, 25, Palette.Muted);
                Label(card, "CardSoil" + id, "—", 28, 664, 300, 67, 45, Palette.Ink, true);
                Label(card, "CardArrow" + id, "›", 385, 666, 55, 60, 44, Palette.Green, false, TextAlignmentOptions.Center);
            }
            Label(p, "MapSection", "Sơ đồ bố trí", 48, 973, 800, 63, 36, Palette.Ink, true);
            var mapCard = Box(p, "MapCard", 48, 1065, 984, 456, Color.white, 18);
            Label(mapCard, "MapTitle", "Khu vườn 01", 28, 22, 760, 43, 25, Palette.Muted);
            var map = Node(mapCard, "GardenMap", 28, 82, 928, 305); map.gameObject.AddComponent<RectMask2D>();
            Box(map, "GardenPath", 450, 15, 28, 265, Palette.Hex("E9ECE5"), 5);
            for (int i = 0; i < 2; i++)
            {
                string id = "plant-0" + (i + 1);
                var pin = Button(map, "MapPlant" + id, "", i == 0 ? 120 : 584, 20, 220, 270, Color.white, Palette.Ink);
                ModelImage(pin, "V3Map" + id, 34, 0, 152, 195);
                Label(pin, "MapShape" + id, i == 0 ? "+" : "!", 172, 158, 38, 43, 28, Palette.Green, true, TextAlignmentOptions.Center);
                Label(pin, "MapName" + id, "Cà chua " + (i + 1), 0, 205, 220, 41, 27, Palette.Ink, true, TextAlignmentOptions.Center);
                Label(pin, "MapSoil" + id, "—", 0, 247, 220, 36, 23, Palette.Muted, false, TextAlignmentOptions.Center);
            }
            Label(mapCard, "MapNote", "Chọn cây để xem chi tiết", 28, 397, 925, 39, 23, Palette.Muted, false, TextAlignmentOptions.Center);
            p.sizeDelta = new Vector2(0, 1570);
        }
        void BuildDetail(RectTransform p)
        {
            Label(p, "DetailTitle", "Cà chua 1", 48, 12, 750, 76, 49, Palette.Ink, true);
            Button(p, "Refresh", "Làm mới", 812, 16, 220, 70, Color.white, Palette.Green, 25);
            Label(p, "UpdateAge", "Chưa có dữ liệu", 48, 94, 980, 42, 24, Palette.Muted);
            var hero = Node(p, "PlantHero", 48, 166, 984, 700);
            ModelImage(hero, "TwinViewport", 248, 0, 488, 610);
            Label(hero, "TwinOfflineBadge", "?  Thiếu dữ liệu · Giữ hình gần nhất", 0, 568, 984, 42, 23, Palette.Muted, false, TextAlignmentOptions.Center);
            var health = Box(hero, "HealthCard", 0, 625, 984, 70, Color.clear, 0);
            Label(health, "HealthEyebrow", "Sức khỏe", 0, 10, 300, 43, 26, Palette.Muted);
            Label(health, "HealthValue", "—  Thiếu dữ liệu", 344, 8, 640, 50, 29, Palette.Ink, true, TextAlignmentOptions.TopRight);
            Box(health, "HealthDivider", 0, 68, 984, 1, Palette.Line, 0);
            Label(hero, "DiseaseCap", "", 0, 699, 984, 51, 23, Palette.Amber);
            Label(p, "SectionMetrics", "Điều kiện hiện tại", 48, 911, 984, 57, 35, Palette.Ink, true);
            string[] keys = { "Soil", "Temperature", "Humidity", "Light" }; string[] labels = { "Độ ẩm đất", "Nhiệt độ", "Độ ẩm không khí", "Ánh sáng" };
            IconKind[] icons = { IconKind.Drop, IconKind.Thermometer, IconKind.Air, IconKind.Sun };
            for (int i = 0; i < 4; i++)
            {
                var card = Box(p, keys[i] + "Card", 48 + i % 2 * 504, 991 + i / 2 * 156, 480, 136, Color.white, 10);
                Icon(card, keys[i] + "Icon", 25, 23, 29, 29, icons[i], Palette.Green);
                Label(card, keys[i] + "Label", labels[i], 73, 18, 380, 41, 25, Palette.Muted);
                Label(card, keys[i] + "Value", "—", 25, 68, 427, 62, 43, Palette.Ink, true);
            }
            var alerts = Box(p, "AlertsCard", 48, 1320, 984, 84, Palette.Hex("E9EDE4"), 8);
            Label(alerts, "AlertsText", "Chưa có cảnh báo", 24, 13, 936, 60, 24, Palette.Muted);
            var charts = Box(p, "ChartCard", 48, 1428, 984, 338, Color.white, 10);
            Label(charts, "ChartTitle", "24 giờ qua", 26, 21, 900, 52, 33, Palette.Ink, true);
            Label(charts, "ChartLegend", "Độ ẩm đất (%)", 26, 85, 430, 39, 24, Palette.Green);
            Label(charts, "TempLegend", "Nhiệt độ (°C)", 516, 85, 430, 39, 24, Palette.Amber);
            Node(charts, "SoilChart", 26, 145, 430, 110).gameObject.AddComponent<SparklineGraphic>().color = Palette.Green;
            Node(charts, "TempChart", 516, 145, 430, 110).gameObject.AddComponent<SparklineGraphic>().color = Palette.Amber;
            Label(charts, "ChartEmpty", "Chưa có dữ liệu", 28, 164, 925, 54, 24, Palette.Muted, false, TextAlignmentOptions.Center);
            Label(charts, "ChartHours", "24h trước                                        Hiện tại", 26, 285, 920, 37, 22, Palette.Muted);
            var pump = Box(p, "PumpCard", 48, 1790, 984, 468, Color.white, 10);
            Label(pump, "PumpTitle", "Tưới nước", 26, 22, 900, 55, 35, Palette.Ink, true);
            Label(pump, "PumpDuration", "Thời lượng  5 giây", 26, 90, 900, 44, 26, Palette.Muted);
            var sliderRoot = Node(pump, "DurationSlider", 26, 151, 932, 66);
            var slider = sliderRoot.gameObject.AddComponent<Slider>(); slider.minValue = 1; slider.maxValue = 30; slider.wholeNumbers = true; slider.value = 5;
            Box(sliderRoot, "SliderTrack", 0, 27, 932, 10, Palette.Line, 5);
            var area = Node(sliderRoot, "HandleArea", 20, 0, 892, 66);
            var handle = Box(area, "SliderHandle", 0, 0, 42, 42, Palette.Green, 21);
            handle.pivot = new Vector2(.5f, .5f); handle.anchorMin = Vector2.zero; handle.anchorMax = new Vector2(0, 1); handle.sizeDelta = new Vector2(42, -24); handle.anchoredPosition = Vector2.zero;
            slider.handleRect = handle; slider.targetGraphic = handle.GetComponent<Graphic>();
            Button(pump, "PumpOn", "Bắt đầu tưới", 26, 238, 584, 90, Palette.Green, Color.white, 28);
            Button(pump, "PumpOff", "Dừng bơm", 632, 238, 326, 90, Palette.Hex("F6ECE8"), Palette.Red, 28);
            Label(pump, "PumpStatus", "Chọn thời lượng và xác nhận để bắt đầu.", 26, 348, 932, 101, 24, Palette.Muted);
            Label(p, "HistoryTitle", "Lịch sử kiểm tra lá", 48, 2296, 984, 59, 35, Palette.Ink, true);
            Label(p, "HistoryNote", "Kết quả tham khảo · cần xác nhận lại trên cây", 48, 2364, 984, 47, 24, Palette.Muted);
            Label(p, "HistoryEmpty", "Chưa có lần kiểm tra nào.", 48, 2436, 984, 65, 26, Palette.Muted);
            for (int i = 0; i < 5; i++)
            {
                var row = Button(p, "Diagnosis" + i, "", 48, 2436 + i * 124, 984, 108, Color.white, Palette.Ink);
                Label(row, "DiagnosisName" + i, "", 24, 13, 935, 43, 27, Palette.Ink, true);
                Label(row, "DiagnosisMeta" + i, "", 24, 62, 935, 35, 22, Palette.Muted);
            }
            p.sizeDelta = new Vector2(0, 3040);
        }
    }
}
