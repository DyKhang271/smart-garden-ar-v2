using UnityEngine;
using UnityEngine.EventSystems;

namespace SmartGarden.UI
{
    public sealed class ArTwinDragHandle : MonoBehaviour, IBeginDragHandler, IDragHandler
    {
        CanvasGroup group;
        public Quaternion Rotation { get; private set; } = Quaternion.identity;
        public Vector3 CenterInMeters { get; private set; }
        public Vector3 FootInMeters { get; private set; }
        public Vector3 BaseModelScale { get; private set; }

        public void Bind(Transform model, CanvasGroup trackingGroup)
        {
            group = trackingGroup; BaseModelScale = model.localScale;
            CenterInMeters = ArTwinPresentation.CenterInMeters(model);
            FootInMeters = ArTwinPresentation.FootInMeters(model);
            Rotation = Quaternion.identity;
        }
        public void OnBeginDrag(PointerEventData eventData) { }
        public void OnDrag(PointerEventData eventData)
        {
            if (!group || !group.interactable || !group.blocksRaycasts || !gameObject.activeInHierarchy) return;
            // Accumulate rotations in the panel's view plane. Horizontal and
            // vertical swipes can turn the model freely, including upside down.
            var delta = eventData.delta;
            if (delta.sqrMagnitude > 0)
                Rotation = Quaternion.Normalize(Quaternion.AngleAxis(delta.magnitude * .9f,
                    new Vector3(-delta.y, delta.x, 0).normalized) * Rotation);
        }
    }
}
