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
        public void SetKind(IconKind value)
        {
            if (kind == value) return;
            kind = value;
            SetVerticesDirty();
        }

        internal static IconGraphic PlaceIn(Transform parent, string name, IconKind kind, Color tint)
        {
            var node = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(IconGraphic));
            node.layer = parent.gameObject.layer;
            node.transform.SetParent(parent, false);
            var rect = (RectTransform)node.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = Vector2.zero;
            var icon = node.GetComponent<IconGraphic>();
            icon.kind = kind;
            icon.color = tint;
            icon.raycastTarget = false;
            return icon;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r = rectTransform.rect; float s = Mathf.Min(r.width, r.height) / 100;
            var center = r.center;
            Vector2 P(float x, float y) => center + new Vector2(x, y) * s;
            void L(float x, float y, float xx, float yy) => MeshUtil.Line(vh, P(x, y), P(xx, yy), 5 * s, color);
            void Stroke(Vector2 a, Vector2 b) => MeshUtil.Line(vh, P(a.x, a.y), P(b.x, b.y), 7 * s, color);
            void Path(params Vector2[] points)
            {
                for (int i = 1; i < points.Length; i++) Stroke(points[i - 1], points[i]);
            }
            void Arc(Vector2 origin, float radius)
            {
                Vector2 Point(int step) => origin + new Vector2(Mathf.Cos(step * Mathf.PI / 12), Mathf.Sin(step * Mathf.PI / 12)) * radius;
                for (int i = 0; i < 24; i++) Stroke(Point(i), Point(i + 1));
            }
            void Curve(Vector2 start, Vector2 c1, Vector2 c2, Vector2 end)
            {
                var previous = start;
                for (int step = 1; step <= 10; step++)
                {
                    float t = step / 10f, inverse = 1 - t;
                    var point = start * (inverse * inverse * inverse) + 3 * c1 * (inverse * inverse * t)
                        + 3 * c2 * (inverse * t * t) + end * (t * t * t);
                    Stroke(previous, point);
                    previous = point;
                }
            }
            if (kind == IconKind.Refresh)
            {
                Vector2 Point(int step)
                {
                    float angle = (42 + step * 22) * Mathf.Deg2Rad;
                    return new Vector2(Mathf.Cos(angle) * 31, Mathf.Sin(angle) * 31);
                }
                for (int i = 0; i < 13; i++) Stroke(Point(i), Point(i + 1));
                Path(new(28, 41), Point(0), new(9, 20));
            }
            else if (kind == IconKind.Leaf)
            {
                L(0, -39, 0, 24);
                MeshUtil.Leaf(vh, P(0, 0), P(-34, 29), 18 * s, color);
                MeshUtil.Leaf(vh, P(0, 11), P(34, 42), 17 * s, color);
            }
            else if (kind == IconKind.Garden)
            {
                Path(new(-35, -9), new(35, -9));
                Path(new(-26, -9), new(-18, -39), new(18, -39), new(26, -9));
                Path(new(0, -9), new(0, 10));
                Curve(new(0, 10), new(-19, 9), new(-33, 17), new(-34, 34));
                Curve(new(-34, 34), new(-15, 34), new(0, 29), new(0, 10));
                Curve(new(0, 10), new(1, 29), new(15, 42), new(34, 42));
                Curve(new(34, 42), new(34, 22), new(22, 10), new(0, 10));
            }
            else if (kind == IconKind.Plant)
            {
                Curve(new(-23, -21), new(-52, 6), new(-17, 39), new(38, 39));
                Curve(new(38, 39), new(36, -9), new(10, -42), new(-23, -21));
                Curve(new(-35, -38), new(-21, -18), new(1, 2), new(19, 17));
            }
            else if (kind == IconKind.Drop)
            {
                var points = new List<Vector2> { P(0, 43) };
                for (int i = 0; i <= 30; i++) { float a = (150 + i * 240f / 30) * Mathf.Deg2Rad; points.Add(P(Mathf.Cos(a) * 30, Mathf.Sin(a) * 30 - 8)); }
                MeshUtil.Polygon(vh, points, color);
            }
            else if (kind == IconKind.Sun)
            {
                Arc(Vector2.zero, 18);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4;
                    var ray = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Stroke(ray * 29, ray * 42);
                }
            }
            else if (kind == IconKind.Thermometer)
            { L(0, -19, 0, 38); MeshUtil.Ellipse(vh, P(0, -25), Vector2.one * 17 * s, color); L(13, 18, 27, 18); L(13, 33, 27, 33); }
            else if (kind == IconKind.Air)
            { L(-38, 20, 33, 20); L(-26, 0, 40, 0); L(-37, -20, 20, -20); }
            else if (kind == IconKind.Chart)
            { L(-35, -38, -35, 36); L(-35, -38, 38, -38); L(-24, -18, -5, 3); L(-5, 3, 14, -5); L(14, -5, 36, 25); }
            else if (kind == IconKind.AR)
            {
                Path(new(-43, 21), new(-43, 38), new(-26, 38));
                Path(new(26, 38), new(43, 38), new(43, 21));
                Path(new(43, -21), new(43, -38), new(26, -38));
                Path(new(-26, -38), new(-43, -38), new(-43, -21));
                Path(new(-29, -20), new(-29, 15), new(-15, 15), new(-9, 24), new(9, 24),
                    new(15, 15), new(29, 15), new(29, -20), new(-29, -20));
                Arc(new(0, -2), 10);
            }
            else if (kind == IconKind.Settings)
            {
                Arc(Vector2.zero, 13);
                Vector2 ToothPoint(int i)
                {
                    float angle = (i + .5f) * Mathf.PI / 16;
                    float radius = i % 4 is 1 or 2 ? 42 : 32;
                    return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                }
                for (int i = 0; i < 32; i++) Stroke(ToothPoint(i), ToothPoint(i + 1));
            }
            else if (kind == IconKind.Back)
            {
                Path(new(-6, 24), new(-30, 0), new(-6, -24));
                Path(new(-30, 0), new(32, 0));
            }
            else if (kind == IconKind.ChevronDown)
                Path(new(-27, 15), new(0, -13), new(27, 15));
            else if (kind == IconKind.ChevronUp)
                Path(new(-27, -15), new(0, 13), new(27, -15));
            else if (kind == IconKind.Check)
                Path(new(-31, -1), new(-9, -23), new(34, 21));
            else if (kind == IconKind.Moon)
            {
                Curve(new(3, 38), new(-44, 34), new(-52, -25), new(-12, -38));
                Curve(new(-12, -38), new(10, -45), new(33, -30), new(39, -10));
                Curve(new(39, -10), new(7, -23), new(-16, 11), new(3, 38));
            }
        }
    }
}
