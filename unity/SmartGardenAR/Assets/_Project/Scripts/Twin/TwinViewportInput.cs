using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace SmartGarden.Twin
{
    public sealed class TwinViewportInput : MonoBehaviour, IDragHandler, IScrollHandler
    {
        public TwinStage Stage;
        float previousDistance;
        public void OnDrag(PointerEventData e) { if (previousDistance <= 0) Stage.Rotate(-e.delta.x * .25f); }
        public void OnScroll(PointerEventData e) => Stage.Zoom(e.scrollDelta.y * .04f);
        void Update()
        {
            var touch = Touchscreen.current;
            if (touch == null || !touch.touches[0].press.isPressed || !touch.touches[1].press.isPressed) { previousDistance = 0; return; }
            var a = touch.touches[0].position.ReadValue(); var b = touch.touches[1].position.ReadValue();
            var rt = (RectTransform)transform;
            if (!RectTransformUtility.RectangleContainsScreenPoint(rt, a) || !RectTransformUtility.RectangleContainsScreenPoint(rt, b)) { previousDistance = 0; return; }
            float distance = Vector2.Distance(a, b);
            if (previousDistance > 0) Stage.Zoom((distance - previousDistance) * .001f);
            previousDistance = distance;
        }
    }
}
