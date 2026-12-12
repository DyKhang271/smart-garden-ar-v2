using System;
using System.Linq;
using SmartGarden.Data;
using SmartGarden.State;
using SmartGarden.Twin;
using SmartGarden.Util;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed partial class ArGardenRuntime
    {
        // Keep the instrument sheet readable against bright camera footage.
        static Color LensSurface => Palette.CameraSurface;
        static Color LensText => Palette.Ink;
        static Color LensSecondary => Palette.Muted;
        static Color LensLine => Palette.Line;
        static Color LensMint => Palette.Green;
        static Color LensOnMint => Palette.OnGreen;
        static Color LensRaised => Palette.CameraRaised;
        static Color LensWarning => Palette.Amber;
        static Color LensDanger => Palette.Danger;
        const float BoardNameWidth = 928;
        sealed class PotBoard
        {
            public RectTransform Health, Alert, Connection, Pump, Leaf, Fruit, Diagnosis, SensorDivider;
            public TMP_Text Tracking, Score, State, Freshness, AlertText, ConnectionText, PumpText, DiagnosisText, FooterText;
            public readonly TMP_Text[] Values = new TMP_Text[4];
            public readonly RectTransform[] Sensors = new RectTransform[4];
            public Button Details;
            public float DiagnosisY;
            public string FullName, DisplayName, SoilCaption;
        }
        readonly PotBoard[] potBoards = new PotBoard[MaxTrackedPlants];
        readonly bool[] boardHasLeaf = new bool[MaxTrackedPlants], boardHasFruit = new bool[MaxTrackedPlants];
        readonly bool[] scrollToDiagnosis = new bool[MaxTrackedPlants];
        SurfaceGraphic RoundSurface(GameObject node, Color color, float radius = 28, bool raycast = false)
        {
            var old = node.GetComponent<Image>(); if (old) old.enabled = false;
            var surface = node.GetComponent<SurfaceGraphic>();
            if (!surface && node.GetComponent<Graphic>())
            {
                // uGUI allows one Graphic per object. Keep the original control component,
                // with a rounded child behind its label instead of adding a second Graphic.
                var child = node.transform.Find("Rounded surface");
                if (!child)
                {
                    var background = new GameObject("Rounded surface", typeof(RectTransform), typeof(CanvasRenderer), typeof(SurfaceGraphic));
                    background.transform.SetParent(node.transform, false); background.layer = node.layer; background.transform.SetAsFirstSibling();
                    GardenAppView.Stretch((RectTransform)background.transform); child = background.transform;
                }
                surface = child.GetComponent<SurfaceGraphic>();
            }
            if (!surface) surface = node.AddComponent<SurfaceGraphic>();
            surface.color = color;
            SurfaceFinish finish = color == LensMint ? SurfaceFinish.Primary
                : color == LensSurface || color == LensRaised || color == LensDanger ? SurfaceFinish.Glass : SurfaceFinish.Solid;
            surface.SetFinish(finish, radius);
            surface.raycastTarget = raycast;
            return surface;
        }
        RectTransform BoardBox(Transform parent, string name, Color color)
        {
            var node = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)); node.transform.SetParent(parent, false);
            node.layer = 5; RoundSurface(node, color); return (RectTransform)node.transform;
        }
        TMP_Text BoardLabel(Transform parent, string name, string value, int size, bool bold = false)
        {
            var label = AddText(parent, value, size, 0, 0, 100, 60, bold); label.name = name; label.gameObject.layer = 5;
            label.color = LensText; label.overflowMode = TextOverflowModes.Overflow; return label;
        }
        void BoardIcon(Transform parent, IconKind kind, float x, float y)
        {
            var node = new GameObject(kind + " icon", typeof(RectTransform), typeof(CanvasRenderer), typeof(IconGraphic));
            node.transform.SetParent(parent, false); node.layer = 5; PanelRect((RectTransform)node.transform, x, y, 44, 44);
            var icon = node.GetComponent<IconGraphic>(); icon.kind = kind; icon.color = LensMint; icon.raycastTarget = false;
        }
        void ModernButton(Button button, bool primary = false, bool danger = false)
        {
            if (!button) return;
            button.targetGraphic = RoundSurface(button.gameObject, danger ? LensDanger : primary ? LensMint : LensRaised, 44, true);
            LiquidControls.Style(button);
            var label = button.GetComponentInChildren<TMP_Text>(true); label.color = danger ? Palette.OnDanger : primary ? LensOnMint : LensText;
            label.fontSize = 42; label.fontStyle = FontStyles.Normal; label.overflowMode = TextOverflowModes.Overflow;
            label.textWrappingMode = TextWrappingModes.Normal;
        }
        void BoardButtonRect(Button button, float x, float y, float width, float height)
        {
            PanelRect((RectTransform)button.transform, x, y, width, height);
            var text = button.GetComponentInChildren<TMP_Text>(true); PanelRect(text.rectTransform, 20, 0, width - 40, height);
        }
        void Rule(Transform parent, string name, float x, float y, float width, float height = 2)
        {
            var rule = BoardBox(parent, name, LensLine); rule.GetComponent<SurfaceGraphic>().radius = 0;
            PanelRect(rule, x, y, width, height);
        }
        void ToolButton(Button button, IconKind icon, string title, bool primary)
        {
            ModernButton(button, primary); button.GetComponentInChildren<TMP_Text>(true).text = title;
            BoardIcon(button.transform, icon, 20, 48);
            button.GetComponentsInChildren<IconGraphic>().Last().color = primary ? LensOnMint : LensMint;
        }
        void BuildModernBoard(int index)
        {
            var root = anchors[index].transform; var header = screenHeaders[index]; var footer = screenFooters[index];
            RoundSurface(anchors[index], Color.clear, 0);
            var board = potBoards[index] = new PotBoard();
            anchorText[index].transform.SetParent(header, false); anchorText[index].color = LensText; anchorText[index].fontSize = 52; anchorText[index].fontStyle = FontStyles.Bold;
            anchorText[index].richText = false;
            board.Tracking = BoardLabel(header, "Tracking state", "", 34);
            board.Tracking.color = LensSecondary;
            board.Health = BoardBox(root, "Health summary", Color.clear);
            board.Score = BoardLabel(board.Health, "Health value", "—", 62, true); PanelRect(board.Score.rectTransform, 0, 4, 250, 80);
            board.State = BoardLabel(board.Health, "Health state", "Thiếu dữ liệu", 42); PanelRect(board.State.rectTransform, 286, 6, 618, 62);
            board.Freshness = BoardLabel(board.Health, "Reading freshness", "Chưa có số đo", 34); board.Freshness.color = LensSecondary; PanelRect(board.Freshness.rectTransform, 286, 62, 618, 48);
            string[] names = { "Độ ẩm đất", "Nhiệt độ", "Ẩm không khí", "Ánh sáng" };
            IconKind[] icons = { IconKind.Drop, IconKind.Thermometer, IconKind.Air, IconKind.Sun };
            for (int sensor = 0; sensor < 4; sensor++)
            {
                var slot = board.Sensors[sensor] = BoardBox(root, names[sensor] + " card", Color.clear);
                BoardIcon(slot, icons[sensor], 0, 8);
                var label = BoardLabel(slot, "Metric label", names[sensor], 35); label.color = LensSecondary; PanelRect(label.rectTransform, 60, 4, 360, 46);
                board.Values[sensor] = BoardLabel(slot, "Metric value", "—", 64); PanelRect(board.Values[sensor].rectTransform, 60, 48, 360, 96);
            }
            Rule(root, "Sensor vertical divider", 500, 144, 2, 276);
            board.SensorDivider = (RectTransform)root.Find("Sensor vertical divider");
            board.Connection = BoardBox(root, "Connection notice", LensRaised); board.ConnectionText = BoardLabel(board.Connection, "Connection message", "", 38);
            board.Alert = BoardBox(root, "Environmental alerts", LensRaised); board.AlertText = BoardLabel(board.Alert, "Alert message", "", 38); board.AlertText.color = LensWarning;
            board.Pump = BoardBox(root, "Irrigation details", Color.clear); board.PumpText = BoardLabel(board.Pump, "Pump explanation", "", 38); board.PumpText.color = LensWarning;
            board.Diagnosis = BoardBox(root, "Latest diagnosis summary", Color.clear); board.DiagnosisText = BoardLabel(board.Diagnosis, "Latest diagnosis message", "", 38);
            board.Leaf = BoardBox(root, "Leaf photo feature", Color.clear); board.Fruit = BoardBox(root, "Fruit count feature", Color.clear);
            board.Details = root.GetComponentsInChildren<Button>(true).Single(b => b.name == "Button Chi tiết");
            // Keep the actual controls/listeners. Only presentation parents change.
            pumpButtons[index].transform.SetParent(footer, false); stopButtons[index].transform.SetParent(footer, false);
            board.FooterText = BoardLabel(footer, "Pump message", "", 34); board.FooterText.color = LensSecondary;
            var separator = BoardBox(footer, "Irrigation separator", LensLine);
            PanelRect(separator, 48, 0, -96, 2); separator.anchorMax = Vector2.one;
            separator.GetComponent<SurfaceGraphic>().radius = 0;
            resetPhotoButtons[index].transform.SetParent(board.Leaf, false); photoNotes[index].transform.SetParent(board.Leaf, false);
            editLeafButtons[index] = AddButton(board.Leaf, "Chỉnh lá 3D", Vector2.zero, new Vector2(440, 144), () => EditCapturedLeaf(index));
            fruitNotes[index].transform.SetParent(board.Fruit, false);
            foreach (var button in root.GetComponentsInChildren<Button>(true).Concat(footer.GetComponentsInChildren<Button>(true))) ModernButton(button, button == captureButtons[index], button == stopButtons[index]);
            ToolButton(captureButtons[index], IconKind.Leaf, "Chụp lá", true);
            ToolButton(fruitButtons[index], IconKind.Garden, "Đếm quả", false);
            ToolButton(board.Details, IconKind.Chart, "Chi tiết", false);
            resetPhotoButtons[index].GetComponentInChildren<TMP_Text>(true).text = "Xóa ảnh lá";
            foreach (var node in root.GetComponentsInChildren<Transform>(true).Concat(header.GetComponentsInChildren<Transform>(true)).Concat(footer.GetComponentsInChildren<Transform>(true))) node.gameObject.layer = 5;
        }
        static bool Connected(GardenStore source) => source != null && (source.Connection == ConnectionMode.Live || source.Connection == ConnectionMode.Polling || source.Connection == ConnectionMode.Mock);
        void BindModernBoard(int index)
        {
            var board = potBoards[index]; if (board == null) return;
            var plant = store?.Plant(LocalPlantId(index)); var last = plant?.Latest;
            string fullName = plant?.Name ?? "Chậu " + (index + 1);
            if (board.FullName != fullName)
            {
                board.FullName = fullName; board.DisplayName = fullName;
                if (anchorText[index].GetPreferredValues(fullName).x > BoardNameWidth)
                {
                    var boundaries = System.Globalization.StringInfo.ParseCombiningCharacters(fullName);
                    for (int end = boundaries.Length - 1; end >= 0; end--)
                    {
                        string abbreviated = fullName.Substring(0, boundaries[end]) + "...";
                        if (anchorText[index].GetPreferredValues(abbreviated).x > BoardNameWidth) continue;
                        board.DisplayName = abbreviated;
                        break;
                    }
                }
            }
            anchorText[index].text = board.DisplayName;
            bool connected = Connected(store), fresh = TimeFmt.ReadingIsFresh(last, DateTimeOffset.UtcNow);
            bool valid = connected && plant?.DeviceOnline == true && fresh, healthKnown = valid && plant.Health?.Value != null;
            board.SoilCaption = !valid || !last.Soil.HasValue ? "Chưa có số đo mới" :
                (store.Connection == ConnectionMode.Mock ? "Mẫu · " : "") + "Ẩm đất " + last.Soil.Value.ToString("0") + "%";
            string marker = MarkerId(index);
            board.Tracking.text = tracked[index]
                ? "Đã nhận mã chậu" + (string.IsNullOrEmpty(marker) ? "" : " · " + marker)
                : "Mất dấu chậu · hướng camera lại";
            board.Tracking.color = tracked[index] ? LensSecondary : LensWarning;
            board.Score.text = healthKnown ? (plant.Health.Value.Value * 100).ToString("0") + "<size=32> / 100</size>" : "—";
            board.State.text = healthKnown ? HealthBadge.Label(plant.Health.State) : "Thiếu dữ liệu";
            board.State.color = healthKnown && plant.Health.State != "healthy" ? LensWarning : LensText;
            string connection = !connected ? "Ngoại tuyến" : plant?.DeviceId == null ? "Chưa ghép cảm biến" :
                plant.DeviceOnline != true ? "Cảm biến ngoại tuyến" : store.Connection == ConnectionMode.Mock ? "Dữ liệu mẫu" : "Đã kết nối";
            board.Freshness.text = connection + (last == null ? " · chưa có số đo" : " · " + TimeFmt.Age(last.Time, DateTimeOffset.UtcNow));
            float?[] values = { last?.Soil, last?.Temperature, last?.Humidity }; string[] units = { "%", "°C", "%" };
            for (int sensor = 0; sensor < 4; sensor++)
            {
                board.Values[sensor].text = sensor == 3 ? store.LightMetric(plant) : values[sensor].HasValue ? values[sensor].Value.ToString("0.#") + " <size=34>" + units[sensor] + "</size>" : "—";
                board.Values[sensor].color = valid ? LensText : LensSecondary;
            }
            board.ConnectionText.text = plant == null ? "Chưa tải được cây của chậu này. Hãy kiểm tra kết nối." : !connected ? "Mất kết nối máy chủ. Số đo đã lưu có thể đã cũ." : plant.DeviceId == null ? "Chưa ghép cảm biến cho cây này." : !plant.DeviceOnline ? "Cảm biến ngoại tuyến. Chưa có số đo mới." : !fresh ? "Số đo chưa cập nhật. Chưa thể kết luận sức khỏe cây." : "";
            board.Connection.gameObject.SetActive(board.ConnectionText.text.Length > 0);
            board.AlertText.text = plant == null ? "" : string.Join("\n\n", store.CareAlerts(plant.Id).Where(a => !a.ResolvedAt.HasValue).Select(a => a.Message));
            board.Alert.gameObject.SetActive(board.AlertText.text.Length > 0);
            string pump = "", compact = plant == null ? "Chưa có dữ liệu thiết bị" : "Tưới thử chỉ dùng ở Dữ liệu mẫu";
            if (plant != null)
            {
                var command = store.LastCommand(plant.Id); bool uncertain = store.PumpUncertain(plant.Id);
                bool mock = app && app.Config && app.Config.useMock && app.Api is SmartGarden.Net.MockGardenApi;
                compact = store.PumpPending(plant.Id, "off") ? "Đang gửi lệnh dừng…" :
                    store.AwaitingStop(plant.Id) ? "Đã gửi lệnh dừng · chờ xác nhận" :
                    uncertain ? "Chưa xác nhận bơm đã tắt" :
                    last?.PumpOn == true ? (valid ? "Đang tưới · cảm biến báo" : "Số đo cuối báo đang tưới") :
                    store.Busy(plant.Id) || store.PumpPending(plant.Id, "on") ? "Đang chờ xác nhận lệnh tưới" :
                    !connected ? "Mất kết nối máy chủ" : !plant.DeviceOnline ? "Thiết bị ngoại tuyến · chưa thể tưới" :
                    !fresh ? "Chưa có số đo mới · chưa thể tưới" :
                    store.RetryAfter(plant.Id) > 0 ? "Bơm đang nghỉ · còn " + store.RetryAfter(plant.Id) + " giây" :
                    mock ? "Tưới thử · tối đa 30 giây" : "Tưới thử chỉ dùng ở Dữ liệu mẫu";
                pump = uncertain ? "Chưa xác nhận bơm đã tắt. Bấm Dừng bơm để yêu cầu tắt. Lệnh tưới chỉ gửi một lần."
                    : command?.Status == "rejected" ? "Thiết bị từ chối lệnh tưới. Kiểm tra kết nối và trạng thái bơm."
                    : !string.IsNullOrEmpty(store.PumpError(plant.Id)) ? "Chưa thực hiện được lệnh bơm. Kiểm tra kết nối rồi thử lại." : "";
                board.FooterText.color = uncertain ? LensWarning : LensSecondary;
            }
            board.FooterText.text = compact; board.PumpText.text = pump.Trim(); board.Pump.gameObject.SetActive(board.PumpText.text.Length > 0);
            var diagnosis = plant?.LastDiagnosis;
            board.DiagnosisText.text = diagnosis == null ? "" : "Chẩn đoán gần nhất · " + TimeFmt.Age(diagnosis.CreatedAt, DateTimeOffset.UtcNow) + "\n" + (diagnosis.Uncertain ? "Chưa chắc chắn. Chụp lại lá đủ sáng và kiểm tra trực tiếp cây." : diagnosis.LabelVi + " · cần kiểm tra trực tiếp.");
            photoNotes[index].text = LeafPhotoOutcomeNote(index) ??
                (boardHasLeaf[index] ? "Ảnh lá trên khung cây minh họa · lưu trên máy" : "Chưa có ảnh lá");
            anchorStatus[index].gameObject.SetActive(false);
        }
        float LayoutModernBoard(int index, float hit)
        {
            var board = potBoards[index];
            PanelRect(anchorText[index].rectTransform, 36, 16, BoardNameWidth, 76); anchorText[index].textWrappingMode = TextWrappingModes.NoWrap; anchorText[index].overflowMode = TextOverflowModes.Truncate;
            PanelRect(board.Tracking.rectTransform, 36, 92, BoardNameWidth, 46);
            float y = 20;
            BoardButtonRect(captureButtons[index], 48, y, 904, hit); var primaryText = captureButtons[index].GetComponentInChildren<TMP_Text>(true); PanelRect(primaryText.rectTransform, 92, 0, 780, hit); primaryText.alignment = TextAlignmentOptions.MidlineLeft;
            y += hit + 24;
            var tools = new[] { fruitButtons[index], board.Details };
            const float toolWidth = 440, toolGap = 24;
            for (int tool = 0; tool < tools.Length; tool++)
            {
                BoardButtonRect(tools[tool], 48 + tool * (toolWidth + toolGap), y, toolWidth, hit);
                var label = tools[tool].GetComponentInChildren<TMP_Text>(true); PanelRect(label.rectTransform, 68, 0, toolWidth - 84, hit); label.fontSize = 38; label.alignment = TextAlignmentOptions.MidlineLeft;
            }
            y += hit + 32;
            PanelRect(board.Health, 48, y, 904, 116);
            y += 134;
            PanelRect(board.SensorDivider, 500, y, 2, 276);
            for (int sensor = 0; sensor < 4; sensor++)
                PanelRect(board.Sensors[sensor], 48 + sensor % 2 * 480, y + sensor / 2 * 144, 424, 132);
            y += 304;
            // Secondary photo metadata and notices follow the tools, never displace their entry points.
            void PhotoRow(RectTransform row, TMP_Text note, Button action, bool showAction)
            {
                var edit = editLeafButtons[index];
                bool canEdit = CanEditLeaf(index);
                edit.gameObject.SetActive(canEdit);
                note.fontSize = 35; note.color = LensSecondary; note.overflowMode = TextOverflowModes.Overflow;
                float noteWidth = showAction && !canEdit ? 610 : 904;
                float noteHeight = Mathf.Max(64, Mathf.Ceil(note.GetPreferredValues(note.text, noteWidth, Mathf.Infinity).y));
                float rowHeight = canEdit ? noteHeight + 24 + hit : Mathf.Max(noteHeight + 8, showAction ? hit : 64);
                PanelRect(row, 48, y, 904, rowHeight);
                PanelRect(note.rectTransform, 0, 8, noteWidth, noteHeight);
                if (canEdit) BoardButtonRect(edit, 0, noteHeight + 24, showAction ? 440 : 904, hit);
                BoardButtonRect(action, canEdit ? 464 : 648, canEdit ? noteHeight + 24 : 0, canEdit ? 440 : 256, hit);
                action.GetComponentInChildren<TMP_Text>(true).fontSize = 36;
                action.gameObject.SetActive(showAction);
                y += rowHeight + 24;
            }
            bool showLeafInfo = boardHasLeaf[index] || LeafPhotoOutcomeNote(index) != null;
            board.Leaf.gameObject.SetActive(showLeafInfo);
            if (showLeafInfo) PhotoRow(board.Leaf, photoNotes[index], resetPhotoButtons[index], boardHasLeaf[index]);
            bool hasFruitPhoto = boardHasFruit[index];
            board.Fruit.gameObject.SetActive(hasFruitPhoto);
            if (hasFruitPhoto)
            {
                PanelRect(board.Fruit, 48, y, 904, 78);
                PanelRect(fruitNotes[index].rectTransform, 0, 8, 904, 64);
                y += 102;
            }
            void Notice(RectTransform card, TMP_Text text)
            {
                if (!card.gameObject.activeSelf) return;
                float height = text.GetPreferredValues(text.text, 840, Mathf.Infinity).y + 48;
                PanelRect(card, 48, y, 904, height); PanelRect(text.rectTransform, 32, 24, 840, height - 48); y += height + 24;
            }
            Notice(board.Connection, board.ConnectionText); Notice(board.Pump, board.PumpText); Notice(board.Alert, board.AlertText);
            board.Diagnosis.gameObject.SetActive(!diagnosisScrolls[index].activeSelf && board.DiagnosisText.text.Length > 0); Notice(board.Diagnosis, board.DiagnosisText);
            if (diagnosisScrolls[index].activeSelf)
            {
                board.DiagnosisY = y; diagnosisBodies[index].fontSize = 40; diagnosisBodies[index].color = LensText;
                float h = Mathf.Clamp(diagnosisBodies[index].GetPreferredValues(diagnosisBodies[index].text, 864, Mathf.Infinity).y + 24, 240, 600);
                PanelRect((RectTransform)diagnosisScrolls[index].transform, 48, y, 904, h); diagnosisBodies[index].rectTransform.sizeDelta = new Vector2(864, diagnosisBodies[index].rectTransform.sizeDelta.y); y += h + 24;
                PanelRect((RectTransform)confidenceTracks[index].transform, 48, y, 904, 10); y += 24;
                bool hasSources = sourceButtons[index].interactable; sourceButtons[index].gameObject.SetActive(hasSources);
                BoardButtonRect(doneButtons[index], 48, y, hasSources ? 440 : 904, hit); BoardButtonRect(sourceButtons[index], 512, y, 440, hit); y += hit + 24;
            }
            return y + 32;
        }

        float LayoutIrrigationFooter(int index, float hit, float unit, float scale, bool critical, float footerWidth)
        {
            var board = potBoards[index];
            bool compact = footerWidth < 1000;
            board.FooterText.textWrappingMode = compact ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
            board.FooterText.overflowMode = compact ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
            if (!critical)
            {
                board.FooterText.fontSize = 34;
                PanelRect(board.FooterText.rectTransform, 48, 12, 904, 48);
                BoardButtonRect(pumpButtons[index], 48, 64, 904, hit);
                var pumpColors = pumpButtons[index].colors;
                pumpColors.disabledColor = new Color(.7f, .75f, .77f, 1);
                pumpButtons[index].colors = pumpColors;
                pumpButtons[index].GetComponentInChildren<TMP_Text>(true).color = pumpButtons[index].interactable ? LensText : LensSecondary;
                return hit + 88;
            }

            const float padding = 24;
            float width = footerWidth - 2 * padding;
            var plant = store?.Plant(LocalPlantId(index));
            string name = plant?.Name ?? "Chậu " + (index + 1);
            string marker = MarkerId(index);
            var label = stopButtons[index].GetComponentInChildren<TMP_Text>(true);
            label.text = "Dừng bơm\n" + (string.IsNullOrEmpty(marker) ? name : compact ? marker + " · " + name : name + " · " + marker);
            label.richText = false;
            label.fontStyle = FontStyles.Bold;
            label.fontSize = ArTextSize(15, unit) / scale;
            label.overflowMode = compact ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
            label.textWrappingMode = compact ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
            board.FooterText.fontSize = ArTextSize(13, unit) / scale;
            float messageHeight = Mathf.Ceil(board.FooterText.GetPreferredValues(board.FooterText.text, width, Mathf.Infinity).y);
            PanelRect(board.FooterText.rectTransform, padding, 16, width, messageHeight);
            float buttonTop = messageHeight + 28;
            float buttonHeight = Mathf.Max(hit, Mathf.Ceil(label.GetPreferredValues(label.text, width - 40, Mathf.Infinity).y) + 20);
            BoardButtonRect(stopButtons[index], padding, buttonTop, width, buttonHeight);
            return buttonTop + buttonHeight + padding;
        }
        void ScrollableReview(GameObject modal, RectTransform card)
        {
            var viewport = new GameObject("Review viewport", typeof(RectTransform), typeof(RectMask2D), typeof(ScrollRect));
            viewport.transform.SetParent(modal.transform, false); viewport.layer = 5;
            var rect = (RectTransform)viewport.transform; GardenAppView.Stretch(rect); rect.offsetMin = new Vector2(24, 24); rect.offsetMax = new Vector2(-24, -24);
            card.SetParent(rect, false); card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, 1); card.anchoredPosition = Vector2.zero;
            var scroll = viewport.GetComponent<ScrollRect>(); scroll.viewport = rect; scroll.content = card;
            scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 45;
        }
        void ResetReviewScroll(GameObject modal)
        {
            var scroll = modal.GetComponentInChildren<ScrollRect>(true); if (!scroll) return;
            scroll.StopMovement(); scroll.content.anchoredPosition = Vector2.zero; scroll.verticalNormalizedPosition = 1;
        }
        readonly RectTransform[] reviewActionFooters = new RectTransform[2];
        RectTransform fruitEditingBar;
        string CapturePlantName => store?.Plant(selectedPlantId)?.Name ?? (selectedTarget >= 0 ? "Chậu " + (selectedTarget + 1) : "Cây đã chọn");
        void LayoutFruitReviewContent()
        {
            var card = (RectTransform)fruitImage.transform.parent;
            float unit = ArUnit;
            float hit = 48 * unit;
            bool showTools = editingFruit && !deletingFruit;
            bool hasMarks = pendingFruit.marks.Count > 0;
            bool hasSelection = showTools && selectedFruit >= 0 && !addingFruit;
            fruitEditingBar.gameObject.SetActive(showTools);
            fruitSelection.gameObject.SetActive(showTools);
            fruitPrevious.gameObject.SetActive(showTools && hasMarks);
            fruitNext.gameObject.SetActive(showTools && hasMarks);
            fruitAdd.gameObject.SetActive(showTools);
            foreach (var button in fruitColors) button.gameObject.SetActive(hasSelection);
            fruitRemove.gameObject.SetActive(hasSelection);
            fruitReset.gameObject.SetActive(showTools && hasSavedFruit);
            fruitCount.gameObject.SetActive(!showTools);
            fruitReviewTitle.fontSize = ArTextSize(13, unit);
            fruitCount.fontSize = ArTextSize(22, unit);
            fruitReviewNote.fontSize = ArTextSize(12, unit);
            float editingBarHeight = hit + 24;
            fruitEditingBar.sizeDelta = new Vector2(1020, editingBarHeight);
            var viewport = (RectTransform)card.parent;
            viewport.offsetMax = new Vector2(-24, -24 - (showTools ? editingBarHeight + 12 : 0));
            float y = 30;
            void TextRow(TMP_Text text, float minimumHeight)
            {
                float height = Mathf.Max(minimumHeight, Mathf.Ceil(text.GetPreferredValues(text.text, 940, Mathf.Infinity).y) + 8);
                PanelRect(text.rectTransform, 40, y, 940, height);
                y += height + 8;
            }

            TextRow(fruitReviewTitle, 48);
            if (!showTools) TextRow(fruitCount, 90);
            if (showTools)
            {
                const float noteWidth = 602;
                float noticeHeight = Mathf.Max(hit, Mathf.Ceil(fruitReviewNote.GetPreferredValues(fruitReviewNote.text, noteWidth, Mathf.Infinity).y) + 8);
                PanelRect(fruitReviewNote.rectTransform, 40, y, noteWidth, noticeHeight);
                fruitReviewNote.alignment = TextAlignmentOptions.MidlineLeft;
                ModernButton(fruitAdd, addingFruit);
                fruitAdd.interactable = pendingFruit.marks.Count < FruitPhotoStore.MaxMarks;
                BoardButtonRect(fruitAdd, 666, y, 314, noticeHeight);
                var addLabel = fruitAdd.GetComponentInChildren<TMP_Text>(true);
                addLabel.text = addingFruit ? "Hủy thêm" : "Thêm quả";
                addLabel.fontSize = ArTextSize(14, unit);
                y += noticeHeight + 8;
            }
            else
            {
                fruitReviewNote.alignment = TextAlignmentOptions.TopLeft;
                TextRow(fruitReviewNote, 48);
            }
            if (showTools)
            {
                fruitSelection.fontSize = ArTextSize(14, unit);
                fruitSelection.fontStyle = FontStyles.Bold;
                fruitSelection.alignment = TextAlignmentOptions.Center;
                PanelRect(fruitSelection.rectTransform, 280, 12, 460, hit);
                if (hasMarks)
                {
                    BoardButtonRect(fruitPrevious, 40, 12, 220, hit);
                    BoardButtonRect(fruitNext, 760, 12, 220, hit);
                    fruitPrevious.GetComponentInChildren<TMP_Text>(true).fontSize = ArTextSize(13, unit);
                    fruitNext.GetComponentInChildren<TMP_Text>(true).fontSize = ArTextSize(13, unit);
                }
            }
            y += 12;

            float aspect = (float)fruitReviewTexture.width / fruitReviewTexture.height;
            fruitReviewViewportHeight = viewport.rect.height;
            // While editing, the image gets the visible scroll space. Secondary actions are below it.
            float belowImage = showTools ? 20 : hit + 42;
            float maxHeight = Mathf.Clamp(fruitReviewViewportHeight - y - belowImage, 240, 1100);
            float height = Mathf.Min(maxHeight, 940 / aspect);
            float width = height * aspect;
            PanelRect(fruitImage.rectTransform, (1020 - width) * .5f, y, width, height);
            y += height + 26;

            BoardButtonRect(fruitEdit, 40, y, 520, hit);
            BoardButtonRect(fruitRetry, 584, y, 396, hit);
            y += hit + 20;

            if (showTools)
            {
                if (hasSelection)
                {
                    for (int i = 0; i < fruitColors.Length; i++)
                        BoardButtonRect(fruitColors[i], 40 + i * 238, y, 222, hit);
                    BoardButtonRect(fruitRemove, 754, y, 226, hit);
                    y += hit + 20;
                }
                if (hasSavedFruit)
                {
                    BoardButtonRect(fruitReset, 40, y, 940, hit);
                    y += hit + 20;
                }
            }
            card.sizeDelta = new Vector2(1020, y + 12);
        }
        RectTransform ReviewFooter(GameObject modal, Button save, Button cancel, string note)
        {
            var footer = BoardBox(modal.transform, "Fixed review actions", LensSurface);
            footer.anchorMin = footer.anchorMax = footer.pivot = new Vector2(.5f, 0);
            float buttonTop = note == null ? 16 : 72;
            footer.sizeDelta = new Vector2(1020, buttonTop + 168);
            if (note != null)
            {
                var label = BoardLabel(footer, "Review action note", note, 36);
                label.color = LensSecondary;
                PanelRect(label.rectTransform, 40, 12, 940, 48);
            }
            save.transform.SetParent(footer, false);
            cancel.transform.SetParent(footer, false);
            ModernButton(save, true);
            ModernButton(cancel);
            BoardButtonRect(save, 40, buttonTop, 580, 144);
            BoardButtonRect(cancel, 644, buttonTop, 336, 144);
            modal.GetComponentInChildren<ScrollRect>(true).viewport.offsetMin = new Vector2(24, 24 + footer.rect.height);
            return footer;
        }
        void StyleArSurfaces()
        {
            foreach(var text in hud.GetComponentsInChildren<TMP_Text>(true)){text.color=LensText;text.fontStyle=FontStyles.Normal;}
            foreach(var button in hud.GetComponentsInChildren<Button>(true))ModernButton(button,button==fruitConfirm||button==photoReviewConfirm||button.name=="Button Chụp ảnh");
            var reviewScrim = Palette.Scrim;
            photoReview.GetComponent<Image>().color = reviewScrim;
            fruitReview.GetComponent<Image>().color = reviewScrim;
            var leafCard=photoReview.transform.Find("Leaf photo card").GetComponent<RectTransform>(); RoundSurface(leafCard.gameObject,LensSurface,56);leafCard.sizeDelta=new Vector2(1000,1220);
            photoReviewTitle.fontSize=48;photoReviewTitle.overflowMode=TextOverflowModes.Overflow;PanelRect(photoReviewTitle.rectTransform,44,24,912,112);
            photoReviewNote.fontSize=36;photoReviewNote.overflowMode=TextOverflowModes.Overflow;PanelRect(photoReviewNote.rectTransform,44,144,912,144);
            var cutout=(RectTransform)photoReviewImage.transform.parent;PanelRect(cutout,160,312,680,680);cutout.GetComponent<Image>().color=LensRaised;
            BoardButtonRect(photoReviewRotate,44,1024,438,144);
            BoardButtonRect(photoReviewRetry,518,1024,438,144);
            ScrollableReview(photoReview,leafCard);reviewActionFooters[0]=ReviewFooter(photoReview,photoReviewConfirm,photoReviewCancel,null);
            var fruitCard=fruitReview.transform.Find("Fruit review card").GetComponent<RectTransform>();RoundSurface(fruitCard.gameObject,LensSurface,56);fruitCard.sizeDelta=new Vector2(1020,2000);
            fruitReviewTitle.color = LensSecondary;
            fruitReviewTitle.overflowMode = TextOverflowModes.Overflow;
            fruitCount.fontStyle = FontStyles.Bold;
            fruitReviewNote.overflowMode = TextOverflowModes.Overflow;
            fruitSelection.overflowMode = TextOverflowModes.Overflow;
            ScrollableReview(fruitReview, fruitCard);
            reviewActionFooters[1] = ReviewFooter(fruitReview, fruitConfirm, fruitClose, null);
            fruitEditingBar = BoardBox(fruitReview.transform, "Fixed fruit selection", LensSurface);
            fruitEditingBar.anchorMin = fruitEditingBar.anchorMax = fruitEditingBar.pivot = new Vector2(.5f, 1);
            fruitEditingBar.anchoredPosition = new Vector2(0, -24);
            fruitSelection.transform.SetParent(fruitEditingBar, false);
            fruitPrevious.transform.SetParent(fruitEditingBar, false);
            fruitNext.transform.SetParent(fruitEditingBar, false);
            fruitEditingBar.gameObject.SetActive(false);
            var focusCard=focusView.transform.Find("Large tree controls").GetComponent<RectTransform>();focusCard.sizeDelta=new Vector2(1020,1690);focusView.GetComponent<Image>().color=reviewScrim;
            RoundSurface(focusCard.gameObject, LensSurface, 56);
            PanelRect(focusImage.rectTransform,180,230,660,880);
            foreach(var button in focusCard.GetComponentsInChildren<Button>()){var r=(RectTransform)button.transform;float y=-r.anchoredPosition.y;BoardButtonRect(button,r.anchoredPosition.x,y<1390?1140:y<1500?1308:1476,r.rect.width,144);}
            ScrollableReview(focusView,focusCard);
            foreach(var button in captureControls.GetComponentsInChildren<Button>())PlaceAtBottom((RectTransform)button.transform,button.name=="Button Hủy chụp"?24:192,144,40);
            lensBackButton = hud.GetComponentsInChildren<Button>(true).Single(b => b.name == "Button Về khu vườn");
            lensBackButton.GetComponentInChildren<TMP_Text>(true).gameObject.SetActive(false);
            lensBackIcon = IconGraphic.PlaceIn(lensBackButton.transform, "Về khu vườn", IconKind.Back, LensText);
            var back = (RectTransform)lensBackButton.transform;
            back.anchorMin = back.anchorMax = back.pivot = Vector2.zero;
            back.anchoredPosition = new Vector2(40, 24);
            back.sizeDelta = Vector2.one * 144;
            LayoutLensBack(144, 3);
        }
    }
}
