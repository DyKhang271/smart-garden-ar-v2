using System;
using System.Collections.Generic;
using SmartGarden.Data;
using SmartGarden.Util;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public sealed class GardenGraphic : MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear(); var r = rectTransform.rect;
            Vector2 P(float x, float y) => new Vector2(r.xMin + x * r.width, r.yMax - y * r.height);
            // Original vector garden illustration: beds, stepping stones, hedges. No external image assets.
            var bg = Palette.Hex("E6EDDA"); MeshUtil.Polygon(vh, new[] { P(0, 0), P(1, 0), P(1, 1), P(0, 1) }, bg);
            MeshUtil.Polygon(vh, new[] { P(.44f, 0), P(.56f, 0), P(.56f, 1), P(.44f, 1) }, Palette.Hex("F8F3E7"));
            for (int i = 0; i < 7; i++)
            {
                float y = .05f + i * .15f;
                MeshUtil.Ellipse(vh, P(.5f, y), new Vector2(r.width * .038f, r.height * .033f), Palette.Hex("D2CFBB"));
            }
            foreach (float x in new[] { .08f, .59f })
            {
                MeshUtil.Polygon(vh, new[] { P(x, .10f), P(x + .33f, .10f), P(x + .33f, .83f), P(x, .83f) }, Palette.Hex("CBD8B7"));
                for (int i = 0; i < 8; i++) MeshUtil.Line(vh, P(x + .025f, .14f + i * .09f), P(x + .305f, .14f + i * .09f), 3, Palette.Hex("BACDA5"));
            }
            for (int i = 0; i < 12; i++)
            {
                var c = P(.03f + i * .086f, .94f); MeshUtil.Ellipse(vh, c, new Vector2(24, 20), Palette.Hex("B8CAA0"));
                MeshUtil.Leaf(vh, c, c + new Vector2(18, 28), 12, Palette.Hex("90AC79"));
            }
        }
    }
}
