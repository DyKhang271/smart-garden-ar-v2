using System;
using System.Collections.Generic;
using System.Threading;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Twin;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed class LeafPhotoTap : MonoBehaviour, IPointerClickHandler
    {
        public Action<Vector2> Tapped;
        public void OnPointerClick(PointerEventData e)
        {
            var rect = (RectTransform)transform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, e.position, e.pressEventCamera, out var p))
                Tapped?.Invoke(new Vector2(p.x / rect.rect.width + rect.pivot.x, p.y / rect.rect.height + rect.pivot.y));
        }
    }
    public sealed partial class ArGardenRuntime
    {
        sealed class LeafCaptureOwner
        {
            // Only this capture can reopen the optional tools. Switching targets releases the JPEG.
            public byte[] CapturedJpeg;
            public readonly int Attempt, Target, Generation;
            public readonly string PlantId, Marker, Garden;
            public readonly GardenStore Store;
            public readonly IGardenApi Api;
            public readonly bool Mock;
            public readonly CancellationTokenSource Session;

            public LeafCaptureOwner(ArGardenRuntime runtime)
            {
                Attempt = runtime.captureAttempt;
                Target = runtime.selectedTarget;
                Generation = runtime.captureGeneration;
                PlantId = runtime.selectedPlantId;
                Marker = runtime.MarkerId(Target);
                Store = runtime.store;
                Garden = Store.PhotoNamespace;
                Api = runtime.app ? runtime.app.Api : null;
                Mock = runtime.LeafMockMode;
                Session = runtime.sceneLifetime;
            }
        }

        string LeafFramingHint => "Đặt trọn một lá giữa khung, cuống xuống. " + (leafCaptureOwner?.Api is HttpGardenApi
            ? "Chụp để cập nhật lá 3D và gửi ảnh chẩn đoán."
            : "Chụp để tự cập nhật lá 3D và chẩn đoán.");
        readonly Button[] resetPhotoButtons = new Button[MaxTrackedPlants];
        readonly UnityEngine.UI.Button[] editLeafButtons = new UnityEngine.UI.Button[MaxTrackedPlants];
        readonly TMP_Text[] photoNotes = new TMP_Text[MaxTrackedPlants];
        TMP_Text leafCaptureGuide, photoReviewTitle, photoReviewNote;
        GameObject photoReview;
        RawImage photoReviewImage;
        Button photoReviewConfirm, photoReviewCancel, photoReviewRetry, photoReviewRotate, photoReviewRestore, photoReviewUndo, photoReviewEdit, photoReviewOriginal;
        bool reviewingLeafCutout, leafEditsExpanded, drawingLeafOutline;
        readonly List<Vector2> leafOutline = new List<Vector2>();
        readonly List<GameObject> leafOutlineGuides = new List<GameObject>();
        TMP_Text leafRepairStatus;
        LeafPhotoRepairSession leafRepair;
        bool leafRestoreMode, canRestoreSourceRgb;
        LeafCaptureOwner leafCaptureOwner;
        byte[] pendingLeafJpeg;
        Texture2D pendingLeafImage, pendingLeaf;
        string leafQualityNote, leafUpdateStatus, leafOutcomeNote;
        bool photoCapture, resettingPhoto, leafDiagnosisPending;
        bool PhotoReviewOpen => photoReview && photoReview.activeSelf;
        bool LeafMockMode => app && app.Config && app.Config.useMock;

        void BindLeafCapture() => leafCaptureOwner = new LeafCaptureOwner(this);

        bool OwnsLeafCapture(LeafCaptureOwner owner) => owner != null && ReferenceEquals(leafCaptureOwner, owner)
            && !destroying && photoCapture && captureAttempt == owner.Attempt && SameBinding(owner.Target, owner.PlantId, owner.Generation)
            && ReferenceEquals(store, owner.Store) && store.PhotoNamespace == owner.Garden && ReferenceEquals(sceneLifetime, owner.Session)
            && MarkerId(owner.Target) == owner.Marker && store.Plant(owner.PlantId)?.MarkerId == owner.Marker
            && LeafMockMode == owner.Mock && (!app || ReferenceEquals(app.Store, owner.Store) && ReferenceEquals(app.Api, owner.Api));

        bool LeafDiagnosisPending(int index) => leafDiagnosisPending && leafCaptureOwner?.Target == index;

        string LeafPhotoOutcomeNote(int index) => leafCaptureOwner?.Target == index && OwnsLeafCapture(leafCaptureOwner)
            ? leafOutcomeNote : null;

        void BuildPhotoButtons(int index, Transform parent)
        {
            resetPhotoButtons[index] = AddButton(parent, "Xóa ảnh lá", new Vector2(410, 880), new Vector2(360, 88), () => ConfirmResetPhoto(index));
            photoNotes[index] = AddText(parent, "Cây minh họa từ ảnh lá · lưu trên máy", 22, 28, 986, 744, 72, false);
        }

        void RefreshPhotoButtons(int index, string id)
        {
            if (!resetPhotoButtons[index]) return;
            bool has = !string.IsNullOrEmpty(id) && LeafPhotoStore.Has(id, store?.PhotoNamespace); boardHasLeaf[index] = has;
            resetPhotoButtons[index].interactable = has && !CaptureOpen;
            photoNotes[index].text = has ? "Ảnh lá đã lưu · cây minh họa, không tái dựng cây thật" : "Cây minh họa từ ảnh lá · lưu riêng trên máy";
        }

        void CancelPhotoCapture()
        {
            InvalidateCapture();
            RefreshAll();
        }

        void BuildPhotoReview(Transform parent)
        {
            photoReview = new GameObject("Leaf photo review", typeof(RectTransform), typeof(Image));
            photoReview.transform.SetParent(parent, false);
            var rect = (RectTransform)photoReview.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            photoReview.GetComponent<Image>().color = new Color(.04f, .08f, .05f, .94f);
            var card = new GameObject("Leaf photo card", typeof(RectTransform), typeof(Image)); card.transform.SetParent(photoReview.transform, false);
            var cr = (RectTransform)card.transform; cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(.5f, .5f); cr.sizeDelta = new Vector2(1000, 1320);
            card.GetComponent<Image>().color = new Color(.97f, .98f, .94f);
            photoReviewTitle = AddText(card.transform, "Lá của cây minh họa", 38, 44, 36, 912, 72, true);
            photoReviewNote = AddText(card.transform, "", 28, 44, 122, 912, 160, false);
            var background = new GameObject("Cutout background", typeof(RectTransform), typeof(Image)); background.transform.SetParent(card.transform, false);
            var br = (RectTransform)background.transform; br.anchorMin = br.anchorMax = br.pivot = new Vector2(0, 1); br.anchoredPosition = new Vector2(140, -290); br.sizeDelta = new Vector2(720, 720);
            background.GetComponent<Image>().color = new Color(.79f, .84f, .79f);
            var image = new GameObject("Isolated photographed leaf", typeof(RectTransform), typeof(RawImage), typeof(LeafPhotoTap)); image.transform.SetParent(background.transform, false);
            var ir = (RectTransform)image.transform; ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(.5f, .5f);
            photoReviewImage = image.GetComponent<RawImage>(); photoReviewImage.raycastTarget = false;
            image.GetComponent<LeafPhotoTap>().Tapped = TapLeafPhoto;
            photoReviewConfirm = AddButton(card.transform, "Xác nhận", new Vector2(44, 1050), new Vector2(912, 100), AcceptLeafPhoto);
            photoReviewRetry = AddButton(card.transform, "Chụp lại", new Vector2(44, 1170), new Vector2(438, 100), RetryLeafPhoto);
            photoReviewEdit = AddButton(card.transform, "Chỉnh ảnh", new Vector2(44, 1050), new Vector2(438, 144), () =>
            {
                if (!reviewingLeafCutout)
                {
                    ProcessLeafPhoto();
                    return;
                }
                if (drawingLeafOutline)
                {
                    if (leafOutline.Count > 0) leafOutline.RemoveAt(leafOutline.Count - 1);
                    photoReviewNote.text = leafQualityNote;
                    RedrawLeafOutline();
                    LayoutLeafReviewContent();
                    return;
                }
                leafEditsExpanded = !leafEditsExpanded;
                if (!leafEditsExpanded) leafRestoreMode = false;
                LayoutLeafReviewContent();
            });
            photoReviewRotate = AddButton(card.transform, "Xoay 180°", new Vector2(518, 1050), new Vector2(438, 100), RotateLeafPhoto);
            photoReviewRestore = AddButton(card.transform, "Khôi phục vùng nhạt", new Vector2(44, 1050), new Vector2(438, 144), ToggleLeafRestore);
            photoReviewUndo = AddButton(card.transform, "Hoàn tác", new Vector2(518, 1050), new Vector2(438, 144), UndoLeafRepair);
            photoReviewOriginal = AddButton(card.transform, "Ảnh gốc", new Vector2(44, 1320), new Vector2(912, 144), ShowOriginalLeafReview);
            leafRepairStatus = AddText(card.transform, "", 32, 44, 1050, 912, 96, false); leafRepairStatus.overflowMode = TextOverflowModes.Overflow;
            photoReviewCancel = AddButton(card.transform, "Hủy", new Vector2(518, 1170), new Vector2(438, 100), CancelPhotoCapture);
            photoReview.SetActive(false);
        }

        bool LoadLeafSource(byte[] jpg)
        {
            if (!OwnsLeafCapture(leafCaptureOwner)) return false;
            var image = new Texture2D(2, 2, TextureFormat.RGB24, false) { name = "Captured leaf source" };
            if (jpg == null || !image.LoadImage(jpg))
            {
                Destroy(image);
                captureFeedback = "Không mở được ảnh. Hãy chụp lại.";
                return false;
            }
            DisposePhotoReview();
            pendingLeafJpeg = jpg;
            pendingLeafImage = image;
            return true;
        }

        void ApplyCapturedLeaf()
        {
            var owner = leafCaptureOwner;
            var jpeg = pendingLeafJpeg;
            if (jpeg == null || !OwnsLeafCapture(owner)) { DisposePhotoReview(); return; }

            // Commit the local appearance immediately, independent of the diagnosis result.
            pendingLeafJpeg = null;
            var status = SaveCapturedLeaf(owner);
            DisposePhotoReview();
            if (!OwnsLeafCapture(owner)) return;
            owner.CapturedJpeg = jpeg;
            leafUpdateStatus = status;
            _ = Diagnose(jpeg);
        }

        bool CanEditLeaf(int index) => leafCaptureOwner?.Target == index && leafCaptureOwner.CapturedJpeg != null
            && OwnsLeafCapture(leafCaptureOwner) && !LeafDiagnosisPending(index) && !ScreenModalOpen;

        void EditCapturedLeaf(int index)
        {
            if (!CanEditLeaf(index)) return;
            if (PrepareLeafReview(leafCaptureOwner.CapturedJpeg)) ProcessLeafPhoto();
        }

        bool PrepareLeafReview(byte[] jpg)
        {
            if (!LoadLeafSource(jpg)) return false;
            ShowOriginalLeafReview();
            return true;
        }

        void ShowOriginalLeafReview()
        {
            if (!OwnsLeafCapture(leafCaptureOwner) || !pendingLeafImage) return;
            ClearLeafRepair();
            if (pendingLeaf) Destroy(pendingLeaf); pendingLeaf = null;
            reviewingLeafCutout = false;
            ShowLeafReview(pendingLeafImage, "Ảnh vừa chụp. Chỉnh lá 3D chỉ thay đổi hình minh họa trên máy.", restoreSource: false);
        }

        void ProcessLeafPhoto()
        {
            if (!OwnsLeafCapture(leafCaptureOwner) || !pendingLeafImage) return;
            ClearLeafRepair();
            if (pendingLeaf) Destroy(pendingLeaf); pendingLeaf = null;
            reviewingLeafCutout = true;
            if (!LeafPhotoExtractor.TryExtract(pendingLeafImage, out pendingLeaf, out var note))
            {
                drawingLeafOutline = true;
                ShowLeafReview(pendingLeafImage, "Chạm lần lượt quanh viền một lá để tách nền.", restoreSource: false);
                return;
            }
            ShowLeafReview(pendingLeaf, note, restoreSource: true);
        }

        void ShowLeafReview(Texture2D preview, string note, bool restoreSource)
        {
            resettingPhoto = false;
            leafEditsExpanded = false;
            photoReviewTitle.text = (drawingLeafOutline ? "Chọn viền lá · " : reviewingLeafCutout ? "Lá 3D · " : "Xác nhận ảnh · ") + CaptureIdentity;
            leafQualityNote = note;
            photoReviewNote.text = leafQualityNote;
            photoReviewImage.texture = preview;
            canRestoreSourceRgb = restoreSource;
            if (canRestoreSourceRgb) leafRepair = new LeafPhotoRepairSession(pendingLeaf);
            leafRepairStatus.text = "Chạm vùng trong suốt cần phục hồi.";
            photoReviewRestore.gameObject.SetActive(true); photoReviewUndo.gameObject.SetActive(true); leafRepairStatus.gameObject.SetActive(true);
            var aspect = (float)preview.width / preview.height;
            photoReviewImage.rectTransform.sizeDelta = aspect < 1 ? new Vector2(680 * aspect, 680) : new Vector2(680, 680 / aspect);
            photoReviewImage.transform.parent.gameObject.SetActive(true);
            photoReviewRetry.gameObject.SetActive(true);
            photoReviewRotate.gameObject.SetActive(true);
            LayoutLeafReviewContent();
            photoReviewConfirm.GetComponentInChildren<TMP_Text>().text = drawingLeafOutline ? "Tách theo viền" : "Xác nhận";
            photoReviewConfirm.interactable = !drawingLeafOutline || leafOutline.Count >= 3;
            ModernButton(photoReviewConfirm, true);
            photoReviewRetry.GetComponentInChildren<TMP_Text>().text = "Chụp lại";
            captureControls.SetActive(false); captureFrame.gameObject.SetActive(false);
            photoReview.SetActive(true);
            photoReview.transform.SetAsLastSibling();
            ResetReviewScroll(photoReview);
        }

        void RetryLeafPhoto()
        {
            if (resettingPhoto) { CancelPhotoCapture(); return; }
            if (!OwnsLeafCapture(leafCaptureOwner)) return;
            DisposePhotoReview();
            CaptureBinding(selectedTarget);
            BindLeafCapture();
            photoReview.SetActive(false); captureControls.SetActive(true); captureFrame.gameObject.SetActive(true);
        }

        void RotateLeafPhoto()
        {
            if (!pendingLeaf || resettingPhoto) return;
            // A vertical capture may be upside down. Rotate pixels, including alpha, before saving.
            var pixels = pendingLeaf.GetPixels32(); Array.Reverse(pixels);
            pendingLeaf.SetPixels32(pixels); pendingLeaf.Apply(false, false);
            leafRepair?.Rotated180();
            LayoutLeafReviewContent();
        }

        void ClearLeafRepair()
        {
            leafRepair?.Clear(); leafRepair = null; canRestoreSourceRgb = false; leafRestoreMode = false;
            drawingLeafOutline = false;
            leafOutline.Clear();
            ClearLeafOutlineGuides();
            if (photoReviewImage) photoReviewImage.raycastTarget = false;
            if (photoReviewRestore) photoReviewRestore.interactable = false;
            if (photoReviewUndo) photoReviewUndo.interactable = false;
        }
        void ToggleLeafRestore()
        {
            if (!canRestoreSourceRgb || !pendingLeaf || leafRepair == null)
            { if (leafRepairStatus) leafRepairStatus.text = "Chụp lại để khôi phục vùng nhạt; ảnh cũ có thể không còn màu ở vùng trong suốt."; return; }
            leafRestoreMode = !leafRestoreMode;
            leafRepairStatus.text = leafRestoreMode ? "Chạm vùng trong suốt kín cần khôi phục. Không tô được nền nối ra ngoài viền lá." : "Đã tắt chọn vùng. Kiểm tra ảnh trước khi dùng; thay đổi sửa tay vẫn còn.";
            LayoutLeafReviewContent();
        }
        void TapLeafPhoto(Vector2 point)
        {
            if (!drawingLeafOutline)
            {
                RestoreLeafRegion(point);
                return;
            }
            if (!OwnsLeafCapture(leafCaptureOwner) || leafOutline.Count >= LeafPhotoExtractor.MaxOutlinePoints ||
                point.x < 0 || point.x > 1 || point.y < 0 || point.y > 1) return;
            if (leafOutline.Count > 0 && (point - leafOutline[leafOutline.Count - 1]).sqrMagnitude < .0001f) return;
            leafOutline.Add(point);
            photoReviewNote.text = leafQualityNote;
            RedrawLeafOutline();
            LayoutLeafReviewContent();
        }

        void ClearLeafOutlineGuides()
        {
            foreach (var guide in leafOutlineGuides)
            {
                guide.SetActive(false);
                Destroy(guide);
            }
            leafOutlineGuides.Clear();
        }

        void RedrawLeafOutline()
        {
            ClearLeafOutlineGuides();
            Vector2 size = photoReviewImage.rectTransform.rect.size;
            Vector2 Local(Vector2 p) => Vector2.Scale(p - Vector2.one * .5f, size);
            Image Guide(string name, Vector2 position, Vector2 dimensions)
            {
                var guide = new GameObject(name, typeof(RectTransform), typeof(Image));
                guide.transform.SetParent(photoReviewImage.transform, false);
                guide.layer = photoReviewImage.gameObject.layer;
                var rect = (RectTransform)guide.transform;
                rect.anchoredPosition = position;
                rect.sizeDelta = dimensions;
                var image = guide.GetComponent<Image>();
                image.color = LensMint;
                image.raycastTarget = false;
                leafOutlineGuides.Add(guide);
                return image;
            }
            int edges = leafOutline.Count >= 3 ? leafOutline.Count : leafOutline.Count - 1;
            for (int i = 0; i < edges; i++)
            {
                Vector2 start = Local(leafOutline[i]);
                Vector2 end = Local(leafOutline[(i + 1) % leafOutline.Count]);
                Vector2 delta = end - start;
                var line = Guide("Leaf outline edge", (start + end) * .5f, new Vector2(delta.magnitude, 5));
                line.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            }
            foreach (var point in leafOutline) Guide("Leaf outline point", Local(point), Vector2.one * 13);
        }

        void RestoreLeafRegion(Vector2 point)
        {
            if (!leafRestoreMode || !canRestoreSourceRgb || !pendingLeaf || leafRepair == null) return;
            leafRepair.TryRestore(point, out var status); leafRepairStatus.text = status; LayoutLeafReviewContent();
        }
        void UndoLeafRepair()
        {
            if (leafRepair == null || !leafRepair.Undo()) return;
            leafRepairStatus.text = "Đã hoàn tác vùng sửa gần nhất. Kiểm tra lỗ và vết nhạt trước khi dùng."; LayoutLeafReviewContent();
        }

        void LayoutLeafReviewContent()
        {
            float hit = 48 * ArUnit;
            var footer = reviewActionFooters[0];
            footer.sizeDelta = new Vector2(1020, hit + 40);
            BoardButtonRect(photoReviewConfirm, 40, 16, 580, hit);
            BoardButtonRect(photoReviewCancel, 644, 16, 336, hit);
            float titleHeight = Mathf.Max(112, Mathf.Ceil(photoReviewTitle.GetPreferredValues(photoReviewTitle.text, 912, Mathf.Infinity).y) + 12);
            PanelRect(photoReviewTitle.rectTransform, 44, 24, 912, titleHeight);
            float noteY = 24 + titleHeight + 8;
            float height = Mathf.Max(144, Mathf.Ceil(photoReviewNote.GetPreferredValues(photoReviewNote.text, 912, Mathf.Infinity).y) + 12);
            PanelRect(photoReviewNote.rectTransform, 44, noteY, 912, height);
            if (resettingPhoto)
            {
                photoReviewEdit.gameObject.SetActive(false);
                photoReviewOriginal.gameObject.SetActive(false);
                photoReview.GetComponentInChildren<ScrollRect>(true).content.sizeDelta = new Vector2(1000, Mathf.Max(360, noteY + height + 48));
                return;
            }
            float imageY = noteY + height + 24;
            PanelRect((RectTransform)photoReviewImage.transform.parent, 160, imageY, 680, 680);
            float row = imageY + 704;
            photoReviewEdit.gameObject.SetActive(true);
            photoReviewEdit.GetComponentInChildren<TMP_Text>().text = !reviewingLeafCutout ? "Chỉnh lá 3D" : drawingLeafOutline ? "Bỏ điểm cuối" : leafEditsExpanded ? "Thu gọn" : "Chỉnh ảnh";
            photoReviewEdit.interactable = !drawingLeafOutline || leafOutline.Count > 0;
            BoardButtonRect(photoReviewEdit, 44, row, 438, hit);
            BoardButtonRect(photoReviewRetry, 518, row, 438, hit);
            row += hit + 20;
            photoReviewOriginal.gameObject.SetActive(reviewingLeafCutout);
            if (reviewingLeafCutout)
            {
                BoardButtonRect(photoReviewOriginal, 44, row, 912, hit);
                row += hit + 20;
            }
            foreach (var button in new[] { photoReviewRotate, photoReviewRestore, photoReviewUndo })
                button.gameObject.SetActive(leafEditsExpanded);
            leafRepairStatus.gameObject.SetActive(leafEditsExpanded);
            photoReviewImage.raycastTarget = drawingLeafOutline || leafEditsExpanded && leafRestoreMode && canRestoreSourceRgb;
            if (drawingLeafOutline) photoReviewConfirm.interactable = leafOutline.Count >= 3;
            if (leafEditsExpanded)
            {
                BoardButtonRect(photoReviewRotate, 44, row, 912, hit);
                row += hit + 16;
                BoardButtonRect(photoReviewRestore, 44, row, 438, hit);
                BoardButtonRect(photoReviewUndo, 518, row, 438, hit);
                photoReviewRestore.interactable = canRestoreSourceRgb;
                photoReviewUndo.interactable = canRestoreSourceRgb && leafRepair != null && leafRepair.UndoCount > 0;
                ModernButton(photoReviewRestore, leafRestoreMode);
                photoReviewUndo.GetComponentInChildren<TMP_Text>().text = "Hoàn tác (" + (leafRepair?.UndoCount ?? 0) + ")";
                row += hit + 16;
                if (!canRestoreSourceRgb) leafRepairStatus.text = "Chụp mới để phục hồi vùng nhạt.";
                float statusHeight = Mathf.Ceil(leafRepairStatus.GetPreferredValues(leafRepairStatus.text, 912, Mathf.Infinity).y) + 12;
                PanelRect(leafRepairStatus.rectTransform, 44, row, 912, statusHeight);
                row += statusHeight;
            }
            photoReview.GetComponentInChildren<ScrollRect>(true).content.sizeDelta = new Vector2(1000, row + 32);
        }

        void AcceptLeafPhoto()
        {
            if (!PhotoReviewOpen || !CaptureBindingValid) return;
            if (resettingPhoto)
            {
                ResetLeafPhoto();
                return;
            }
            var owner = leafCaptureOwner;
            if (!OwnsLeafCapture(owner) || pendingLeafJpeg == null) return;
            if (drawingLeafOutline)
            {
                if (!LeafPhotoExtractor.TryCutOutline(pendingLeafImage, leafOutline, out pendingLeaf))
                {
                    photoReviewNote.text = "Viền quá nhỏ. Bỏ điểm cuối hoặc chụp lá gần hơn.";
                    LayoutLeafReviewContent();
                    return;
                }
                ClearLeafRepair();
                ShowLeafReview(pendingLeaf, "Kiểm tra phần lá đã tách trước khi dùng.", restoreSource: false);
                return;
            }

            // An optional correction only changes the local appearance, never repeats diagnosis.
            pendingLeafJpeg = null;
            photoReview.SetActive(false);
            var status = SaveCapturedLeaf(owner);
            DisposePhotoReview();
            if (!OwnsLeafCapture(owner)) return;
            owner.CapturedJpeg = null;
            leafUpdateStatus = status;
            SetHud(CaptureIdentity + "\n" + status);
            RefreshAll();
        }

        string SaveCapturedLeaf(LeafCaptureOwner owner)
        {
            try
            {
                // The extractor and the request use the same JPEG, even if the next camera frame changes.
                if (pendingLeaf) leafOutcomeNote = leafQualityNote;
                else if (!LeafPhotoExtractor.TryExtract(pendingLeafImage, out pendingLeaf, out leafOutcomeNote))
                    return "Lá 3D giữ nguyên. Chụp lại một lá trên nền trơn.";
                if (!OwnsLeafCapture(owner)) return null;
                LeafPhotoStore.Save(owner.PlantId, pendingLeaf, owner.Garden);
                return "Đã cập nhật lá 3D.";
            }
            catch (Exception e)
            {
                Debug.LogWarning("Leaf photo storage failed: " + e.GetType().Name);
                leafOutcomeNote = null;
                return "Lá 3D giữ nguyên vì chưa lưu được ảnh.";
            }
        }

        void SetLeafDiagnosisStatus(string diagnosisStatus) => SetHud(leafUpdateStatus == null ? diagnosisStatus :
            CaptureIdentity + "\n" + leafUpdateStatus + "\n" + diagnosisStatus);

        void ResetLeafPhoto()
        {
            try
            {
                LeafPhotoStore.Delete(selectedPlantId, store?.PhotoNamespace);
                CancelPhotoCapture();
                SetHud("Đã xóa ảnh lá trên máy và khôi phục cây ban đầu.");
            }
            catch (Exception e)
            {
                photoReviewNote.text = "Chưa xóa được ảnh lá. Hãy kiểm tra bộ nhớ rồi thử lại.";
                LayoutLeafReviewContent();
                Debug.LogWarning("Leaf photo storage failed: " + e.GetType().Name);
            }
        }

        void ConfirmResetPhoto(int index)
        {
            if (CaptureOpen) return;
            CaptureBinding(index);
            resettingPhoto = true;
            leafQualityNote = null;
            ClearLeafRepair();
            photoReviewTitle.text = "Xóa ảnh lá · " + CapturePlantName + "?";
            photoReviewNote.text = "Ảnh đã lưu trên máy sẽ được xóa. Cây 3D trở về mẫu cà chua ban đầu; số đo và chẩn đoán được giữ nguyên.";
            photoReviewImage.transform.parent.gameObject.SetActive(false);
            photoReviewRetry.gameObject.SetActive(false);
            photoReviewRotate.gameObject.SetActive(false);
            photoReviewRestore.gameObject.SetActive(false); photoReviewUndo.gameObject.SetActive(false); leafRepairStatus.gameObject.SetActive(false);
            LayoutLeafReviewContent();
            photoReviewConfirm.GetComponentInChildren<TMP_Text>().text = "Xóa ảnh lá";
            photoReviewConfirm.interactable = true;
            ModernButton(photoReviewConfirm, false, true);
            photoReviewRetry.GetComponentInChildren<TMP_Text>().text = "Hủy";
            photoReview.SetActive(true); photoReview.transform.SetAsLastSibling(); ResetReviewScroll(photoReview); RefreshAll();
        }

        void DisposePhotoReview()
        {
            ClearLeafRepair();
            if (photoReviewImage) photoReviewImage.texture = null;
            if (pendingLeaf) Destroy(pendingLeaf);
            if (pendingLeafImage) Destroy(pendingLeafImage);
            pendingLeaf = pendingLeafImage = null;
            pendingLeafJpeg = null;
            reviewingLeafCutout = false;
        }
    }
}
