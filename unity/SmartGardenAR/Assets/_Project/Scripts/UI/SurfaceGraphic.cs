using SmartGarden.Util;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    public enum SurfaceFinish { Solid, Glass, RaisedGlass, Primary, Atmosphere, PlantDisplay, LiquidGlass, LiquidSelection }

    [RequireComponent(typeof(CanvasRenderer))]
    public class SurfaceGraphic : MaskableGraphic
    {
        public float radius = 28;
        SurfaceFinish finish;
        bool liquidControl;
        internal bool IsLiquid => liquidControl || finish == SurfaceFinish.LiquidGlass || finish == SurfaceFinish.LiquidSelection;

        internal void UseLiquidControl()
        {
            if (liquidControl) return;
            liquidControl = true;
            SetVerticesDirty();
        }

        public void SetFinish(SurfaceFinish value, float cornerRadius)
        {
            if (finish == value && Mathf.Approximately(radius, cornerRadius)) return;
            finish = value;
            radius = cornerRadius;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect rect = rectTransform.rect;
            if (rect.width <= 0 || rect.height <= 0 || color.a <= 0 && !raycastTarget) return;
            if (finish == SurfaceFinish.Atmosphere)
            {
                DrawAtmosphere(vh, rect, color);
                return;
            }

            float edgeWidth = (finish == SurfaceFinish.Solid && !IsLiquid) || color.a <= 0 ? 0 : Mathf.Min(IsLiquid ? 5 : 3, Mathf.Min(rect.width, rect.height) / 4);
            int count = radius > 0 ? 36 : 4;
            vh.AddVert(rect.center, Tint(rect.center, rect), Vector2.zero);
            for (int i = 0; i < count; i++)
            {
                var point = OutlinePoint(rect, radius, i, count);
                if (edgeWidth > 0)
                {
                    var inset = Rect.MinMaxRect(rect.xMin + edgeWidth, rect.yMin + edgeWidth,
                        rect.xMax - edgeWidth, rect.yMax - edgeWidth);
                    var inner = OutlinePoint(inset, Mathf.Max(0, radius - edgeWidth), i, count);
                    vh.AddVert(inner, Tint(inner, rect), Vector2.zero);
                }
                Color edge = Tint(point, rect);
                if (edgeWidth > 0)
                {
                    float height = Mathf.InverseLerp(rect.yMin, rect.yMax, point.y);
                    float strength = Mathf.Lerp(.14f, .43f, height);
                    edge = Color.Lerp(edge, finish == SurfaceFinish.Primary ? Color.white : Palette.GlassEdge, strength);
                    if (IsLiquid)
                    {
                        float across = Mathf.InverseLerp(rect.xMin, rect.xMax, point.x);
                        float glint = SoftLight(across, height, .22f, 1, .52f, .23f);
                        float reflected = SoftLight(across, height, .85f, 0, .36f, .22f);
                        edge = Color.Lerp(edge, Color.white, .42f * glint + .18f * reflected);
                    }
                    edge.a = Mathf.Max(color.a, .72f);
                }
                vh.AddVert(point, edge, Vector2.zero);
            }
            int stride = edgeWidth > 0 ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                int current = 1 + i * stride;
                int next = 1 + (i + 1) % count * stride;
                vh.AddTriangle(0, current, next);
                if (stride == 1) continue;
                vh.AddTriangle(current, current + 1, next);
                vh.AddTriangle(current + 1, next + 1, next);
            }
        }

        Color Tint(Vector2 position, Rect rect)
        {
            if (finish == SurfaceFinish.Solid && !IsLiquid) return color;
            float y = Mathf.InverseLerp(rect.yMin, rect.yMax, position.y);
            float x = Mathf.InverseLerp(rect.xMin, rect.xMax, position.x);
            bool filledAction = finish == SurfaceFinish.Primary || finish == SurfaceFinish.LiquidSelection || color == Palette.Danger;
            Color baseShade = Palette.IsLight && filledAction ? Palette.Ink : Palette.Paper;
            Color low = Color.Lerp(color, baseShade, filledAction ? .10f : .26f);
            Color high = Color.Lerp(color, finish == SurfaceFinish.Primary ? Palette.Green : Palette.GlassHighlight,
                finish == SurfaceFinish.Primary ? .14f : .10f);
            if (finish == SurfaceFinish.RaisedGlass) high = Color.Lerp(color, Palette.GlassHighlight, .18f);
            if (finish == SurfaceFinish.PlantDisplay) high = Color.Lerp(color, Palette.GlassHighlight, .30f);
            Color tint = Color.Lerp(low, high, Mathf.Clamp01(y * .82f + x * .18f));
            if (IsLiquid)
            {
                float highlight = SoftLight(x, y, .19f, 1, .70f, .31f);
                float bounce = SoftLight(x, y, .93f, .04f, .55f, .46f);
                float sheen = filledAction ? (Palette.IsLight ? .17f : .25f) : .16f;
                tint = Color.Lerp(tint, Color.white, highlight * sheen);
                tint = Color.Lerp(tint, Palette.GlassHighlight, bounce * .13f);
            }
            tint.a = finish == SurfaceFinish.LiquidGlass ? color.a * .92f : color.a;
            return tint;
        }

        static Vector2 OutlinePoint(Rect rect, float radius, int index, int count)
        {
            int corner = count == 4 ? index : index / 9;
            float rad = Mathf.Min(radius, Mathf.Min(rect.width, rect.height) / 2);
            float x = corner == 0 || corner == 3 ? rect.xMax - rad : rect.xMin + rad;
            float y = corner < 2 ? rect.yMax - rad : rect.yMin + rad;
            if (count == 4) return new Vector2(x, y);
            float angle = (corner * 90 + (index % 9) * 90f / 8) * Mathf.Deg2Rad;
            return new Vector2(x + Mathf.Cos(angle) * rad, y + Mathf.Sin(angle) * rad);
        }

        static void DrawAtmosphere(VertexHelper vh, Rect rect, Color shade)
        {
            const int columns = 18, rows = 26;
            Color jade = Palette.AtmosphereJade, sage = Palette.AtmosphereSage, teal = Palette.AtmosphereTeal;
            for (int row = 0; row <= rows; row++)
            for (int column = 0; column <= columns; column++)
            {
                float x = (float)column / columns, y = (float)row / rows;
                float limeGlow = SoftLight(x, y, .92f, .94f, .47f, .30f);
                float jadeGlow = SoftLight(x, y, .83f, .69f, .63f, .62f);
                float tealGlow = SoftLight(x, y, -.12f, .40f, .64f, .43f);
                Color light = Color.Lerp(shade, jade, .24f * y + .68f * jadeGlow);
                light = Color.Lerp(light, sage, .63f * limeGlow);
                light = Color.Lerp(light, teal, .29f * tealGlow);
                vh.AddVert(new Vector2(rect.xMin + rect.width * x, rect.yMin + rect.height * y), light, Vector2.zero);
                if (row == 0 || column == 0) continue;
                int topRight = row * (columns + 1) + column, bottomRight = topRight - columns - 1;
                vh.AddTriangle(bottomRight - 1, bottomRight, topRight - 1);
                vh.AddTriangle(bottomRight, topRight, topRight - 1);
            }
        }

        static float SoftLight(float x, float y, float centerX, float centerY, float width, float height)
        {
            float dx = (x - centerX) / width, dy = (y - centerY) / height;
            return Mathf.Exp(-2 * (dx * dx + dy * dy));
        }
    }
}
