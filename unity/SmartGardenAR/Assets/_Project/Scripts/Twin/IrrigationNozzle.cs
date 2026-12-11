using UnityEngine;
using UnityEngine.Rendering;

namespace SmartGarden.Twin
{
    internal sealed class IrrigationNozzle
    {
        internal static readonly Vector3 Outlet = new Vector3(.271f, .659f, -.16f);
        internal static readonly Vector3 Impact = new Vector3(.151f, .299f, -.109f);
        internal readonly MeshRenderer Renderer;
        readonly Material material;
        readonly Mesh mesh;

        internal IrrigationNozzle(Transform plant, int layer, Material water)
        {
            material = new Material(water) { name = "Irrigation nozzle", renderQueue = (int)RenderQueue.Geometry };
            material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Opaque");
            material.SetFloat("_Surface", 0);
            material.SetFloat("_SrcBlend", (int)BlendMode.One);
            material.SetFloat("_DstBlend", (int)BlendMode.Zero);
            material.SetFloat("_DstBlendAlpha", (int)BlendMode.Zero);
            material.SetFloat("_ZWrite", 1);
            material.SetTexture("_BaseMap", Texture2D.whiteTexture);

            var nozzle = new GameObject("Irrigation nozzle", typeof(MeshFilter), typeof(MeshRenderer));
            nozzle.layer = layer;
            nozzle.transform.SetParent(plant, false);
            mesh = BuildMesh();
            nozzle.GetComponent<MeshFilter>().sharedMesh = mesh;
            Renderer = nozzle.GetComponent<MeshRenderer>();
            Renderer.sharedMaterial = material;
            Renderer.shadowCastingMode = ShadowCastingMode.Off;
            Renderer.receiveShadows = false;
            Renderer.enabled = false;
        }

        static Mesh BuildMesh()
        {
            // A small pipe bends inward over the pot, with a brass collar at the outlet.
            var path = new[]
            {
                new Vector3(.207f, .247f, -.16f), new Vector3(.278f, .254f, -.16f),
                new Vector3(.315f, .277f, -.16f), new Vector3(.336f, .314f, -.16f),
                new Vector3(.340f, .355f, -.16f), new Vector3(.340f, .630f, -.16f),
                new Vector3(.337f, .652f, -.16f), new Vector3(.321f, .670f, -.16f),
                new Vector3(.304f, .677f, -.16f), new Vector3(.288f, .675f, -.16f),
                new Vector3(.282f, .671f, -.16f), new Vector3(.278f, .667f, -.16f),
                new Vector3(.275f, .663f, -.16f), Outlet
            };
            var dark = new Color(.13f, .34f, .34f);
            var shell = new Color(.21f, .38f, .32f);
            var metal = new Color(.79f, .66f, .43f);
            Color[] bands = { dark, shell, shell, shell, shell, shell, shell, shell, shell, shell, metal, metal, dark, dark };
            float[] radii = { .013f, .013f, .013f, .013f, .013f, .013f, .013f, .013f, .013f, .013f, .022f, .022f, .019f, .018f };
            const int sides = 14;
            var points = new Vector3[path.Length * sides];
            var tints = new Color[points.Length];
            var faces = new int[(path.Length - 1) * sides * 6];
            for (int ring = 0; ring < path.Length; ring++)
            {
                var axis = path[Mathf.Min(ring + 1, path.Length - 1)] - path[Mathf.Max(ring - 1, 0)];
                var across = Vector3.Cross(axis.normalized, Vector3.forward);
                for (int side = 0; side < sides; side++)
                {
                    float angle = side * (2 * Mathf.PI / sides);
                    var normal = Mathf.Cos(angle) * across + Mathf.Sin(angle) * Vector3.forward;
                    int vertex = ring * sides + side;
                    points[vertex] = path[ring] + normal * radii[ring];
                    float light = Mathf.Clamp01((Vector3.Dot(normal, new Vector3(.5f, .5f, -.7f)) + 1) * .5f);
                    var shade = Color.Lerp(bands[ring] * .55f, bands[ring], light);
                    shade.a = 1;
                    tints[vertex] = shade;
                    if (ring == path.Length - 1) continue;
                    int next = ring * sides + (side + 1) % sides;
                    int f = vertex * 6;
                    faces[f] = vertex; faces[f + 1] = next; faces[f + 2] = vertex + sides;
                    faces[f + 3] = next; faces[f + 4] = next + sides; faces[f + 5] = vertex + sides;
                }
            }
            var result = new Mesh { name = "Curved irrigation hose" };
            result.vertices = points;
            result.colors = tints;
            result.uv = new Vector2[points.Length];
            result.triangles = faces;
            result.RecalculateNormals();
            return result;
        }

        internal void Dispose()
        {
            Object.Destroy(mesh);
            Object.Destroy(material);
        }
    }
}
