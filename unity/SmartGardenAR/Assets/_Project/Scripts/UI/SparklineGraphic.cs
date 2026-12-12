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
        float minimum, maximum;

        // Keep the two partial quarters at the edges of a rolling 24-hour window.
        public static Reading[] DaySlots(IReadOnlyList<Reading> rows, DateTimeOffset end)
        {
            if (rows == null || rows.Count == 0) return Array.Empty<Reading>();
            const long quarter = 15 * TimeSpan.TicksPerMinute;
            var slots = new Reading[24 * 4 + 1];
            long first = end.UtcTicks / quarter - (slots.Length - 1);
            foreach (var row in rows)
            {
                if (row == null || row.Time > end) continue;
                long index = row.Time.UtcTicks / quarter - first;
                if (index >= 0 && index < slots.Length) slots[index] = row;
            }
            return slots;
        }

        public string Set(IEnumerable<float?> samples, string unit)
        {
            values.Clear();
            minimum = float.MaxValue;
            maximum = float.MinValue;
            foreach (var sample in samples)
            {
                if (sample is float n && float.IsFinite(n))
                {
                    minimum = Mathf.Min(minimum, n);
                    maximum = Mathf.Max(maximum, n);
                    values.Add(n);
                }
                else values.Add(null);
            }
            SetVerticesDirty();
            if (minimum > maximum) return "—";
            string low = TimeFmt.Metric(minimum, ""), high = TimeFmt.Metric(maximum, "");
            return (low == high ? low : low + "–" + high) + unit;
        }
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r = rectTransform.rect;
            if (values.Count == 0 || minimum > maximum) return;
            float min = minimum, max = maximum;
            float padding = Math.Max(1, (max - min) * .15f); min -= padding; max += padding;
            Vector2 P(int i, float y) => new Vector2(values.Count == 1 ? r.center.x : r.xMin + r.width * i / (values.Count - 1), r.yMin + r.height * (y - min) / (max - min));
            for (int i = 0; i < values.Count; i++)
            {
                if (values[i] is not float value) continue;
                if (i > 0 && values[i - 1] is float previous) MeshUtil.Line(vh, P(i - 1, previous), P(i, value), 5, color);
                else if (i + 1 == values.Count || !values[i + 1].HasValue) MeshUtil.Ellipse(vh, P(i, value), Vector2.one * 6, color);
            }
        }
    }
}
