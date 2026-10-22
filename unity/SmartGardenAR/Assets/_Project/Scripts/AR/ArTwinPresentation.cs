using System;
using SmartGarden.Data;
using SmartGarden.Twin;
using UnityEngine;

namespace SmartGarden.UI
{
    public static class ArTwinPresentation
    {
        public const int Layer = 28;
        public const float Height = .16f;
        public const float MaxWidth = .12f;

        public static void Configure(GameObject twin)
        {
            foreach (var node in twin.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = Layer;
            // Fit the supplied V3 geometry in meters, rather than treating its
            // arbitrary source-unit scale as a physical height.
            var bounds = LocalBounds(twin.transform);
            float diameter = Mathf.Sqrt(bounds.size.x * bounds.size.x + bounds.size.z * bounds.size.z);
            float scale = Mathf.Min(Height / Mathf.Max(bounds.size.y, .001f), MaxWidth / Mathf.Max(diameter, .001f));
            twin.transform.localScale = Vector3.one * scale;
            var controller = twin.GetComponent<PlantTwinController>();
            controller.AutoBind = false;
            controller.PresentationMapper = Map;
            controller.PlantId = string.Empty;
        }

        public static float ViewScale(Camera camera, Vector3 markerPosition)
        {
            float depth = Mathf.Max(.05f, Vector3.Dot(markerPosition - camera.transform.position, camera.transform.forward));
            float width = 2 * depth * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) * camera.aspect;
            return Mathf.Clamp(width * .92f / .38f, .15f, 1);
        }

        public static Vector3 CenterInMeters(Transform twin) => Vector3.Scale(LocalBounds(twin).center, twin.localScale);

        public static void Place(Transform twin, Transform panel, Quaternion rotation, Vector3 centerInMeters, float viewScale = 1)
        {
            // The panel is camera-facing. Keep the entire miniature outside its
            // left edge, including when the marker itself is tilted.
            var orientation = panel.rotation * rotation;
            var center = panel.position - panel.right * (.19f * viewScale) - panel.up * (.01f * viewScale);
            twin.SetPositionAndRotation(center - orientation * (centerInMeters * viewScale), orientation);
        }

        static Bounds LocalBounds(Transform root)
        {
            var result = new Bounds(); bool any = false;
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer is ParticleSystemRenderer) continue;
                var bounds = renderer.localBounds;
                var matrix = root.worldToLocalMatrix * renderer.transform.localToWorldMatrix;
                for (int corner = 0; corner < 8; corner++)
                {
                    var point = matrix.MultiplyPoint3x4(bounds.center + Vector3.Scale(bounds.extents,
                        new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1)));
                    if (!any) { result = new Bounds(point, Vector3.zero); any = true; } else result.Encapsulate(point);
                }
            }
            return result;
        }

        public static void AddLighting(Transform parent, Transform camera)
        {
            AddLight("AR soft key", parent, camera.rotation * Quaternion.Euler(35, -30, 0), 1.4f, new Color(1, .98f, .94f));
            AddLight("AR soft fill", parent, camera.rotation * Quaternion.Euler(20, 145, 0), .7f, new Color(.94f, .97f, 1));
        }

        static void AddLight(string name, Transform parent, Quaternion rotation, float intensity, Color color)
        {
            var light = new GameObject(name, typeof(Light)).GetComponent<Light>();
            light.transform.SetParent(parent, false); light.transform.rotation = rotation;
            light.type = LightType.Directional; light.intensity = intensity; light.color = color;
            light.shadows = LightShadows.None; light.cullingMask = 1 << Layer;
        }

        public static TwinVisualState Map(PlantSummary plant, DateTime nowLocal, Diagnosis detail)
        {
            var state = TwinStateMapper.Map(plant, nowLocal, detail);
            if (plant == null) return state;
            var diagnosis = plant.LastDiagnosis;
            var now = new DateTimeOffset(DateTime.SpecifyKind(nowLocal, DateTimeKind.Unspecified), TimeSpan.FromHours(7));
            bool recent = diagnosis != null && now >= diagnosis.CreatedAt && now - diagnosis.CreatedAt <= TimeSpan.FromDays(1);
            bool confirmed = recent && !diagnosis.Uncertain && !string.IsNullOrEmpty(diagnosis.Label);
            if (!confirmed)
            {
                // No diagnosis is invented from an error/uncertain image. Clear
                // previous lesions while retaining unknown sensor pose channels.
                state.SpotLevel = 0;
                if (state.HoldPose) state.HoldPose = false;
                return state;
            }
            bool healthy = diagnosis.Label == "tomato_healthy";
            if (state.HoldPose)
            {
                // A recent photo remains useful when sensors are offline. Only
                // update leaf appearance; never invent droop, soil, health or water.
                state.HoldPose = false; state.Greyed = false;
                state.LeafColor = healthy ? TwinStateMapper.Green : TwinStateMapper.Yellow;
            }
            state.SpotLevel = 0;
            if (!healthy && detail != null && detail.PlantId == plant.Id && detail.Label == diagnosis.Label &&
                detail.CreatedAt == diagnosis.CreatedAt && !detail.Uncertain)
                state.SpotLevel = detail.Advice?.Severity switch { "low" => 1, "medium" => 2, "high" => 3, _ => 0 };
            return state;
        }
    }
}
