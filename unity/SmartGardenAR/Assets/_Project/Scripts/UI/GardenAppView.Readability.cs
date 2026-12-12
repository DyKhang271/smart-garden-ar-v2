using System.Collections.Generic;
using SmartGarden.Util;
using TMPro;
using UnityEngine;
using UnityEngine.Accessibility;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed partial class GardenAppView
    {
        static readonly string[] DetailMetrics = { "Soil", "Temperature", "Humidity", "Light" };
        MobileDisplayMetrics displayMetrics;
        float previewFontScale;
        int diagnosisCount;
        bool stopFirst, refreshingDetail;
        float detailToastBaseY;
        string detailRequestPlant;
        AccessibilityHierarchy refreshHierarchy;
        readonly Dictionary<string, AccessibilityNode> accessibleDetailNodes = new Dictionary<string, AccessibilityNode>();
        float nextAccessibilityLayoutNotice;
        bool ownsRefreshHierarchy;
        readonly Vector3[] refreshCorners = new Vector3[4];

        // mobileUnit is the number of canvas units in one logical dp.
        float MobileText(float sp) => mobileUnit * (previewFontScale > 0
            ? sp * previewFontScale : displayMetrics.TextPixels(sp) / displayMetrics.Density);

        void BuildDetailReadability(RectTransform content)
        {
            var refresh = C<RectTransform>("Refresh");
            Set("RefreshText", false);
            var visual = Box(refresh, "RefreshVisual", 0, 0, 1, 1, Palette.Raised, 0);
            visual.GetComponent<SurfaceGraphic>().raycastTarget = false;
            IconGraphic.PlaceIn(visual, "RefreshIcon", IconKind.Refresh, Palette.Green);
            Label(content, "RefreshStatus", "Đang làm mới…", 0, 0, 1, 1, 39, Palette.Muted);
            Label(content, "DetailAttention", "", 0, 0, 1, 1, 42, Palette.Amber, true);
            var chart = C<RectTransform>("ChartCard");
            C<TMP_Text>("ChartLegend").text = "Độ ẩm đất";
            C<TMP_Text>("TempLegend").text = "Nhiệt độ";
            Label(chart, "RangeHeading", "Thấp nhất – cao nhất", 0, 0, 1, 1, 36, Palette.Muted, false, TextAlignmentOptions.Right);
            Label(chart, "SoilRange", "", 0, 0, 1, 1, 54, Palette.Ink, true);
            Label(chart, "TempRange", "", 0, 0, 1, 1, 54, Palette.Ink, true);
            var hero = C<RectTransform>("PlantHero");
            Label(hero, "PhotographedLeafNote", "Cây minh họa · màu lá từ ảnh đã chụp", 0, 0, 1, 1,
                39, Palette.Muted, false, TextAlignmentOptions.Center).gameObject.SetActive(false);
            Label(hero, "VisibleFruitCountNote", "Chưa đếm quả · chưa có ảnh đếm", 0, 0, 1, 1,
                39, Palette.Muted, false, TextAlignmentOptions.Center).gameObject.SetActive(false);

            // Keep the urgent action outside the scroll and below modal layers.
            var stopDock = Box(C<RectTransform>("SafeArea"), "PumpStopDock", 0, 0, 1, 1, Palette.Chrome, 0);
            stopDock.SetSiblingIndex(C<RectTransform>("Pages").GetSiblingIndex() + 1);
            stopDock.GetComponent<SurfaceGraphic>().SetFinish(SurfaceFinish.Solid, 0);
            stopDock.gameObject.SetActive(false);
            detailToastBaseY = C<RectTransform>("Toast").anchoredPosition.y;

            var modalCard = C<RectTransform>("ModalCard");
            var body = Scroll(modalCard, "ModalBodyScroll", 1);
            C<RectTransform>("ModalText").SetParent(body, false);
            C<RectTransform>("ModalCancel").SetAsLastSibling();
            C<RectTransform>("ModalConfirm").SetAsLastSibling();
        }

        void LayoutDetail()
        {
            if (!detailBody || mobileSize.x <= 0) return;
            detailLayoutDirty = false;
            float u = mobileUnit, gutter = mobileGutter, inner = mobileSize.x - 2 * gutter;
            float gap = 10 * u, pad = 12 * u;
            float y = 8 * u;
            y += PlaceDetailLabel("DetailTitle", 24, gutter, y, inner) + 2 * u;
            float rowTop = y, ageWidth = inner - mobileTouchHeight - 8 * u;
            float ageHeight = PlaceDetailLabel("UpdateAge", 14, gutter, y, ageWidth);
            float busyHeight = refreshingDetail
                ? PlaceDetailLabel("RefreshStatus", 13, gutter, y + ageHeight, ageWidth) : 0;
            float rowHeight = Mathf.Max(mobileTouchHeight, ageHeight + busyHeight);
            float centerAge = (rowHeight - ageHeight - busyHeight) * .5f;
            C<RectTransform>("UpdateAge").anchoredPosition -= Vector2.up * centerAge;
            if (refreshingDetail) C<RectTransform>("RefreshStatus").anchoredPosition -= Vector2.up * centerAge;
            var refresh = C<RectTransform>("Refresh");
            Place(refresh, gutter + inner - mobileTouchHeight, rowTop + (rowHeight - mobileTouchHeight) * .5f,
                mobileTouchHeight, mobileTouchHeight);
            float face = 30 * u;
            Place(C<RectTransform>("RefreshVisual"), (mobileTouchHeight - face) * .5f,
                (mobileTouchHeight - face) * .5f, face, face);
            C<RectTransform>("RefreshIcon").sizeDelta = new Vector2(18 * u, 18 * u);
            Finish("Refresh", Color.clear, SurfaceFinish.Glass, mobileTouchHeight * .5f);
            Finish("RefreshVisual", Palette.Raised, SurfaceFinish.Glass, face * .5f);
            y += rowHeight + 7 * u;

            Set("SectionMetrics", false);
            if (!string.IsNullOrEmpty(C<TMP_Text>("DetailAttention").text))
                y += PlaceDetailLabel("DetailAttention", 14, gutter, y, inner) + 6 * u;
            LayoutDetailStopDock(inner);
            y += LayoutDetailMetrics(0, y, inner) + gap;
            y += LayoutDetailAlerts(y, inner) + gap;
            y += LayoutDetailPreview(y, inner) + gap;
            y += LayoutDetailMetrics(2, y, inner) + 8 * u;
            if (!stopFirst) y += LayoutDetailPump(y, inner) + gap;
            y += LayoutDetailChart(y, inner) + 16 * u;

            y += PlaceDetailLabel("HistoryTitle", 19, gutter, y, inner) + 4 * u;
            y += PlaceDetailLabel("HistoryNote", 14, gutter, y, inner) + 8 * u;
            if (diagnosisCount == 0)
                y += PlaceDetailLabel("HistoryEmpty", 15, gutter, y, inner) + gap;
            for (int i = 0; i < diagnosisCount; i++)
            {
                float h = pad + PlaceDetailLabel("DiagnosisName" + i, 16, pad, pad, inner - 2 * pad);
                h += PlaceDetailLabel("DiagnosisMeta" + i, 14, pad, h, inner - 2 * pad) + pad;
                Place(C<RectTransform>("Diagnosis" + i), gutter, y, inner, Mathf.Max(mobileTouchHeight, h));
                y += Mathf.Max(mobileTouchHeight, h) + 6 * u;
            }

            if (nodes["ManagePlant"].activeSelf)
            {
                var manage = C<RectTransform>("ManagePlant");
                float buttonY = 0;
                foreach (var name in new[] { "ViewPlantMarker", "PlantActionsToggle", "EditPlant", "DeletePlant" })
                {
                    if (!nodes[name].activeSelf) continue;
                    buttonY += PlaceDetailButton(name, 0, buttonY, inner) + 6 * u;
                }
                Place(manage, gutter, y, inner, buttonY);
                y += buttonY;
            }

            detailBody.localScale = Vector3.one;
            Place(detailBody, 0, 0, mobileSize.x, y + 12 * u);
            ((RectTransform)detailBody.parent).sizeDelta = new Vector2(0, detailBody.rect.height);
        }

        float LayoutDetailMetrics(int first, float y, float inner)
        {
            bool primary = first == 0;
            float u = mobileUnit, gap = 8 * u, cardWidth = (inner - gap) / 2;
            float pad = 10 * u, labelX = pad + 18 * u;
            float height = 0;
            float valueSize = MobileText(primary ? 27 : 22);
            for (int i = 0; i < 2; i++)
            {
                var value = C<TMP_Text>(DetailMetrics[first + i] + "Value");
                value.textWrappingMode = TextWrappingModes.NoWrap;
                value.overflowMode = TextOverflowModes.Overflow;
                value.fontSize = valueSize;
                float naturalWidth = value.GetPreferredValues(value.text, Mathf.Infinity, Mathf.Infinity).x;
                float available = cardWidth - 2 * pad;
                if (naturalWidth > available) valueSize *= available / naturalWidth;
            }
            for (int i = 0; i < 2; i++)
            {
                string key = DetailMetrics[first + i];
                Place(C<RectTransform>(key + "Icon"), pad, pad + 2 * u, 13 * u, 13 * u);
                float label = PlaceDetailLabel(key + "Label", 14, labelX, pad, cardWidth - labelX - pad);
                var valueLabel = C<TMP_Text>(key + "Value");
                valueLabel.fontSize = valueSize;
                float value = PlaceFormLabel(key + "Value", pad, pad + label + 2 * u, cardWidth - 2 * pad);
                height = Mathf.Max(height, 2 * pad + label + value + 2 * u);
            }
            for (int i = 0; i < 2; i++)
                Place(C<RectTransform>(DetailMetrics[first + i] + "Card"), mobileGutter + i * (cardWidth + gap), y, cardWidth, height);
            return height;
        }

        void LayoutDetailStopDock(float inner)
        {
            var dock = C<RectTransform>("PumpStopDock");
            var card = C<RectTransform>("PumpCard");
            bool showDock = stopFirst && page == "Detail" && !arPlaceholder;
            var parent = showDock ? dock : card;
            var stop = C<RectTransform>("PumpOff");
            var status = C<TMP_Text>("PumpStatus");
            if (stop.parent != parent) stop.SetParent(parent, false);
            if (status.transform.parent != parent) status.transform.SetParent(parent, false);
            Set("PumpCard", !stopFirst);
            Set("PumpTitle", false);
            Set("PumpOn", !stopFirst);
            Set("PumpDuration", !stopFirst);
            Set("DurationSlider", !stopFirst);
            Set("PumpStatus", !string.IsNullOrEmpty(status.text));

            float height = 0;
            if (showDock)
            {
                float u = mobileUnit, pad = 6 * u;
                float yy = pad;
                if (status.gameObject.activeSelf)
                    yy += PlaceDetailLabel("PumpStatus", 14, mobileGutter, yy, inner) + 4 * u;
                Finish("PumpOff", Palette.Danger, SurfaceFinish.Glass, 14 * u);
                yy += PlaceDetailButton("PumpOff", mobileGutter, yy, inner);
                height = yy + pad;
                Bottom(dock, height);
                dock.anchoredPosition = Vector2.up * mobileNavigationHeight;
            }
            Set("PumpStopDock", showDock);
            C<RectTransform>("Pages").offsetMin = new Vector2(0, mobileNavigationHeight + height);
            var toast = C<RectTransform>("Toast");
            toast.anchoredPosition = new Vector2(toast.anchoredPosition.x, showDock
                ? Mathf.Max(detailToastBaseY, mobileNavigationHeight + height + 4 * mobileUnit) : detailToastBaseY);
        }

        float LayoutDetailPump(float y, float inner)
        {
            float u = mobileUnit, pad = 8 * u, gap = 6 * u, width = inner - 2 * pad;
            float yy = pad;
            Finish("PumpOn", Palette.Green, SurfaceFinish.Primary, 14 * u);
            Finish("PumpOff", Palette.Danger, SurfaceFinish.Glass, 14 * u);
            C<TMP_Text>("PumpOnText").fontSize = C<TMP_Text>("PumpOffText").fontSize = MobileText(16);
            float startMin = Mathf.Max(mobileTouchHeight, ButtonLabelWidth("PumpOn"));
            float stopMin = Mathf.Max(mobileTouchHeight, ButtonLabelWidth("PumpOff"));
            if (startMin + stopMin + gap > width)
            {
                yy += PlaceDetailButton("PumpOn", pad, yy, width) + gap;
                yy += PlaceDetailButton("PumpOff", pad, yy, width);
            }
            else
            {
                float startWidth = Mathf.Clamp(width * .56f, startMin, width - gap - stopMin);
                yy += Mathf.Max(PlaceDetailButton("PumpOn", pad, yy, startWidth),
                    PlaceDetailButton("PumpOff", pad + startWidth + gap, yy, width - startWidth - gap));
            }

            if (nodes["PumpStatus"].activeSelf)
            {
                yy += 4 * u;
                yy += PlaceDetailLabel("PumpStatus", 14, pad, yy, width);
            }
            yy += 4 * u;
            yy += PlaceDetailLabel("PumpDuration", 14, pad, yy, width);
            Place(C<RectTransform>("DurationSlider"), pad, yy, width, mobileTouchHeight);
            yy += mobileTouchHeight + pad;
            Place(C<RectTransform>("PumpCard"), mobileGutter, y, inner, yy);
            return yy;
        }

        float LayoutDetailPreview(float y, float inner)
        {
            float u = mobileUnit, pad = 10 * u, width = inner - 2 * pad;
            float previewLimit = mobileWidthDp <= 320 || mobileSize.y < 480 * u ? 110 : 166;
            bool hasLeafPhoto = nodes["PhotographedLeafNote"].activeSelf;
            float preview = Mathf.Clamp(mobileSize.y * .22f, 96 * u, previewLimit * u) - (hasLeafPhoto ? 16 * u : 0);
            var model = C<RectTransform>("TwinViewport");
            const float aspect = .8f;
            float w = preview * aspect;
            Place(model, (inner - w) / 2, pad, w, preview);
            var open = C<RectTransform>("OpenModelViewer");
            Place(open, pad, pad, width, preview);
            float chipWidth = Mathf.Max(80 * u, MobileText(15) * 5);
            Place(C<RectTransform>("ModelViewerChip"), width - chipWidth, 0, chipWidth, mobileTouchHeight);
            Place(C<RectTransform>("ModelViewerChipText"), 0, 0, chipWidth, mobileTouchHeight);
            C<TMP_Text>("ModelViewerChipText").fontSize = MobileText(15);
            Place(C<RectTransform>("DetailPlantEmpty"), pad, pad, width, preview);
            C<TMP_Text>("DetailPlantEmpty").fontSize = MobileText(15);

            float yy = preview + pad + 6 * u;
            if (hasLeafPhoto)
                yy += PlaceDetailLabel("PhotographedLeafNote", 13, pad, yy, width) + 4 * u;
            if (nodes["VisibleFruitCountNote"].activeSelf)
                yy += PlaceDetailLabel("VisibleFruitCountNote", 13, pad, yy, width) + 4 * u;
            if (nodes["TwinOfflineBadge"].activeSelf)
                yy += PlaceDetailLabel("TwinOfflineBadge", 13, pad, yy, width) + 4 * u;
            var health = C<RectTransform>("HealthCard");
            float labelWidth = width * .33f;
            float label = PlaceDetailLabel("HealthEyebrow", 14, 0, 8 * u, labelWidth);
            float value = PlaceDetailLabel("HealthValue", 15, labelWidth + 4 * u, 8 * u, width - labelWidth - 4 * u);
            float healthHeight = 8 * u + Mathf.Max(label, value);
            Place(health, pad, yy, width, healthHeight);
            Place(C<RectTransform>("HealthDivider"), 0, 0, width, 1 * u);
            yy += healthHeight;
            if (!string.IsNullOrEmpty(C<TMP_Text>("DiseaseCap").text))
                yy += PlaceDetailLabel("DiseaseCap", 14, pad, yy + 4 * u, width) + 4 * u;
            Place(C<RectTransform>("PlantHero"), mobileGutter, y, inner, yy + pad);
            Place(C<RectTransform>("DetailPlantGlass"), 0, 0, inner, yy + pad);
            return yy + pad;
        }

        internal void UpdateTwinPreviewNotes(string fruitSummary, bool photographed)
        {
            bool showFruit = !string.IsNullOrEmpty(fruitSummary);
            bool layoutChanged = nodes["PhotographedLeafNote"].activeSelf != photographed ||
                nodes["VisibleFruitCountNote"].activeSelf != showFruit;
            Set("PhotographedLeafNote", photographed);
            Set("VisibleFruitCountNote", showFruit);
            if (showFruit) Text("VisibleFruitCountNote", fruitSummary);
            if (page == "Detail" && (layoutChanged || detailLayoutDirty)) LayoutDetail();
        }

        float LayoutDetailAlerts(float y, float inner)
        {
            float pad = 10 * mobileUnit;
            float height = PlaceDetailLabel("AlertsText", 14, pad, pad, inner - 2 * pad) + 2 * pad;
            Place(C<RectTransform>("AlertsCard"), mobileGutter, y, inner, height);
            return height;
        }

        float LayoutDetailChart(float y, float inner)
        {
            float u = mobileUnit, pad = 10 * u, width = inner - 2 * pad;
            bool empty = nodes["ChartEmpty"].activeSelf;
            Set("RangeHeading", !empty);
            float title = PlaceDetailLabel("ChartTitle", 17, pad, pad, width);
            float yy = pad + title + 6 * u;
            if (!empty)
            {
                var heading = C<TMP_Text>("RangeHeading");
                heading.fontSize = MobileText(13);
                float space = width - C<TMP_Text>("ChartTitle").preferredWidth - 8 * u;
                bool beside = heading.preferredWidth <= space;
                heading.alignment = beside ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.Left;
                if (beside) Place(heading.rectTransform, pad + width - space, pad, space, title);
                else yy += PlaceFormLabel("RangeHeading", pad, yy, width) + 4 * u;
            }
            float col = (width - 8 * u) / 2;
            float left = PlaceDetailLabel("ChartLegend", 14, pad, yy, col);
            float right = PlaceDetailLabel("TempLegend", 14, pad + col + 8 * u, yy, col);
            yy += Mathf.Max(left, right) + 2 * u;
            if (!empty)
            {
                float size = MobileText(20);
                foreach (var name in new[] { "SoilRange", "TempRange" })
                {
                    var range = C<TMP_Text>(name);
                    range.fontSize = size;
                    if (range.preferredWidth > col) size *= col / range.preferredWidth;
                }
                C<TMP_Text>("SoilRange").fontSize = C<TMP_Text>("TempRange").fontSize = size;
                left = PlaceFormLabel("SoilRange", pad, yy, col);
                right = PlaceFormLabel("TempRange", pad + col + 8 * u, yy, col);
                yy += Mathf.Max(left, right) + 4 * u;
            }
            Place(C<RectTransform>("SoilChart"), pad, yy, col, 40 * u);
            Place(C<RectTransform>("TempChart"), pad + col + 8 * u, yy, col, 40 * u);
            Place(C<RectTransform>("ChartEmpty"), pad, yy, width, 40 * u);
            C<TMP_Text>("ChartEmpty").fontSize = MobileText(14);
            yy += 44 * u;
            if (!empty) yy += PlaceDetailLabel("ChartHours", 13, pad, yy, width);
            yy += pad;
            Place(C<RectTransform>("ChartCard"), mobileGutter, y, inner, yy);
            return yy;
        }

        float PlaceDetailLabel(string name, float sp, float x, float y, float width)
        {
            var label = C<TMP_Text>(name);
            label.fontSize = MobileText(sp);
            label.overflowMode = TextOverflowModes.Overflow;
            return PlaceFormLabel(name, x, y, width);
        }

        float ButtonLabelWidth(string name)
        {
            var label = C<TMP_Text>(name + "Text");
            return label.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity).x + 12 * mobileUnit;
        }

        float PlaceDetailButton(string name, float x, float y, float width)
        {
            var label = C<TMP_Text>(name + "Text");
            label.fontSize = MobileText(16);
            float pad = 6 * mobileUnit;
            float height = Mathf.Max(mobileTouchHeight, label.GetPreferredValues(label.text, width - 2 * pad, Mathf.Infinity).y + 8 * mobileUnit);
            Place(C<RectTransform>(name), x, y, width, height);
            Place(label.rectTransform, pad, 0, width - 2 * pad, height);
            return height;
        }

        void LayoutDetailDialog(bool confirmation)
        {
            float u = mobileUnit, pad = 12 * u, gap = 8 * u;
            float w = mobileSize.x - 2 * mobileGutter, inner = w - 2 * pad;
            var title = C<TMP_Text>("ModalTitle");
            title.fontSize = MobileText(21);
            float titleHeight = Mathf.Min(title.GetPreferredValues(title.text, inner, Mathf.Infinity).y + 6, mobileSize.y * .27f);
            Place(title.rectTransform, pad, pad, inner, titleHeight);
            float bodyTop = pad + titleHeight + gap;
            var body = C<TMP_Text>("ModalText");
            body.fontSize = MobileText(16);
            body.overflowMode = TextOverflowModes.Overflow;
            float bodyHeight = body.GetPreferredValues(body.text, inner, Mathf.Infinity).y + 6;
            float buttonWidth = confirmation ? (inner - gap) / 2 : inner;
            float buttonsHeight = PlaceDetailButton("ModalCancel", pad, 0, buttonWidth);
            if (confirmation)
                buttonsHeight = Mathf.Max(buttonsHeight, PlaceDetailButton("ModalConfirm", pad + buttonWidth + gap, 0, buttonWidth));
            float available = Mathf.Max(20 * u, mobileSize.y - bodyTop - buttonsHeight - 3 * pad - gap);
            float visible = Mathf.Min(bodyHeight, available);
            Place(C<RectTransform>("ModalBodyScroll"), pad, bodyTop, inner, visible);
            var scrollContent = C<RectTransform>("ModalBodyScrollContent");
            scrollContent.sizeDelta = new Vector2(0, bodyHeight);
            scrollContent.anchoredPosition = Vector2.zero;
            Place(body.rectTransform, 0, 0, inner, bodyHeight);
            float buttonY = bodyTop + visible + gap;
            PlaceDetailButton("ModalCancel", pad, buttonY, buttonWidth);
            if (confirmation) PlaceDetailButton("ModalConfirm", pad + buttonWidth + gap, buttonY, buttonWidth);
            C<RectTransform>("ModalCard").sizeDelta = new Vector2(w, buttonY + buttonsHeight + pad);
        }

        void SetDetailRefreshState(bool busy)
        {
            if (refreshingDetail == busy) return;
            refreshingDetail = busy;
            C<Button>("Refresh").interactable = !busy;
            Set("RefreshStatus", busy);
            detailLayoutDirty = true;
            if (page == "Detail") LayoutDetail();
        }

        static readonly (string Name, AccessibilityRole Role, string Label)[] DetailAccessibilityItems =
        {
            ("DetailViewport", AccessibilityRole.ScrollView, "Chi tiết cây"),
            ("DetailTitle", AccessibilityRole.StaticText, null),
            ("UpdateAge", AccessibilityRole.StaticText, null),
            ("Refresh", AccessibilityRole.Button, "Làm mới số đo"),
            ("DetailAttention", AccessibilityRole.StaticText, null),
            ("SoilValue", AccessibilityRole.StaticText, "Độ ẩm đất"),
            ("TemperatureValue", AccessibilityRole.StaticText, "Nhiệt độ"),
            ("AlertsText", AccessibilityRole.StaticText, null),
            ("HumidityValue", AccessibilityRole.StaticText, "Độ ẩm không khí"),
            ("LightValue", AccessibilityRole.StaticText, "Ánh sáng"),
            ("ChartTitle", AccessibilityRole.StaticText, null),
            ("SoilRange", AccessibilityRole.StaticText, "Độ ẩm đất thấp nhất đến cao nhất"),
            ("TempRange", AccessibilityRole.StaticText, "Nhiệt độ thấp nhất đến cao nhất"),
            ("ChartEmpty", AccessibilityRole.StaticText, null),
            ("PumpOn", AccessibilityRole.Button, "Bắt đầu tưới"),
            ("PumpOff", AccessibilityRole.Button, "Dừng bơm"),
            ("PumpStatus", AccessibilityRole.StaticText, null),
            ("OpenModelViewer", AccessibilityRole.Button, "Xem cây 3D"),
            ("TabGarden", AccessibilityRole.TabButton, "Vườn"),
            ("TabDetail", AccessibilityRole.TabButton, "Cây"),
            ("TabAR", AccessibilityRole.TabButton, "AR"),
            ("TabSettings", AccessibilityRole.TabButton, "Cài đặt")
        };

        void UpdateRefreshAccessibility()
        {
            var icon = C<RectTransform>("RefreshIcon");
            if (icon.gameObject.activeInHierarchy)
                icon.localRotation = refreshingDetail ? Quaternion.Euler(0, 0, -Time.unscaledTime * 180) : Quaternion.identity;

            bool covered = nodes["Modal"].activeSelf || nodes["PlantForm"].activeSelf ||
                nodes["MarkerSheet"].activeSelf || nodes["ModelViewer"].activeSelf;
            if (page != "Detail" || covered || !AssistiveSupport.isScreenReaderEnabled)
            {
                ClearRefreshAccessibility();
                return;
            }

            var active = AssistiveSupport.activeHierarchy;
            if (refreshHierarchy != active) ClearRefreshAccessibility();
            if (refreshHierarchy == null)
            {
                refreshHierarchy = active ?? new AccessibilityHierarchy();
                ownsRefreshHierarchy = active == null;
            }

            var viewport = C<RectTransform>("DetailViewport");
            var screen = AccessibilityFrame(C<RectTransform>("SafeArea"));
            var clip = AccessibilityFrame(viewport);
            bool structureChanged = false, framesChanged = false;
            foreach (var (name, role, label) in DetailAccessibilityItems)
            {
                var target = C<RectTransform>(name);
                bool inContent = target.IsChildOf(viewport);
                var limit = inContent ? clip : screen;
                var frame = AccessibilityFrame(target);
                bool visible = target.gameObject.activeInHierarchy && frame.width > 0 && frame.height > 0 &&
                    frame.xMin >= limit.xMin - .5f && frame.yMin >= limit.yMin - .5f &&
                    frame.xMax <= limit.xMax + .5f && frame.yMax <= limit.yMax + .5f;
                var text = target.GetComponent<TMP_Text>();
                visible &= !text || !string.IsNullOrEmpty(text.text);
                accessibleDetailNodes.TryGetValue(name, out var node);
                if (!visible)
                {
                    if (node == null) continue;
                    refreshHierarchy.RemoveNode(node);
                    accessibleDetailNodes.Remove(name);
                    structureChanged = true;
                    continue;
                }

                if (node == null)
                {
                    node = refreshHierarchy.AddNode(label ?? text?.text ?? "");
                    node.role = role;
                    node.frameGetter = () => AccessibilityFrame(target);
                    if (target.TryGetComponent<Button>(out var button))
                        node.invoked += () => InvokeDetailAccessibility(button);
                    if (role == AccessibilityRole.ScrollView)
                        node.scrolled += ScrollDetailAccessibility;
                    accessibleDetailNodes.Add(name, node);
                    structureChanged = true;
                }
                if (node.frame != frame)
                {
                    node.frame = frame;
                    framesChanged = true;
                }
                var control = target.GetComponent<Selectable>();
                var state = control && !control.interactable ? AccessibilityState.Disabled : AccessibilityState.None;
                if (node.state != state) node.state = state;
                if (label == null && text && node.label != text.text) node.label = text.text;
                string value = name == "Refresh" && refreshingDetail ? "Đang làm mới" : label != null && text ? text.text : "";
                if (node.value != value) node.value = value;
            }

            if (ownsRefreshHierarchy && AssistiveSupport.activeHierarchy != refreshHierarchy)
            {
                if (accessibleDetailNodes.Count > 0) AssistiveSupport.activeHierarchy = refreshHierarchy;
            }
            else if (structureChanged || (framesChanged && Time.unscaledTime >= nextAccessibilityLayoutNotice))
            {
                nextAccessibilityLayoutNotice = Time.unscaledTime + .2f;
                AssistiveSupport.notificationDispatcher?.SendLayoutChanged();
            }
        }

        Rect AccessibilityFrame(RectTransform target)
        {
            var canvas = target.GetComponentInParent<Canvas>();
            Camera camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            float h = camera && camera.targetTexture ? camera.targetTexture.height : Screen.height;
            target.GetWorldCorners(refreshCorners);
            var a = RectTransformUtility.WorldToScreenPoint(camera, refreshCorners[0]);
            var b = RectTransformUtility.WorldToScreenPoint(camera, refreshCorners[2]);
            return Rect.MinMaxRect(a.x, h - b.y, b.x, h - a.y);
        }

        static bool InvokeDetailAccessibility(Button button)
        {
            if (!button.isActiveAndEnabled || !button.interactable) return false;
            button.onClick.Invoke();
            return true;
        }

        bool ScrollDetailAccessibility(AccessibilityScrollDirection direction)
        {
            int step = direction switch
            {
                AccessibilityScrollDirection.Up or AccessibilityScrollDirection.Backward => 1,
                AccessibilityScrollDirection.Down or AccessibilityScrollDirection.Forward => -1,
                _ => 0
            };
            var scroll = C<ScrollRect>("Detail");
            float distance = Mathf.Max(1, scroll.content.rect.height - scroll.viewport.rect.height);
            float position = Mathf.Clamp01(scroll.verticalNormalizedPosition + step * .8f * scroll.viewport.rect.height / distance);
            if (Mathf.Approximately(scroll.verticalNormalizedPosition, position)) return false;
            scroll.verticalNormalizedPosition = position;
            return true;
        }

        void ClearRefreshAccessibility()
        {
            if (refreshHierarchy == null) return;
            foreach (var node in accessibleDetailNodes.Values) refreshHierarchy.RemoveNode(node);
            accessibleDetailNodes.Clear();
            if (AssistiveSupport.activeHierarchy == refreshHierarchy)
            {
                if (ownsRefreshHierarchy && refreshHierarchy.rootNodes.Count == 0)
                    AssistiveSupport.activeHierarchy = null;
                else AssistiveSupport.notificationDispatcher?.SendLayoutChanged();
            }
            refreshHierarchy = null;
            ownsRefreshHierarchy = false;
        }
    }
}
