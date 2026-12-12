using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.Net;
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
        PumpBinding pumpConfirmation;
        string pumpConfirmationPlant;
        public string CurrentPage => page;
        public string SelectedPlant => selected;
        public GardenStore State => store;
        internal string FeaturedPlantId { get; private set; }
        public void Preview(GardenStore preview, string panel)
        {
            Collect();
            EnsurePlantManagement();
            InitializeMobileLayout();
            if (store != preview) { rosterSignature = null; FeaturedPlantId = null; }
            store = preview; Navigate(panel); Render();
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
            for (int i = 0; i < 4; i++)
            {
                var button = Button(nav, "Tab" + names[i], "", i * 270 + 17, 14, 236, 126, Color.white, Palette.Ink);
                Icon(button, "TabIcon" + names[i], 94, 9, 48, 48, MobileTabIcons[i], i == 0 ? Palette.Green : Palette.Muted);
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
            var rt = Node(p, n, x, y, w, h); var t = rt.gameObject.AddComponent<TextMeshProUGUI>(); t.font = font; t.richText = false; t.text = value; t.fontSize = size; t.color = color;
            t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal; t.alignment = alignment; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.Normal; t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }
        void Icon(Transform p, string n, float x, float y, float w, float h, IconKind kind, Color color)
        { var rt = Node(p, n, x, y, w, h); var icon = rt.gameObject.AddComponent<IconGraphic>(); icon.kind = kind; icon.color = color; icon.raycastTarget = false; }
        RectTransform Button(Transform p, string n, string value, float x, float y, float w, float h, Color background, Color foreground, int size = 30)
        {
            var rt = Box(p, n, x, y, w, h, background, 40); var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = rt.GetComponent<Graphic>();
            LiquidControls.Style(b);
            if (!string.IsNullOrEmpty(value)) Label(rt, n + "Text", value, 18, 0, w - 36, h, size, foreground, true, TextAlignmentOptions.Center);
            return rt;
        }
        void Input(Transform p, string n, string placeholder, float x, float y, float w, float h, bool password)
        {
            var rt = Box(p, n, x, y, w, h, Palette.Recessed, 38); var input = rt.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = rt.GetComponent<SurfaceGraphic>();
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
        void Collect() { foreach (var text in GetComponentsInChildren<TMP_Text>(true)) text.richText = false; nodes.Clear(); foreach (var t in GetComponentsInChildren<RectTransform>(true)) nodes[t.name] = t.gameObject; }
        T C<T>(string name) where T : Component => nodes[name].GetComponent<T>();
        void Text(string n, string value)
        {
            var label = C<TMP_Text>(n);
            if (label.text == value) return;
            label.text = value;
            if (n == "PumpStatus" || (detailBody && label.transform.IsChildOf(detailBody))) detailLayoutDirty = true;
            if (n == "PlantFormError")
            {
                bool hasError = !string.IsNullOrEmpty(value);
                Set(n, hasError); Set("PlantFormErrorGroup", hasError); LayoutPlantFormContent();
                if (!hasError) revealPlantFormError = false;
            }
            else if (n == "PlantFormNote") LayoutPlantFormContent();
            else if (n == "SettingsResult" || n == "ModeNote") LayoutSettings(mobileSize.x - 2 * mobileGutter);
            else if (n == "MarkerSheetTitle" || n == "MarkerSheetIdentity" || n == "MarkerPrintHelp" || n == "MarkerSheetStatus") LayoutMarkerSheet();
        }
        void Set(string n, bool value) { if (nodes.TryGetValue(n, out var go)) go.SetActive(value); }
        void Bind(string name, Action action) => C<Button>(name).onClick.AddListener(() => action());
        void Awake()
        {
            if (transform.Find("Canvas") == null) Build(font); else Collect();
            lifetime = new CancellationTokenSource();
            EnsurePlantManagement();
            InitializeMobileLayout();
        }
        async void Start()
        {
            try
            {
                var startToken = lifetime.Token;
                while (ServiceLocator.App?.Store == null) { startToken.ThrowIfCancellationRequested(); await Task.Yield(); }
                startToken.ThrowIfCancellationRequested();
                if (!this) return;
                app = ServiceLocator.App; app.ServicesChanged += ConnectStore; app.Error += ShowAppError;
                ConnectStore();
                if (arPlaceholder)
                {
                    Set("Backdrop", false); Set("Header", false); Set("Navigation", false); Set("ARPanel", false);
                    var ar = gameObject.AddComponent<ArGardenRuntime>();
                    ar.Initialize(font, () => OpenMainPage("Garden"), id => { selected = id; OpenMainPage("Detail"); });
                }
                selected = NavigationState.SelectedPlantId;
                Bind("TabGarden", () => OpenMainPage("Garden")); Bind("TabDetail", () => OpenMainPage("Detail")); Bind("TabSettings", () => OpenMainPage("Settings"));
                Bind("TabAR", OpenArTab);
                Bind("ARBack", () => OpenMainPage("Garden"));
                C<Slider>("DurationSlider").onValueChanged.AddListener(v => { seconds = (int)v; Text("PumpDuration", $"Thời lượng  {seconds} giây"); });
                Bind("PumpOn", ConfirmPump); Bind("PumpOff", () => _ = SendPump("off"));
                Bind("ModalCancel", CloseModal);
                Bind("ModalConfirm", () => { var action = confirmAction; CloseModal(); action?.Invoke(); });
                Bind("Refresh", () => _ = RefreshDetail());
                BindSettings();
                for (int i = 0; i < 5; i++) { int index = i; Bind("Diagnosis" + i, () => ShowDiagnosis(index)); }
                if (!arPlaceholder && NavigationState.ReturningFromAr)
                {
                    NavigationState.ReturningFromAr = false;
                    SetTabSelection(ArTab, false);
                }
                Navigate(arPlaceholder ? "ARPanel" : NavigationState.MainPage);
            }
            catch (OperationCanceledException) { }
        }
        void ConnectStore()
        {
            DisconnectStore(); store = app.Store;
            CancelDetailRequest();
            ++formGeneration; rosterSignature = null; FeaturedPlantId = null; mapPage = 0;
            Set("PlantForm", false); CloseMarkerSheet();
            CloseModal();
            store.OnPlantUpdated += PlantChanged; store.OnDeviceStatus += PlantChanged;
            store.OnPumpEvent += PumpChanged; store.OnConnectionChanged += Render;
            C<Toggle>("MockToggle").onValueChanged.RemoveListener(RenderToggle);
            C<Toggle>("MockToggle").onValueChanged.AddListener(RenderToggle);
            if (!savingSettings) LeaveSettings();
            C<TMP_InputField>("URLInput").SetTextWithoutNotify(app.Config.apiBaseUrl);
            C<TMP_InputField>("KeyInput").SetTextWithoutNotify(app.Config.apiKey);
            C<Toggle>("MockToggle").SetIsOnWithoutNotify(app.Config.useMock);
            RenderToggle(app.Config.useMock); Render();
        }
        void RenderToggle(bool value)
        {
            var track = C<SurfaceGraphic>("SettingsToggleTrack");
            track.color = value ? Palette.Green : Palette.Line;
            track.SetFinish(value ? SurfaceFinish.Primary : SurfaceFinish.Glass, 15 * mobileUnit);
            var handle = C<SurfaceGraphic>("ToggleCheck");
            Place(handle.rectTransform, (value ? 33 : 7) * mobileUnit, 13 * mobileUnit, 22 * mobileUnit, 22 * mobileUnit);
            handle.color = value ? Palette.OnGreen : Palette.Ink;
            handle.SetFinish(SurfaceFinish.LiquidGlass, 11 * mobileUnit);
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
            "sent" => c.Action == "off" ? "Đã gửi lệnh dừng · đang chờ xác nhận." : "Đã gửi lệnh tưới · đang chờ xác nhận.",
            "accepted" => c.Action == "off" ? "Đang chờ xác nhận dừng bơm." : $"Đang tưới ({c.Duration} giây) · thiết bị đã nhận lệnh.",
            "done" => c.Action == "off" || c.StopReason == "off_cmd" ? "Đã dừng bơm." : "Tưới xong. Bơm nghỉ 60 giây.",
            "rejected" => "Từ chối: " + (c.Reason == "cooldown" ? "bơm đang nghỉ" : "đang có lệnh tưới"),
            "timeout" => "Không phản hồi. Chưa xác nhận bơm đã tắt; có thể bấm Dừng bơm.", _ => "Chưa rõ trạng thái lệnh."
        };
        public void Navigate(string name)
        {
            if (arPlaceholder && name != "ARPanel" && Application.isPlaying) { OpenMainPage(name); return; }
            arTabPending = false;
            CloseModelViewer();
            if (!arPlaceholder && name != "ARPanel" && Application.isPlaying) NavigationState.MainPage = name;
            Set("Header", name == "Garden");
            C<RectTransform>("Pages").offsetMax = new Vector2(0, name == "Garden" ? -185 : 0);
            string previous = activeTab == ArTab && !arPlaceholder ? "AR" : page;
            if (page == "Settings" && name != "Settings") LeaveSettings();
            if (page == "Detail" && name != "Detail") CancelDetailRequest();
            bool enteringGarden = name == "Garden" && page != "Garden";
            page = name;
            if (enteringGarden && store != null)
            {
                reconsiderFeaturedPlant = true;
                Render();
            }
            RefreshMobileLayout();
            foreach (string panel in new[] { "Garden", "Detail", "Settings", "ARPanel" }) Set(panel, panel == name && !arPlaceholder);
            MoveToTab(previous, name);
            if (name == "Detail") _ = RefreshDetail();
        }
        void OpenMainPage(string name)
        {
            NavigationState.MainPage = name; NavigationState.SelectedPlantId = selected;
            if (arPlaceholder)
            {
                NavigationState.ReturningFromAr = true;
                SceneManager.LoadScene("Main");
            }
            else Navigate(name);
        }
        public void Select(string id)
        {
            if (store?.Plant(id) == null) return;
            if (markerPlant != null && markerPlant != id) CloseMarkerSheet();
            CloseModelViewer();
            selected = id; NavigationState.SelectedPlantId = id; Render(); OpenMainPage("Detail");
            C<ScrollRect>("Detail").verticalNormalizedPosition = 1;
        }
        public void Toast(string message) { Text("ToastText", message); Set("Toast", true); toastUntil = Time.unscaledTime + 5; }
        void ShowAppError(string message)
        {
            if (page != "Settings" || !savingSettings) Toast(message);
        }
        void Update()
        {
            if (!arPlaceholder && UnityEngine.InputSystem.Keyboard.current?.escapeKey.wasPressedThisFrame == true)
                HandleMainBack();
            if (Time.unscaledTime > toastUntil) Set("Toast", false);
            if (Time.unscaledTime < nextUpdate || store == null) return;
            nextUpdate = Time.unscaledTime + .5f;
            if (page != "Settings" || !lastSettingsInput) Render();
        }
        void HandleMainBack()
        {
            if (nodes["ModelViewer"].activeInHierarchy) return; // The full-screen model owns its Back action.
            if (nodes["Modal"].activeInHierarchy) { CloseModal(); return; }
            if (nodes["MarkerSheet"].activeInHierarchy) { CloseMarkerSheet(); return; }
            if (nodes["PlantForm"].activeInHierarchy)
            {
                var name = C<TMP_InputField>("PlantNameInput");
                if (name.isFocused) name.DeactivateInputField(); else ClosePlantForm();
                return;
            }
            if (page == "Settings" && connectionSettingsExpanded)
            {
                if (lastSettingsInput)
                {
                    lastSettingsInput.DeactivateInputField();
                    return;
                }
                connectionSettingsExpanded = false;
                ResetSettingsFeedback();
                LayoutSettings(mobileSize.x - 2 * mobileGutter);
                return;
            }
            if (page == "Garden" && (arrangingMap || editingMap))
            {
                arrangingMap = editingMap = false;
                movingPlant = null;
                rosterSignature = null;
                Render();
                return;
            }
            if (page == "Detail" || page == "Settings") OpenMainPage("Garden");
        }
        void Render()
        {
            if (store == null) return;
            BlockRejectedMarkerSheet();
            RenderRoster();
            if (store.Plant(selected) == null)
            {
                var replacement = store.Plants.FirstOrDefault()?.Id;
                if (selected != replacement)
                {
                    CloseModelViewer();
                    CancelDetailRequest();
                    CloseModal();
                    selected = replacement;
                    NavigationState.SelectedPlantId = selected;
                    CloseMarkerSheet();
                    if (page == "Detail" && selected != null) _ = LoadDetailForSelection(refreshRoster: false);
                }
            }
            int plantCount = store.Plants.Count();
            bool synchronized = store.Roster == RosterStatus.Synchronized;
            Text("GardenCount", synchronized || plantCount > 0 ? $"{plantCount:00} cây" : "");
            int needsAttention = store.Plants.Count(p => p.Health?.State == "warning" || p.Health?.State == "critical" || store.CareAlerts(p.Id).Count > 0);
            string rosterAttention = synchronized ? needsAttention > 0 ? $"{needsAttention} cây cần chú ý" : "Chưa có cây cần chú ý"
                : plantCount > 0 ? "Danh sách đã lưu" : "";
            Text("AttentionCount", rosterAttention);
            C<TMP_Text>("AttentionCount").color = synchronized && needsAttention > 0 ? Palette.Amber : Palette.Muted;
            Text("EmptyGarden", store.Roster switch
            {
                RosterStatus.Synchronized => "Chưa có cây nào.\nThêm cây để tạo marker đầu tiên.",
                RosterStatus.Pending => "Đang tải danh sách cây…",
                _ => "Chưa tải được danh sách cây.\nKiểm tra kết nối trong Cài đặt."
            });
            RenderConnectionStatus();
            var now = DateTimeOffset.UtcNow;
            int plantIndex = 0;
            foreach (var plant in store.Plants)
            {
                plantIndex++; string id = plant.Id;
                string state = plant?.Health?.State ?? "unknown"; Color color = Palette.State(state);
                C<TMP_Text>("MapShape" + id).color = color;
                bool watering = Watering(plant);
                bool stale = plant.Latest != null && !TimeFmt.ReadingIsFresh(plant.Latest, now);
                C<Graphic>("CardBadge" + id).color = watering ? Palette.Recessed : state switch
                {
                    "healthy" => Palette.Raised, "warning" => Palette.AmberSurface, "critical" => Palette.DangerSurface, _ => Palette.Recessed
                };
                string name = plant?.Name ?? "Cây " + plantIndex;
                Text("MapName" + id, name);
                Text("MapSoil" + id, TimeFmt.PinMetric(plant?.Latest));
                Text("MapShape" + id, HealthBadge.Shape(state));
                bool showMetric = TimeFmt.PinMetric(plant?.Latest) != "—";
                C<TMP_Text>("MapShape" + id).enabled = showMetric;
                C<TMP_Text>("MapSoil" + id).enabled = showMetric;
                C<TMP_Text>("MapShape" + id).alpha = plant != null && store.CareAlerts(id).Count > 0 ? .6f + .4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2)) : 1;
                Text("CardName" + id, name);
                Text("CardStatus" + id, watering ? "Đang tưới" : stale ? "Số đo cũ" : HealthBadge.Label(state));
                C<TMP_Text>("CardStatus" + id).color = watering ? Palette.Water : stale ? Palette.Amber : color;
                C<WateringEffect>("V3Plant" + id + "Water").SetWatering(watering);
                C<WateringEffect>("V3Map" + id + "Water").SetWatering(watering);
                var metric = TimeFmt.CardMetric(plant?.Latest);
                string label = metric.Value == "—" ? "Chưa có số đo" : id == FeaturedPlantId ? metric.Label :
                    plant?.Latest?.Soil != null ? "Độ ẩm đất" : "Nhiệt độ";
                Text("CardSoilLabel" + id, label);
                Text("CardSoil" + id, metric.Value);
                C<TMP_Text>("CardSoil" + id).color = stale ? Palette.Muted : Palette.Ink;

            }
            var p = store.Plant(selected);
            if (p == null) CloseModal();
            if (pumpConfirmation != null && !store.MatchesPumpBinding(pumpConfirmationPlant, pumpConfirmation))
            {
                CloseModal(); Toast("Cảm biến của cây đã đổi. Hãy mở lại xác nhận tưới.");
            }
            bool connected = ConnectedForPump;
            bool online = p?.DeviceOnline == true && connected;
            bool fresh = TimeFmt.ReadingIsFresh(p?.Latest, now);
            bool healthKnown = online && fresh && p.Health?.Value != null;
            Text("DetailTitle", p?.Name ?? "Chọn một cây");
            string age = TimeFmt.Age(p?.Latest?.Time, now);
            Text("UpdateAge", p == null ? "Chưa có dữ liệu" : p.DeviceId == null ? "Chưa ghép cảm biến" :
                (!connected ? "Mất kết nối · " : !online ? "Cảm biến ngoại tuyến · " : p.Latest == null ? "" : fresh ? "Cập nhật " : "Số đo cũ · ") + age);
            Set("DetailPlantEmpty", p == null);
            Set("OpenModelViewer", p != null && portraitStage);
            bool showTwinBadge = p != null && (!healthKnown || p.Health?.State == "unknown");
            detailLayoutDirty |= nodes["TwinOfflineBadge"].activeSelf != showTwinBadge;
            Set("TwinOfflineBadge", showTwinBadge);
            Text("HealthValue", healthKnown ? $"{p.Health.Value.Value * 100:0}/100 · {HealthBadge.Label(p.Health.State)}" : "—  Thiếu dữ liệu");
            C<TMP_Text>("HealthValue").color = Palette.State(healthKnown ? p.Health.State : "unknown");
            C<WateringEffect>("TwinViewportWater").SetWatering(Watering(p));
            Text("HealthEyebrow", Watering(p) ? "Đang tưới" : "Sức khỏe");
            Text("DiseaseCap", healthKnown && p.Health.DiseaseCapped ? "! Bị giới hạn do bệnh · cần kiểm tra lại cây" : "");
            Text("SoilValue", TimeFmt.Metric(p?.Latest?.Soil, "%")); Text("TemperatureValue", TimeFmt.Metric(p?.Latest?.Temperature, "°C"));
            Text("HumidityValue", TimeFmt.Metric(p?.Latest?.Humidity, "%")); Text("LightValue", store.LightMetric(p));
            foreach (string sensorValue in new[] { "SoilValue", "TemperatureValue", "HumidityValue", "LightValue" })
                C<TMP_Text>(sensorValue).color = online && fresh ? Palette.Ink : Palette.Muted;
            var alerts = p == null ? Array.Empty<Alert>() : store.CareAlerts(selected);
            Text("AlertsText", p == null ? "Chưa có dữ liệu cảnh báo" : alerts.Count > 0
                ? string.Join("\n", alerts.Select(a => "! " + a.Message)) : "Chưa có cảnh báo đang mở");
            C<Graphic>("AlertsCard").color = alerts.Count > 0 ? Palette.AmberSurface : Palette.Recessed;
            C<TMP_Text>("AlertsText").color = alerts.Count > 0 ? Palette.Amber : Palette.Muted;
            string attention = healthKnown && (p.Health.State == "critical" || p.Health.State == "warning")
                ? HealthBadge.Label(p.Health.State) : alerts.Count > 0 ? $"{alerts.Count} cảnh báo đang mở" : "";
            Text("DetailAttention", attention);
            C<TMP_Text>("DetailAttention").color = healthKnown && p.Health.State == "critical" ? Palette.Red : Palette.Amber;
            var points = SparklineGraphic.DaySlots(p == null ? null : store.Readings(selected)?.Points, DateTimeOffset.UtcNow);
            string soil = C<SparklineGraphic>("SoilChart").Set(points.Select(r => r?.Soil), "%");
            string temp = C<SparklineGraphic>("TempChart").Set(points.Select(r => r?.Temperature), "°C");
            bool empty = soil == "—" && temp == "—";
            Text("SoilRange", empty ? "" : soil);
            Text("TempRange", empty ? "" : temp);
            Text("ChartHours", empty ? "" : "Mỗi điểm là trung bình 15 phút");
            Set("ChartEmpty", empty);
            var list = p == null ? Array.Empty<Diagnosis>() : store.Diagnoses(selected);
            Set("HistoryEmpty", list.Count == 0);
            int visibleDiagnoses = Math.Min(5, list.Count);
            detailLayoutDirty |= diagnosisCount != visibleDiagnoses || nodes["ManagePlant"].activeSelf != (p != null);
            diagnosisCount = visibleDiagnoses;
            Set("ManagePlant", p != null);
            if (plantActionsId != selected)
            {
                plantActionsId = selected;
                plantActionsExpanded = false;
            }
            Set("EditPlant", plantActionsExpanded);
            Set("DeletePlant", plantActionsExpanded);
            Text("PlantActionsToggleText", plantActionsExpanded ? "Thu gọn" : "Chỉnh sửa");
            for (int i = 0; i < 5; i++)
            {
                Set("Diagnosis" + i, i < list.Count);
                if (i >= list.Count) continue;
                var d = list[i]; Text("DiagnosisName" + i, d.Uncertain ? "Chưa chắc chắn · Chụp lại lá" : "Gợi ý: " + d.LabelVi);
                Text("DiagnosisMeta" + i, TimeFmt.Vietnam(d.CreatedAt));
            }
            int retry = store.RetryAfter(selected);
            C<Button>("PumpOn").interactable = CanConfirmPump(p);
            C<Button>("PumpOff").interactable = PumpBinding.From(p) != null && !store.PumpPending(selected, "off");
            var command = store.LastCommand(selected);
            bool priority = p?.Latest?.PumpOn == true || store.Busy(selected) || store.PumpPending(selected, "on") ||
                store.PumpPending(selected, "off") || store.PumpUncertain(selected) || store.AwaitingStop(selected);
            detailLayoutDirty |= stopFirst != priority;
            stopFirst = priority;
            if (store.PumpPending(selected, "off")) Text("PumpStatus", "Đang gửi lệnh dừng…");
            else if (store.AwaitingStop(selected)) Text("PumpStatus", "Đã gửi lệnh dừng · đang chờ xác nhận.");
            else if (store.PumpUncertain(selected)) Text("PumpStatus", "Chưa xác nhận bơm đã tắt. Bạn có thể bấm Dừng bơm. Không tự gửi lại.");
            else if (store.PumpPending(selected, "on")) Text("PumpStatus", "Đang gửi lệnh tưới…");
            else if (store.PumpError(selected) != null) Text("PumpStatus", store.PumpError(selected));
            else if (p?.DeviceId == null) Text("PumpStatus", "Chưa ghép cảm biến.");
            else if (!online) Text("PumpStatus", "Thiết bị hoặc kết nối đang ngoại tuyến.");
            else if (p.Latest?.PumpOn == true && !store.Busy(selected)) Text("PumpStatus", fresh ? "Cảm biến báo bơm đang tưới." : "Số đo cuối báo bơm đang tưới.");
            else if (retry > 0 && !store.Busy(selected)) Text("PumpStatus", $"Bơm đang nghỉ · còn {retry} giây.");
            else if (command != null) Text("PumpStatus", PumpMessage(command));
            else if (!fresh) Text("PumpStatus", "Chưa có số đo mới để bắt đầu tưới.");
            else Text("PumpStatus", "");
            if (page == "Detail" && detailLayoutDirty) LayoutDetail();
        }
        void CancelDetailRequest()
        {
            var previous = detailLifetime;
            detailLifetime = null;
            detailRequestPlant = null;
            previous?.Cancel();
            SetDetailRefreshState(false);
            Set("Loading", false);
        }

        Task RefreshDetail() => LoadDetailForSelection(refreshRoster: true);

        async Task LoadDetailForSelection(bool refreshRoster)
        {
            if (app == null || selected == null || (detailLifetime != null && detailRequestPlant == selected)) return;
            CancelDetailRequest();
            using var request = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token, app.Token);
            detailLifetime = request;
            var ct = request.Token;
            var id = selected;
            detailRequestPlant = id;
            var source = store;
            SetDetailRefreshState(true);
            Set("Loading", page != "Detail");
            try
            {
                if (app.InitialRoster is { IsCompleted: false } startup) await startup;
                else if (refreshRoster) await app.Refresh(ct);
                ct.ThrowIfCancellationRequested();
                if (store == source && app.Store == source && selected == id && source.Plant(id) != null)
                    await app.LoadDetail(id, ct);
            }
            catch (OperationCanceledException) { }
            finally
            {
                if (this != null && detailLifetime == request)
                {
                    detailLifetime = null;
                    detailRequestPlant = null;
                    SetDetailRefreshState(false);
                    Set("Loading", false);
                }
            }
        }
        void CloseModal()
        {
            Set("Modal", false); confirmAction = null; pumpConfirmation = null; pumpConfirmationPlant = null;
        }
        bool ConnectedForPump => store.Connection == ConnectionMode.Live || store.Connection == ConnectionMode.Polling || store.Connection == ConnectionMode.Mock;
        bool CanConfirmPump(PlantSummary plant) => ConnectedForPump && plant?.DeviceOnline == true && PumpBinding.From(plant) != null &&
            TimeFmt.ReadingIsFresh(plant.Latest, DateTimeOffset.UtcNow) && store.CanStartPump(plant.Id);

        void ConfirmPump()
        {
            string id = selected; int duration = Mathf.Clamp(seconds, 1, 30); var source = store; var plant = source.Plant(id);
            if (!CanConfirmPump(plant)) return;
            var binding = PumpBinding.From(plant);
            pumpConfirmation = binding; pumpConfirmationPlant = id;
            Text("ModalTitle", "Tưới cho " + plant.Name + "?");
            Finish("ModalConfirm", Palette.Green, SurfaceFinish.Primary, 48);
            Text("ModalConfirmText", "Xác nhận tưới");
            C<TMP_Text>("ModalConfirmText").color = Palette.OnGreen;
            string channel = AvailableDevice.ChannelId.IsMatch(binding.DeviceId) ? new AvailableDevice { Id = binding.DeviceId }.DisplayName + "\n" : "";
            Text("ModalText", $"{channel}Tưới {duration} giây, sau đó nghỉ ít nhất 60 giây.\n\nKhi có kết nối, bạn có thể bấm Dừng bơm bất kỳ lúc nào.");
            Set("ModalConfirm", true);
            confirmAction = () => { if (store == source && app.Store == source && selected == id) _ = SendPump("on", id, duration, binding); };
            FitDialog(true); Set("Modal", true);
        }
        async Task SendPump(string action, string id = null, int duration = 0, PumpBinding expected = null)
        {
            id ??= selected; var source = store;
            if (source.PumpPending(id, action)) return;
            if (action == "on" && source.MatchesPumpBinding(id, expected) && !CanConfirmPump(source.Plant(id)))
            {
                Toast("Chưa thể tưới. Kiểm tra số đo, kết nối và trạng thái bơm.");
                return;
            }
            try
            {
                var request = app.Pump(id, action, duration, lifetime.Token, expected); Render();
                var result = await request;
                if (this == null || lifetime.IsCancellationRequested || store != source) return;
                if (!result.Ok && selected == id && (expected == null || source.MatchesPumpBinding(id, expected) || result.Error.Code == "PLANT_CHANGED"))
                    Toast(action == "off" ? "Chưa dừng được. " + result.Error.Message :
                        source.PumpUncertain(id) ? "Chưa xác nhận bơm đã tắt. Có thể bấm Dừng bơm; không tự gửi lại." : result.Error.Message);
            }
            catch (OperationCanceledException) { }
            finally { if (this != null) Render(); }
        }

        void ShowDiagnosis(int index)
        {
            var list = store.Diagnoses(selected); if (index >= list.Count) return; var d = list[index];
            CloseModal();
            Text("ModalTitle", d.Uncertain ? "Chụp lại để kiểm tra" : "Gợi ý: " + d.LabelVi);
            string body = d.Uncertain ? "Chưa thể nhận diện từ ảnh này.\n\nChụp lại một lá rõ nét, đủ sáng; tránh bóng tối và nền rối." : d.Advice?.Summary + "\n" + string.Join("\n", d.Advice?.Actions ?? Array.Empty<string>());
            body += "\n\nGợi ý tự động có thể sai. Hãy kiểm tra trực tiếp trước khi xử lý cây.";
            Text("ModalText", body); Set("ModalConfirm", false); FitDialog(false); Set("Modal", true);
        }
        bool Watering(PlantSummary plant) => ConnectedForPump && plant?.DeviceOnline == true && plant.Latest?.PumpOn == true &&
            TimeFmt.ReadingIsFresh(plant.Latest, DateTimeOffset.UtcNow);
        void FitDialog(bool confirmation) => LayoutDetailDialog(confirmation);
        public void PreviewDiagnosis(int index) => ShowDiagnosis(index);
        void OnDestroy()
        {
            ClearRefreshAccessibility();
            if (markerTexture) Destroy(markerTexture);
            lifetime?.Cancel(); detailLifetime?.Cancel(); DisconnectStore();
            if (app != null) { app.ServicesChanged -= ConnectStore; app.Error -= ShowAppError; }
            lifetime?.Dispose();
        }
    }
}
