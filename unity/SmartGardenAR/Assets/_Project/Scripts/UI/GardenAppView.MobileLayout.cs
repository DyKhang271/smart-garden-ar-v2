using System.Linq;
using SmartGarden.Util;
using TMPro;
using UnityEngine;

namespace SmartGarden.UI
{
    public sealed partial class GardenAppView
    {
        Vector2 mobileSize;
        float mobileGutter = 48, mobileWidthDp = 360;
        // A device preview can override density without changing the production CanvasScaler.
        float previewWidthDp;
        float mobileUnit = 3, mobileTouchHeight = 144, mobileNavigationHeight = 168, mobileActionHeight = 204;
        bool revealPlantFormError;
        bool mobileLayoutInitialized;
        readonly Vector3[] mobileSafeCorners = new Vector3[4];
        static readonly string[] MobileTabs = { "Garden", "Detail", "AR", "Settings" };
        static readonly IconKind[] MobileTabIcons = { IconKind.Garden, IconKind.Plant, IconKind.AR, IconKind.Settings };
        static readonly string[] ThemeChoices = { "ThemeLight", "ThemeDark" };
        float gardenRosterTop;
        RectTransform detailBody;
        bool detailLayoutDirty;
        SurfaceGraphic tabSelection;
        RectTransform movingPage;
        float pageStarted, pageDistance, tabStarted, tabOrigin;
        int activeTab = -1;
        bool arTabPending;
        const int ArTab = 2;
        const float TabMotionSeconds = .36f;
        const float PageMotionSeconds = .26f;

        void BuildMobilePlantForm(RectTransform overlay)
        {
            var header = Node(overlay, "PlantFormHeader", 0, 0, 1080, 132);
            Button(header, "PlantFormBack", "", 0, 0, 144, 144, Palette.Raised, Palette.Ink);
            Label(header, "PlantFormTitle", "Thêm cây", 48, 24, 984, 84, 72, Palette.Ink, true);
            var content = Scroll(overlay, "PlantFormScroll", 0);
            var flow = content.gameObject.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            flow.childControlHeight = true; flow.childControlWidth = true;
            flow.childForceExpandHeight = false; flow.childForceExpandWidth = true;
            flow.spacing = 24;
            var fit = content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fit.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            var note = Box(content, "PlantFormContext", 0, 0, 984, 1, Palette.Recessed, 48);
            Icon(note, "PlantFormContextIcon", 0, 0, 52, 52, IconKind.Garden, Palette.Green);
            Label(note, "PlantFormNote", "Cây có marker riêng để in và dán lên chậu. Có thể ghép cảm biến sau.", 0, 0, 984, 1, 42, Palette.Muted);
            var name = Box(content, "PlantFormNameGroup", 0, 0, 984, 1, Palette.Surface, 60);
            Label(name, "PlantNameLabel", "Tên cây", 0, 0, 984, 1, 48, Palette.Ink, true);
            Input(name, "PlantNameInput", "Ví dụ: Cà chua ban công", 0, 0, 984, Palette.MobileTouchHeight, false);
            Label(name, "PlantNameHelp", "Từ 1 đến 80 ký tự", 0, 0, 984, 1, 36, Palette.Muted);
            var device = Box(content, "PlantFormDeviceGroup", 0, 0, 984, 1, Palette.Surface, 60);
            Label(device, "PlantDeviceLabel", "Đã lắp cảm biến đất?", 0, 0, 984, 1, 48, Palette.Ink, true);
            Button(device, "PlantDeviceChoice", "Tìm cảm biến", 0, 0, 984, Palette.MobileTouchHeight, Palette.Recessed, Palette.Ink, 42);
            Button(device, "PlantDeviceSkip", "Ghép sau", 0, 0, 984, Palette.MobileTouchHeight, Palette.Raised, Palette.Ink, 42);
            Label(device, "PlantDeviceHelp", "", 0, 0, 984, 1, 42, Palette.Muted);
            Node(device, "PlantDeviceResults", 0, 0, 984, 1);
            var error = Box(content, "PlantFormErrorGroup", 0, 0, 984, 1, Palette.DangerSurface, 42);
            Label(error, "PlantFormError", "", 0, 0, 984, 1, 42, Palette.Red);
            var footer = Box(overlay, "PlantFormActions", 0, 0, 1080, Palette.MobileActionHeight, Palette.Chrome, 0);
            Button(footer, "CancelPlantForm", "Hủy", 48, 30, 300, Palette.MobileTouchHeight, Palette.Surface, Palette.Ink, 42);
            Button(footer, "SavePlantForm", "Lưu cây", 384, 30, 648, Palette.MobileTouchHeight, Palette.Green, Palette.OnGreen, 42);
            Box(footer, "PlantFormActionLine", 0, 0, 1080, 2, Palette.Line, 0).GetComponent<SurfaceGraphic>().raycastTarget = false;
            Collect();
            Set("PlantFormError", false);
            Set("PlantFormErrorGroup", false);
            LayoutPlantFormContent();
        }

        void InitializeMobileLayout()
        {
            if (mobileLayoutInitialized) return;
            mobileLayoutInitialized = true;
            var header = C<RectTransform>("Header");
            Box(header, "BrandTile", 0, 0, 96, 96, Palette.Raised, 30);
            Icon(header, "BrandLeaf", 0, 0, 56, 56, IconKind.Leaf, Palette.Green);
            if (!arPlaceholder && !nodes.ContainsKey("BottomBackdrop"))
            {
                var canvas = GetComponentInChildren<Canvas>();
                var bottom = Box(canvas.transform, "BottomBackdrop", 0, 0, 0, 0, Palette.Chrome, 0);
                Bottom(bottom, mobileNavigationHeight);
                bottom.SetSiblingIndex(C<RectTransform>("SafeArea").GetSiblingIndex());
                bottom.GetComponent<SurfaceGraphic>().raycastTarget = false;
            }
            var navigation = C<RectTransform>("Navigation");
            var navGlass = Box(navigation, "NavGlass", 0, 0, 984, 144, Palette.Surface, 50);
            navGlass.SetAsFirstSibling();
            tabSelection = Box(navigation, "TabSelection", 0, 0, 100, 100, Palette.Green, 43).GetComponent<SurfaceGraphic>();
            tabSelection.transform.SetSiblingIndex(1);
            tabSelection.raycastTarget = false;
            tabSelection.SetFinish(SurfaceFinish.LiquidSelection, 43);
            tabSelection.gameObject.SetActive(false);
            var pages = C<RectTransform>("Pages");
            if (!pages.GetComponent<UnityEngine.UI.RectMask2D>()) pages.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();

            var content = C<RectTransform>("DetailContent");
            var detailChildren = content.Cast<Transform>().ToArray();
            detailBody = Node(content, "DetailBody", 0, 0, 1080, 3040);
            foreach (var child in detailChildren) child.SetParent(detailBody, false);
            var hero = C<RectTransform>("PlantHero");
            Place(hero, 48, 154, 984, 752);
            Box(hero, "DetailPlantGlass", 0, 0, 984, 752, Palette.Surface, 72).SetAsFirstSibling();
            Label(hero, "DetailPlantEmpty", "Chọn cây trong Vườn để xem mô hình và số đo.", 68, 256, 848, 150,
                38, Palette.Muted, false, TextAlignmentOptions.Center);
            Place(C<RectTransform>("TwinOfflineBadge"), 42, 565, 900, 54);
            var health = C<RectTransform>("HealthCard");
            Place(health, 42, 625, 900, 69);
            Place(C<RectTransform>("HealthEyebrow"), 0, 13, 250, 43);
            Place(C<RectTransform>("HealthValue"), 262, 10, 638, 50);
            Place(C<RectTransform>("HealthDivider"), 0, 0, 900, 2);
            Place(C<RectTransform>("DiseaseCap"), 42, 694, 900, 53);
            BuildModelViewer(C<RectTransform>("SafeArea"), hero);
            BuildDetailReadability(detailBody);
            var marker = C<RectTransform>("MarkerSheetScrollContent");
            Box(marker, "MarkerMount", 108, 258, 864, 864, Palette.Surface, 48).SetAsFirstSibling();
            var settings = C<RectTransform>("SettingsContent");
            var appearance = Box(settings, "ThemeCard", 48, 0, 984, 260, Palette.Surface, 52);
            Label(appearance, "ThemeTitle", "Giao diện", 0, 0, 984, 80, 48, Palette.Ink, true);
            Button(appearance, ThemeChoices[0], "Sáng", 0, 0, 400, 144, Palette.Recessed, Palette.Ink, 42);
            Button(appearance, ThemeChoices[1], "Tối", 0, 0, 400, 144, Palette.Recessed, Palette.Ink, 42);
            var settingsNetwork = Box(settings, "SettingsNetwork", 48, 300, 984, 550, Palette.Surface, 52);
            settingsNetwork.GetComponent<SurfaceGraphic>().raycastTarget = false;
            Button(settings, "EditConnection", "Chỉnh kết nối", 48, 0, 984, 144, Palette.Raised, Palette.Ink, 38);
            Button(settings, "SetupWifi", "Đổi Wi-Fi ESP32", 48, 0, 984, 144, Palette.Raised, Palette.Ink, 38);
            foreach (string name in new[] { "URLLabel", "URLInput", "URLHelp", "KeyLabel", "KeyInput", "KeyHelp" })
                C<RectTransform>(name).SetParent(settingsNetwork, false);
            settingsScroll = C<UnityEngine.UI.ScrollRect>("Settings");
            urlInput = C<TMP_InputField>("URLInput"); keyInput = C<TMP_InputField>("KeyInput");
            urlInput.keyboardType = TouchScreenKeyboardType.URL;
            foreach (var field in new[] { urlInput, keyInput })
            {
                // GameActivity has no native edit box. TMP owns selection; Android still provides the IME.
                field.shouldHideMobileInput = true;
                field.onFocusSelectAll = false;
                field.richText = false;
                field.caretWidth = 2;
                field.textComponent.alignment = TextAlignmentOptions.Left;
                field.textComponent.overflowMode = TextOverflowModes.Overflow;
                field.targetGraphic.raycastTarget = true;
#if UNITY_ANDROID && !UNITY_EDITOR
                field.restoreOriginalTextOnEscape = false; // Back dismisses the IME, not the draft.
#endif
            }
            var toggle = C<RectTransform>("MockToggle");
            var toggleTrack = Box(toggle, "SettingsToggleTrack", 0, 0, 150, 84, Palette.Green, 42);
            toggleTrack.SetAsFirstSibling();
            var toggleSurface = toggleTrack.GetComponent<SurfaceGraphic>();
            toggleSurface.raycastTarget = false;
            toggle.GetComponent<UnityEngine.UI.Toggle>().targetGraphic = toggleSurface;
            Collect();
            Set("RefreshStatus", false);
            ApplyGlassTheme();
            StyleModelViewer();
            var slider = C<UnityEngine.UI.Slider>("DurationSlider");
            Place((RectTransform)slider.transform, 26, 136, 932, 96);
            LiquidControls.Slider(slider, C<SurfaceGraphic>("SliderTrack"), C<SurfaceGraphic>("SliderHandle"),
                Palette.Recessed, Palette.Green);
            for (int i = 0; i < MobileTabs.Length; i++) C<IconGraphic>("TabIcon" + MobileTabs[i]).SetKind(MobileTabIcons[i]);
            AddBackIcon("PlantFormBack", "Quay lại");
            AddBackIcon("CloseMarkerSheet", "Về cây");
            AddBackIcon("ARBack", "Về khu vườn");
            Icon(C<RectTransform>(ThemeChoices[0]), ThemeChoices[0] + "Icon", 0, 0, 0, 0, IconKind.Sun, Palette.Ink);
            Icon(C<RectTransform>(ThemeChoices[1]), ThemeChoices[1] + "Icon", 0, 0, 0, 0, IconKind.Moon, Palette.Ink);
            foreach (string choice in ThemeChoices)
                Icon(C<RectTransform>(choice), choice + "Check", 0, 0, 0, 0, IconKind.Check, Palette.OnGreen);
            Collect();
            Bind("SetupWifi", OpenGardenWifi);
#if UNITY_ANDROID && !UNITY_EDITOR
            Bind("EditConnection", OpenConnectionEditor);
#else
            Bind("EditConnection", () =>
            {
                connectionSettingsExpanded = !connectionSettingsExpanded;
                ResetSettingsFeedback();
                LayoutSettings(mobileSize.x - 2 * mobileGutter);
            });
#endif
            Bind(ThemeChoices[0], () => ChangeTheme(true));
            Bind(ThemeChoices[1], () => ChangeTheme(false));
            RenderThemeChoices();
            RenderToggle(C<UnityEngine.UI.Toggle>("MockToggle").isOn);
            RefreshMobileLayout();
            MoveToTab(null, page);
        }

        void AddBackIcon(string name, string label)
        {
            var button = C<UnityEngine.UI.Button>(name);
            if (nodes.ContainsKey(name + "Text")) Set(name + "Text", false);
            IconGraphic.PlaceIn(button.transform, label, IconKind.Back, Palette.Ink);
        }

        void LayoutBackButton(string name, float x, float y)
        {
            Place(C<RectTransform>(name), x, y, mobileTouchHeight, mobileTouchHeight);
            Finish(name, Palette.Raised, SurfaceFinish.Glass, mobileTouchHeight / 2);
            C<RectTransform>(name).GetComponentInChildren<IconGraphic>().rectTransform.sizeDelta = Vector2.one * (25 * mobileUnit);
        }

        void ChangeTheme(bool light)
        {
            bool previous = Palette.IsLight;
            if (previous == light) return;
            Palette.SaveTheme(light);
            RepaintTheme(previous);
            Finish("Modal", Palette.ModalScrim, SurfaceFinish.Solid, 0);
            RenderThemeChoices();
        }

        void RepaintTheme(bool previous)
        {
            bool light = Palette.IsLight;
            // Serialized and generated views share the semantic colors. Leave photos, markers,
            // and render textures intact while recoloring every existing surface and label.
            foreach (var graphic in GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
            {
                if (graphic is SurfaceGraphic or IconGraphic or TMP_Text or SparklineGraphic)
                    graphic.color = Palette.Retheme(graphic.color, previous, light);
                if (graphic is SurfaceGraphic) graphic.SetVerticesDirty();
            }
            foreach (var control in GetComponentsInChildren<UnityEngine.UI.Selectable>(true))
                LiquidControls.Style(control);
        }

        void RenderThemeChoices()
        {
            for (int i = 0; i < ThemeChoices.Length; i++)
            {
                string choice = ThemeChoices[i];
                bool active = i == (Palette.IsLight ? 0 : 1);
                Finish(choice, active ? Palette.Green : Palette.Recessed,
                    active ? SurfaceFinish.Primary : SurfaceFinish.Glass, 17 * mobileUnit);
                var color = active ? Palette.OnGreen : Palette.Ink;
                C<TMP_Text>(choice + "Text").color = color;
                C<IconGraphic>(choice + "Icon").color = color;
                C<IconGraphic>(choice + "Check").color = color;
                Set(choice + "Check", active);
            }
        }

        void ApplyGlassTheme()
        {
            // Main and AR scenes already serialize the original canvas. Interpret these colors once,
            // then use the same surface finishes for serialized and dynamically created controls.
            RepaintTheme(!Palette.IsLight);
            foreach (var text in GetComponentsInChildren<TMP_Text>(true))
            {
                if (text.color == Palette.Hex("202D26")) text.color = Palette.Ink;
                else if (text.color == Palette.Hex("758078")) text.color = Palette.Muted;
                else if (text.color == Palette.Hex("315B3E")) text.color = Palette.Green;
                else if (text.color == Palette.Hex("A76813")) text.color = Palette.Amber;
                else if (text.color == Palette.Hex("B94939")) text.color = Palette.Red;
            }
            foreach (var icon in GetComponentsInChildren<IconGraphic>(true))
                icon.color = icon.color == Palette.Hex("758078") ? Palette.Muted : Palette.Green;
            foreach (var surface in GetComponentsInChildren<SurfaceGraphic>(true))
            {
                if (surface.color == Color.white && surface.name != "ToggleCheck") surface.color = Palette.Surface;
                else if (surface.color == Palette.Hex("315B3E")) surface.color = Palette.Green;
                else if (surface.color == Palette.Hex("E9ECE5")) surface.color = Palette.Line;
                if (surface.color == Palette.Surface) surface.SetFinish(SurfaceFinish.Glass, 48);
                if (surface.color == Palette.Green) surface.SetFinish(SurfaceFinish.Primary, surface.GetComponent<UnityEngine.UI.Selectable>() ? 44 : surface.radius);
            }
            foreach (string name in new[] { "AddPlant", "SavePlantForm", "SaveMarkerPdf", "ViewPlantMarker", "SaveSettings", "PumpOn", "ModalConfirm" })
            {
                Finish(name, Palette.Green, SurfaceFinish.Primary, 48);
                C<TMP_Text>(name + "Text").color = Palette.OnGreen;
            }
            foreach (string name in new[] { "URLInput", "KeyInput", "PlantNameInput", "PlantDeviceChoice" })
            {
                var surface = Finish(name, Palette.Recessed, SurfaceFinish.Glass, 38);
                var input = surface.GetComponent<TMP_InputField>();
                if (input) input.targetGraphic = surface;
                C<TMP_Text>(name + "Text").color = Palette.Ink;
            }
            foreach (string name in new[] { "Backdrop", "PlantForm", "MarkerSheet" }) Finish(name, Palette.Paper, SurfaceFinish.Atmosphere, 0);
            foreach (string name in new[] { "ConnectionPill", "BrandTile", "NavGlass", "ModalCard", "Toast", "Loading", "MarkerMount" })
                Finish(name, Palette.Surface, SurfaceFinish.RaisedGlass, name == "ConnectionPill" ? 36 : 54);
            foreach (string name in new[] { "PlantFormContext", "PlantFormNameGroup", "PlantFormDeviceGroup", "PlantFormErrorGroup" })
            {
                var graphic = C<SurfaceGraphic>(name);
                graphic.SetFinish(SurfaceFinish.Glass, graphic.radius);
                graphic.raycastTarget = false;
            }
            Finish("DetailPlantGlass", Palette.Surface, SurfaceFinish.LiquidGlass, 72).raycastTarget = false;
            Finish("PlantFormActions", Palette.Chrome, SurfaceFinish.Solid, 0);
            Finish("Navigation", Color.clear, SurfaceFinish.Solid, 0).raycastTarget = false;
            Finish("NavGlass", Palette.Surface, SurfaceFinish.LiquidGlass, 56).raycastTarget = false;
            Finish("TabSelection", Palette.Green, SurfaceFinish.LiquidSelection, 43).raycastTarget = false;
            Finish("NavLine", Color.clear, SurfaceFinish.Solid, 0).raycastTarget = false;
            Finish("Modal", Palette.ModalScrim, SurfaceFinish.Solid, 0);
            Finish("ModalCancel", Palette.Raised, SurfaceFinish.Glass, 40);
            Finish("PumpOff", Palette.Danger, SurfaceFinish.Glass, 40);
            Finish("DeletePlant", Palette.DangerSurface, SurfaceFinish.Glass, 40);
            Finish("HealthDivider", Palette.Line, SurfaceFinish.Solid, 0);
            Finish("ToggleCheck", Palette.Ink, SurfaceFinish.LiquidGlass, 25);
            Finish("MockToggle", Color.clear, SurfaceFinish.Solid, 0);
            Finish("AlertsCard", Palette.Recessed, SurfaceFinish.Glass, 30);
            C<TMP_Text>("PumpOffText").color = Palette.OnDanger;
            C<TMP_Text>("ToastText").color = Palette.Ink;
            C<SurfaceGraphic>("Toast").raycastTarget = false;
            C<TMP_Text>("LoadingText").color = Palette.Ink;
            C<TMP_Text>("Brand").color = Palette.Ink;
            C<TMP_Text>("ConnectionLabel").color = Palette.Green;
            C<TMP_Text>("GardenTitle").color = Palette.Ink;
            Text("GardenTitle", "Khu vườn");
            C<TMP_Text>("GardenCount").color = Palette.Muted;
            C<TMP_Text>("AttentionCount").color = Palette.Muted;
            C<SparklineGraphic>("SoilChart").color = Palette.Green;
            C<SparklineGraphic>("TempChart").color = Palette.Amber;
            foreach (var tab in MobileTabs) Finish("Tab" + tab, Color.clear, SurfaceFinish.Glass, 43);
        }

        SurfaceGraphic Finish(string name, Color color, SurfaceFinish finish, float radius)
        {
            var graphic = C<SurfaceGraphic>(name);
            graphic.color = color;
            graphic.SetFinish(finish, radius);
            return graphic;
        }

        void OnApplicationFocus(bool focused)
        {
            if (focused && mobileLayoutInitialized) RefreshMobileLayout();
        }

        void LateUpdate()
        {
            if (mapNeedsMeasurement && nodes.TryGetValue("MapCard", out var mapCard) && mapCard.activeInHierarchy)
            {
                mapNeedsMeasurement = false;
                LayoutGardenRoster();
            }
            if (!nodes.ContainsKey("PlantFormActions")) return;
            var size = C<RectTransform>("SafeArea").rect.size;
            if (size != mobileSize)
            {
                FinishPageMotion();
                if (page == "Settings" && size.x == mobileSize.x) mobileSize = size;
                else RefreshMobileLayout();
            }
            if (movingPage)
            {
                float progress = Mathf.Clamp01((Time.unscaledTime - pageStarted) / PageMotionSeconds);
                float ease = 1 - Mathf.Pow(1 - progress, 3);
                movingPage.anchoredPosition = Vector2.right * (pageDistance * (1 - ease));
                if (progress >= 1) FinishPageMotion();
            }
            bool settled = DrawTabSelection();
            if (arTabPending && settled)
            {
                arTabPending = false;
                UnityEngine.SceneManagement.SceneManager.LoadScene("AR");
                return;
            }
            if (C<RectTransform>("PlantForm").gameObject.activeInHierarchy)
            {
                if (revealPlantFormError)
                {
                    C<TMP_InputField>("PlantNameInput").DeactivateInputField();
                    C<UnityEngine.UI.ScrollRect>("PlantFormScroll").verticalNormalizedPosition = 0;
                    revealPlantFormError = false;
                }
                else KeepPlantInputVisible();
            }
            if (page == "Settings" || lastSettingsInput) KeepSettingsInputVisible();
            UpdateModelViewer();
            UpdateRefreshAccessibility();
            UpdateBottomBackdrop();
        }

        void RefreshMobileLayout()
        {
            if (!nodes.ContainsKey("PlantFormActions")) return;
            var safe = C<RectTransform>("SafeArea"); mobileSize = safe.rect.size;
            if (mobileSize.x <= 0) return;
            displayMetrics = MobileDisplayMetrics.Read();
            mobileWidthDp = previewWidthDp > 0 ? previewWidthDp : Screen.safeArea.width / displayMetrics.Density;
            if (mobileWidthDp <= 0) return;
            mobileUnit = mobileSize.x / mobileWidthDp;
            mobileTouchHeight = 48 * mobileUnit;
            var navLabel = C<TMP_Text>("TabLabelSettings");
            navLabel.fontSize = MobileText(13);
            float navLabelHeight = Mathf.Max(1.55f * navLabel.fontSize,
                navLabel.GetPreferredValues(navLabel.text, Mathf.Infinity, Mathf.Infinity).y + 4);
            float navButtonHeight = Mathf.Max(mobileTouchHeight, 23 * mobileUnit + navLabelHeight);
            mobileNavigationHeight = navButtonHeight + 8 * mobileUnit;
            mobileActionHeight = mobileTouchHeight + 20 * mobileUnit;
            mobileGutter = (mobileWidthDp < 360 ? 12 : mobileWidthDp < 420 ? 16 : 20) * mobileUnit;
            float width = mobileSize.x, inner = width - mobileGutter * 2;
            var header = C<RectTransform>("Header");
            var brand = C<TMP_Text>("Brand");
            brand.fontSize = MobileText(15);
            brand.alignment = TextAlignmentOptions.MidlineLeft;
            var connection = C<TMP_Text>("ConnectionLabel");
            connection.fontSize = MobileText(13);
            connection.alignment = TextAlignmentOptions.Center;
            float statusWidth = Mathf.Min(inner * .46f, Mathf.Max(108 * mobileUnit, MobileText(13) * 8));
            float statusLabelWidth = statusWidth - 8 * mobileUnit;
            float statusHeight = Mathf.Max(28 * mobileUnit,
                connection.GetPreferredValues("Kết nối hạn chế", statusLabelWidth, Mathf.Infinity).y + 4 * mobileUnit);
            float headerHeight = Mathf.Max(46 * mobileUnit, statusHeight + 8 * mobileUnit);
            Place(header, 0, 0, width, headerHeight);
            float statusX = width - mobileGutter - statusWidth, statusY = (headerHeight - statusHeight) * .5f;
            float brandTile = 30 * mobileUnit, brandX = mobileGutter;
            bool showTile = brand.GetPreferredValues(brand.text, Mathf.Infinity, Mathf.Infinity).x + brandTile + 12 * mobileUnit
                <= statusX - mobileGutter;
            Set("BrandTile", showTile);
            Set("BrandLeaf", showTile);
            if (showTile)
            {
                float tileY = (headerHeight - brandTile) * .5f;
                Place(C<RectTransform>("BrandTile"), mobileGutter, tileY, brandTile, brandTile);
                Place(C<RectTransform>("BrandLeaf"), mobileGutter + 5 * mobileUnit, tileY + 5 * mobileUnit, 20 * mobileUnit, 20 * mobileUnit);
                brandX += brandTile + 8 * mobileUnit;
            }
            Place(brand.rectTransform, brandX, 0, statusX - brandX - 6 * mobileUnit, headerHeight);
            Set("BrandNote", false);
            Place(C<RectTransform>("ConnectionPill"), statusX, statusY, statusWidth, statusHeight);
            Place(connection.rectTransform, statusX + 4 * mobileUnit, statusY, statusLabelWidth, statusHeight);
            var pages = C<RectTransform>("Pages");
            pages.offsetMin = new Vector2(0, mobileNavigationHeight);
            pages.offsetMax = new Vector2(0, page == "Garden" ? -header.rect.height : 0);
            var nav = C<RectTransform>("Navigation"); Bottom(nav, mobileNavigationHeight);
            Place(C<RectTransform>("NavGlass"), mobileGutter, 0, inner, navButtonHeight + 4 * mobileUnit);
            float tabPad = 3 * mobileUnit, tabWidth = (inner - 2 * tabPad) / MobileTabs.Length;
            for (int i = 0; i < MobileTabs.Length; i++)
            {
                string tab = MobileTabs[i];
                Place(C<RectTransform>("Tab" + tab), mobileGutter + tabPad + i * tabWidth, 2 * mobileUnit, tabWidth, navButtonHeight);
                float icon = 19 * mobileUnit;
                Place(C<RectTransform>("TabIcon" + tab), (tabWidth - icon) / 2, 3 * mobileUnit, icon, icon);
                Place(C<RectTransform>("TabLabel" + tab), 0, 22 * mobileUnit, tabWidth, navLabelHeight);
                var label = C<TMP_Text>("TabLabel" + tab);
                label.fontSize = MobileText(13);
                label.overflowMode = TextOverflowModes.Overflow;
            }
            float actionWidth = Mathf.Min(inner * .52f, Mathf.Max(119 * mobileUnit, MobileText(16) * 7));
            float actionX = width - mobileGutter - actionWidth;
            float metaWidth = inner - actionWidth - 8 * mobileUnit;
            float metaY = 4 * mobileUnit + PlaceDetailLabel("GardenTitle", 29, mobileGutter, 4 * mobileUnit, inner);
            var count = C<TMP_Text>("GardenCount");
            count.alignment = TextAlignmentOptions.MidlineLeft;
            var attention = C<TMP_Text>("AttentionCount");
            attention.alignment = TextAlignmentOptions.MidlineLeft;
            float countHeight = PlaceDetailLabel("GardenCount", 15, mobileGutter, metaY, metaWidth);
            float attentionHeight = PlaceDetailLabel("AttentionCount", 14, mobileGutter, metaY + countHeight, metaWidth);
            float addHeight = PlaceDetailButton("AddPlant", actionX, metaY, actionWidth);
            gardenRosterTop = metaY + Mathf.Max(addHeight, countHeight + attentionHeight) + 9 * mobileUnit;
            Place(C<RectTransform>("PlantRoster"), mobileGutter, gardenRosterTop, inner, 100);
            var formTitle = C<TMP_Text>("PlantFormTitle"); formTitle.fontSize = MobileText(26);
            float titleX = mobileGutter + mobileTouchHeight + 10 * mobileUnit;
            float titleWidth = width - titleX - mobileGutter;
            float formHeaderHeight = Mathf.Max(mobileTouchHeight, formTitle.GetPreferredValues(formTitle.text, titleWidth, Mathf.Infinity).y + 4);
            Place(C<RectTransform>("PlantFormHeader"), 0, 0, width, formHeaderHeight + 16 * mobileUnit);
            LayoutBackButton("PlantFormBack", mobileGutter, 8 * mobileUnit);
            formTitle.alignment = TextAlignmentOptions.MidlineLeft;
            Place(formTitle.rectTransform, titleX, 8 * mobileUnit, titleWidth, formHeaderHeight);
            LayoutBackButton("ARBack", mobileGutter, 8 * mobileUnit);
            Bottom(C<RectTransform>("PlantFormActions"), mobileActionHeight);
            float cancel = Mathf.Max(96 * mobileUnit, inner * .33f), gap = 12 * mobileUnit;
            Place(C<RectTransform>("CancelPlantForm"), mobileGutter, 10 * mobileUnit, cancel, mobileTouchHeight);
            Place(C<RectTransform>("SavePlantForm"), mobileGutter + cancel + gap, 10 * mobileUnit, inner - cancel - gap, mobileTouchHeight);
            SizeButtonText("CancelPlantForm"); SizeButtonText("SavePlantForm");
            Place(C<RectTransform>("PlantFormActionLine"), 0, 0, width, 2);
            var formScroll = C<RectTransform>("PlantFormScroll");
            formScroll.offsetMin = new Vector2(0, C<RectTransform>("PlantFormActions").rect.height);
            formScroll.offsetMax = new Vector2(0, -C<RectTransform>("PlantFormHeader").rect.height);
            LayoutDetail();
            if (nodes["Modal"].activeSelf) FitDialog(nodes["ModalConfirm"].activeSelf);
            LayoutModelViewer(width, inner);
            LayoutPlantFormContent(); LayoutGardenRoster(); LayoutSettings(inner); LayoutMarkerSheet(); UpdateBottomBackdrop();
        }

        void MoveToTab(string previous, string current)
        {
            int next = System.Array.IndexOf(MobileTabs, current == "ARPanel" ? "AR" : current);
            if (next < 0 || !tabSelection) return;

            SetTabSelection(next, previous != null);
            if (previous == current) return;
            FinishPageMotion();
            if (arPlaceholder || previous == null || !Application.isPlaying) return;

            int from = System.Array.IndexOf(MobileTabs, previous);
            if (from < 0) return;
            movingPage = C<RectTransform>(current);
            pageStarted = Time.unscaledTime;
            pageDistance = Mathf.Sign(next - from) * mobileSize.x * .11f;
            movingPage.anchoredPosition = Vector2.right * pageDistance;
        }

        void OpenArTab()
        {
            if (arTabPending) return;
            arTabPending = true;
            SetTabSelection(ArTab, true);
        }

        void SetTabSelection(int next, bool animate)
        {
            if (next != activeTab || !animate)
            {
                // Sample the running transition before changing target, so a quick reversal
                // starts from the current position. Tab units survive resizes during motion.
                tabOrigin = animate && activeTab >= 0 ? TabPosition(TabProgress()) : next;
                tabStarted = animate ? Time.unscaledTime : Time.unscaledTime - TabMotionSeconds;
                activeTab = next;
            }
            tabSelection.gameObject.SetActive(!arPlaceholder);
            DrawTabSelection();
        }

        float TabProgress() => Application.isPlaying
            ? Mathf.Clamp01((Time.unscaledTime - tabStarted) / TabMotionSeconds)
            : 1;

        float TabPosition(float progress)
        {
            float ease = .5f - .5f * Mathf.Cos(Mathf.PI * progress);
            return Mathf.Lerp(tabOrigin, activeTab, ease);
        }

        void FinishPageMotion()
        {
            if (!movingPage) return;
            movingPage.anchoredPosition = Vector2.zero;
            movingPage = null;
        }

        bool DrawTabSelection()
        {
            if (activeTab < 0 || arPlaceholder || !tabSelection) return true;
            var first = C<RectTransform>("Tab" + MobileTabs[0]);
            float progress = TabProgress();
            float slot = TabPosition(progress);
            float edge = 2 * mobileUnit;
            float stretch = 8 * mobileUnit * Mathf.Clamp01(Mathf.Abs(activeTab - tabOrigin)) * Mathf.Sin(progress * Mathf.PI);
            var rect = tabSelection.rectTransform;
            float x = first.anchoredPosition.x + first.rect.width * slot + edge - stretch / 2;
            float width = first.rect.width - 2 * edge + stretch;
            var position = new Vector2(x, first.anchoredPosition.y - edge);
            var size = new Vector2(width, first.rect.height - 2 * edge);
            if (rect.anchoredPosition != position) rect.anchoredPosition = position;
            if (rect.sizeDelta != size) rect.sizeDelta = size;
            for (int i = 0; i < MobileTabs.Length; i++)
            {
                Color ink = Mathf.Abs(i - slot) < .45f ? Palette.OnGreen : Palette.Muted;
                C<TMP_Text>("TabLabel" + MobileTabs[i]).color = ink;
                C<IconGraphic>("TabIcon" + MobileTabs[i]).color = ink;
            }
            return progress >= 1;
        }

        bool connectionSettingsExpanded;
        TMP_InputField urlInput, keyInput, lastSettingsInput;
        UnityEngine.UI.ScrollRect settingsScroll;
        float lastSettingsViewHeight;

        void KeepSettingsInputVisible()
        {
            var field = page != "Settings" || !connectionSettingsExpanded ? null :
                urlInput.isFocused ? urlInput : keyInput.isFocused ? keyInput : null;
            if (!field && !lastSettingsInput) return;
            var viewport = settingsScroll.viewport;
            var outer = (RectTransform)settingsScroll.transform;
            float inset = 0;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (field && field.touchScreenKeyboard != null)
            {
                // Android keyboard rect uses a top-left origin. Inset only its overlap with the page.
                var area = TouchScreenKeyboard.area;
                if (area.height > 0 && RectTransformUtility.ScreenPointToLocalPointInRectangle(outer,
                    new Vector2(0, Screen.height - area.yMin), null, out var top))
                    inset = Mathf.Clamp(top.y - outer.rect.yMin, 0, Mathf.Max(0, outer.rect.height - mobileTouchHeight));
            }
#endif
            if (!Mathf.Approximately(viewport.offsetMin.y, inset)) viewport.offsetMin = new Vector2(0, inset);
            float height = viewport.rect.height;
            if (field == lastSettingsInput && Mathf.Approximately(height, lastSettingsViewHeight)) return;
            lastSettingsInput = field; lastSettingsViewHeight = height;
            if (!field) return;

            var row = (RectTransform)field.transform;
            float pad = Mathf.Min(8 * mobileUnit, Mathf.Max(0, (height - row.rect.height) / 2));
            float topY = viewport.InverseTransformPoint(row.TransformPoint(row.rect.max)).y;
            float bottomY = viewport.InverseTransformPoint(row.TransformPoint(row.rect.min)).y;
            var save = C<RectTransform>("SaveSettings");
            float saveY = viewport.InverseTransformPoint(save.TransformPoint(save.rect.min)).y;
            if (topY - saveY <= height - 2 * pad) bottomY = saveY;
            float shift = Mathf.Max(0, viewport.rect.yMin + pad - bottomY) + Mathf.Min(0, viewport.rect.yMax - pad - topY);
            var content = settingsScroll.content;
            var pos = content.anchoredPosition;
            settingsScroll.StopMovement();
            pos.y = Mathf.Clamp(pos.y + shift, 0, Mathf.Max(0, content.rect.height - height));
            if (content.anchoredPosition != pos) content.anchoredPosition = pos;
        }

        void LayoutSettings(float inner)
        {
            if (inner <= 0) return;
            float u = mobileUnit, pad = 14 * u;
            float titleH = PlaceDetailLabel("SettingsTitle", 26, mobileGutter, 8 * u, inner);
            float themeTop = 18 * u + titleH;
            float themeTitleH = Mathf.Max(PlaceDetailLabel("ThemeTitle", 17, pad, 10 * u, inner - 2 * pad),
                MobileText(17) * 1.55f);
            float themeButtonY = 22 * u + themeTitleH;
            float themeHeight = themeButtonY + mobileTouchHeight + 12 * u;
            float choiceWidth = (inner - 2 * pad - 8 * u) / 2;
            Place(C<RectTransform>("ThemeCard"), mobileGutter, themeTop, inner, themeHeight);
            for (int i = 0; i < ThemeChoices.Length; i++)
            {
                string choice = ThemeChoices[i];
                Place(C<RectTransform>(choice), pad + i * (choiceWidth + 8 * u), themeButtonY, choiceWidth, mobileTouchHeight);
                Place(C<RectTransform>(choice + "Icon"), 8 * u, 14 * u, 20 * u, 20 * u);
                Place(C<RectTransform>(choice + "Check"), choiceWidth - 24 * u, 16 * u, 16 * u, 16 * u);
                var label = C<TMP_Text>(choice + "Text"); label.fontSize = MobileText(15);
                label.alignment = TextAlignmentOptions.MidlineLeft;
                Place(label.rectTransform, 34 * u, 0, choiceWidth - 58 * u, mobileTouchHeight);
            }
            float touchWidth = 62 * u;
            var demo = C<RectTransform>("ModeCard");
            float copyWidth = inner - 2 * pad - touchWidth;
            float noteY = 12 * u + PlaceDetailLabel("ModeTitle", 16, pad, 12 * u, copyWidth) + 3 * u;
            float noteHeight = PlaceDetailLabel("ModeNote", 15, pad, noteY, copyWidth);
            float demoHeight = Mathf.Max(70 * u, noteY + noteHeight + 10 * u);
            float demoTop = themeTop + themeHeight + 12 * u;
            Place(demo, mobileGutter, demoTop, inner, demoHeight);
            Place(C<RectTransform>("MockToggle"), inner - pad - touchWidth, (demoHeight - mobileTouchHeight) / 2, touchWidth, mobileTouchHeight);
            Place(C<RectTransform>("SettingsToggleTrack"), 3 * u, 9 * u, touchWidth - 6 * u, 30 * u);
            RenderToggle(C<UnityEngine.UI.Toggle>("MockToggle").isOn);

            float connectionTop = demoTop + demoHeight + 12 * u;
            Place(C<RectTransform>("EditConnection"), mobileGutter, connectionTop, inner, mobileTouchHeight);
            var editLabel = C<TMP_Text>("EditConnectionText");
            editLabel.text = connectionSettingsExpanded ? "Thu gọn" : "Chỉnh kết nối";
            editLabel.fontSize = MobileText(16);
            SizeButtonText("EditConnection");
            Set("SettingsNetwork", connectionSettingsExpanded);
            Set("SetupWifi", !connectionSettingsExpanded);
            Set("SaveSettings", connectionSettingsExpanded);
            Set("TestHealth", connectionSettingsExpanded);
            var result = C<TMP_Text>("SettingsResult"); result.fontSize = MobileText(15);
            result.alignment = TextAlignmentOptions.Center;
            bool hasResult = !string.IsNullOrEmpty(result.text);
            Set("SettingsResult", hasResult);
            if (!connectionSettingsExpanded)
            {
                float bottom = connectionTop + mobileTouchHeight + 12 * u;
                bottom += PlaceDetailButton("SetupWifi", mobileGutter, bottom, inner) + 12 * u;
                if (hasResult) bottom += PlaceFormLabel("SettingsResult", mobileGutter, bottom, inner);
                C<RectTransform>("SettingsContent").sizeDelta = new Vector2(0, bottom + 16 * u);
                return;
            }

            float w = inner - 2 * pad;
            float y = pad;
            foreach (var field in new[] { "URL", "Key" })
            {
                C<TMP_Text>(field + "Label").fontSize = MobileText(16);
                C<TMP_Text>(field + "Help").fontSize = MobileText(15);
                y += PlaceFormLabel(field + "Label", pad, y, w) + 5 * u;
                Place(C<RectTransform>(field + "Input"), pad, y, w, mobileTouchHeight);
                PlaceInputArea(field + "Input");
                y += mobileTouchHeight + 6 * u;
                Set(field + "Help", false);
                y += 8 * u;
            }
            float cardTop = connectionTop + mobileTouchHeight + 10 * u;
            Place(C<RectTransform>("SettingsNetwork"), mobileGutter, cardTop, inner, y);
            y += cardTop + 14 * u;
            foreach (var action in new[] { "SaveSettings", "TestHealth" })
            {
                Place(C<RectTransform>(action), mobileGutter, y, inner, mobileTouchHeight);
                C<TMP_Text>(action + "Text").fontSize = MobileText(16);
                SizeButtonText(action);
                y += mobileTouchHeight + 8 * u;
            }
            if (hasResult) y += PlaceFormLabel("SettingsResult", mobileGutter, y, inner);
            y += 16 * u;
            C<RectTransform>("SettingsContent").sizeDelta = new Vector2(0, y);
        }

        void LayoutMarkerSheet()
        {
            float u = mobileUnit, width = mobileSize.x - 2 * mobileGutter;
            if (width <= 0) return;
            var title = C<TMP_Text>("MarkerSheetTitle");
            title.fontSize = MobileText(23); title.alignment = TextAlignmentOptions.MidlineLeft;
            float titleX = mobileGutter + mobileTouchHeight + 10 * u, titleWidth = width - mobileTouchHeight - 10 * u;
            float titleHeight = Mathf.Max(mobileTouchHeight, Mathf.Ceil(title.GetPreferredValues(title.text, titleWidth, Mathf.Infinity).y) + 6);
            float headerHeight = titleHeight + 20 * u;
            Place(C<RectTransform>("MarkerSheetHeader"), 0, 0, mobileSize.x, headerHeight);
            LayoutBackButton("CloseMarkerSheet", mobileGutter, 10 * u);
            Place(title.rectTransform, titleX, 10 * u, titleWidth, titleHeight);
            C<RectTransform>("MarkerSheetScroll").offsetMax = new Vector2(0, -headerHeight);
            foreach (var name in new[] { "MarkerSheetIdentity", "MarkerPrintHelp", "MarkerSheetStatus" })
                C<TMP_Text>(name).fontSize = MobileText(16);
            float y = 2 * u;
            y += PlaceFormLabel("MarkerSheetIdentity", mobileGutter, y, width) + 10 * u;
            float edge = Mathf.Min(width - 24 * u, Mathf.Clamp(mobileSize.y * .39f, 160 * u, 254 * u));
            float x = (mobileSize.x - edge) / 2, frame = 8 * u;
            Place(C<RectTransform>("MarkerMount"), x - frame, y, edge + 2 * frame, edge + 2 * frame);
            Place(C<RectTransform>("MarkerImage"), x, y + frame, edge, edge);
            y += edge + 2 * frame + 14 * u;
            y += PlaceFormLabel("MarkerPrintHelp", mobileGutter, y, width) + 8 * u;
            y += PlaceFormLabel("MarkerSheetStatus", mobileGutter, y, width) + 14 * u;
            float gap = 8 * u, buttonWidth = (width - gap) / 2;
            C<TMP_Text>("SaveMarkerPdfText").fontSize = C<TMP_Text>("SaveMarkerPngText").fontSize = MobileText(16);
            bool stack = ButtonLabelWidth("SaveMarkerPdf") > buttonWidth || ButtonLabelWidth("SaveMarkerPng") > buttonWidth;
            if (stack)
            {
                y += PlaceDetailButton("SaveMarkerPdf", mobileGutter, y, width) + gap;
                y += PlaceDetailButton("SaveMarkerPng", mobileGutter, y, width);
            }
            else y += Mathf.Max(PlaceDetailButton("SaveMarkerPdf", mobileGutter, y, buttonWidth),
                PlaceDetailButton("SaveMarkerPng", mobileGutter + buttonWidth + gap, y, buttonWidth));
            C<RectTransform>("MarkerSheetScrollContent").sizeDelta = new Vector2(0, y + 14 * u);
        }

        void LayoutPlantFormContent()
        {
            if (!nodes.ContainsKey("PlantFormScrollContent")) return;
            var content = C<RectTransform>("PlantFormScrollContent");
            var flow = content.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            if (!flow) return;
            flow.padding = new RectOffset((int)mobileGutter, (int)mobileGutter, (int)(3 * mobileUnit), (int)(12 * mobileUnit));
            flow.spacing = 10 * mobileUnit;
            float width = Mathf.Max(1, C<RectTransform>("SafeArea").rect.width - mobileGutter * 2);
            float pad = 12 * mobileUnit, fieldWidth = Mathf.Max(1, width - 2 * pad), fieldGap = 7 * mobileUnit;
            foreach (var name in new[] { "PlantFormNote", "PlantDeviceHelp", "PlantFormError" }) C<TMP_Text>(name).fontSize = MobileText(15);
            foreach (var name in new[] { "PlantNameLabel", "PlantDeviceLabel" }) C<TMP_Text>(name).fontSize = MobileText(16);
            C<TMP_Text>("PlantNameHelp").fontSize = MobileText(14);
            foreach (var name in new[] { "CancelPlantFormText", "SavePlantFormText", "PlantDeviceChoiceText", "PlantDeviceSkipText" }) C<TMP_Text>(name).fontSize = MobileText(16);
            float contextX = pad + 29 * mobileUnit, contextWidth = Mathf.Max(1, width - contextX - pad);
            Place(C<RectTransform>("PlantFormContextIcon"), pad, pad, 20 * mobileUnit, 20 * mobileUnit);
            float noteHeight = PlaceFormLabel("PlantFormNote", contextX, pad, contextWidth);
            SetFormGroupHeight("PlantFormContext", Mathf.Max(20 * mobileUnit, noteHeight) + 2 * pad);
            float y = pad + PlaceFormLabel("PlantNameLabel", pad, pad, fieldWidth) + fieldGap;
            Place(C<RectTransform>("PlantNameInput"), pad, y, fieldWidth, mobileTouchHeight);
            y += mobileTouchHeight + fieldGap;
            SetFormGroupHeight("PlantFormNameGroup", y + PlaceFormLabel("PlantNameHelp", pad, y, fieldWidth) + pad);
            y = pad + PlaceFormLabel("PlantDeviceLabel", pad, pad, fieldWidth) + fieldGap;
            bool skip = nodes["PlantDeviceSkip"].activeSelf;
            float skipWidth = Mathf.Max(ButtonLabelWidth("PlantDeviceSkip"), fieldWidth * .4f);
            float choiceWidth = fieldWidth - skipWidth - fieldGap;
            if (skip && choiceWidth >= Mathf.Max(mobileTouchHeight, ButtonLabelWidth("PlantDeviceChoice")))
                y += Mathf.Max(PlaceDetailButton("PlantDeviceChoice", pad, y, choiceWidth),
                    PlaceDetailButton("PlantDeviceSkip", pad + choiceWidth + fieldGap, y, skipWidth));
            else
            {
                y += PlaceDetailButton("PlantDeviceChoice", pad, y, fieldWidth);
                if (skip) y += fieldGap + PlaceDetailButton("PlantDeviceSkip", pad, y + fieldGap, fieldWidth);
            }
            if (nodes["PlantDeviceHelp"].activeSelf)
                y += fieldGap + PlaceFormLabel("PlantDeviceHelp", pad, y + fieldGap, fieldWidth);
            var results = C<RectTransform>("PlantDeviceResults");
            float rows = 0;
            foreach (RectTransform row in results)
                rows += fieldGap + PlaceDetailButton(row.name, 0, rows + fieldGap, fieldWidth);
            Place(results, pad, y, fieldWidth, rows);
            SetFormGroupHeight("PlantFormDeviceGroup", y + rows + pad);
            SetFormGroupHeight("PlantFormErrorGroup", 2 * pad + PlaceFormLabel("PlantFormError", pad, pad, fieldWidth));
            PlaceInputArea("PlantNameInput");
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        }

        void PlaceInputArea(string name)
        {
            var input = C<TMP_InputField>(name);
            var area = C<RectTransform>(name + "Area");
            area.anchorMin = Vector2.zero; area.anchorMax = Vector2.one;
            area.offsetMin = new Vector2(8 * mobileUnit, 4 * mobileUnit); area.offsetMax = -area.offsetMin;
            foreach (var text in area.GetComponentsInChildren<TMP_Text>(true))
            {
                // TMP shifts single-line text horizontally to follow the caret.
                if (!input.isFocused || text != input.textComponent) Stretch(text.rectTransform);
                text.fontSize = MobileText(text.name.EndsWith("Hint") ? 15 : 16);
            }
            input.textViewport = area;
        }

        float PlaceFormLabel(string name, float x, float y, float width)
        {
            var text = C<TMP_Text>(name);
            float height = Mathf.Ceil(text.GetPreferredValues(text.text, width, Mathf.Infinity).y) + 6;
            Place(text.rectTransform, x, y, width, height);
            return height;
        }

        void SetFormGroupHeight(string name, float height)
        {
            var group = C<RectTransform>(name);
            var element = group.GetComponent<UnityEngine.UI.LayoutElement>() ?? group.gameObject.AddComponent<UnityEngine.UI.LayoutElement>();
            element.preferredHeight = height;
            element.minHeight = height;
            element.flexibleHeight = 0;
        }

        void ShowPlantFormError(string message)
        {
            Text("PlantFormError", message);
            revealPlantFormError = !string.IsNullOrEmpty(message);
        }

        void KeepPlantInputVisible()
        {
            // Android may already resize the Player for the keyboard. Use the actual viewport;
            // subtracting TouchScreenKeyboard.area again would apply the inset twice.
            var input = C<TMP_InputField>("PlantNameInput");
            if (!input.isFocused) return;
            var scroll = C<UnityEngine.UI.ScrollRect>("PlantFormScroll");
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, input.transform);
            float shift = bounds.min.y < scroll.viewport.rect.yMin + 24 ? scroll.viewport.rect.yMin + 24 - bounds.min.y
                : bounds.max.y > scroll.viewport.rect.yMax - 24 ? scroll.viewport.rect.yMax - 24 - bounds.max.y : 0;
            if (Mathf.Abs(shift) < 1) return;
            var pos = scroll.content.anchoredPosition;
            pos.y = Mathf.Clamp(pos.y + shift, 0, Mathf.Max(0, scroll.content.rect.height - scroll.viewport.rect.height));
            scroll.content.anchoredPosition = pos;
        }

        void UpdateBottomBackdrop()
        {
            if (arPlaceholder || !nodes.ContainsKey("BottomBackdrop")) return;
            var canvas = (RectTransform)C<RectTransform>("BottomBackdrop").parent;
            var safe = C<RectTransform>("SafeArea"); safe.GetWorldCorners(mobileSafeCorners);
            float inset = Mathf.Max(0, canvas.InverseTransformPoint(mobileSafeCorners[0]).y - canvas.rect.yMin);
            bool form = C<RectTransform>("PlantForm").gameObject.activeInHierarchy;
            bool marker = C<RectTransform>("MarkerSheet").gameObject.activeInHierarchy;
            var bottom = C<RectTransform>("BottomBackdrop");
            var color = marker ? Palette.Paper : Palette.Chrome;
            var graphic = bottom.GetComponent<SurfaceGraphic>();
            if (graphic.color != color) graphic.color = color;
            float height = inset + (form ? mobileActionHeight : marker ? 0 : mobileNavigationHeight);
            if (!Mathf.Approximately(bottom.rect.height, height)) Bottom(bottom, height);
        }

        void LayoutGardenRoster()
        {
            if (store == null || !nodes.ContainsKey("PlantRoster")) return;
            var host = C<RectTransform>("PlantRoster"); float width = host.rect.width;
            var plants = store.Plants.OrderByDescending(p => p.Id == FeaturedPlantId).ToArray();
            int columns = plants.Length > 2 && (width / mobileUnit - 12) / 2 >= 152 ? 2 : 1;
            float gap = 12 * mobileUnit, cardWidth = (width - (columns - 1) * gap) / columns;
            float featureHeight = 0, rowHeight = 0;
            float u = mobileUnit;
            for (int i = 0; i < plants.Length; i++)
            {
                string id = plants[i].Id;
                if (!nodes.ContainsKey("PlantCard" + id)) continue;
                bool feature = i == 0;
                float w = feature ? width : cardWidth;
                float pad = (feature ? 14 : 10) * u;
                float displayW = feature ? w * .35f : 36 * u;
                float titleWidth = w - 2 * pad;
                float textWidth = w - 2 * pad - displayW - 7 * u;
                var name = C<TMP_Text>("CardName" + id);
                name.fontSize = MobileText(feature ? 21 : 17);
                name.textWrappingMode = feature ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
                float oneLine = name.GetPreferredValues("Cà chua", Mathf.Infinity, Mathf.Infinity).y + 3;
                float titleHeight = feature
                    ? Mathf.Min(oneLine * 2, name.GetPreferredValues(name.text, titleWidth, Mathf.Infinity).y + 3)
                    : oneLine;
                Place(name.rectTransform, pad, pad, titleWidth, titleHeight);
                float titleY = pad + titleHeight + 3 * u;
                float badgeW = feature ? textWidth : w - 2 * pad - displayW - 4 * u;
                var badge = C<TMP_Text>("CardStatus" + id);
                badge.fontSize = MobileText(13);
                float badgeH = badge.fontSize * 1.35f + 3 * u;
                float valueY = feature ? titleY + badgeH + 7 * u : titleY + 4 * u;
                float metricLabel = PlaceDetailLabel("CardSoilLabel" + id, 13, pad, valueY, textWidth);
                float metricValue = PlaceDetailLabel("CardSoil" + id, feature ? 28 : 21, pad, valueY + metricLabel, textWidth);
                float badgeY = feature ? titleY : valueY + metricLabel + metricValue + 2 * u;
                Place(C<RectTransform>("CardBadge" + id), pad, badgeY, badgeW, badgeH);
                Place(badge.rectTransform, 6 * u, 0, badgeW - 12 * u, badgeH);
                float h = badgeY + badgeH + pad;
                float displayX = w - displayW - pad;
                float actionHeight = 0;
                if (feature)
                {
                    h = Mathf.Max(164 * u, valueY + metricLabel + metricValue + pad);
                    featureHeight = h;
                    actionHeight = PlaceDetailLabel("CardAction" + id, 14, displayX + 4 * u, titleY + 6 * u, displayW - 8 * u);
                    C<TMP_Text>("CardAction" + id).alignment = TextAlignmentOptions.Top;
                }
                else rowHeight = Mathf.Max(rowHeight, h);
                float displayH = feature ? h - titleY - pad : 46 * u;
                float displayY = feature ? titleY : Mathf.Max(titleY, (h - displayH) * .5f);
                var display = C<RectTransform>("CardDisplay" + id);
                Place(display, displayX, displayY, displayW, displayH);
                display.GetComponent<SurfaceGraphic>().SetFinish(SurfaceFinish.PlantDisplay, feature ? 52 : 38);
                Set("CardDisplay" + id, feature);
                Set("CardAction" + id, feature);
                const float portraitAspect = .8f;
                float reserved = feature ? actionHeight + 6 * u : 0;
                float modelHeight = Mathf.Max(1, Mathf.Min(displayH - reserved, displayW / portraitAspect));
                float modelWidth = modelHeight * portraitAspect;
                Place(C<RectTransform>("V3Plant" + id), displayX + (displayW - modelWidth) / 2,
                    displayY + reserved + (displayH - reserved - modelHeight) / 2, modelWidth, modelHeight);
                float icon = (feature ? 55 : 23) * u;
                Place(C<RectTransform>("PlantIcon" + id), displayX + (displayW - icon) / 2,
                    displayY + (displayH - icon) / 2, icon, icon);
            }
            for (int i = 0; i < plants.Length; i++)
            {
                if (!nodes.TryGetValue("PlantCard" + plants[i].Id, out var node)) continue;
                bool feature = i == 0;
                float y = feature ? 0 : featureHeight + gap + (i - 1) / columns * (rowHeight + gap);
                Place((RectTransform)node.transform, feature ? 0 : (i - 1) % columns * (cardWidth + gap),
                    y, feature ? width : cardWidth, feature ? featureHeight : rowHeight);
                node.GetComponent<SurfaceGraphic>().SetFinish(feature ? SurfaceFinish.RaisedGlass : SurfaceFinish.Glass, feature ? 68 : 54);
            }
            float gridHeight = featureHeight + Mathf.CeilToInt(Mathf.Max(0, plants.Length - 1) / (float)columns) * (rowHeight + gap);
            if (nodes.ContainsKey("EmptyGardenCard"))
            {
                Place(C<RectTransform>("EmptyGardenCard"), 0, 0, width, 124 * mobileUnit);
                Place(C<RectTransform>("EmptyGardenIcon"), 14 * mobileUnit, 16 * mobileUnit, 36 * mobileUnit, 36 * mobileUnit);
                Place(C<RectTransform>("EmptyGarden"), 62 * mobileUnit, 16 * mobileUnit, width - 78 * mobileUnit, 96 * mobileUnit);
                C<TMP_Text>("EmptyGarden").fontSize = MobileText(16);
            }
            float bottom = plants.Length == 0 ? 124 * mobileUnit : gridHeight;
            if (nodes.ContainsKey("MapCard")) bottom += LayoutGardenMap(bottom, width);
            C<RectTransform>("GardenContent").sizeDelta = new Vector2(0, gardenRosterTop + bottom + 36);
            host.sizeDelta = new Vector2(width, bottom);
        }

        float LayoutGardenMap(float bottom, float width)
        {
            var map = C<RectTransform>("MapCard");
            float scale = width / 984;
            float u = mobileUnit;
            map.localScale = new Vector3(scale, scale, 1);
            map.anchoredPosition = new Vector2(0, -(bottom + 12 * u));
            float touch = mobileTouchHeight / scale;
            const float gridWidth = 936;
            const float columnGap = 24;
            const float rowGap = 20;
            bool wideType = MobileText(16) > 18 * u;
            int columns = wideType && width < 400 * u ? 1 : MapColumns;
            float cellWidth = (gridWidth - columnGap * (columns - 1)) / columns;
            var rowHeights = MeasureMapRows(scale, columns, cellWidth, touch);
            var rowTops = new float[rowHeights.Length];
            for (int row = 1; row < rowTops.Length; row++) rowTops[row] = rowTops[row - 1] + rowHeights[row - 1] + rowGap;

            for (int slot = 0; slot < mapSlots.Length; slot++)
            {
                string id = mapSlots[slot];
                string name = id != null ? "MapPlant" + id : (arrangingMap ? "MapEmpty" : "Vacant") + slot;
                if (!nodes.TryGetValue(name, out var node)) continue;
                int onPage = slot % MapPageSize, row = onPage / columns;
                var cell = (RectTransform)node.transform;
                Place(cell, onPage % columns * (cellWidth + columnGap), rowTops[row], cellWidth, rowHeights[row]);
                if (id == null && arrangingMap) SizeButtonText(name);
            }

            var title = C<TMP_Text>("MapSection");
            title.fontSize = MobileText(18) / scale;
            title.overflowMode = TextOverflowModes.Overflow;
            float titleH = Mathf.Max(PlaceFormLabel("MapSection", 24, 12, gridWidth), title.fontSize * 1.55f);
            float actionsTop = titleH + 26;
            foreach (var action in new[] { "ArrangeMap", "EditMapPlant" })
            {
                var rect = C<RectTransform>(action);
                Place(rect, rect.anchoredPosition.x, actionsTop, rect.rect.width, touch);
                C<TMP_Text>(action + "Text").fontSize = MobileText(15) / scale;
                SizeButtonText(action);
            }
            float gridTop = actionsTop + touch + 22;
            float gridHeight = rowTops[rowTops.Length - 1] + rowHeights[rowHeights.Length - 1];
            Place(C<RectTransform>("GardenMap"), 24, gridTop, gridWidth, gridHeight);
            for (int i = 0; i < mapPageCount; i++)
                C<RectTransform>("MapPage" + i).sizeDelta = new Vector2(gridWidth, gridHeight);
            float end = gridTop + gridHeight + 26;
            if (mapPageCount > 1)
            {
                foreach (var name in new[] { "MapPrevious", "MapPageNumber", "MapNext" })
                {
                    var rect = C<RectTransform>(name);
                    Place(rect, rect.anchoredPosition.x, end, rect.rect.width, touch);
                    if (name == "MapPageNumber") C<TMP_Text>(name).fontSize = MobileText(14) / scale;
                    else
                    {
                        C<TMP_Text>(name + "Text").fontSize = MobileText(13) / scale;
                        SizeButtonText(name);
                    }
                }
                end += touch + 24;
            }
            map.sizeDelta = new Vector2(984, end);
            return end * scale + 12 * u;
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height);
        }
        static void Bottom(RectTransform rect, float height)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = new Vector2(1, 0); rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = Vector2.zero; rect.sizeDelta = new Vector2(0, height);
        }
        void SizeButtonText(string name, float width = 0)
        {
            if (!nodes.ContainsKey(name + "Text")) return;
            var rect = C<RectTransform>(name);
            Place(C<RectTransform>(name + "Text"), 18, 0, (width > 0 ? width : rect.rect.width) - 36, rect.rect.height);
        }
    }
}
