using UnityEngine;
using UnityEngine.Rendering;

namespace SmartGarden.Twin
{
    // The saved V3 variants share one emitter and material. Dress their existing
    // emitter on first use so the dashboard, large view and marker AR agree.
    internal sealed class PlantIrrigationLook
    {
        const int RingCount = 3;
        const float RingPeriod = 1.15f;
        const float FirstSplash = .51f;
        readonly IrrigationNozzle nozzle;
        readonly Mesh rippleMesh;
        readonly MeshRenderer rippleRenderer;
        readonly Vector3[] vertices = new Vector3[4 * RingCount];
        readonly Color32[] colors = new Color32[4 * RingCount];
        float elapsed;

        internal PlantIrrigationLook(ParticleSystem droplets, Transform pot)
        {
            ConfigureDrops(droplets);
            var waterMaterial = droplets.GetComponent<ParticleSystemRenderer>().sharedMaterial;
            nozzle = new IrrigationNozzle(pot, droplets.gameObject.layer, waterMaterial);
            var ringObject = new GameObject("Soil water ripples", typeof(MeshFilter), typeof(MeshRenderer));
            ringObject.layer = droplets.gameObject.layer;
            ringObject.transform.SetParent(pot, false);
            rippleRenderer = ringObject.GetComponent<MeshRenderer>();
            rippleRenderer.sharedMaterial = waterMaterial;
            rippleRenderer.shadowCastingMode = ShadowCastingMode.Off;
            rippleRenderer.receiveShadows = false;
            rippleRenderer.enabled = false;

            // Tile zero is the droplet sprite. The mesh uses tile one with a gutter
            // so the strip at the texture seam never appears on the soil.
            var uv = new Vector2[vertices.Length];
            var triangles = new int[6 * RingCount];
            for (int i = 0; i < RingCount; i++)
            {
                int v = i * 4, t = i * 6;
                uv[v] = new Vector2(.508f, .016f);
                uv[v + 1] = new Vector2(.992f, .016f);
                uv[v + 2] = new Vector2(.992f, .984f);
                uv[v + 3] = new Vector2(.508f, .984f);
                triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
                triangles[t + 3] = v; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
            }
            rippleMesh = new Mesh { name = "Irrigation ripple quads" };
            rippleMesh.MarkDynamic();
            rippleMesh.vertices = vertices;
            rippleMesh.uv = uv;
            rippleMesh.triangles = triangles;
            rippleMesh.bounds = new Bounds(new Vector3(0, .30f, 0), new Vector3(.45f, .025f, .45f));
            ringObject.GetComponent<MeshFilter>().sharedMesh = rippleMesh;
        }

        static void ConfigureDrops(ParticleSystem droplets)
        {
            droplets.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            droplets.transform.localPosition = IrrigationNozzle.Outlet;
            droplets.transform.localRotation = Quaternion.LookRotation(IrrigationNozzle.Impact - IrrigationNozzle.Outlet, Vector3.forward);
            var main = droplets.main;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.51f, .58f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.64f, .74f);
            main.startSize = new ParticleSystem.MinMaxCurve(.046f, .068f);
            main.startColor = Color.white;
            main.startRotation = new ParticleSystem.MinMaxCurve(-.15f, .15f);
            main.gravityModifier = 0;
            main.maxParticles = 24;
            var emission = droplets.emission;
            emission.rateOverTime = 30;
            var shape = droplets.shape;
            shape.angle = 3.2f;
            shape.radius = .013f;

            var sheet = droplets.textureSheetAnimation;
            sheet.enabled = true;
            sheet.numTilesX = 2;
            sheet.numTilesY = 1;
            sheet.startFrame = 0;
            sheet.frameOverTime = 0;

            var alpha = new Gradient();
            alpha.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .20f),
                    new GradientAlphaKey(1, .79f), new GradientAlphaKey(0, 1) });
            var fade = droplets.colorOverLifetime;
            fade.enabled = true;
            fade.color = new ParticleSystem.MinMaxGradient(alpha);

            var renderer = droplets.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.alignment = ParticleSystemRenderSpace.View;
        }

        internal void Animate(float deltaTime)
        {
            elapsed += deltaTime;
            if (!nozzle.Renderer.enabled) nozzle.Renderer.enabled = true;
            // The first ring appears when the first drops reach the pot.
            rippleRenderer.enabled = elapsed >= FirstSplash;
            if (!rippleRenderer.enabled) return;

            for (int i = 0; i < RingCount; i++)
            {
                float age = elapsed - FirstSplash - i * RingPeriod / RingCount;
                float phase = Mathf.Repeat(Mathf.Max(0, age), RingPeriod) / RingPeriod;
                float size = Mathf.Lerp(.014f, .105f, phase);
                byte opacity = age < 0 ? (byte)0 : (byte)(194 * Mathf.Sin(phase * Mathf.PI) * (1 - phase * .55f));
                int v = i * 4;
                var center = IrrigationNozzle.Impact + new Vector3(-i * .023f, i * .0004f, (i % 2) * .024f);
                vertices[v] = center + new Vector3(-size, 0, -size);
                vertices[v + 1] = center + new Vector3(size, 0, -size);
                vertices[v + 2] = center + new Vector3(size, 0, size);
                vertices[v + 3] = center + new Vector3(-size, 0, size);
                for (int corner = 0; corner < 4; corner++) colors[v + corner] = new Color32(255, 255, 255, opacity);
            }
            rippleMesh.SetVertices(vertices, 0, vertices.Length, MeshUpdateFlags.DontRecalculateBounds);
            rippleMesh.colors32 = colors;
        }

        internal void Clear()
        {
            elapsed = 0;
            if (nozzle.Renderer) nozzle.Renderer.enabled = false;
            if (rippleRenderer) rippleRenderer.enabled = false;
        }

        internal bool OwnsRenderer(Renderer renderer) => renderer == nozzle.Renderer || renderer == rippleRenderer;

        internal void Dispose()
        {
            nozzle.Dispose();
            Object.Destroy(rippleMesh);
        }
    }
}
