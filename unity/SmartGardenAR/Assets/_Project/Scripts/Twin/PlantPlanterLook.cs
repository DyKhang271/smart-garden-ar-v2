using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SmartGarden.Twin
{
    // A glazed sleeve gives both V3 variants the same rounded ceramic body while
    // leaving the original soil surface, stem anchor and sensor intact.
    internal static class PlantPlanterLook
    {
        internal static Mesh Add(Transform plant, Material glaze, int layer)
        {
            var mesh = BuildProfile();
            var display = new GameObject("Glazed ceramic planter", typeof(MeshFilter), typeof(MeshRenderer));
            display.layer = layer;
            display.transform.SetParent(plant, false);
            display.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = display.GetComponent<MeshRenderer>();
            renderer.sharedMaterials = new[] { glaze, glaze, glaze };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ApplyGlaze(renderer, 0, new Color(.48f, .65f, .57f), .34f);
            ApplyGlaze(renderer, 1, new Color(.69f, .73f, .62f), .32f);
            ApplyGlaze(renderer, 2, new Color(.24f, .37f, .32f), .23f);
            return mesh;
        }

        static void ApplyGlaze(MeshRenderer renderer, int slot, Color shade, float smoothness)
        {
            var properties = new MaterialPropertyBlock();
            properties.SetColor("_BaseColor", shade);
            properties.SetFloat("_Smoothness", smoothness);
            renderer.SetPropertyBlock(properties, slot);
        }

        static Mesh BuildProfile()
        {
            const int sides = 96;
            // The last rings roll inward onto the existing soil, inside the ceramic lip.
            Vector2[] profile =
            {
                new Vector2(.151f, .006f), new Vector2(.177f, .006f), new Vector2(.189f, .014f),
                new Vector2(.192f, .026f), new Vector2(.214f, .045f), new Vector2(.233f, .075f),
                new Vector2(.250f, .13f), new Vector2(.263f, .188f), new Vector2(.270f, .244f),
                new Vector2(.273f, .282f), new Vector2(.276f, .298f), new Vector2(.281f, .309f),
                new Vector2(.280f, .325f), new Vector2(.269f, .332f), new Vector2(.245f, .332f),
                new Vector2(.229f, .324f), new Vector2(.220f, .312f), new Vector2(.216f, .289f)
            };
            var points = new Vector3[profile.Length * sides];
            var faces = new[] { new List<int>(), new List<int>(), new List<int>() };
            for (int ring = 0; ring < profile.Length; ring++)
            {
                float y = profile[ring].y;
                float flute = .0045f * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.035f, .080f, y)) *
                    (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.265f, .302f, y)));
                if (ring >= 10) flute = 0;
                int material = ring < 3 ? 2 : ring >= 10 ? 1 : 0;
                for (int side = 0; side < sides; side++)
                {
                    float angle = side * (2 * Mathf.PI / sides);
                    float radius = profile[ring].x + flute * Mathf.Cos(24 * angle);
                    int v = ring * sides + side, next = ring * sides + (side + 1) % sides;
                    points[v] = new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
                    if (ring == profile.Length - 1) continue;
                    var destination = faces[material];
                    destination.Add(v); destination.Add(v + sides); destination.Add(next);
                    destination.Add(next); destination.Add(v + sides); destination.Add(next + sides);
                }
            }
            var mesh = new Mesh { name = "Fluted ceramic planter", vertices = points, subMeshCount = 3 };
            for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i);
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
