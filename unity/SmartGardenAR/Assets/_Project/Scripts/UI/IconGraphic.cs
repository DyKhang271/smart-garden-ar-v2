using System;
using System.Collections.Generic;
using SmartGarden.Data;
using SmartGarden.Util;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed class IconGraphic : MaskableGraphic
    {
        public IconKind kind;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r = rectTransform.rect; float s = Mathf.Min(r.width, r.height) / 100;
            var center = r.center;
            Vector2 P(float x, float y) => center + new Vector2(x, y) * s;
            void L(float x, float y, float xx, float yy) => MeshUtil.Line(vh, P(x, y), P(xx, yy), 5 * s, color);
            if (kind == IconKind.Leaf || kind == IconKind.Garden)
            {
                L(0, -39, 0, 24);
                MeshUtil.Leaf(vh, P(0, 0), P(-34, 29), 18 * s, color);
                MeshUtil.Leaf(vh, P(0, 11), P(34, 42), 17 * s, color);
                if (kind == IconKind.Garden) { L(-32, -37, 32, -37); L(-24, -45, 24, -45); }
            }
            else if (kind == IconKind.Drop)
            {
                var points = new List<Vector2> { P(0, 43) };
                for (int i = 0; i <= 30; i++) { float a = (150 + i * 240f / 30) * Mathf.Deg2Rad; points.Add(P(Mathf.Cos(a) * 30, Mathf.Sin(a) * 30 - 8)); }
                MeshUtil.Polygon(vh, points, color);
            }
            else if (kind == IconKind.Sun)
            {
                MeshUtil.Ellipse(vh, center, Vector2.one * 20 * s, color);
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4; MeshUtil.Line(vh, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 29 * s, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 42 * s, 5 * s, color); }
            }
            else if (kind == IconKind.Thermometer)
            { L(0, -19, 0, 38); MeshUtil.Ellipse(vh, P(0, -25), Vector2.one * 17 * s, color); L(13, 18, 27, 18); L(13, 33, 27, 33); }
            else if (kind == IconKind.Air)
            { L(-38, 20, 33, 20); L(-26, 0, 40, 0); L(-37, -20, 20, -20); }
            else if (kind == IconKind.Chart)
            { L(-35, -38, -35, 36); L(-35, -38, 38, -38); L(-24, -18, -5, 3); L(-5, 3, 14, -5); L(14, -5, 36, 25); }
            else if (kind == IconKind.AR)
            { L(-34, -15, -34, 33); L(-34, 33, -10, 33); L(10, 33, 34, 33); L(34, 33, 34, 9); L(34, -10, 34, -33); L(34, -33, 10, -33); L(-10, -33, -34, -33); MeshUtil.Ellipse(vh, center, Vector2.one * 12 * s, color); }
            else
            { for (int i = 0; i < 3; i++) { float y = 26 - i * 26; L(-37, y, 37, y); MeshUtil.Ellipse(vh, P(i == 1 ? 14 : -14, y), Vector2.one * 10 * s, color); } }
        }
    }
}
