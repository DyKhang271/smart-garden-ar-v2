using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed partial class ArGardenRuntime
    {
        bool screenPanels;
        bool sheetCollapsed = true;
        string captureFeedback;
        int screenPot = -1;
        RectTransform screenPanelGroup, screenSafetyRoot, lensHint, lensChrome, lensCaptureGuide, markerLeader;
        RectTransform lensHeader, lensScanSurface;
        TMP_Text lensModeTitle, lensScanStatus, markerReading, sheetToggleLabel;
        readonly ScrollRect[] screenScrolls = new ScrollRect[MaxTrackedPlants];
        readonly RectTransform[] screenFrames = new RectTransform[MaxTrackedPlants], screenHeaders = new RectTransform[MaxTrackedPlants], screenFooters = new RectTransform[MaxTrackedPlants];
        readonly Button[] screenPotButtons = new Button[MaxTrackedPlants];
        readonly RectTransform[] screenPotUnderlines = new RectTransform[MaxTrackedPlants];
        Button screenFocusButton, lensBackButton, sheetToggle;
        IconGraphic lensBackIcon, sheetToggleIcon;
        float panelWidth, panelHeight, panelDpi, panelCanvasScale, nextPanelLayout, safetyHeight;
        float previewDensity, previewFontScale, panelFontScale;
        float nextDisplayMetricsRead;
        MobileDisplayMetrics displayMetrics;
        string panelCaptureGuideText, panelHudText, panelScanStatus;
        float panelActionsTop, panelContentTop;
        bool panelHasActions;
        TMP_Text lensFeedback;
        bool panelHasFeedback;
        int panelStopMask;
        readonly string[] panelStatusText = new string[MaxTrackedPlants];
        bool CaptureOpen => capturing || PhotoReviewOpen || FruitReviewOpen || (captureControls && captureControls.activeSelf);
        bool ScreenModalOpen => CaptureOpen || (pumpDialog && pumpDialog.activeSelf) ||
            (focusView && focusView.activeSelf);
        bool HasScreenPlant => cameraProblem == null && screenPot >= 0 && tracked[screenPot] && targets[screenPot];
        bool CaptureProcessing => capturing && captureControls && !captureControls.activeSelf && !PhotoReviewOpen && !FruitReviewOpen;
        bool NeedsStop(int index)
        {
            var plant = store?.Plant(LocalPlantId(index));
            return plant != null && (store.PumpUncertain(plant.Id) || store.Busy(plant.Id) || plant.Latest?.PumpOn == true ||
                store.PumpPending(plant.Id, "on") || store.PumpPending(plant.Id, "off") || store.AwaitingStop(plant.Id));
        }
        void PromotePanelsToHud()
        {
            if (screenPanels || !hud) return;
            var safe = hud.transform.Find("AR safe controls");
            var chrome = lensChrome = BoardBox(safe, "Field Lens camera chrome", LensSurface); PanelRect(chrome, 24, 24, 1032, 144); chrome.SetAsFirstSibling();
            screenPanelGroup = BoardBox(safe, "Field Lens sheets", Color.clear); GardenAppView.Stretch(screenPanelGroup);
            screenSafetyRoot = BoardBox(safe, "Fixed irrigation safety lane", Color.clear); GardenAppView.Stretch(screenSafetyRoot);
            lensCaptureGuide = BoardBox(captureControls.transform, "Framing instruction surface", LensSurface); lensCaptureGuide.SetAsFirstSibling();
            // A narrow dark backing around the white edge keeps the crop legible on either feed tone.
            captureFrame.GetComponent<UnityEngine.UI.Outline>().enabled = false;
            captureFrame.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            for (int backing = 0; backing < 2; backing++)
            for (int edge = 0; edge < 4; edge++)
            {
                bool horizontal = edge < 2; float side = edge % 2;
                var line = BoardBox(captureFrame, (backing == 0 ? "Frame contrast " : "Frame edge ") + edge,
                    backing == 0 ? Color.black : Color.white);
                line.GetComponent<SurfaceGraphic>().radius = 0;
                line.anchorMin = horizontal ? new Vector2(0, side) : new Vector2(side, 0);
                line.anchorMax = horizontal ? new Vector2(1, side) : new Vector2(side, 1);
                line.pivot = new Vector2(.5f, .5f); line.anchoredPosition = Vector2.zero;
                float thickness = backing == 0 ? 12 : 4;
                line.sizeDelta = horizontal ? new Vector2(backing == 0 ? 12 : 0, thickness) : new Vector2(thickness, backing == 0 ? 12 : 0);
            }
            for (int i = 0; i < MaxTrackedPlants; i++)
            {
                int index = i;
                screenPotButtons[i] = AddButton(screenPanelGroup, "Chậu " + (i + 1), Vector2.zero, new Vector2(194, 144), () => SelectScreenPot(index)); ModernButton(screenPotButtons[i]); screenPotButtons[i].GetComponentInChildren<TMP_Text>(true).richText = false;
                var tabHit = screenPotButtons[i].GetComponent<UnityEngine.UI.Image>(); tabHit.enabled = true; tabHit.color = Color.clear; tabHit.raycastTarget = true;
                screenPotButtons[i].targetGraphic.raycastTarget = false;
                screenPotUnderlines[i] = BoardBox(screenPotButtons[i].transform, "Selected pot indicator", LensMint);
                if (!anchors[i]) continue;
                PromotePanelSlot(i);
            }
            // Selector is fixed in the sheet header, not inside its scrolling text.
            foreach (var button in screenPotButtons) button.transform.SetAsLastSibling();
            screenFocusButton = AddButton(safe, "Xem cây", Vector2.zero, new Vector2(240, 144), () => { if (!ScreenModalOpen && screenPot >= 0) ShowFocus(screenPot); }); ModernButton(screenFocusButton);
            if (focusEntrance) focusEntrance.gameObject.SetActive(false);
            cameraStatusCard.gameObject.SetActive(false);
            var title = lensModeTitle = BoardLabel(safe, "Field Lens title", "Quan sát cây", 44); title.alignment = TextAlignmentOptions.Center;
            PanelRect(title.rectTransform, 300, 52, 480, 80);
            lensHint = BoardBox(safe, "Camera feedback", LensSurface); PanelRect(lensHint, 48, 184, 984, 112);
            hudStatus.gameObject.SetActive(false);
            lensFeedback = BoardLabel(lensHint, "Visible camera feedback", "", 34);
            lensFeedback.richText = false;
            lensFeedback.alignment = TextAlignmentOptions.MidlineLeft;
            lensFeedback.overflowMode = TextOverflowModes.Ellipsis;
            lensHeader = BoardBox(safe, "Camera header", Color.clear);
            lensBackButton.transform.SetParent(lensHeader, false);
            lensScanSurface = BoardBox(lensHeader, "Marker status surface", LensSurface);
            lensScanStatus = BoardLabel(lensScanSurface, "Marker scan status", "", 42);
            lensScanStatus.alignment = TextAlignmentOptions.MidlineLeft;
            lensScanStatus.richText = false;
            markerLeader = BoardBox(safe, "Marker callout stem", LensMint);
            sheetToggle = AddButton(safe, "Thu gọn", Vector2.zero, new Vector2(280, 144), ToggleScreenSheet);
            sheetToggle.name = "Field Lens sheet toggle";
            ModernButton(sheetToggle);
            sheetToggleLabel = sheetToggle.GetComponentInChildren<TMP_Text>(true);
            markerReading = BoardLabel(sheetToggle.transform, "Pot reading", "", 32);
            markerReading.richText = false;
            markerReading.textWrappingMode = TextWrappingModes.NoWrap;
            markerReading.overflowMode = TextOverflowModes.Ellipsis;
            markerReading.alignment = TextAlignmentOptions.MidlineLeft;
            sheetToggleLabel.richText = false;
            sheetToggleLabel.overflowMode = TextOverflowModes.Ellipsis;
            sheetToggleLabel.alignment = TextAlignmentOptions.MidlineLeft;
            sheetToggleLabel.textWrappingMode = TextWrappingModes.NoWrap;
            sheetToggleIcon = IconGraphic.PlaceIn(sheetToggle.transform, "Chevron", IconKind.ChevronDown, LensMint);
            screenPanels = true; Canvas.ForceUpdateCanvases(); UpdateScreenPanels();
        }
        void ToggleScreenSheet()
        {
            if (!HasScreenPlant || ScreenModalOpen) return;
            sheetCollapsed = !sheetCollapsed;
            if (sheetCollapsed && screenScrolls[screenPot]) screenScrolls[screenPot].StopMovement();
            nextPanelLayout = 0;
            UpdateScreenPanels();
        }

        void LayoutLensBack(float size, float unit)
        {
            ((SurfaceGraphic)lensBackButton.targetGraphic).SetFinish(SurfaceFinish.Glass, size / 2);
            lensBackIcon.rectTransform.sizeDelta = Vector2.one * (25 * unit);
        }
        void PromotePanelSlot(int index)
        {
            if (!anchors[index] || screenFrames[index]) return;
                var frame = screenFrames[index] = BoardBox(screenPanelGroup, "Field Lens sheet " + (index + 1), LensSurface); frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, 1); frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                var header = screenHeaders[index] = BoardBox(frame, "Sheet header", Color.clear); header.anchorMin = header.anchorMax = header.pivot = new Vector2(.5f, 1);
                var footer = screenFooters[index] = BoardBox(screenSafetyRoot, "Fixed irrigation " + (index + 1), LensSurface); footer.anchorMin = footer.anchorMax = footer.pivot = new Vector2(.5f, 0);
                var scrollObject = new GameObject("Sheet ScrollView " + (index + 1), typeof(RectTransform), typeof(UnityEngine.UI.ScrollRect)); scrollObject.layer = 5; scrollObject.transform.SetParent(frame, false);
                var viewportObject = new GameObject("Viewport", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(RectMask2D)); viewportObject.layer = 5; viewportObject.transform.SetParent(scrollObject.transform, false);
                var viewport = (RectTransform)viewportObject.transform; GardenAppView.Stretch(viewport); viewportObject.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
                var canvas = anchors[index].GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.overrideSorting = false;
                anchors[index].transform.SetParent(viewport, false); var content = anchors[index].GetComponent<RectTransform>(); content.anchorMin = content.anchorMax = content.pivot = new Vector2(.5f, 1); content.anchoredPosition = Vector2.zero;
                var scroll = scrollObject.GetComponent<UnityEngine.UI.ScrollRect>(); scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false; scroll.vertical = true; scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 45; screenScrolls[index] = scroll;
                if (twinDragHandles[index]) twinDragHandles[index].gameObject.SetActive(false);
                BuildModernBoard(index);
        }
        bool SelectScreenPot(int index)
        {
            if (index < 0 || index >= MaxTrackedPlants || ScreenModalOpen) return false;
            if (!tracked[index]) { SetHud("Hướng camera vào mã trên chậu của cây."); return false; }
            if (selectedTarget >= 0 && index != selectedTarget) InvalidateCapture();
            screenPot = index;
            sheetCollapsed = false;
            SetTrackingHint("Đã nhận mã chậu.");
            RefreshAll(); UpdateScreenPanels(); return true;
        }
        static void PanelRect(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height);
        }
        string CaptureModeTitle => fruitCapture ? "Đếm quả" : "Chụp lá";
        string CaptureIdentity => CapturePlantName + (MarkerId(selectedTarget) is string marker ? " · " + marker : "");
        string CaptureBlockMessage => cameraProblem ?? (captureConflictingMarker == null ? null :
            "Đang thấy " + captureConflictingMarker + ". Quét lại " + MarkerId(selectedTarget) + " để chụp.");
        string CaptureGuideText => CaptureIdentity + "\n" + (CaptureBlockMessage ?? captureFeedback ??
            (fruitCapture ? "Đưa chùm quả cần đếm vào khung."
            : "Đặt một lá trên nền sáng trơn, chừa khoảng trống quanh lá."));
        string MarkerDisplayMode => MarkerExport.ModeName(app && app.Config && app.Config.useMock);

        string IdleMarkerHint => MarkerDisplayMode +
            " · Chưa nhận mã\nQuét đúng mã của chậu trong vườn này.";

        string CameraScanStatus => MarkerDisplayMode + " · " + (cameraProblem != null ? "Camera chưa sẵn sàng" :
            tracked.Any(found => found) ? "Đã nhận mã" : "Chưa nhận mã");

        string LensFeedbackText
        {
            get
            {
                if (CaptureProcessing)
                    return CaptureIdentity + "\n" + (fruitCapture ? "Đang nhận diện quả trên máy…" : "Đang phân tích ảnh lá…");
                if (!hudTrackingHint) return hudStatus.text;
                return rosterHint ?? (showingSavedRoster ? "Danh sách cây đã lưu." : null);
            }
        }
        void UpdateCaptureLabels()
        {
            lensModeTitle.text = CaptureModeTitle;
            leafCaptureGuide.text = CaptureGuideText;
            captureShutter.interactable = !capturing && CaptureBlockMessage == null;
            foreach (var button in captureControls.GetComponentsInChildren<Button>(true))
            {
                bool cancel = button.name == "Button Hủy chụp";
                button.GetComponentInChildren<TMP_Text>(true).text = cancel ? "Hủy" : fruitCapture ? "Chụp quả" : "Chụp lá";
            }
        }

        MobileDisplayMetrics CurrentDisplayMetrics
        {
            get
            {
                if (displayMetrics.Density <= 0 || Time.unscaledTime >= nextDisplayMetricsRead)
                {
                    displayMetrics = MobileDisplayMetrics.Read();
                    nextDisplayMetricsRead = Time.unscaledTime + .5f;
                }
                return displayMetrics;
            }
        }

        float ArDensity
        {
            get
            {
                if (previewDensity > 0) return previewDensity;
#if UNITY_ANDROID && !UNITY_EDITOR
                return CurrentDisplayMetrics.Density;
#else
                return Screen.dpi >= 100 && Screen.dpi <= 1000 ? Screen.dpi / 160 : Screen.width / 360f;
#endif
            }
        }

        float ArUnit => Mathf.Max(3, ArDensity / Mathf.Max(.1f, hud.scaleFactor));

        float ArTextSize(float sp, float unit)
        {
            if (previewFontScale > 0) return sp * unit * previewFontScale;
            var metrics = CurrentDisplayMetrics;
            return unit * metrics.TextPixels(sp) / metrics.Density;
        }

        void LayoutScreenPanels(string scanStatus, bool hasActions, string feedback)
        {
            if (!screenPanelGroup) return;
            float width = Mathf.Max(1, screenPanelGroup.rect.width), height = Mathf.Max(1, screenPanelGroup.rect.height);
            float dpi = ArDensity * 160, canvasScale = Mathf.Max(.1f, hud.scaleFactor);
            float fontScale = previewFontScale > 0 ? previewFontScale : CurrentDisplayMetrics.FontScale;
            int stopMask = 0, activeStops = 0;
            for (int i = 0; i < MaxTrackedPlants; i++)
                if (NeedsStop(i)) { stopMask |= 1 << i; activeStops++; }
            bool changed = panelStopMask != stopMask || panelCaptureGuideText != CaptureGuideText || panelHudText != feedback || panelScanStatus != scanStatus || panelHasActions != hasActions || panelFontScale != fontScale ||
                Enumerable.Range(0, MaxTrackedPlants).Any(i => anchorStatus[i] && anchorStatus[i].text != panelStatusText[i]);
            if (Time.unscaledTime < nextPanelLayout && !changed && Mathf.Abs(width-panelWidth)<.1f && Mathf.Abs(height-panelHeight)<.1f && Mathf.Abs(dpi-panelDpi)<.1f && Mathf.Abs(canvasScale-panelCanvasScale)<.01f) return;
            panelStopMask = stopMask;
            panelWidth=width; panelHeight=height; panelDpi=dpi; panelCanvasScale=canvasScale; panelFontScale=fontScale; nextPanelLayout=Time.unscaledTime+.25f;
            panelCaptureGuideText = CaptureGuideText;
            panelHudText = feedback;
            panelScanStatus = scanStatus;
            panelHasActions = hasActions;
            panelHasFeedback = !string.IsNullOrEmpty(feedback);
            float unit = Mathf.Max(width/360, dpi/160/canvasScale), minimum=48*unit;
            float displayWidth=width*.90f, scale=displayWidth/1000, hit=Mathf.Max(136,minimum/scale);
            float inset = 12 * unit, controlTop = 8 * unit, laneGap = 8 * unit;
            float focusWidth = 83 * unit;
            float rowHeight = LayoutCameraHeader(scanStatus, width, unit, inset, controlTop, minimum);
            panelActionsTop = controlTop + rowHeight + laneGap;
            panelContentTop = panelActionsTop + (hasActions ? minimum + laneGap : 0);
            float statusTop = hasActions ? panelContentTop : panelContentTop - 3 * unit;
            float headerHeight = 144 * scale, footerHeight = (hit + 88) * scale;
            int columns = activeStops > 1 ? 2 : 1;
            float cellWidth = (displayWidth - (columns - 1) * laneGap) / columns, stopRowHeight = 0;
            for (int i = 0; i < screenFooters.Length; i++)
            {
                if (!screenFooters[i]) continue;
                BindModernBoard(i);
                bool criticalStop = (stopMask & (1 << i)) != 0;
                float footerWidth = criticalStop && columns > 1 ? cellWidth / scale : 1000;
                float footer = LayoutIrrigationFooter(i, hit, unit, scale, criticalStop, footerWidth);
                screenFooters[i].sizeDelta = new Vector2(footerWidth, footer);
                screenFooters[i].localScale = Vector3.one * scale;
                if (criticalStop) stopRowHeight = Mathf.Max(stopRowHeight, footer * scale);
            }
            int cell = 0;
            for (int i = 0; i < MaxTrackedPlants; i++)
            {
                if (!screenFooters[i]) continue;
                bool stop = (stopMask & (1 << i)) != 0;
                float x = stop && columns > 1 ? (cell % columns - .5f) * (cellWidth + laneGap) : 0;
                screenFooters[i].anchoredPosition = new Vector2(x, laneGap + (stop ? cell / columns : 0) * (stopRowHeight + laneGap));
                if (stop) cell++;
            }
            safetyHeight = activeStops == 0 ? footerHeight : laneGap + ((activeStops + columns - 1) / columns) * (stopRowHeight + laneGap);
            lensFeedback.fontSize = 14 * unit;
            float feedbackWidth = width - 2 * inset;
            float feedbackHeight = Mathf.Clamp(Mathf.Ceil(lensFeedback.GetPreferredValues(feedback ?? "", feedbackWidth - 16 * unit, Mathf.Infinity).y) + 12 * unit, minimum, 2 * minimum);
            PanelRect(lensHint, inset, statusTop, feedbackWidth, feedbackHeight);
            PanelRect(lensFeedback.rectTransform, 8 * unit, 0, feedbackWidth - 16 * unit, feedbackHeight);
            float sheetTop = (panelHasFeedback ? statusTop + feedbackHeight + laneGap : panelContentTop) + minimum + laneGap;
            float sheetHeight = Mathf.Min(height * .44f, Mathf.Max(0, height - sheetTop - safetyHeight - inset - 8 * unit));
            for (int i = 0; i < MaxTrackedPlants; i++)
            {
                if (!screenScrolls[i]) continue; panelStatusText[i]=anchorStatus[i].text;
                var frame=screenFrames[i]; frame.sizeDelta=new Vector2(displayWidth,sheetHeight); frame.GetComponent<SurfaceGraphic>().radius=20*unit;
                var header=screenHeaders[i]; header.anchoredPosition=Vector2.zero; header.sizeDelta=new Vector2(1000,144); header.localScale=Vector3.one*scale;
                var scrollRoot=(RectTransform)screenScrolls[i].transform; GardenAppView.Stretch(scrollRoot); scrollRoot.offsetMax=new Vector2(0,-headerHeight); scrollRoot.offsetMin=new Vector2(0,8*unit);
                var content=screenScrolls[i].content; content.localScale=Vector3.one*scale; content.sizeDelta=new Vector2(1000,LayoutModernBoard(i,hit));
                if(scrollToDiagnosis[i] && diagnosisScrolls[i].activeSelf && i == screenPot && HasScreenPlant && !sheetCollapsed && !ScreenModalOpen)
                {
                    float visibleHeight=screenScrolls[i].viewport.rect.height/scale; screenScrolls[i].verticalNormalizedPosition=1-Mathf.Clamp01(potBoards[i].DiagnosisY/Mathf.Max(1,content.rect.height-visibleHeight)); scrollToDiagnosis[i]=false;
                }
            }
            // Reserve a separate row for marker choices even when their camera poses overlap.
            float markerButtonWidth = Mathf.Min(108 * unit, (width - 2 * inset - (MaxTrackedPlants - 2) * laneGap) / (MaxTrackedPlants - 1));
            for (int i = 0; i < MaxTrackedPlants; i++)
            {
                BoardButtonRect(screenPotButtons[i], 0, 0, markerButtonWidth, minimum);
                var label = screenPotButtons[i].GetComponentInChildren<TMP_Text>(true);
                label.fontSize = 15 * unit;
                label.alignment = TextAlignmentOptions.Center;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
                screenPotUnderlines[i].gameObject.SetActive(false);
            }
            PanelRect(lensChrome, 8 * unit, 4 * unit, width - 16 * unit, minimum + 8 * unit);
            BoardButtonRect(screenFocusButton, width - inset - focusWidth, panelActionsTop, focusWidth, minimum);
            screenFocusButton.GetComponentInChildren<TMP_Text>(true).fontSize = 16 * unit;
            float titleX = inset + minimum + 9 * unit;
            lensModeTitle.fontSize = 16 * unit;
            lensModeTitle.overflowMode = TextOverflowModes.Ellipsis;
            PanelRect(lensModeTitle.rectTransform, titleX, controlTop, width - titleX - inset - focusWidth - 9 * unit, minimum);
            ((SurfaceGraphic)sheetToggle.targetGraphic).SetFinish(SurfaceFinish.Glass, 15 * unit);
            sheetToggleLabel.fontSize = ArTextSize(16, unit);
            markerReading.fontSize = 14 * unit;
            markerReading.color = LensMint;
            // Reflow framing/review around critical STOP; ReadPixels still hides the entire HUD.
            bool critical=activeStops>0; float reserved=critical?safetyHeight:0;
            if (PhotoReviewOpen) LayoutLeafReviewContent();
            foreach(var modal in new[]{photoReview,fruitReview,focusView})
            {
                var scroll=modal?modal.GetComponentInChildren<UnityEngine.UI.ScrollRect>(true):null;
                if(scroll)
                {
                    int reviewIndex=modal==photoReview?0:modal==fruitReview?1:-1;
                    float actionHeight=reviewIndex>=0&&reviewActionFooters[reviewIndex]?reviewActionFooters[reviewIndex].rect.height:0;
                    var viewport=scroll.viewport;viewport.offsetMin=new Vector2(24,24+reserved+actionHeight);
                    if(reviewIndex>=0&&reviewActionFooters[reviewIndex])reviewActionFooters[reviewIndex].anchoredPosition=new Vector2(0,reserved);
                    if (modal == fruitReview && FruitReviewOpen && pendingFruit != null &&
                        Mathf.Abs(fruitReviewViewportHeight - viewport.rect.height) > 1)
                        RedrawFruitReview();
                }
            }
            if (pumpDialog && pumpDialog.activeSelf)
                ((RectTransform)pumpDialog.transform.GetChild(0)).anchoredPosition = new Vector2(0, reserved * .5f);
            if(captureControls)
            {
                UpdateCaptureLabels();
                float actionsTop = height - reserved - minimum - 12 * unit;
                float x = inset;
                float gap = 8 * unit;
                float cancelWidth = 84 * unit;
                foreach (var button in captureControls.GetComponentsInChildren<Button>(true))
                {
                    bool cancel = button.name == "Button Hủy chụp";
                    BoardButtonRect(button, cancel ? x : x + cancelWidth + gap, actionsTop,
                        cancel ? cancelWidth : width - 2 * x - cancelWidth - gap, minimum);
                    var label = button.GetComponentInChildren<TMP_Text>(true);
                    label.fontSize = 16 * unit;
                    label.alignment = TextAlignmentOptions.Center;
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    label.overflowMode = TextOverflowModes.Ellipsis;
                }
                leafCaptureGuide.fontSize = 15 * unit;
                float guideHeight = Mathf.Max(52 * unit, leafCaptureGuide.GetPreferredValues(
                    leafCaptureGuide.text, width - 4 * inset, Mathf.Infinity).y + 10 * unit);
                float guideTop = actionsTop - guideHeight - gap;
                float frameTop = statusTop + 8 * unit;
                float frameArea = Mathf.Max(1, guideTop - frameTop - gap);
                float edge = Mathf.Min(width * .78f, frameArea);
                captureFrame.sizeDelta = Vector2.one * edge;
                captureFrame.anchoredPosition = new Vector2(0, height * .5f - frameTop - frameArea * .5f);
                PanelRect(lensCaptureGuide, inset, guideTop, width - 2 * inset, guideHeight);
                PanelRect(leafCaptureGuide.rectTransform, 2 * inset, guideTop, width - 4 * inset, guideHeight);
            }
        }

        float LayoutCameraHeader(string status, float width, float unit, float inset, float top, float touch)
        {
            float padding = 8 * unit;
            float statusX = inset + touch + 8 * unit;
            float statusWidth = Mathf.Max(1, width - inset - statusX);
            float textWidth = Mathf.Max(1, statusWidth - 2 * padding);
            lensScanStatus.fontSize = ArTextSize(15, unit);
            if (status != null && lensScanStatus.GetPreferredValues(status).x > textWidth)
                status = status.Replace(" · ", "\n");
            lensScanStatus.text = status ?? "";
            float textHeight = lensScanStatus.GetPreferredValues(lensScanStatus.text, textWidth, Mathf.Infinity).y;
            float height = Mathf.Max(touch, Mathf.Ceil(textHeight) + 8 * unit);
            PanelRect(lensHeader, 0, top, width, height);
            PanelRect((RectTransform)lensBackButton.transform, inset, (height - touch) * .5f, touch, touch);
            LayoutLensBack(touch, unit);
            PanelRect(lensScanSurface, statusX, 0, statusWidth, height);
            PanelRect(lensScanStatus.rectTransform, padding, 0, textWidth, height);
            return height;
        }

        bool TryMarkerPoint(int index, out Vector2 point)
        {
            point = default;
            if (!tracked[index] || !targets[index] || !arCamera) return false;
            var markerPose = slotRoots[index] ? slotRoots[index] : targets[index].transform;
            var viewport = arCamera.WorldToViewportPoint(markerPose.position);
            if (viewport.z <= arCamera.nearClipPlane || viewport.x < 0 || viewport.x > 1 ||
                viewport.y < 0 || viewport.y > 1) return false;
            var full = (RectTransform)hud.transform;
            var canvasPoint = full.TransformPoint(new Vector3(
                Mathf.Lerp(full.rect.xMin, full.rect.xMax, viewport.x),
                Mathf.Lerp(full.rect.yMin, full.rect.yMax, viewport.y)));
            var local = screenPanelGroup.InverseTransformPoint(canvasPoint);
            var rect = screenPanelGroup.rect;
            point = new Vector2(local.x - rect.xMin, rect.yMax - local.y);
            return true;
        }

        void UpdateScreenPanels()
        {
            if (!screenPanels || destroying) return;
            if (!HasScreenPlant && !ScreenModalOpen)
            {
                int next = cameraProblem != null ? -1 : Array.IndexOf(tracked, true);
                if (next >= 0 && selectedTarget >= 0 && next != selectedTarget)
                {
                    InvalidateCapture();
                    SetTrackingHint("Đã nhận mã chậu.");
                }
                screenPot = next;
                sheetCollapsed = true;
            }
            bool framing = captureControls && captureControls.activeSelf;
            bool review = PhotoReviewOpen || FruitReviewOpen || (focusView && focusView.activeSelf);
            bool confirmingPump = pumpDialog && pumpDialog.activeSelf;
            bool idle = !capturing && !review && !framing && !confirmingPump;
            bool markerVisible = false;
            Vector2 marker = default;
            if (idle && HasScreenPlant) markerVisible = TryMarkerPoint(screenPot, out marker);
            bool expanded = markerVisible && !sheetCollapsed;
            bool showAlternates = idle && cameraProblem == null && !expanded;
            int alternateMask = 0;
            if (showAlternates)
                for (int i = 0; i < MaxTrackedPlants; i++)
                    if (i != screenPot && TryMarkerPoint(i, out _)) alternateMask |= 1 << i;
            string feedback = markerVisible && hudTrackingHint ? null : LensFeedbackText;
            LayoutScreenPanels(idle ? CameraScanStatus : null, expanded || alternateMask != 0, feedback);
            float unit = Mathf.Max(panelWidth / 360, panelDpi / 160 / panelCanvasScale);
            float inset = 12 * unit, gap = 8 * unit, touch = 48 * unit;
            float topLimit = panelContentTop;
            bool anyStop = panelStopMask != 0;
            var plant = screenPot >= 0 ? store?.Plant(LocalPlantId(screenPot)) : null;
            bool showStart = expanded && app && app.Config && app.Config.useMock;

            screenPanelGroup.gameObject.SetActive(idle);
            lensChrome.gameObject.SetActive(framing || CaptureProcessing);
            lensModeTitle.gameObject.SetActive(framing || CaptureProcessing);
            lensModeTitle.text = framing || CaptureProcessing ? CaptureModeTitle : "Quan sát cây";
            sheetToggle.gameObject.SetActive(markerVisible);
            markerReading.gameObject.SetActive(markerVisible && sheetCollapsed);
            markerLeader.gameObject.SetActive(markerVisible && sheetCollapsed);
            sheetToggleIcon.SetKind(sheetCollapsed ? IconKind.ChevronUp : IconKind.ChevronDown);
            lensScanSurface.gameObject.SetActive(idle);
            lensHint.gameObject.SetActive(CaptureProcessing || idle && panelHasFeedback);
            lensFeedback.text = panelHudText ?? "";
            if (lensHint.gameObject.activeSelf) topLimit = -lensHint.anchoredPosition.y + lensHint.rect.height + gap;
            float bottomLimit = panelHeight - inset - (anyStop || showStart ? safetyHeight + gap : 0);
            if (markerVisible)
            {
                var toggle = (RectTransform)sheetToggle.transform;
                if (expanded)
                {
                    sheetToggleLabel.text = "Thu gọn";
                    float toggleWidth = Mathf.Max(touch, Mathf.Ceil(sheetToggleLabel.GetPreferredValues(sheetToggleLabel.text).x) + 46 * unit);
                    var frame = screenFrames[screenPot];
                    float y = Mathf.Clamp(marker.y + gap, topLimit + touch + gap,
                        Mathf.Max(topLimit + touch + gap, bottomLimit - frame.rect.height));
                    float x = Mathf.Clamp(marker.x, inset + frame.rect.width * .5f,
                        panelWidth - inset - frame.rect.width * .5f);
                    frame.anchoredPosition = new Vector2(x - panelWidth * .5f, -y);
                    PanelRect(toggle, x + frame.rect.width * .5f - toggleWidth, y - touch - gap, toggleWidth, touch);
                    PanelRect(sheetToggleIcon.rectTransform, 8 * unit, 14 * unit, 20 * unit, 20 * unit);
                    PanelRect(sheetToggleLabel.rectTransform, 34 * unit, 0, toggleWidth - 46 * unit, touch);
                }
                else
                {
                    float width = Mathf.Min(166 * unit, panelWidth - 2 * inset);
                    float x = Mathf.Clamp(marker.x - width * .5f, inset, panelWidth - inset - width);
                    float y = marker.y + 14 * unit;
                    if (y + touch > bottomLimit) y = marker.y - touch - 14 * unit;
                    y = Mathf.Clamp(y, topLimit, Mathf.Max(topLimit, bottomLimit - touch));
                    PanelRect(toggle, x, y, width, touch);
                    PanelRect(sheetToggleLabel.rectTransform, 12 * unit, 2 * unit, width - 43 * unit, 24 * unit);
                    PanelRect(markerReading.rectTransform, 12 * unit, 25 * unit, width - 36 * unit, 20 * unit);
                    PanelRect(sheetToggleIcon.rectTransform, width - 27 * unit, 16 * unit, 16 * unit, 16 * unit);
                    sheetToggleLabel.text = plant?.Name ?? "Chậu " + (screenPot + 1);
                    markerReading.text = potBoards[screenPot]?.SoilCaption ?? "Chưa có số đo";
                    Vector2 nearest = new Vector2(Mathf.Clamp(marker.x, x, x + width), Mathf.Clamp(marker.y, y, y + touch));
                    Vector2 delta = nearest - marker;
                    markerLeader.anchorMin = markerLeader.anchorMax = new Vector2(0, 1);
                    markerLeader.pivot = new Vector2(0, .5f);
                    markerLeader.anchoredPosition = new Vector2(marker.x, -marker.y);
                    markerLeader.sizeDelta = new Vector2(delta.magnitude, 1.5f * unit);
                    markerLeader.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-delta.y, delta.x) * Mathf.Rad2Deg);
                }
            }

            if (idle && !markerVisible && everTracked.Any(v => v) && hudTrackingHint)
                hudStatus.text = RosterAwareTrackingHint(IdleMarkerHint);
            float selectorX = inset;
            bool safetyVisible = hud.gameObject.activeSelf && (anyStop || showStart);
            screenSafetyRoot.gameObject.SetActive(safetyVisible);
            for (int i = 0; i < MaxTrackedPlants; i++)
            {
                bool selected = i == screenPot;
                var alternate = screenPotButtons[i];
                bool visibleAlternate = (alternateMask & (1 << i)) != 0;
                alternate.gameObject.SetActive(visibleAlternate);
                if (visibleAlternate)
                {
                    var rect = (RectTransform)alternate.transform;
                    rect.anchoredPosition = new Vector2(selectorX, -panelActionsTop);
                    selectorX += rect.rect.width + gap;
                }
                bool showDetails = selected && expanded;
                if (screenFrames[i]) screenFrames[i].gameObject.SetActive(showDetails);
                if (anchors[i]) anchors[i].SetActive(showDetails);
                if (anchorGroups[i])
                {
                    anchorGroups[i].alpha = 1;
                    anchorGroups[i].interactable = anchorGroups[i].blocksRaycasts = showDetails;
                }
                bool stop = (panelStopMask & (1 << i)) != 0;
                bool footer = safetyVisible && (stop || (!anyStop && selected && showStart));
                if (screenFooters[i])
                {
                    screenFooters[i].gameObject.SetActive(footer);
                    if (footer)
                    {
                        pumpButtons[i].gameObject.SetActive(!stop);
                        stopButtons[i].gameObject.SetActive(stop);
                    }
                }
                if (!twins[i] || !arCamera) continue;
                bool showTree = idle && cameraProblem == null && TryMarkerPoint(i, out _);
                twins[i].SetActive(showTree);
                if (!showTree) continue;
                // Metric content inherits EasyAR's filtered target pose. The model keeps
                // its dimensions in metres so moving the phone changes perspective naturally.
                var handle = twinDragHandles[i];
                twins[i].transform.localScale = handle.BaseModelScale;
                twins[i].transform.localRotation = Quaternion.identity;
                twins[i].transform.localPosition = -handle.FootInMeters;
            }
            screenFocusButton.gameObject.SetActive(expanded);
            lensBackButton.gameObject.SetActive(idle || CaptureProcessing);
            if (anyStop && safetyVisible) screenSafetyRoot.SetAsLastSibling();
        }

        void PositionScreenPumpDialog()
        {
            pumpDialog.transform.SetParent(hud.transform.Find("AR safe controls"), false);
            foreach (var node in pumpDialog.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = 5;
            GardenAppView.Stretch((RectTransform)pumpDialog.transform);
            var card = (RectTransform)pumpDialog.transform.GetChild(0); card.localScale = Vector3.one; card.sizeDelta = new Vector2(960, 820); card.anchoredPosition = new Vector2(0, panelStopMask != 0 ? safetyHeight * .5f : 0);
            var surface = RoundSurface(card.gameObject, LensSurface, 36);
            var opaqueGlass = LensSurface;
            opaqueGlass.a = 1;
            surface.color = opaqueGlass;
            if (!card.Find("Pump heading"))
            {
                var heading = BoardLabel(card, "Pump heading", "Xác nhận tưới thử", 42, true); PanelRect(heading.rectTransform, 50, 40, 860, 70);
                var note = BoardLabel(card, "Pump safety", "Dữ liệu mẫu · bơm nghỉ 60 giây sau khi hoàn tất.\nKhông có bơm thật được điều khiển.", 28); note.color = LensSecondary;
                PanelRect(note.rectTransform, 50, 300, 860, 100);
            }
            dialogText.color = LensText;
            dialogText.fontSize = 40;
            dialogText.fontStyle = FontStyles.Normal;
            dialogText.enableAutoSizing = true;
            dialogText.fontSizeMin = 28;
            dialogText.fontSizeMax = 40;
            dialogText.overflowMode = TextOverflowModes.Truncate;
            PanelRect(dialogText.rectTransform, 50, 130, 860, 160);
            var limits = card.GetComponentsInChildren<TMP_Text>().First(t => t.text.StartsWith("Thời lượng 1–30"));
            PanelRect(limits.rectTransform, 50, 548, 860, 54); limits.fontSize = 26; limits.color = LensSecondary;
            float minimum = 48 * panelDpi / 160 / Mathf.Max(.1f, hud.scaleFactor);
            foreach (var button in pumpDialog.GetComponentsInChildren<Button>())
            {
                var rect = (RectTransform)button.transform;
                ModernButton(button, button.name == "Button Tưới thử");
                BoardButtonRect(button, rect.anchoredPosition.x, 640, 400, Mathf.Max(144, minimum));
            }
            var sliderRect = (RectTransform)durationSlider.transform; sliderRect.anchoredPosition = new Vector2(0, -55); sliderRect.sizeDelta = new Vector2(820, Mathf.Max(144, minimum));
            pumpDialog.transform.SetAsLastSibling();
        }
    }
}
