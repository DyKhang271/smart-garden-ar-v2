using System;
using System.Collections.Generic;
using SmartGarden.Data;
using SmartGarden.Util;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public class SurfaceGraphic : MaskableGraphic
    {
        public float radius = 28;
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r = rectTransform.rect; float rad = Mathf.Min(radius, Mathf.Min(r.width, r.height) / 2);
            var points = new List<Vector2>();
            for (int corner = 0; corner < 4; corner++)
            {
                var center = new Vector2(corner == 0 || corner == 3 ? r.xMax - rad : r.xMin + rad, corner < 2 ? r.yMax - rad : r.yMin + rad);
                for (int i = 0; i <= 8; i++)
                {
                    float a = (corner * 90 + i * 90f / 8) * Mathf.Deg2Rad;
                    points.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad);
                }
            }
            MeshUtil.Polygon(vh, points, color);
        }
    }
}
