using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.State;
using SmartGarden.Util;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed partial class GardenAppView : MonoBehaviour
    {
        public TMP_FontAsset font;
        public bool arPlaceholder;
        readonly Dictionary<string, GameObject> nodes = new Dictionary<string, GameObject>();
        AppBootstrap app; GardenStore store;
        CancellationTokenSource lifetime, detailLifetime;
        string selected = "plant-01", page = "Garden";
        int seconds = 5;
        float nextUpdate, toastUntil;
        Action confirmAction;
        public string CurrentPage => page;
        public string SelectedPlant => selected;
        public void Preview(GardenStore preview, string panel)
        {
            Collect(); store = preview; Navigate(panel); Render();
        }

        public void Build(TMP_FontAsset uiFont)
        {
            font = uiFont;
            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);
            canvasObject.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920); scaler.matchWidthOrHeight = 0;
            var backdrop = Box(canvasObject.transform, "Backdrop", 0, 0, 1080, 1920, Palette.Paper, 0);
            Stretch(backdrop); var safe = Node(canvasObject.transform, "SafeArea", 0, 0, 1080, 1920); Stretch(safe); safe.gameObject.AddComponent<SafeArea>();
            var header = Node(safe, "Header", 0, 0, 1080, 190);
            Label(header, "Brand", "Smart Garden", 48, 22, 740, 73, 44, Palette.Ink, true);
            Label(header, "BrandNote", "Khu vườn của tôi", 48, 103, 740, 42, 25, Palette.Muted);
            Box(header, "ConnectionPill", 770, 43, 262, 63, Color.white, 10);
            Label(header, "ConnectionLabel", "Dữ liệu mẫu", 779, 52, 244, 44, 23, Palette.Green, false, TextAlignmentOptions.Center);
            var panels = Node(safe, "Pages", 0, 185, 1080, 1550);
            panels.anchorMax = new Vector2(1, 1); panels.anchorMin = new Vector2(0, 0); panels.offsetMin = new Vector2(0, 158); panels.offsetMax = new Vector2(0, -185);
            var garden = Scroll(panels, "Garden", 1490); BuildGarden(garden);
            var detail = Scroll(panels, "Detail", 2470); BuildDetail(detail);
            var settings = Scroll(panels, "Settings", 1660); BuildSettings(settings);
            var ar = Scroll(panels, "ARPanel", 1300); BuildAR(ar);
            var nav = Box(safe, "Navigation", 0, 1760, 1080, 160, Color.white, 0);
            nav.anchorMin = Vector2.zero; nav.anchorMax = new Vector2(1, 0); nav.pivot = new Vector2(.5f, 0); nav.anchoredPosition = Vector2.zero; nav.sizeDelta = new Vector2(0, 158);
            Box(nav, "NavLine", 48, 0, 984, 2, Palette.Line, 0);
            string[] tabs = { "Vườn", "Cây", "AR", "Cài đặt" }; string[] names = { "Garden", "Detail", "AR", "Settings" };
            IconKind[] kinds = { IconKind.Garden, IconKind.Chart, IconKind.AR, IconKind.Settings };
            for (int i = 0; i < 4; i++)
            {
                var button = Button(nav, "Tab" + names[i], "", i * 270 + 17, 14, 236, 126, Color.white, Palette.Ink);
                Icon(button, "TabIcon" + names[i], 94, 9, 48, 48, kinds[i], i == 0 ? Palette.Green : Palette.Muted);
                Label(button, "TabLabel" + names[i], tabs[i], 0, 69, 236, 42, 26, Palette.Muted, true, TextAlignmentOptions.Center);
            }
            var toast = Box(safe, "Toast", 48, 1540, 984, 112, Palette.Ink, 24);
            toast.anchorMin = toast.anchorMax = new Vector2(0, 0); toast.pivot = new Vector2(0, 0); toast.anchoredPosition = new Vector2(48, 176);
            Label(toast, "ToastText", "", 28, 14, 928, 84, 26, Color.white);
            var modal = Box(safe, "Modal", 0, 0, 1080, 1920, new Color(.08f, .09f, .08f, .38f), 0); Stretch(modal);
            var card = Box(modal, "ModalCard", 48, 350, 984, 1100, Color.white, 20);
            card.anchorMin = card.anchorMax = new Vector2(.5f, .5f); card.pivot = new Vector2(.5f, .5f); card.anchoredPosition = Vector2.zero;
            Label(card, "ModalTitle", "Xác nhận tưới", 48, 40, 880, 64, 42, Palette.Ink, true);
            Label(card, "ModalText", "", 48, 130, 880, 760, 29, Palette.Muted);
            Button(card, "ModalCancel", "Đóng", 48, 950, 420, 100, Palette.Hex("ECF1E8"), Palette.Ink);
            Button(card, "ModalConfirm", "Xác nhận", 500, 950, 436, 100, Palette.Green, Color.white);
            var loading = Box(safe, "Loading", 220, 320, 640, 100, Palette.Ink, 26);
            Label(loading, "LoadingText", "Đang tải dữ liệu…", 25, 18, 590, 64, 29, Color.white, true, TextAlignmentOptions.Center);
            Collect(); Set("Modal", false); Set("Toast", false); Set("Loading", false);
            Set("Detail", false); Set("Settings", false); Set("ARPanel", false);
            if (arPlaceholder) { Set("Garden", false); Set("ARPanel", true); }
        }
        void BuildAR(RectTransform p)
        {
            Icon(p, "ARHero", 450, 170, 180, 180, IconKind.AR, Palette.Green);
            Label(p, "ARTitle", "Khu vườn qua camera", 48, 420, 984, 120, 58, Palette.Ink, true, TextAlignmentOptions.Center);
            Label(p, "ARNote", "Tính năng đang được chuẩn bị.\nBạn vẫn có thể theo dõi cây trong Vườn.", 85, 585, 910, 170, 31, Palette.Muted, false, TextAlignmentOptions.Center);
            Button(p, "ARBack", "Về khu vườn", 218, 845, 644, 110, Palette.Green, Color.white);
        }
        public RectTransform Node(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)); go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform; rt.anchorMin = rt.anchorMax = new Vector2(0, 1); rt.pivot = new Vector2(0, 1); rt.anchoredPosition = new Vector2(x, -y); rt.sizeDelta = new Vector2(w, h); return rt;
        }
        RectTransform Box(Transform p, string n, float x, float y, float w, float h, Color color, float radius)
        { var rt = Node(p, n, x, y, w, h); var g = rt.gameObject.AddComponent<SurfaceGraphic>(); g.color = color; g.radius = radius; return rt; }
        TextMeshProUGUI Label(Transform p, string n, string value, float x, float y, float w, float h, int size, Color color, bool bold = false, TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft)
        {
            var rt = Node(p, n, x, y, w, h); var t = rt.gameObject.AddComponent<TextMeshProUGUI>(); t.font = font; t.text = value; t.fontSize = size; t.color = color;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal; t.alignment = alignment; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }
        void Icon(Transform p, string n, float x, float y, float w, float h, IconKind kind, Color color)
        { var rt = Node(p, n, x, y, w, h); var icon = rt.gameObject.AddComponent<IconGraphic>(); icon.kind = kind; icon.color = color; icon.raycastTarget = false; }
        RectTransform Button(Transform p, string n, string value, float x, float y, float w, float h, Color background, Color foreground, int size = 30)
        {
            var rt = Box(p, n, x, y, w, h, background, 10); var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = rt.GetComponent<Graphic>();
            var colors = b.colors; colors.disabledColor = new Color(.68f, .72f, .66f); colors.pressedColor = new Color(.8f, .86f, .78f); b.colors = colors;
            if (!string.IsNullOrEmpty(value)) Label(rt, n + "Text", value, 18, 0, w - 36, h, size, foreground, true, TextAlignmentOptions.Center);
            return rt;
        }
        void Input(Transform p, string n, string placeholder, float x, float y, float w, float h, bool password)
        {
            var rt = Box(p, n, x, y, w, h, Color.white, 24); var input = rt.gameObject.AddComponent<TMP_InputField>();
            var textArea = Node(rt, n + "Area", 24, 12, w - 48, h - 24); textArea.gameObject.AddComponent<RectMask2D>();
            var text = Label(textArea, n + "Text", "", 0, 0, w - 48, h - 24, 30, Palette.Ink, false, TextAlignmentOptions.MidlineLeft);
            var hint = Label(textArea, n + "Hint", placeholder, 0, 0, w - 48, h - 24, 27, Palette.Muted, false, TextAlignmentOptions.MidlineLeft);
            input.textViewport = textArea; input.textComponent = text; input.placeholder = hint; input.contentType = password ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.Standard;
            input.characterLimit = password ? 512 : 256; input.lineType = TMP_InputField.LineType.SingleLine;
        }
        RectTransform Scroll(Transform parent, string name, float height)
        {
            var outer = Node(parent, name, 0, 0, 1080, 1500); Stretch(outer); var scroll = outer.gameObject.AddComponent<ScrollRect>(); scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 45;
            var viewport = Node(outer, name + "Viewport", 0, 0, 1080, 1500); Stretch(viewport); viewport.gameObject.AddComponent<RectMask2D>(); viewport.gameObject.AddComponent<Image>().color = Color.clear;
            var content = Node(viewport, name + "Content", 0, 0, 1080, height); content.anchorMax = new Vector2(1, 1); content.sizeDelta = new Vector2(0, height);
            scroll.viewport = viewport; scroll.content = content; return content;
        }
        public static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }
        void Collect() { nodes.Clear(); foreach (var t in GetComponentsInChildren<RectTransform>(true)) nodes[t.name] = t.gameObject; }
        T C<T>(string name) where T : Component => nodes[name].GetComponent<T>();
        void Text(string n, string value) => C<TMP_Text>(n).text = value;
        void Set(string n, bool value) { if (nodes.TryGetValue(n, out var go)) go.SetActive(value); }
        void Bind(string name, Action action) => C<Button>(name).onClick.AddListener(() => action());
        void Awake()
        {
            if (transform.Find("Canvas") == null) Build(font); else Collect();
            lifetime = new CancellationTokenSource();
        }
        async void Start()
        {
            try
            {
                var startToken = lifetime.Token;
                while (ServiceLocator.App?.Store == null) { startToken.ThrowIfCancellationRequested(); await Task.Yield(); }
                startToken.ThrowIfCancellationRequested();
                if (!this) return;
                app = ServiceLocator.App; app.ServicesChanged += ConnectStore; app.Error += Toast;
                ConnectStore();
                if (arPlaceholder)
                {
                    Set("Backdrop", false); Set("Header", false); Set("Navigation", false); Set("ARPanel", false);
                    var ar = gameObject.AddComponent<ArGardenRuntime>();
                    ar.Initialize(font, () => OpenMainPage("Garden"), id => { selected = id; OpenMainPage("Detail"); });
                }
                selected = NavigationState.SelectedPlantId;
                Bind("TabGarden", () => OpenMainPage("Garden")); Bind("TabDetail", () => OpenMainPage("Detail")); Bind("TabSettings", () => OpenMainPage("Settings"));
                Bind("TabAR", () => SceneManager.LoadScene("AR"));
                Bind("ARBack", () => OpenMainPage("Garden"));
                for (int i = 1; i <= 2; i++)
                {
                    string id = "plant-0" + i; Bind("MapPlant" + id, () => Select(id)); Bind("PlantCard" + id, () => Select(id));
                }
                C<Slider>("DurationSlider").onValueChanged.AddListener(v => { seconds = (int)v; Text("PumpDuration", $"Thời lượng  {seconds} giây"); });
                Bind("PumpOn", ConfirmPump); Bind("PumpOff", () => _ = SendPump("off"));
                Bind("ModalCancel", () => Set("Modal", false)); Bind("ModalConfirm", () => { Set("Modal", false); var action = confirmAction; confirmAction = null; action?.Invoke(); });
                Bind("Refresh", () => _ = RefreshDetail());
                Bind("TestHealth", () => _ = TestHealth()); Bind("SaveSettings", () => _ = SaveSettings());
                for (int i = 0; i < 5; i++) { int index = i; Bind("Diagnosis" + i, () => ShowDiagnosis(index)); }
                Navigate(arPlaceholder ? "ARPanel" : NavigationState.MainPage);
                if (!arPlaceholder) await RefreshDetail();
            }
            catch (OperationCanceledException) { }
        }
        void ConnectStore()
        {
            DisconnectStore(); store = app.Store;
            Set("Modal", false); confirmAction = null;
            store.OnPlantUpdated += PlantChanged; store.OnDeviceStatus += PlantChanged;
            store.OnPumpEvent += PumpChanged; store.OnConnectionChanged += Render;
            C<Toggle>("MockToggle").onValueChanged.RemoveListener(RenderToggle);
            C<Toggle>("MockToggle").onValueChanged.AddListener(RenderToggle);
            C<TMP_InputField>("URLInput").text = app.Config.apiBaseUrl; C<TMP_InputField>("KeyInput").text = app.Config.apiKey; C<Toggle>("MockToggle").isOn = app.Config.useMock;
            RenderToggle(app.Config.useMock); Render();
        }
        void RenderToggle(bool value)
        {
            C<Graphic>("MockToggle").color = value ? Palette.Green : Palette.Line;
            var handle = C<RectTransform>("ToggleCheck"); handle.anchoredPosition = new Vector2(value ? 60 : 10, -13);
        }
        void DisconnectStore()
        {
            if (store == null) return;
            store.OnPlantUpdated -= PlantChanged; store.OnDeviceStatus -= PlantChanged; store.OnPumpEvent -= PumpChanged; store.OnConnectionChanged -= Render;
        }
        void PlantChanged(string id) => Render();
        void PumpChanged(CommandStatus c) => Render();
        static string PumpMessage(CommandStatus c) => c.Status switch
        {
            "sent" => "Đang gửi…", "accepted" => $"Đang tưới ({c.Duration} giây)",
            "done" => c.Action == "off" || c.StopReason == "off_cmd" ? "Đã dừng bơm." : "Tưới xong. Bơm nghỉ 60 giây.",
            "rejected" => "Từ chối: " + (c.Reason == "cooldown" ? "bơm đang nghỉ" : "đang có lệnh tưới"),
            "timeout" => "Không phản hồi. Chưa xác nhận bơm đã tắt; có thể bấm Dừng bơm.", _ => "Chưa rõ trạng thái lệnh."
        };
        public void Navigate(string name)
        {
            if (arPlaceholder && name != "ARPanel" && Application.isPlaying) { OpenMainPage(name); return; }
            if (!arPlaceholder && name != "ARPanel" && Application.isPlaying) NavigationState.MainPage = name;
            Set("Header", name == "Garden");
            C<RectTransform>("Pages").offsetMax = new Vector2(0, name == "Garden" ? -185 : 0);
            page = name; foreach (string panel in new[] { "Garden", "Detail", "Settings", "ARPanel" }) Set(panel, panel == name && !arPlaceholder);
            foreach (string tab in new[] { "Garden", "Detail", "AR", "Settings" })
            {
                bool active = tab == name || tab == "AR" && name == "ARPanel";
                C<Graphic>("Tab" + tab).color = Color.white;
                C<TMP_Text>("TabLabel" + tab).color = active ? Palette.Green : Palette.Muted;
                C<IconGraphic>("TabIcon" + tab).color = active ? Palette.Green : Palette.Muted;
            }
            if (name == "Detail") _ = RefreshDetail();
        }
        void OpenMainPage(string name)
        {
            NavigationState.MainPage = name; NavigationState.SelectedPlantId = selected;
            if (arPlaceholder) SceneManager.LoadScene("Main"); else Navigate(name);
        }
        public void Select(string id) { selected = id; NavigationState.SelectedPlantId = id; Render(); OpenMainPage("Detail"); }
        public void Toast(string message) { Text("ToastText", message); Set("Toast", true); toastUntil = Time.unscaledTime + 5; }
        void Update()
        {
            if (Time.unscaledTime > toastUntil) Set("Toast", false);
            if (Time.unscaledTime < nextUpdate || store == null) return;
            nextUpdate = Time.unscaledTime + .5f; Render();
        }
        void Render()
        {
            if (store == null) return;
            int plantCount = store.Plants.Count();
            Text("GardenCount", $"{plantCount:00} cây" + (plantCount > 0 ? " · Cà chua" : ""));
            Text("AttentionCount", store.Plants.Count(p => p.Health?.State == "warning" || p.Health?.State == "critical") + " cây cần chú ý");
            Text("ConnectionLabel", store.Connection switch { ConnectionMode.Mock => "Dữ liệu mẫu", ConnectionMode.Live => "Đã kết nối", ConnectionMode.Polling => "Đồng bộ", ConnectionMode.Connecting => "Đang kết nối…", _ => "Mất kết nối" });
            C<Graphic>("ConnectionPill").color = store.Connection == ConnectionMode.Offline ? Palette.Hex("F9E9E2") : Palette.Hex("E3ECDF");
            for (int i = 1; i <= 2; i++)
            {
                string id = "plant-0" + i; var plant = store.Plant(id);
                string state = plant?.Health?.State ?? "unknown"; Color color = Palette.State(state);
                C<Graphic>("MapPlant" + id).color = Color.white;
                C<TMP_Text>("MapShape" + id).color = color;
                C<Graphic>("CardBadge" + id).color = state == "unknown" ? Palette.Line : state == "healthy" ? Palette.Hex("E9F0E7") : Palette.Hex("FBF0DC");
                var mapButton = C<RectTransform>("MapPlant" + id); var map = C<RectTransform>("GardenMap");
                mapButton.anchoredPosition = plant?.Map != null
                    ? new Vector2(Mathf.Clamp01(plant.Map.X) * map.rect.width - 110, -Mathf.Clamp01(plant.Map.Y) * map.rect.height + 110)
                    : new Vector2(i == 1 ? 120 : 584, -20);
                string name = plant?.Name ?? "Cây " + i;
                Text("MapName" + id, name); Text("MapSoil" + id, TimeFmt.PinMetric(plant?.Latest)); Text("MapShape" + id, HealthBadge.Shape(state));
                C<TMP_Text>("MapShape" + id).alpha = plant != null && store.Alerts(id).Count > 0 ? .6f + .4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2)) : 1;
                bool watering = Watering(plant);
                Text("CardName" + id, name); Text("CardStatus" + id, watering ? "Đang tưới" : HealthBadge.Label(state));
                C<TMP_Text>("CardStatus" + id).color = watering ? Palette.Hex("2E7E96") : color;
                C<WateringEffect>("V3Plant" + id + "Water").SetWatering(watering);
                C<WateringEffect>("V3Map" + id + "Water").SetWatering(watering);
                var metric = TimeFmt.CardMetric(plant?.Latest); Text("CardSoilLabel" + id, metric.Label); Text("CardSoil" + id, metric.Value);

            }
            var p = store.Plant(selected);
            if (p == null) { Set("Modal", false); confirmAction = null; }
            Text("DetailTitle", p?.Name ?? "Chọn một cây"); Text("UpdateAge", p == null ? "Chưa có dữ liệu" : (p.DeviceOnline ? "Cập nhật " : "Ngoại tuyến · ") + TimeFmt.Age(p.Latest?.Time, DateTimeOffset.UtcNow));
            Set("TwinOfflineBadge", p == null || !p.DeviceOnline || p.Health?.Value == null || p.Health?.State == "unknown" || store.Connection == ConnectionMode.Offline || store.Connection == ConnectionMode.Connecting);
            Text("HealthValue", p?.Health?.Value == null ? "—  Thiếu dữ liệu" : $"{p.Health.Value.Value * 100:0}/100 · {HealthBadge.Label(p.Health.State)}");
            C<TMP_Text>("HealthValue").color = Palette.State(p?.Health?.State);
            C<WateringEffect>("TwinViewportWater").SetWatering(Watering(p));
            Text("HealthEyebrow", Watering(p) ? "Đang tưới" : "Sức khỏe");
            Text("DiseaseCap", p?.Health?.DiseaseCapped == true ? "! Bị giới hạn do bệnh · cần kiểm tra lại cây" : "");
            Text("SoilValue", TimeFmt.Metric(p?.Latest?.Soil, "%")); Text("TemperatureValue", TimeFmt.Metric(p?.Latest?.Temperature, "°C"));
            Text("HumidityValue", TimeFmt.Metric(p?.Latest?.Humidity, "%")); Text("LightValue", TimeFmt.Metric(p?.Latest?.Light, " lux", "#,0"));
            var alerts = p == null ? Array.Empty<Alert>() : store.Alerts(selected); Text("AlertsText", p == null ? "Chưa có dữ liệu cảnh báo" : alerts.Count > 0 ? "! " + string.Join(" · ", alerts.Select(a => a.Message)) : "Chưa có cảnh báo đang mở");
            C<Graphic>("AlertsCard").color = alerts.Count > 0 ? Palette.Hex("FFF1D9") : Palette.Hex("E5EDDF");
            var series = p == null ? null : store.Readings(selected); bool hasSeries = series?.Points?.Any(r => r.Soil.HasValue || r.Temperature.HasValue) == true;
            Set("ChartEmpty", !hasSeries);
            C<SparklineGraphic>("SoilChart").Set(series?.Points?.Select(r => r.Soil) ?? Array.Empty<float?>());
            C<SparklineGraphic>("TempChart").Set(series?.Points?.Select(r => r.Temperature) ?? Array.Empty<float?>());
            var list = p == null ? Array.Empty<Diagnosis>() : store.Diagnoses(selected);
            Set("HistoryEmpty", list.Count == 0);
            C<RectTransform>("DetailContent").sizeDelta = new Vector2(0, 2436 + Mathf.Max(1, Math.Min(5, list.Count)) * 124 + 48);
            for (int i = 0; i < 5; i++)
            {
                Set("Diagnosis" + i, i < list.Count);
                if (i >= list.Count) continue;
                var d = list[i]; Text("DiagnosisName" + i, d.Uncertain ? "Chưa chắc chắn · Chụp lại lá" : "Gợi ý: " + d.LabelVi);
                Text("DiagnosisMeta" + i, TimeFmt.Vietnam(d.CreatedAt));
            }
            bool connected = store.Connection == ConnectionMode.Live || store.Connection == ConnectionMode.Polling || store.Connection == ConnectionMode.Mock;
            bool online = p?.DeviceOnline == true && connected;
            int retry = store.RetryAfter(selected); bool cooling = retry > 0;
            C<Button>("PumpOn").interactable = online && store.CanStartPump(selected);
            C<Button>("PumpOff").interactable = online && !store.PumpPending(selected, "off");
            if (store.PumpUncertain(selected)) Text("PumpStatus", "Không phản hồi. Chưa xác nhận bơm đã tắt; có thể bấm Dừng bơm khi có kết nối. Không tự gửi lại.");
            else if (store.PumpPending(selected, "on") || store.PumpPending(selected, "off")) Text("PumpStatus", store.PumpPending(selected, "off") ? "Đang gửi lệnh dừng…" : "Đang gửi…");
            else if (!online) Text("PumpStatus", "Thiết bị hoặc kết nối đang ngoại tuyến.");
            else if (store.PumpError(selected) != null) Text("PumpStatus", store.PumpError(selected));
            else if (cooling && !store.Busy(selected)) Text("PumpStatus", $"Bơm đang nghỉ · còn {retry} giây.");
            else if (store.LastCommand(selected) is CommandStatus command) Text("PumpStatus", PumpMessage(command));
            else Text("PumpStatus", p?.Latest?.PumpOn == true ? "Đang tưới." : "Chọn thời lượng và xác nhận để bắt đầu.");
        }
        async Task RefreshDetail()
        {
            if (app == null) return;
            detailLifetime?.Cancel(); detailLifetime?.Dispose(); detailLifetime = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, app.Token);
            var request = detailLifetime; var ct = request.Token; var id = selected; Set("Loading", true);
            try { await app.Refresh(ct); await app.LoadDetail(id, ct); }
            catch (OperationCanceledException) { }
            finally { if (this != null && detailLifetime == request) Set("Loading", false); }
        }
        void ConfirmPump()
        {
            string id = selected; int duration = seconds;
            Text("ModalTitle", "Tưới cho " + (store.Plant(id)?.Name ?? "cây") + "?");
            Text("ModalText", $"Bơm sẽ tưới trong {duration} giây, sau đó nghỉ ít nhất 60 giây.\n\nBạn có thể bấm Dừng bơm bất kỳ lúc nào khi có kết nối.");
            Set("ModalConfirm", true); confirmAction = () => _ = SendPump("on", id, duration); FitDialog(true); Set("Modal", true);
        }
        async Task SendPump(string action, string id = null, int duration = 0)
        {
            id ??= selected; if (store.PumpPending(id, action)) return;
            try
            {
                var request = app.Pump(id, action, duration, lifetime.Token); Render();
                var result = await request;
                if (this == null || lifetime.IsCancellationRequested) return;
                if (!result.Ok && selected == id) Toast(store.PumpUncertain(id) ? "Chưa xác nhận bơm đã tắt. Có thể bấm Dừng bơm; không tự gửi lại." : result.Error.Message);
            }
            catch (OperationCanceledException) { }
            finally { if (this != null) Render(); }
        }
        async Task TestHealth()
        {
            string url = C<TMP_InputField>("URLInput").text.Trim();
            if (!AppConfig.ValidUrl(url)) { Text("SettingsResult", "Nhập địa chỉ http:// hoặc https:// hợp lệ, không kèm đường dẫn."); return; }
            C<Button>("TestHealth").interactable = false; Text("SettingsResult", "Đang kiểm tra kết nối…");
            try
            {
                using var api = new Net.HttpGardenApi(url, C<TMP_InputField>("KeyInput").text);
                var result = await api.CheckHealth(lifetime.Token);
                Text("SettingsResult", result.Ok && result.Value.Status == "ok" ? "+ Máy chủ đã sẵn sàng. Lưu cài đặt để bắt đầu." : result.Ok ? "Máy chủ đang gián đoạn. Vui lòng thử lại sau." : result.Error.Message);
            }
            catch (OperationCanceledException) { }
            finally { if (this != null) C<Button>("TestHealth").interactable = true; }
        }
        async Task SaveSettings()
        {
            string url = C<TMP_InputField>("URLInput").text.Trim(), key = C<TMP_InputField>("KeyInput").text;
            bool mock = C<Toggle>("MockToggle").isOn;
            if (!AppConfig.ValidUrl(url)) { Toast("Địa chỉ máy chủ chưa hợp lệ."); return; }
            if (!mock && string.IsNullOrWhiteSpace(key)) { Toast("Nhập khóa truy cập để kết nối khu vườn."); return; }
            detailLifetime?.Cancel(); app.Config.Save(url, key, mock); Set("Loading", true);
            try { await app.Restart(); Text("SettingsResult", "Đã lưu cài đặt."); Toast("Đã lưu cài đặt."); }
            catch (OperationCanceledException) { }
            finally { if (this != null) Set("Loading", false); }
        }
        void ShowDiagnosis(int index)
        {
            var list = store.Diagnoses(selected); if (index >= list.Count) return; var d = list[index];
            Text("ModalTitle", d.Uncertain ? "Chụp lại để kiểm tra" : "Gợi ý: " + d.LabelVi);
            string body = d.Uncertain ? "Chưa thể nhận diện từ ảnh này.\n\nChụp lại một lá rõ nét, đủ sáng; tránh bóng tối và nền rối." : d.Advice?.Summary + "\n" + string.Join("\n", d.Advice?.Actions ?? Array.Empty<string>());
            body += "\n\nGợi ý tự động có thể sai. Hãy kiểm tra trực tiếp trước khi xử lý cây.";
            Text("ModalText", body); Set("ModalConfirm", false); FitDialog(false); Set("Modal", true);
        }
        bool Watering(PlantSummary plant) => plant?.DeviceOnline == true && plant.Latest?.PumpOn == true && store.Connection != ConnectionMode.Offline;
        void FitDialog(bool confirmation)
        {
            var title = C<TMP_Text>("ModalTitle"); var body = C<TMP_Text>("ModalText");
            float titleHeight = Mathf.Max(64, title.GetPreferredValues(title.text, 880, 0).y + 4);
            float bodyHeight = Mathf.Clamp(body.GetPreferredValues(body.text, 880, 0).y + 10, 84, 1000);
            title.rectTransform.sizeDelta = new Vector2(880, titleHeight);
            body.rectTransform.anchoredPosition = new Vector2(48, -(40 + titleHeight + 20)); body.rectTransform.sizeDelta = new Vector2(880, bodyHeight);
            float buttonY = 40 + titleHeight + 20 + bodyHeight + 32;
            C<RectTransform>("ModalCard").sizeDelta = new Vector2(984, buttonY + 100 + 40);
            var close = C<RectTransform>("ModalCancel"); close.anchoredPosition = new Vector2(48, -buttonY); close.sizeDelta = new Vector2(confirmation ? 420 : 888, 100);
            C<RectTransform>("ModalCancelText").sizeDelta = new Vector2(confirmation ? 384 : 852, 100);
            C<RectTransform>("ModalConfirm").anchoredPosition = new Vector2(500, -buttonY);
        }
        public void PreviewDiagnosis(int index) => ShowDiagnosis(index);
        void OnDestroy()
        {
            lifetime?.Cancel(); detailLifetime?.Cancel(); DisconnectStore();
            if (app != null) { app.ServicesChanged -= ConnectStore; app.Error -= Toast; }
            lifetime?.Dispose(); detailLifetime?.Dispose();
        }
    }
}
