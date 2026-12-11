using SmartGarden.Util;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    internal static class LiquidControls
    {
        const float TrackHeight = 22;
        const float ThumbSize = 64;

        internal static void Style(Selectable control)
        {
            if (control.targetGraphic is SurfaceGraphic surface) surface.UseLiquidControl();

            var colors = control.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Palette.IsLight ? new Color(.94f, .98f, .96f) : new Color(.94f, 1, .96f);
            colors.pressedColor = Palette.IsLight ? new Color(.82f, .91f, .86f) : new Color(.72f, .85f, .78f);
            colors.selectedColor = colors.highlightedColor;
            colors.disabledColor = Palette.IsLight ? new Color(.84f, .89f, .86f) : new Color(.66f, .73f, .70f);
            colors.fadeDuration = .12f;
            control.colors = colors;
        }

        internal static void Slider(Slider slider, SurfaceGraphic track, SurfaceGraphic thumb, Color groove, Color accent)
        {
            var hit = slider.GetComponent<Image>() ?? slider.gameObject.AddComponent<Image>();
            hit.color = Color.clear;
            hit.raycastTarget = true;

            CenterSpan(track.rectTransform, ThumbSize - TrackHeight);
            track.color = groove;
            track.SetFinish(SurfaceFinish.LiquidGlass, TrackHeight / 2);
            track.raycastTarget = false;

            var travel = (RectTransform)thumb.transform.parent;
            CenterSpan(travel, ThumbSize);
            thumb.rectTransform.pivot = new Vector2(.5f, .5f);
            thumb.rectTransform.anchoredPosition = Vector2.zero;
            thumb.rectTransform.sizeDelta = new Vector2(ThumbSize, ThumbSize - TrackHeight);
            // Slider drives both anchor components on the thumb to its value and the
            // center band spans the full height in the cross axis.
            thumb.color = accent;
            thumb.SetFinish(SurfaceFinish.Primary, ThumbSize / 2);
            thumb.raycastTarget = true;

            var fillObject = new GameObject("Liquid slider fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(SurfaceGraphic));
            fillObject.layer = slider.gameObject.layer;
            fillObject.transform.SetParent(travel, false);
            fillObject.transform.SetAsFirstSibling();
            var fill = fillObject.GetComponent<SurfaceGraphic>();
            fill.rectTransform.sizeDelta = new Vector2(TrackHeight, 0);
            fill.color = accent;
            fill.SetFinish(SurfaceFinish.Primary, TrackHeight / 2);
            fill.UseLiquidControl();
            fill.raycastTarget = false;

            slider.fillRect = fill.rectTransform;
            slider.handleRect = thumb.rectTransform;
            slider.targetGraphic = thumb;
            Style(slider);
        }

        static void CenterSpan(RectTransform rect, float totalInset)
        {
            rect.anchorMin = new Vector2(0, .5f);
            rect.anchorMax = new Vector2(1, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(-totalInset, TrackHeight);
        }
    }
}
