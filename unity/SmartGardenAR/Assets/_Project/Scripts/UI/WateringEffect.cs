using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    // Fallback for plants whose card has no running 3D portrait.
    public sealed class WateringEffect : MaskableGraphic
    {
        const int Sides = 16;
        static readonly Color Water = new Color(.50f, .82f, .94f);
        static readonly Vector2[] Circle = BuildCircle();
        bool watering, modelWatering;
        float started;
        public bool IsWatering => watering;
        bool DrawWater => watering && !modelWatering;

        public void SetWatering(bool active)
        {
            if (watering == active) return;
            watering = active;
            if (active) started = Time.unscaledTime;
            SetVerticesDirty();
        }

        internal void SetModelWatering(bool active)
        {
            if (modelWatering == active) return;
            modelWatering = active;
            SetVerticesDirty();
        }

        void Update() { if (DrawWater) SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (!DrawWater) return;
            var bounds = rectTransform.rect;
            float unit = Mathf.Min(bounds.width, bounds.height);
            if (unit < 1) return;
            var soil = new Vector2(bounds.center.x, bounds.yMin + bounds.height * .25f);
            float age = Time.unscaledTime - started;
            var outlet = soil + unit * new Vector2(.26f, .48f);
            var bend = outlet + unit * new Vector2(.12f, .035f);
            var tip = outlet + Vector2.up * (.02f * unit);
            var hoseColor = new Color(.28f, .59f, .60f);
            AddTube(mesh, bend - unit * new Vector2(-.025f, .17f), bend, .035f * unit, hoseColor);
            AddTube(mesh, bend, tip, .035f * unit, hoseColor);
            AddTube(mesh, tip, outlet, .051f * unit, new Color(.70f, .91f, .88f));
            for (int i = 0; i < 2; i++)
            {
                float local = age - .45f - i * .42f;
                if (local <= 0) continue;
                float phase = Mathf.Repeat(local, .84f) / .84f;
                float radius = unit * Mathf.Lerp(.012f, .096f, phase);
                AddEllipse(mesh, soil + Vector2.right * (i * unit * .028f),
                    new Vector2(radius, radius * .35f), new Vector2(.85f, .76f),
                    0, .54f * Mathf.Sin(phase * Mathf.PI));
            }
            for (int i = 0; i < 7; i++)
            {
                float phase = Mathf.Repeat(age / .69f + i * .147f, 1);
                float drift = Mathf.Sin(i * 2.17f) * .038f;
                var point = Vector2.Lerp(outlet, soil + Vector2.right * (unit * drift), phase * phase);
                float strength = .84f * Mathf.Sin(phase * Mathf.PI);
                AddEllipse(mesh, point, unit * new Vector2(.009f, .017f), new Vector2(.56f, .64f), strength, strength * .62f);
            }
        }

        static void AddTube(VertexHelper mesh, Vector2 start, Vector2 end, float width, Color color)
        {
            var side = Vector2.Perpendicular(end - start).normalized * (width / 2);
            int first = mesh.currentVertCount;
            mesh.AddVert(start - side, color, Vector2.zero);
            mesh.AddVert(start + side, color, Vector2.zero);
            mesh.AddVert(end + side, color, Vector2.zero);
            mesh.AddVert(end - side, color, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first, first + 2, first + 3);
        }

        static void AddEllipse(VertexHelper mesh, Vector2 center, Vector2 radius, Vector2 innerScale,
            float centerAlpha, float innerAlpha)
        {
            int first = mesh.currentVertCount;
            mesh.AddVert(center, new Color(.87f, .98f, 1, centerAlpha), Vector2.zero);
            var innerColor = new Color(Water.r, Water.g, Water.b, innerAlpha);
            var outerColor = new Color(Water.r, Water.g, Water.b, 0);
            for (int i = 0; i < Sides; i++)
            {
                var offset = Vector2.Scale(Circle[i], radius);
                mesh.AddVert(center + Vector2.Scale(offset, innerScale), innerColor, Vector2.zero);
                mesh.AddVert(center + offset, outerColor, Vector2.zero);
                int inner = first + 1 + 2 * i;
                int next = first + 1 + 2 * ((i + 1) % Sides);
                mesh.AddTriangle(first, inner, next);
                mesh.AddTriangle(inner, inner + 1, next);
                mesh.AddTriangle(inner + 1, next + 1, next);
            }
        }

        static Vector2[] BuildCircle()
        {
            var result = new Vector2[Sides];
            for (int i = 0; i < result.Length; i++)
            {
                float angle = i * (2 * Mathf.PI / Sides);
                result[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return result;
        }
    }
}
