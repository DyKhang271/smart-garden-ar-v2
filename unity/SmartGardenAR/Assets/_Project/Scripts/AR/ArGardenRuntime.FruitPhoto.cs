using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SmartGarden.Twin;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed class FruitPhotoTap : MonoBehaviour, IPointerClickHandler
    {
        public Action<Vector2> Tapped;
        public void OnPointerClick(PointerEventData e)
        {
            var rect = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var p))
                Tapped?.Invoke(new Vector2(p.x / rect.rect.width + rect.pivot.x, p.y / rect.rect.height + rect.pivot.y));
        }
    }
    sealed class FruitFocusGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            for (int y = 0; y < 2; y++)
            for (int x = 0; x < 2; x++)
            {
                var corner = new Vector2(x == 0 ? rect.xMin : rect.xMax, y == 0 ? rect.yMin : rect.yMax);
                Vector2 vertical = Vector2.up * (y == 0 ? 12 : -12);
                Vector2 horizontal = Vector2.right * (x == 0 ? 12 : -12);
                Segment(corner, corner + vertical, 3, Color.black);
                Segment(corner, corner + horizontal, 3, Color.black);
                Segment(corner, corner + vertical, 1.5f, Color.white);
                Segment(corner, corner + horizontal, 1.5f, Color.white);
            }

            void Segment(Vector2 start, Vector2 end, float halfWidth, Color color)
            {
                Vector2 offset = Vector2.Perpendicular((end - start).normalized) * halfWidth;
                int first = mesh.currentVertCount;
                mesh.AddVert(start + offset, color, Vector2.zero);
                mesh.AddVert(end + offset, color, Vector2.zero);
                mesh.AddVert(end - offset, color, Vector2.zero);
                mesh.AddVert(start - offset, color, Vector2.zero);
                mesh.AddTriangle(first, first + 1, first + 2);
                mesh.AddTriangle(first + 2, first + 3, first);
            }
        }
    }

    public sealed partial class ArGardenRuntime
    {
        const int DenseFruitThreshold = 128;
        const float FruitBadgeSize = 46;
        const float SelectedFruitBadgeSize = 60;
        const float FruitCenterClearance = 14;
        readonly Button[] fruitButtons = new Button[MaxTrackedPlants];
        readonly TMP_Text[] fruitNotes = new TMP_Text[MaxTrackedPlants];
        GameObject fruitReview;
        RawImage fruitImage;
        TMP_Text fruitReviewNote, fruitSelection, fruitReviewTitle, fruitCount;
        Button fruitConfirm, fruitClose, fruitEdit, fruitRetry, fruitPrevious, fruitNext, fruitAdd, fruitRemove, fruitReset;
        readonly Button[] fruitColors = new Button[3];
        bool editingFruit, addingFruit, deletingFruit, hasSavedFruit, fruitPhotoUsesDots;
        string fruitReviewFeedback;
        float fruitReviewViewportHeight;
        readonly List<GameObject> fruitMarkerObjects = new List<GameObject>();
        readonly List<GameObject> fruitMarkerGuides = new List<GameObject>();
        FruitPhotoSnapshot pendingFruit;
        Texture2D fruitReviewTexture;
        bool fruitCapture;
        CancellationTokenSource fruitInferenceLifetime;
        int selectedFruit = -1;
        bool FruitReviewOpen => fruitReview && fruitReview.activeSelf;

        void BuildFruitButtons(int index, Transform parent)
        {
            fruitButtons[index] = AddButton(parent, "Đếm quả", new Vector2(28, 1050), new Vector2(360, 86), () => EditFruitPhoto(index));
            fruitNotes[index] = AddText(parent, "", 32, 28, 1150, 744, 78, true);
        }
        void RefreshFruitButtons(int index, string id)
        {
            if (!fruitButtons[index]) return;
            int? count = string.IsNullOrEmpty(id) ? null : FruitPhotoStore.Count(id, store?.PhotoNamespace);
            boardHasFruit[index] = count.HasValue;
            fruitNotes[index].text = count.HasValue ? $"{count} quả trong ảnh" : "";
            fruitButtons[index].GetComponentInChildren<TMP_Text>().text = count.HasValue ? "Xem số quả" : "Đếm quả";
            fruitButtons[index].interactable = !string.IsNullOrEmpty(id) && !capturing && !PhotoReviewOpen && !FruitReviewOpen && (count.HasValue || tracked[index]);
        }
        void BeginFruitPhoto(int index)
        {
            if (capturing || PhotoReviewOpen || cameraProblem != null || !tracked[index] || !targets[index]) return;
            CloseFocus();
            DisposeFruitPending(); if (fruitReview) fruitReview.SetActive(false);
            CaptureBinding(index);
            fruitCapture = true; photoCapture = false;
            capturePreview.gameObject.SetActive(false);
            captureFrame.gameObject.SetActive(true); captureControls.SetActive(true);
            SetHud("");
        }
        void RetryFruitPhoto()
        {
            if (capturing || string.IsNullOrEmpty(selectedPlantId) || selectedTarget < 0) return;
            CloseFocus(); DisposeFruitPending(); fruitReview.SetActive(false);
            captureFeedback = null;
            fruitCapture = true; photoCapture = false;
            captureFrame.gameObject.SetActive(true); captureControls.SetActive(true);
            SetHud("");
        }
        void EditFruitPhoto(int index)
        {
            if (capturing || PhotoReviewOpen || FruitReviewOpen) return;
            CaptureBinding(index);
            try
            {
                pendingFruit = FruitPhotoStore.Load(selectedPlantId, store?.PhotoNamespace);
                if (pendingFruit == null) { BeginFruitPhoto(index); return; }
                fruitReviewTexture = FruitPhotoStore.Image(pendingFruit);
                ShowFruitReview();
            }
            catch { DisposeFruitPending(); SetHud("Ảnh đếm đã lưu bị lỗi. Hãy chụp ảnh mới."); }
        }
        void BuildFruitReview(Transform parent)
        {
            fruitReview = new GameObject("Fruit count review", typeof(RectTransform), typeof(Image)); fruitReview.transform.SetParent(parent, false);
            var rect = (RectTransform)fruitReview.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            fruitReview.GetComponent<Image>().color = new Color(.035f, .07f, .04f, .97f);
            var card = new GameObject("Fruit review card", typeof(RectTransform), typeof(Image)); card.transform.SetParent(fruitReview.transform, false);
            var cr = (RectTransform)card.transform; cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(.5f, .5f); cr.sizeDelta = new Vector2(1020, 1700);
            card.GetComponent<Image>().color = new Color(.97f, .98f, .94f);
            fruitReviewTitle = AddText(card.transform, "", 38, 40, 24, 940, 60, false);
            fruitCount = AddText(card.transform, "", 66, 40, 84, 940, 94, true);
            fruitReviewNote = AddText(card.transform, "", 34, 40, 180, 940, 56, false);
            var image = new GameObject("Photographed fruits", typeof(RectTransform), typeof(RawImage), typeof(FruitPhotoTap));
            image.transform.SetParent(card.transform, false);
            fruitImage = image.GetComponent<RawImage>();
            image.GetComponent<FruitPhotoTap>().Tapped = TapFruitPhoto;
            fruitEdit = AddButton(card.transform, "Sửa kết quả", Vector2.zero, new Vector2(440, 144), ToggleFruitEditing);
            fruitRetry = AddButton(card.transform, "Chụp lại", Vector2.zero, new Vector2(440, 144), RetryFruitPhoto);
            fruitAdd = AddButton(card.transform, "Thêm quả", Vector2.zero, new Vector2(300, 144), ToggleFruitAdding);
            fruitSelection = AddText(card.transform, "", 36, 40, 0, 940, 68, false);
            fruitPrevious = AddButton(card.transform, "Trước", Vector2.zero, new Vector2(440, 144), () => StepFruit(-1));
            fruitNext = AddButton(card.transform, "Sau", Vector2.zero, new Vector2(440, 144), () => StepFruit(1));
            string[] names = { "Đỏ", "Vàng", "Xanh" };
            for (int i = 0; i < names.Length; i++)
            {
                int color = i;
                fruitColors[i] = AddButton(card.transform, names[i], Vector2.zero, new Vector2(440, 144), () => SetFruitColor(color));
            }
            fruitRemove = AddButton(card.transform, "Bỏ quả", Vector2.zero, new Vector2(440, 144), RemoveFruit);
            fruitReset = AddButton(card.transform, "Xóa ảnh đã lưu", Vector2.zero, new Vector2(440, 144), ResetFruitPhoto);
            fruitConfirm = AddButton(card.transform, "Lưu số quả", Vector2.zero, new Vector2(440, 144), AcceptFruitPhoto);
            fruitClose = AddButton(card.transform, "Đóng", Vector2.zero, new Vector2(440, 144), CancelPhotoCapture);
            fruitReview.SetActive(false);
        }
        Func<Texture2D, CancellationToken, Task<FruitDetectionResult>> detectFruit =
            (photo, token) => FruitPhotoDetector.DetectWithInfoAsync(photo, token);

        async Task ProcessFruitPhoto()
        {
            int attempt = captureAttempt;
            if (!OwnsCapture(attempt)) return;
            string id = selectedPlantId;
            DisposeFruitPending();
            var lifetime = CancellationTokenSource.CreateLinkedTokenSource(sceneLifetime?.Token ?? CancellationToken.None);
            fruitInferenceLifetime = lifetime;
            capturing = true; captureControls.SetActive(false); captureFrame.gameObject.SetActive(false);
            SetHud("Đang nhận diện quả trên máy. Hãy đợi một chút…");
            try
            {
                string timestamp = DateTime.UtcNow.ToString("o"), png = Convert.ToBase64String(captureBuffer.EncodeToPNG());
                var detection = await detectFruit(captureBuffer, lifetime.Token);
                lifetime.Token.ThrowIfCancellationRequested(); if (!OwnsCapture(attempt)) return;
                pendingFruit = new FruitPhotoSnapshot { plantId = id, capturedUtc = timestamp, png = png, marks = detection.Marks, inferenceBackend = detection.Backend, fallbackReason = detection.FallbackReason };
                fruitReviewTexture = FruitPhotoStore.Image(pendingFruit); ShowFruitReview();
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                if (OwnsCapture(attempt)) captureFeedback = "Chưa phân tích được ảnh. Chụp nhóm quả rõ hơn rồi thử lại.";
                Debug.LogWarning("Fruit candidates failed: " + e.GetType().Name);
            }
            finally
            {
                if (ReferenceEquals(fruitInferenceLifetime, lifetime)) fruitInferenceLifetime = null;
                lifetime.Dispose();
                if (OwnsCapture(attempt)) { capturing = false; if (!FruitReviewOpen) { captureControls.SetActive(true); captureFrame.gameObject.SetActive(true); } RefreshAll(); }
            }
        }
        void ShowFruitReview()
        {
            fruitCapture = false;
            editingFruit = addingFruit = deletingFruit = false;
            selectedFruit = -1;
            fruitReviewFeedback = null;
            hasSavedFruit = !string.IsNullOrEmpty(selectedPlantId) && FruitPhotoStore.Count(selectedPlantId, store?.PhotoNamespace).HasValue;
            fruitReviewTitle.text = CapturePlantName;
            fruitImage.texture = fruitReviewTexture;
            fruitReview.SetActive(true); fruitReview.transform.SetAsLastSibling();
            ResetReviewScroll(fruitReview);
            captureControls.SetActive(false); captureFrame.gameObject.SetActive(false); RedrawFruitReview(); RefreshAll();
        }
        void ToggleFruitEditing()
        {
            editingFruit = !editingFruit;
            addingFruit = false;
            selectedFruit = -1;
            fruitReviewFeedback = null;
            if (deletingFruit) ResetFruitConfirm();
            RedrawFruitReview();
            if (editingFruit) ResetReviewScroll(fruitReview);
        }

        void ToggleFruitAdding()
        {
            if (!editingFruit || deletingFruit || pendingFruit == null || pendingFruit.marks.Count >= FruitPhotoStore.MaxMarks) return;
            addingFruit = !addingFruit;
            fruitReviewFeedback = null;
            RedrawFruitReview();
        }

        void ShowFruitFeedback(string message)
        {
            fruitReviewFeedback = message;
            RedrawFruitReview();
            ResetReviewScroll(fruitReview);
        }

        void AddFruitAt(Vector2 point)
        {
            if (!editingFruit || deletingFruit || pendingFruit == null || point.x < 0 || point.x > 1 || point.y < 0 || point.y > 1) return;
            if (pendingFruit.marks.Count >= FruitPhotoStore.MaxMarks) { ShowFruitFeedback("Tối đa 512 quả mỗi ảnh."); return; }
            pendingFruit.marks.Add(new FruitMark { x = point.x, y = point.y, radius = .035f, color = 2, small = true });
            selectedFruit = pendingFruit.marks.Count - 1; RedrawFruitReview();
        }
        void TapFruitPhoto(Vector2 point)
        {
            if (deletingFruit || pendingFruit == null || point.x < 0 || point.x > 1 || point.y < 0 || point.y > 1) return;
            if (addingFruit)
            {
                addingFruit = false;
                AddFruitAt(point);
                return;
            }
            if (!editingFruit && !fruitPhotoUsesDots) return;
            var size = fruitImage.rectTransform.rect.size;
            // Measure distance on the displayed photo, where both axes have the same units.
            // A touch near two marks selects the nearer center. Previous/Next also reaches coincident marks.
            float radius = 14 * ArUnit;
            float nearestDistance = radius * radius;
            int nearest = -1;
            for (int i = 0; i < pendingFruit.marks.Count; i++)
            {
                var mark = pendingFruit.marks[i];
                float distance = Vector2.Scale(point - new Vector2(mark.x, mark.y), size).sqrMagnitude;
                if (distance >= nearestDistance) continue;
                nearest = i;
                nearestDistance = distance;
            }
            if (nearest >= 0) SelectFruit(nearest);
        }
        void SelectFruit(int index)
        {
            bool openingEditor = !editingFruit;
            editingFruit = true;
            addingFruit = false;
            selectedFruit = index;
            fruitReviewFeedback = null;
            RedrawFruitReview();
            if (openingEditor) ResetReviewScroll(fruitReview);
        }
        void SetFruitColor(int color)
        {
            if (pendingFruit == null || selectedFruit < 0 || selectedFruit >= pendingFruit.marks.Count) return;
            var m = pendingFruit.marks[selectedFruit]; m.color = color; m.small = color == 2; m.automatic = false; RedrawFruitReview();
        }
        void RemoveFruit() { if (pendingFruit == null || selectedFruit < 0 || selectedFruit >= pendingFruit.marks.Count) return; pendingFruit.marks.RemoveAt(selectedFruit); selectedFruit = -1; RedrawFruitReview(); }
        void StepFruit(int direction)
        {
            if (pendingFruit == null || pendingFruit.marks.Count == 0) return;
            addingFruit = false;
            selectedFruit = selectedFruit < 0 ? (direction < 0 ? pendingFruit.marks.Count - 1 : 0) : (selectedFruit + direction + pendingFruit.marks.Count) % pendingFruit.marks.Count;
            RedrawFruitReview();
        }
        void RedrawFruitReview()
        {
            foreach (var go in fruitMarkerObjects) { go.SetActive(false); Destroy(go); } fruitMarkerObjects.Clear();
            foreach (var go in fruitMarkerGuides) { go.SetActive(false); Destroy(go); } fruitMarkerGuides.Clear();
            if (pendingFruit == null) return;
            fruitCount.text = $"{pendingFruit.marks.Count} quả trong ảnh";
            int count = pendingFruit.marks.Count;
            string note = count == 0 ? "Kiểm tra ảnh trước khi lưu 0." : "Gợi ý · Kiểm tra trước khi lưu.";
            if (editingFruit && !deletingFruit)
                note = count == FruitPhotoStore.MaxMarks ? "Chạm gần quả để chọn. Tối đa 512 dấu." : "Chạm gần quả để chọn.";
            if (addingFruit) note = "Chạm vào vị trí quả mới.";
            fruitReviewNote.text = fruitReviewFeedback ?? note;
            fruitReviewNote.color = fruitReviewFeedback != null || addingFruit ? LensWarning : LensSecondary;
            fruitSelection.text = $"Quả {(selectedFruit >= 0 ? (selectedFruit + 1).ToString() : count > 0 ? "—" : "0")} / {count}";
            fruitEdit.GetComponentInChildren<TMP_Text>().text = editingFruit ? "Xong chỉnh sửa" : "Sửa kết quả";
            LayoutFruitReviewContent();
            var size = fruitImage.rectTransform.rect.size;
            // Leave room for badges and nearby taps on the photo. A fixed stop can shrink a normal photo
            // enough to warrant dots before the mark count reaches the dense-photo limit.
            const float badgePitch = FruitBadgeSize + 2 * FruitCenterClearance;
            fruitPhotoUsesDots = count > DenseFruitThreshold || count * badgePitch * badgePitch > .65f * size.x * size.y;
            fruitImage.raycastTarget = !deletingFruit && (editingFruit || fruitPhotoUsesDots);
            if (deletingFruit) return;
            var placed = new List<Rect>();
            var centers = new List<Vector2>(count);
            foreach (var mark in pendingFruit.marks)
                centers.Add(new Vector2(mark.x * size.x, (1 - mark.y) * size.y));
            for (int i = 0; i < count; i++)
            {
                int index = i; var m = pendingFruit.marks[i];
                var center = centers[i];
                bool selected = i == selectedFruit;
                bool dot = fruitPhotoUsesDots && !selected;
                float badge = selected ? SelectedFruitBadgeSize : FruitBadgeSize;
                var position = FruitLabelPosition(center, size, placed, centers, badge, dot, fruitPhotoUsesDots);
                if (!dot) placed.Add(new Rect(position, Vector2.one * badge));
                if (!dot) FruitMarkerGuide(center, position + Vector2.one * (badge / 2), selected);
                var button = AddButton(fruitImage.transform, (i + 1).ToString(), position, Vector2.one * badge,
                    () => SelectFruit(index));
                var label = button.GetComponentInChildren<TMP_Text>();
                PanelRect(label.rectTransform, 2, 0, badge - 4, badge);
                label.fontSize = selected ? (i < 99 ? 32 : 28) : 20;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Overflow;
                var surface = (SurfaceGraphic)button.targetGraphic;
                surface.color = m.color == 0 ? new Color(.72f, .12f, .08f, .96f)
                    : m.color == 1 ? new Color(.93f, .68f, .22f, .96f) : new Color(.12f, .36f, .10f, .96f);
                surface.SetFinish(SurfaceFinish.Primary, 14);
                surface.raycastTarget = false;
                label.color = m.color == 1 ? new Color(.19f, .12f, .03f) : Color.white;
                var hit = button.GetComponent<Image>();
                hit.enabled = !dot && !addingFruit;
                hit.color = Color.clear;
                if (dot)
                {
                    // Keep only a small center dot in dense photos. The image owns touch selection.
                    label.enabled = false;
                    surface.color = new Color(surface.color.r, surface.color.g, surface.color.b, .78f);
                    Vector2 dotCenter = center - position;
                    PanelRect(surface.rectTransform, dotCenter.x - 4, dotCenter.y - 4, 8, 8);
                    surface.SetFinish(SurfaceFinish.Solid, 4);
                }
                if (selected)
                {
                    var outline = surface.gameObject.AddComponent<Outline>();
                    outline.effectColor = Color.white;
                    outline.effectDistance = Vector2.one * 3;
                    AddFruitFocus(center, m.radius, size);
                }
                fruitMarkerObjects.Add(button.gameObject);
            }
            // Badges remain directly tappable; decoration never intercepts taps.
            foreach (var go in fruitMarkerObjects) go.transform.SetAsLastSibling();
            if (selectedFruit >= 0 && selectedFruit < fruitMarkerObjects.Count) fruitMarkerObjects[selectedFruit].transform.SetAsLastSibling();
        }
        static Vector2 FruitLabelPosition(Vector2 center, Vector2 size, List<Rect> placed, List<Vector2> centers, float badge, bool dot, bool dense)
        {
            Vector2 Clamp(Vector2 p) => new Vector2(Mathf.Clamp(p.x, 4, Mathf.Max(4, size.x - badge - 4)),
                Mathf.Clamp(p.y, 4, Mathf.Max(4, size.y - badge - 4)));
            if (dot) return Clamp(center - Vector2.one * (badge / 2));
            bool Free(Vector2 p, bool keepCentersClear)
            {
                var rect = new Rect(p - Vector2.one * 2, Vector2.one * (badge + 4));
                if (placed.Exists(rect.Overlaps)) return false;
                if (!keepCentersClear) return true;
                var touchArea = new Rect(p - Vector2.one * FruitCenterClearance, Vector2.one * (badge + 2 * FruitCenterClearance));
                return !centers.Exists(touchArea.Contains);
            }
            var origin = Clamp(center - new Vector2(badge / 2, badge + 30));
            if (dense || Free(origin, true)) return origin;
            Vector2 fallback = origin;
            bool foundFallback = Free(origin, false);
            for (int ring = 1; ring <= 32; ring++)
                for (int angle = 0; angle < 16; angle++)
                {
                    float radians = angle * Mathf.PI / 8;
                    var p = Clamp(origin + new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * (ring * 8));
                    if (Free(p, true)) return p;
                    if (foundFallback || !Free(p, false)) continue;
                    fallback = p;
                    foundFallback = true;
                }
            return fallback;
        }
        void AddFruitFocus(Vector2 center, float radius, Vector2 size)
        {
            var focus = new GameObject("Selected fruit outline", typeof(RectTransform), typeof(CanvasRenderer), typeof(FruitFocusGraphic));
            focus.transform.SetParent(fruitImage.transform, false);
            focus.layer = fruitImage.gameObject.layer;
            var graphic = focus.GetComponent<FruitFocusGraphic>();
            graphic.raycastTarget = false;
            float edge = Mathf.Clamp(radius * Mathf.Min(size.x, size.y) * 2, 38, 85);
            float width = Mathf.Min(edge, size.x - 6), height = Mathf.Min(edge, size.y - 6);
            PanelRect(graphic.rectTransform, Mathf.Clamp(center.x - width / 2, 3, size.x - width - 3),
                Mathf.Clamp(center.y - height / 2, 3, size.y - height - 3), width, height);
            fruitMarkerGuides.Add(focus);
        }
        void FruitMarkerGuide(Vector2 center, Vector2 label, bool selected)
        {
            var line = new GameObject("Fruit marker leader", typeof(RectTransform), typeof(UnityEngine.UI.Image)); line.transform.SetParent(fruitImage.transform, false); line.layer = fruitImage.gameObject.layer;
            var r = (RectTransform)line.transform; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.pivot = new Vector2(0, .5f);
            r.anchoredPosition = new Vector2(center.x, -center.y); var delta = new Vector2(label.x - center.x, center.y - label.y);
            r.sizeDelta = new Vector2(delta.magnitude, selected ? 3 : 1.5f);
            r.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            var image = line.GetComponent<UnityEngine.UI.Image>(); image.color = new Color(1, 1, 1, selected ? 1 : .6f); image.raycastTarget = false; fruitMarkerGuides.Add(line);
            var dot = new GameObject("Fruit original center", typeof(RectTransform), typeof(UnityEngine.UI.Image)); dot.transform.SetParent(fruitImage.transform, false); dot.layer = fruitImage.gameObject.layer;
            var dr = (RectTransform)dot.transform; dr.anchorMin = dr.anchorMax = new Vector2(0, 1);
            dr.anchoredPosition = new Vector2(center.x, -center.y); dr.sizeDelta = Vector2.one * (selected ? 7 : 4);
            var di = dot.GetComponent<UnityEngine.UI.Image>(); di.color = Color.white; di.raycastTarget = false; fruitMarkerGuides.Add(dot);
        }
        void AcceptFruitPhoto()
        {
            if (pendingFruit == null || !CaptureBindingValid || pendingFruit.plantId != selectedPlantId) return;
            try { FruitPhotoStore.Save(pendingFruit, store?.PhotoNamespace); CancelPhotoCapture(); SetHud("Đã lưu số quả nhìn thấy trong ảnh. Không gồm quả bị khuất."); }
            catch (Exception e) { ShowFruitFeedback("Chưa lưu được. Kiểm tra bộ nhớ rồi thử lại."); Debug.LogWarning("Fruit storage failed: " + e.GetType().Name); }
        }
        void ResetFruitPhoto()
        {
            if (pendingFruit == null || !CaptureBindingValid || pendingFruit.plantId != selectedPlantId) return;
            if (!deletingFruit)
            {
                addingFruit = false;
                deletingFruit = true;
                fruitConfirm.GetComponentInChildren<TMP_Text>().text = "Xác nhận xóa";
                ModernButton(fruitConfirm, false, true);
                fruitConfirm.onClick.RemoveAllListeners();
                fruitConfirm.onClick.AddListener(ResetFruitPhoto);
                ShowFruitFeedback("Xóa ảnh và số quả đã lưu của cây này?");
                return;
            }
            try { FruitPhotoStore.Delete(selectedPlantId, store?.PhotoNamespace); CancelPhotoCapture(); SetHud("Đã xóa số đếm."); }
            catch { ShowFruitFeedback("Chưa xóa được. Hãy thử lại."); }
        }

        void ResetFruitConfirm()
        {
            deletingFruit = false;
            if (!fruitConfirm) return;
            fruitConfirm.GetComponentInChildren<TMP_Text>().text = "Lưu số quả";
            ModernButton(fruitConfirm, true);
            fruitConfirm.onClick.RemoveAllListeners();
            fruitConfirm.onClick.AddListener(AcceptFruitPhoto);
        }

        void DisposeFruitPending()
        {
            if (fruitReviewTexture) Destroy(fruitReviewTexture);
            fruitReviewTexture = null;
            pendingFruit = null;
            selectedFruit = -1;
            addingFruit = false;
            ResetFruitConfirm();
        }
        void CancelFruitInference() { fruitInferenceLifetime?.Cancel(); fruitInferenceLifetime = null; }
    }
}
