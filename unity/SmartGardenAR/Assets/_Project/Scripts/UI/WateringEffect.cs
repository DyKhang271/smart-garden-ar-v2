using SmartGarden.Util;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    // A per-plant UI overlay, so a shared static V3 render never waters the other plant.
    public sealed class WateringEffect : MaskableGraphic
    {
        bool watering;
        public bool IsWatering => watering;
        public void SetWatering(bool active) { if (watering == active) return; watering = active; SetVerticesDirty(); }
        void Update() { if (watering) SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); if (!watering) return;
            var r = rectTransform.rect;
            Vector2 P(float x, float y) => new Vector2(r.xMin + x * r.width, r.yMin + y * r.height);
            float now = Time.realtimeSinceStartup;
            Color water = Palette.Hex("368CA6");
            for (int i = 0; i < 15; i++)
            {
                float t = Mathf.Repeat(now * .85f + i / 15f, 1);
                var a = P(.30f, .36f); var b = P(.42f, .39f); var c = P(.50f, .23f);
                var point = (1 - t) * (1 - t) * a + 2 * (1 - t) * t * b + t * t * c;
                MeshUtil.Ellipse(vh, point, new Vector2(2.6f, 4.4f) * (r.height / 430), water);
            }
            var center = P(.50f, .23f);
            for (int ring = 0; ring < 3; ring++)
            {
                float phase = Mathf.Repeat(now * 1.1f + ring / 3f, 1);
                var tint = new Color(water.r, water.g, water.b, (1 - phase) * .65f);
                for (int i = 0; i < 36; i++)
                {
                    float a = i * Mathf.PI * 2 / 36, b = (i + 1) * Mathf.PI * 2 / 36;
                    var radius = new Vector2(r.width * .07f, r.height * .018f) * phase;
                    MeshUtil.Line(vh, center + new Vector2(Mathf.Cos(a) * radius.x, Mathf.Sin(a) * radius.y), center + new Vector2(Mathf.Cos(b) * radius.x, Mathf.Sin(b) * radius.y), 1.8f, tint);
                }
            }
        }
    }
}
