using System;
using System.Collections.Generic;
using SmartGarden.Data;
using SmartGarden.Util;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public static class MeshUtil
    {
        public static void Polygon(VertexHelper vh, IList<Vector2> points, Color color)
        {
            int start = vh.currentVertCount; var center = Vector2.zero;
            foreach (var point in points) center += point;
            center /= points.Count; vh.AddVert(center, color, Vector2.zero);
            foreach (var point in points) vh.AddVert(point, color, Vector2.zero);
            for (int i = 0; i < points.Count; i++) vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % points.Count);
        }
        public static void Ellipse(VertexHelper vh, Vector2 center, Vector2 radius, Color color)
        {
            var points = new List<Vector2>();
            for (int i = 0; i < 36; i++) { float a = i * Mathf.PI * 2 / 36; points.Add(center + new Vector2(Mathf.Cos(a) * radius.x, Mathf.Sin(a) * radius.y)); }
            Polygon(vh, points, color);
        }
        public static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
        {
            var n = new Vector2(-(b - a).y, (b - a).x).normalized * width / 2;
            Polygon(vh, new[] { a + n, b + n, b - n, a - n }, color);
        }
        public static void Leaf(VertexHelper vh, Vector2 a, Vector2 b, float width, Color color)
        {
            var n = new Vector2(-(b - a).y, (b - a).x).normalized * width;
            var mid = (a + b) / 2;
            Polygon(vh, new[] { a, mid + n * .8f, b, mid - n * .8f }, color);
        }
    }
}
