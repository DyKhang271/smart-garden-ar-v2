using System;
using System.Collections.Generic;
using SmartGarden.Data;
using SmartGarden.Util;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed class SparklineGraphic : MaskableGraphic
    {
        public List<float?> values = new List<float?>();
        public void Set(IEnumerable<float?> samples) { values = new List<float?>(samples); SetVerticesDirty(); }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r = rectTransform.rect;
            if (values.Count < 2) return;
            float min = float.MaxValue, max = float.MinValue;
            foreach (var v in values) if (v.HasValue) { min = Mathf.Min(min, v.Value); max = Mathf.Max(max, v.Value); }
            if (min == float.MaxValue) return;
            float padding = Math.Max(1, (max - min) * .15f); min -= padding; max += padding;
            Vector2 P(int i, float y) => new Vector2(r.xMin + r.width * i / (values.Count - 1), r.yMin + r.height * (y - min) / (max - min));
            for (int i = 1; i < values.Count; i++) if (values[i - 1].HasValue && values[i].HasValue) MeshUtil.Line(vh, P(i - 1, values[i - 1].Value), P(i, values[i].Value), 5, color);
        }
    }
}
