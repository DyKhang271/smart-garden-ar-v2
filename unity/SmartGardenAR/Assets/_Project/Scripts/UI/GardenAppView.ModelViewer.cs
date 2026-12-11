using SmartGarden.Twin;
using SmartGarden.Util;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed partial class GardenAppView
    {
        TwinStage portraitStage;
        GameObject modelViewer;
        RawImage modelViewerImage;
        TwinViewportInput modelViewerInput;

        void BuildModelViewer(RectTransform safe, RectTransform hero)
        {
            var entry = Button(hero, "OpenModelViewer", "", 24, 8, 936, 492, Color.clear, Palette.Ink);
            entry.GetComponent<Button>().onClick.AddListener(OpenModelViewer);
            var chip = Box(entry, "ModelViewerChip", 718, 390, 202, 84, Palette.Raised, 40);
            chip.GetComponent<SurfaceGraphic>().raycastTarget = false;
            Label(chip, "ModelViewerChipText", "Xem 3D", 4, 0, 194, 84, 28, Palette.Ink, true, TextAlignmentOptions.Center);

            var overlay = Box(safe, "ModelViewer", 0, 0, 1080, 1920, Palette.Paper, 0);
            Stretch(overlay);
            modelViewer = overlay.gameObject;
            var back = Button(overlay, "ModelViewerBack", "", 0, 0, 144, 144, Palette.Raised, Palette.Ink);
            back.GetComponent<Button>().onClick.AddListener(CloseModelViewer);
            IconGraphic.PlaceIn(back, "ModelViewerBackIcon", IconKind.Back, Palette.Ink);
            Label(overlay, "ModelViewerTitle", "", 0, 0, 900, 120, 56, Palette.Ink, true, TextAlignmentOptions.MidlineLeft);

            var stage = Box(overlay, "ModelViewerStage", 0, 0, 984, 1200, Palette.Surface, 64);
            stage.GetComponent<SurfaceGraphic>().raycastTarget = false;
            var image = Node(stage, "ModelViewerImage", 0, 0, 768, 960);
            modelViewerImage = image.gameObject.AddComponent<RawImage>();
            modelViewerInput = image.gameObject.AddComponent<TwinViewportInput>();
            Label(stage, "ModelViewerFruitNotice", "", 0, 0, 984, 64, 30,
                Palette.Muted, false, TextAlignmentOptions.Center).gameObject.SetActive(false);
            var controls = Node(overlay, "ModelViewerControls", 0, 0, 1080, 282);
            Bottom(controls, 282);
            Label(controls, "ModelViewerHint", "Kéo để xoay · Chụm hoặc cuộn để zoom", 0, 0, 984, 64, 34,
                Palette.Muted, false, TextAlignmentOptions.Center);
            Button(controls, "ModelViewerZoomOut", "−", 0, 0, 144, 144, Palette.Raised, Palette.Ink, 48)
                .GetComponent<Button>().onClick.AddListener(() => portraitStage.Zoom(-.10f));
            Button(controls, "ModelViewerReset", "Đặt lại", 0, 0, 300, 144, Palette.Raised, Palette.Ink, 40)
                .GetComponent<Button>().onClick.AddListener(() => portraitStage.ResetInspection());
            Button(controls, "ModelViewerZoomIn", "+", 0, 0, 144, 144, Palette.Green, Palette.OnGreen, 48)
                .GetComponent<Button>().onClick.AddListener(() => portraitStage.Zoom(.10f));
            entry.gameObject.SetActive(false);
            overlay.gameObject.SetActive(false);
        }

        void StyleModelViewer()
        {
            Finish("ModelViewer", Palette.Paper, SurfaceFinish.Atmosphere, 0);
            Finish("ModelViewerStage", Palette.Surface, SurfaceFinish.LiquidGlass, 64).raycastTarget = false;
            Finish("ModelViewerChip", Palette.Raised, SurfaceFinish.LiquidGlass, 42).raycastTarget = false;
            Finish("ModelViewerZoomIn", Palette.Green, SurfaceFinish.Primary, 44);
        }

        internal void AttachPortraitStage(TwinStage stage)
        {
            portraitStage = stage;
            if (modelViewerInput) modelViewerInput.Stage = stage;
        }

        void OpenModelViewer()
        {
            var plant = store?.Plant(selected);
            if (!portraitStage || plant == null || !portraitStage.SelectedPortrait) return;
            portraitStage.SetInspection(true);
            Text("ModelViewerTitle", plant.Name);
            modelViewerImage.texture = portraitStage.SelectedPortrait;
            modelViewer.SetActive(true);
            modelViewer.transform.SetAsLastSibling();
        }

        void CloseModelViewer()
        {
            if (!modelViewer || !modelViewer.activeSelf) return;
            modelViewer.SetActive(false);
            modelViewerImage.texture = null;
            if (portraitStage) portraitStage.SetInspection(false);
        }

        void UpdateModelViewer()
        {
            if (!modelViewer || !modelViewer.activeSelf) return;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true || !portraitStage ||
                store?.Plant(selected) == null)
            {
                CloseModelViewer();
                return;
            }
            modelViewerImage.texture = portraitStage.SelectedPortrait;
            var fruit = portraitStage.Selected?.GetComponent<FruitPhotoAppearance>();
            int count = fruit?.Snapshot?.marks.Count ?? 0;
            bool previewOnly = fruit && fruit.RenderedCount < count;
            Set("ModelViewerFruitNotice", previewOnly);
            if (previewOnly) Text("ModelViewerFruitNotice", $"{count} quả trong ảnh · 3D hiển thị {fruit.RenderedCount}");
        }

        void LayoutModelViewer(float width, float inner)
        {
            float u = mobileUnit, hit = mobileTouchHeight;
            float top = hit + 16 * u, footer = hit + 46 * u;
            LayoutBackButton("ModelViewerBack", mobileGutter, 6 * u);
            var title = C<TMP_Text>("ModelViewerTitle");
            title.fontSize = MobileText(23);
            Place(title.rectTransform, mobileGutter + hit + 12 * u, 6 * u, inner - hit - 12 * u, hit);
            float imageHeight = Mathf.Max(1, mobileSize.y - top - footer);
            Place(C<RectTransform>("ModelViewerStage"), mobileGutter, top, inner, imageHeight);
            float portraitWidth = Mathf.Min(inner, imageHeight * .8f);
            float portraitHeight = portraitWidth / .8f;
            Place(modelViewerImage.rectTransform, (inner - portraitWidth) / 2, (imageHeight - portraitHeight) / 2, portraitWidth, portraitHeight);
            var fruitNote = C<TMP_Text>("ModelViewerFruitNotice");
            fruitNote.fontSize = MobileText(14);
            Place(fruitNote.rectTransform, 8 * u, 5 * u, inner - 16 * u, 24 * u);
            var hint = C<TMP_Text>("ModelViewerHint");
            hint.fontSize = MobileText(14);
            Bottom(C<RectTransform>("ModelViewerControls"), footer);
            Place(hint.rectTransform, mobileGutter, 7 * u, inner, 26 * u);
            float y = footer - hit - 7 * u;
            float rowWidth = 2 * hit + 124 * u;
            float x = (width - rowWidth) / 2;
            Place(C<RectTransform>("ModelViewerZoomOut"), x, y, hit, hit);
            Place(C<RectTransform>("ModelViewerReset"), x + hit + 8 * u, y, 108 * u, hit);
            Place(C<RectTransform>("ModelViewerZoomIn"), x + hit + 124 * u, y, hit, hit);
            C<TMP_Text>("ModelViewerZoomOutText").fontSize = MobileText(20);
            C<TMP_Text>("ModelViewerResetText").fontSize = MobileText(16);
            C<TMP_Text>("ModelViewerZoomInText").fontSize = MobileText(20);
            SizeButtonText("ModelViewerZoomOut"); SizeButtonText("ModelViewerReset"); SizeButtonText("ModelViewerZoomIn");
        }
    }
}
