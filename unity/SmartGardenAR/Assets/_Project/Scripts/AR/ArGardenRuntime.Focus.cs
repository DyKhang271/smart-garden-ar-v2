using System;
using SmartGarden.Twin;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed class FruitFocusDrag : MonoBehaviour, IDragHandler
    {
        public Action<Vector2> Dragged;
        public void OnDrag(PointerEventData e) => Dragged?.Invoke(e.delta);
    }
    public sealed partial class ArGardenRuntime
    {
        GameObject focusView, focusModel, focusCameraObject;
        Camera focusCamera;
        RenderTexture focusTexture;
        RawImage focusImage;
        TMP_Text focusNote;
        int focusTarget = -1;
        Button focusEntrance;
        void BuildFocusView(Transform parent)
        {
            focusEntrance = AddButton(parent, "Xem cây lớn", Vector2.zero, new Vector2(1000, 80), OpenFirstFocus);
            PlaceAtBottom((RectTransform)focusEntrance.transform, 192, 144, 48);
            var entranceLabel = focusEntrance.GetComponentInChildren<TMP_Text>();
            GardenAppView.Stretch(entranceLabel.rectTransform);
            entranceLabel.alignment = TextAlignmentOptions.Center;
            focusEntrance.gameObject.SetActive(false);
            focusView = new GameObject("Large tree view", typeof(RectTransform), typeof(Image)); focusView.transform.SetParent(parent, false);
            var rect = (RectTransform)focusView.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            focusView.GetComponent<Image>().color = new Color(.06f, .1f, .07f, 1f);
            var card = new GameObject("Large tree controls", typeof(RectTransform)); card.transform.SetParent(focusView.transform, false);
            var cr = (RectTransform)card.transform; cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(.5f, .5f); cr.sizeDelta = new Vector2(1020, 1650);
            var title = AddText(card.transform, "Cây minh họa · vuốt để xoay", 36, 40, 10, 940, 70, true); title.color = Color.white;
            focusNote = AddText(card.transform, "", 26, 40, 90, 940, 150, false); focusNote.color = Color.white;
            var image = new GameObject("Large V3 plant", typeof(RectTransform), typeof(RawImage), typeof(FruitFocusDrag)); image.transform.SetParent(card.transform, false);
            focusImage = image.GetComponent<RawImage>(); var ir = focusImage.rectTransform; ir.anchorMin = ir.anchorMax = ir.pivot = new Vector2(0, 1); ir.anchoredPosition = new Vector2(120, -230); ir.sizeDelta = new Vector2(780, 1040);
            image.GetComponent<FruitFocusDrag>().Dragged = delta =>
            {
                if (!focusModel) return;
                focusModel.GetComponent<PlantTwinController>().PauseRotation();
                focusModel.transform.Rotate(Vector3.up, -delta.x * .5f, Space.World);
            };
            AddButton(card.transform, "−", new Vector2(40, 1280), new Vector2(285, 90), () => ZoomFocus(-1));
            AddButton(card.transform, "Đặt lại", new Vector2(365, 1280), new Vector2(285, 90), () =>
            {
                if (focusCamera) focusCamera.orthographicSize = .84f;
                if (!focusModel) return;
                focusModel.GetComponent<PlantTwinController>().PauseRotation();
                focusModel.transform.rotation = Quaternion.identity;
            });
            AddButton(card.transform, "+", new Vector2(690, 1280), new Vector2(285, 90), () => ZoomFocus(1));
            AddButton(card.transform, "Đổi chậu", new Vector2(40, 1395), new Vector2(450, 90), NextFocus);
            AddButton(card.transform, "Sửa số quả", new Vector2(530, 1395), new Vector2(450, 90), () => { int index = focusTarget; CloseFocus(); EditFruitPhoto(index); });
            AddButton(card.transform, "Về camera AR", new Vector2(40, 1510), new Vector2(940, 90), CloseFocus);
            focusView.SetActive(false);
        }
        void OpenFirstFocus()
        {
            if (capturing || PhotoReviewOpen || FruitReviewOpen || captureControls.activeSelf) return;
            int index = Array.IndexOf(tracked, true);
            if (index < 0) index = Array.IndexOf(everTracked, true);
            if (index < 0) { SetHud("Nhận marker trước để xem cây của đúng chậu."); return; } ShowFocus(index);
        }
        void NextFocus()
        {
            for (int step = 1; step < MaxTrackedPlants; step++)
            {
                int next = (focusTarget + step) % MaxTrackedPlants;
                if (everTracked[next]) { ShowFocus(next); return; }
            }
            SetHud("Chưa nhận mã của chậu khác.");
        }
        void ShowFocus(int index)
        {
            if (index < 0 || index >= MaxTrackedPlants || !everTracked[index]) { SetHud("Hướng camera vào mã chậu muốn xem."); return; }
            if (focusModel) { focusModel.SetActive(false); Destroy(focusModel); }
            focusTarget = index;
            if (!focusCamera)
            {
                focusTexture = new RenderTexture(768, 1024, 24) { name = "Large tree render" }; focusTexture.Create();
                focusCameraObject = new GameObject("Large tree camera", typeof(Camera)); focusCamera = focusCameraObject.GetComponent<Camera>();
                focusCamera.transform.position = new Vector3(1000, .73f, -2.1f); focusCamera.transform.rotation = Quaternion.identity;
                focusCamera.orthographic = true; focusCamera.orthographicSize = .84f; focusCamera.cullingMask = 1 << 29;
                focusCamera.clearFlags = CameraClearFlags.SolidColor; focusCamera.backgroundColor = new Color(.08f, .13f, .09f); focusCamera.targetTexture = focusTexture;
                var light = new GameObject("Large tree light", typeof(Light)); light.transform.SetParent(focusCameraObject.transform, false); light.transform.localRotation = Quaternion.Euler(35, -25, 0);
                var l = light.GetComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.6f; l.cullingMask = 1 << 29;
                var fill = new GameObject("Large tree fill", typeof(Light)); fill.transform.SetParent(focusCameraObject.transform, false); fill.transform.localRotation = Quaternion.Euler(20, 145, 0);
                var f = fill.GetComponent<Light>(); f.type = LightType.Directional; f.intensity = .8f; f.cullingMask = 1 << 29;
            }
            focusModel = Instantiate(Resources.Load<GameObject>("Twins/PlantTwin_LOD")); focusModel.name = "Large measured plant";
            focusModel.transform.position = new Vector3(1000, 0, 0);
            foreach (var t in focusModel.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 29;
            var controller = focusModel.GetComponent<PlantTwinController>(); controller.AutoBind = false;
            controller.AutoRotate = true;
            controller.Bind(store, store?.Plant(LocalPlantId(index))?.Id ?? LocalPlantId(index));
            focusImage.texture = focusTexture; focusCamera.enabled = true;
            focusView.SetActive(true); focusView.transform.SetAsLastSibling(); ResetReviewScroll(focusView); UpdateFocusView();
        }
        void UpdateFocusView()
        {
            if (focusEntrance) focusEntrance.gameObject.SetActive(!screenPanels && Array.IndexOf(everTracked, true) >= 0 && !capturing && !(captureControls && captureControls.activeSelf) && !PhotoReviewOpen && !FruitReviewOpen);
            if (!focusView || !focusView.activeSelf || !focusModel) return;
            var fruit = focusModel.GetComponent<FruitPhotoAppearance>();
            var leaf = focusModel.GetComponent<LeafPhotoAppearance>();
            focusNote.text = (store?.Plant(LocalPlantId(focusTarget))?.Name ?? "Cây đã chọn") + (tracked[focusTarget] ? " · marker đang được nhận" : " · mất marker, đang xem ảnh minh họa đã lưu") + "\n" +
                (fruit?.DisplaySummary ?? "Chưa đếm quả · chưa có ảnh đếm") + "\n" + (leaf && leaf.Active ? "Cây minh họa từ ảnh lá trên khung cà chua mẫu. " : "") + "Vị trí quả minh họa theo chùm trên mô hình.";
        }
        void ZoomFocus(int direction)
        {
            if (focusModel) focusModel.GetComponent<PlantTwinController>().PauseRotation();
            if (focusCamera) focusCamera.orthographicSize = Mathf.Clamp(focusCamera.orthographicSize - direction * .1f, .36f, 1.1f);
        }
        void CloseFocus() { if (focusView) focusView.SetActive(false); if (focusCamera) focusCamera.enabled = false; if (focusModel) { focusModel.SetActive(false); Destroy(focusModel); focusModel = null; } }
        void DisposeFocusView() { CloseFocus(); if (focusCameraObject) Destroy(focusCameraObject); if (focusTexture) { focusTexture.Release(); Destroy(focusTexture); } }
    }
}
