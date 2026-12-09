using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SmartGarden.Twin
{
    public sealed class TwinViewportInput : MonoBehaviour, IDragHandler, IScrollHandler
    {
        public TwinStage Stage;
        Graphic surface;
        float previousDistance;
        void Awake() => surface = GetComponent<Graphic>();
        void OnDisable() => previousDistance = 0;
        public void OnDrag(PointerEventData e) { if (isActiveAndEnabled && Stage && previousDistance <= 0) Stage.Rotate(-e.delta.x * .25f); }
        public void OnScroll(PointerEventData e) { if (isActiveAndEnabled && Stage) Stage.Zoom(e.scrollDelta.y * .04f); }
        void Update()
        {
            if (!Stage) return;
            var touch = Touchscreen.current;
            if (touch == null || !touch.touches[0].press.isPressed || !touch.touches[1].press.isPressed) { previousDistance = 0; return; }
            var a = touch.touches[0].position.ReadValue(); var b = touch.touches[1].position.ReadValue();
            var rt = (RectTransform)transform;
            var canvas = surface ? surface.canvas : null;
            var camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            if (!RectTransformUtility.RectangleContainsScreenPoint(rt, a, camera) ||
                !RectTransformUtility.RectangleContainsScreenPoint(rt, b, camera)) { previousDistance = 0; return; }
            float distance = Vector2.Distance(a, b);
            if (previousDistance > 0) Stage.Zoom((distance - previousDistance) * .001f);
            previousDistance = distance;
        }
    }
}
