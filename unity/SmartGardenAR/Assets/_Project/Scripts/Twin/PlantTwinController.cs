using System;
using System.Linq;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.State;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SmartGarden.Twin
{
    // Adapted from the user's V3 TomatoTwinController. Original is preserved in Art/.../Source.
    // Keeps its attached branch pivots, geometry palette, MPB rendering and irrigation emitter.
    [DisallowMultipleComponent]
    public sealed class PlantTwinController : MonoBehaviour
    {
        public string PlantId = "plant-01";
        public float SmoothSeconds = 1.5f;
        public bool AutoBind = true;
        internal bool AutoRotate { get; set; }
        float rotateAfter;
        internal void PauseRotation() => rotateAfter = Time.unscaledTime + 3f;
        // Optional view policy. Dashboard/default mapping remains unchanged.
        public Func<PlantSummary, DateTime, Diagnosis, TwinVisualState> PresentationMapper { get; set; }
        [SerializeField] Transform growth;
        [SerializeField] Transform[] pivots = Array.Empty<Transform>();
        [SerializeField] Vector3[] directions = Array.Empty<Vector3>();
        [SerializeField] Renderer[] renderers = Array.Empty<Renderer>();
        [SerializeField] GameObject[] spots = Array.Empty<GameObject>();
        [SerializeField] ParticleSystem irrigation;
        PlantIrrigationLook irrigationLook;
        Mesh ceramicPlanter;
        RealisticTomatoVisual realistic;
        Quaternion[] branchRest;
        struct Channel { public Renderer Renderer; public int Index; public Color Color; public bool Leaf, Soil; public Texture2D Outline; }
        Channel[] channels;
        MaterialPropertyBlock block;
        GardenStore store; AppBootstrap app;
        LeafPhotoAppearance photo;
        FruitPhotoAppearance fruitPhoto;
        int spotLevel;
        TwinVisualState target;
        float droop, curl, droopSpeed, curlSpeed, grey, greySpeed;
        Vector4 leaf = TwinStateMapper.Green, soil = new Color(.35f, .25f, .16f), leafSpeed, soilSpeed;
        public float CurrentDroop => droop;
        public float CurrentCurl => curl;
        public Color CurrentLeafColor => leaf;
        public TwinVisualState Target => target;
        public bool OverrideActive { get; private set; }
        public bool Watering => irrigation && irrigation.isPlaying && target.Watering;
        internal Transform GrowthRoot => growth;
        internal bool IsIrrigationDecoration(Renderer renderer) => irrigationLook?.OwnsRenderer(renderer) == true;
        public void Configure(Transform stem, Transform[] branches, Vector3[] rays, Renderer[] surfaces, ParticleSystem water, GameObject[] lesions)
        { growth = stem; pivots = branches; directions = rays; renderers = surfaces; irrigation = water; spots = lesions; }
        void Awake()
        {
            UseSuppliedVisual();
            CacheChannels();
            if (!realistic)
            {
                var glazeSource = renderers.Where(r => r).SelectMany(r => r.sharedMaterials)
                    .FirstOrDefault(material => material && material.name == "PotBody");
                if (glazeSource) ceramicPlanter = PlantPlanterLook.Add(transform, glazeSource, gameObject.layer);
                if (growth) growth.localScale = new Vector3(1.13f, .94f, 1.10f);
            }
            branchRest = pivots.Select(pivot => pivot.localRotation).ToArray();
            EnsurePhoto();
            EnsureFruitPhoto();
        }
        void UseSuppliedVisual()
        {
            if (!growth || pivots.Length == 0) return;
            var prefab = Resources.Load<GameObject>(pivots.Length <= 11 ? "Twins/RealisticTomato_LOD" : "Twins/RealisticTomato");
            if (!prefab || !prefab.TryGetComponent<RealisticTomatoVisual>(out var resource) ||
                !resource.Growth || resource.Branches == null || resource.Branches.Length == 0) return;
            foreach (var renderer in renderers)
            {
                if (!renderer) continue;
                var oldGroup = renderer.transform;
                while (oldGroup.parent != transform && oldGroup.parent) oldGroup = oldGroup.parent;
                if (oldGroup != transform) oldGroup.gameObject.SetActive(false);
            }
            realistic = Instantiate(resource, transform);
            realistic.name = resource.name;
            foreach (var node in realistic.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = gameObject.layer;
            growth = realistic.Growth;
            pivots = realistic.Branches;
            directions = pivots.Select(pivot =>
            {
                var ray = pivot.GetComponent<MeshFilter>().sharedMesh.bounds.center;
                return new Vector3(ray.x, 0, ray.z).normalized;
            }).ToArray();
            renderers = realistic.GetComponentsInChildren<MeshRenderer>();
            spots = Array.Empty<GameObject>();
        }
        void EnsureFruitPhoto() { if (!fruitPhoto) fruitPhoto = gameObject.AddComponent<FruitPhotoAppearance>(); }
        void EnsurePhoto() { if (photo) return; photo = gameObject.AddComponent<LeafPhotoAppearance>(); photo.AppearanceChanged += UpdateSpots; }
        void CacheChannels()
        {
            block = new MaterialPropertyBlock();
            channels = renderers.Where(r => r).SelectMany(r => r.sharedMaterials.Select((m, i) => new Channel {
                Renderer = r, Index = i, Color = m && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white,
                Leaf = m && (m.name.Contains("Leaf") || m.name.Contains("Vein")), Soil = m && m.name.Contains("Soil"),
                Outline = m && m.HasProperty("_HasPhoto") ? m.mainTexture as Texture2D : null
            })).ToArray();
        }
        void Update()
        {
            if (AutoRotate && Time.unscaledTime >= rotateAfter && Pointer.current?.press.isPressed != true)
                transform.Rotate(0, 12f * Time.deltaTime, 0);
            if (AutoBind && app != ServiceLocator.App)
            {
                if (app) app.ServicesChanged -= ServicesChanged;
                app = ServiceLocator.App;
                if (app) { app.ServicesChanged += ServicesChanged; ServicesChanged(); }
            }
            if (channels == null) CacheChannels();
            if (!target.HoldPose)
            {
                float dt = Time.unscaledDeltaTime;
                if (target.Droop.HasValue) droop = Mathf.SmoothDamp(droop, target.Droop.Value, ref droopSpeed, SmoothSeconds, Mathf.Infinity, dt);
                if (target.Curl.HasValue) curl = Mathf.SmoothDamp(curl, target.Curl.Value, ref curlSpeed, SmoothSeconds, Mathf.Infinity, dt);
                if (target.LeafColor.HasValue) leaf = Smooth(leaf, target.LeafColor.Value, ref leafSpeed, dt);
                if (target.SoilColor.HasValue) soil = Smooth(soil, target.SoilColor.Value, ref soilSpeed, dt);
            }
            grey = Mathf.SmoothDamp(grey, target.Greyed ? .8f : 0, ref greySpeed, SmoothSeconds, Mathf.Infinity, Time.unscaledDeltaTime);
            if (growth) growth.localRotation = Quaternion.Euler(0, 0, droop * 12);
            for (int i = 0; i < pivots.Length; i++)
            {
                // Lower branches have less ground clearance. Keep their cuppings on the stem.
                float limit = Mathf.Lerp(18, 60, Mathf.InverseLerp(.43f, .85f, pivots[i].localPosition.y));
                float variation = Mathf.Sin((i + 1) * 2.4f);
                pivots[i].localRotation = Quaternion.AngleAxis(droop * limit, Vector3.Cross(Vector3.up, directions[i])) *
                    Quaternion.AngleAxis(realistic ? 0 : variation * 7, Vector3.up) * branchRest[i];
                float shape = (realistic ? 1 : .98f + .065f * variation) * (1 - .3f * curl);
                pivots[i].localScale = new Vector3(shape, 1 - .25f * curl, shape);
            }
            foreach (var c in channels)
            {
                Color color = c.Color;
                if (c.Leaf) color = (Color)leaf * new Color(c.Color.r / TwinStateMapper.Green.r, c.Color.g / TwinStateMapper.Green.g, c.Color.b / TwinStateMapper.Green.b, 1);
                if (c.Soil) color = realistic ? Color.Lerp(new Color(.65f, .48f, .29f), Color.white,
                    Mathf.InverseLerp(.18f, .51f, soil.x)) : (Color)soil;
                float luminance = color.r * .21f + color.g * .72f + color.b * .07f;
                block.Clear();
                if (realistic && c.Outline) realistic.WriteLeafProperties(block, c.Outline, color, grey, spotLevel);
                else block.SetColor("_BaseColor", Color.Lerp(color, new Color(luminance, luminance, luminance), grey));
                c.Renderer.SetPropertyBlock(block, c.Index);
            }
            if (irrigation && target.Watering)
            {
                irrigationLook ??= new PlantIrrigationLook(irrigation, transform);
                if (!irrigation.isPlaying) irrigation.Play();
                irrigationLook.Animate(Time.unscaledDeltaTime);
            }
            else if (irrigation && irrigation.isPlaying) ClearIrrigation();
        }
        Vector4 Smooth(Vector4 value, Vector4 goal, ref Vector4 velocity, float dt)
        {
            for (int i = 0; i < 4; i++) { float v = velocity[i]; value[i] = Mathf.SmoothDamp(value[i], goal[i], ref v, SmoothSeconds, Mathf.Infinity, dt); velocity[i] = v; }
            return value;
        }
        void ServicesChanged() => Bind(app.Store, PlantId);
        public void Bind(GardenStore source, string plantId)
        {
            if (PlantId != plantId || store != source) ClearIrrigation();
            if (PlantId != plantId) { droop = curl = droopSpeed = curlSpeed = grey = greySpeed = 0; leaf = TwinStateMapper.Green; soil = new Color(.35f, .25f, .16f); leafSpeed = soilSpeed = Vector4.zero; spotLevel = 0; }
            Unsubscribe(); store = source; PlantId = plantId; OverrideActive = false;
            EnsurePhoto(); photo.Bind(plantId, source?.PhotoNamespace);
            EnsureFruitPhoto(); fruitPhoto.Bind(plantId, source?.PhotoNamespace);
            if (store != null) { store.OnPlantUpdated += Changed; store.OnConnectionChanged += Refresh; }
            Refresh();
        }
        void Changed(string id) { if (id == PlantId) Refresh(); }
        public void Refresh()
        {
            if (OverrideActive) return;
            var p = store?.Plant(PlantId);
            var detail = store?.Diagnoses(PlantId).FirstOrDefault(d => d.Label == p?.LastDiagnosis?.Label && d.CreatedAt == p.LastDiagnosis.CreatedAt);
            var state = PresentationMapper != null
                ? PresentationMapper(p, DateTime.UtcNow.AddHours(7), detail)
                : TwinStateMapper.Map(p, DateTime.UtcNow.AddHours(7), detail);
            if (store?.Connection == ConnectionMode.Offline || store?.Connection == ConnectionMode.Connecting)
            { state.HoldPose = state.Greyed = true; state.Watering = false; }
            Apply(state);
        }
        public void Apply(TwinVisualState state)
        {
            if (state.HoldPose) { droopSpeed = curlSpeed = 0; leafSpeed = soilSpeed = Vector4.zero; }
            target = state;
            if (!state.HoldPose) spotLevel = state.SpotLevel;
            UpdateSpots();
        }
        void UpdateSpots()
        {
            if (spots != null) for (int i = 0; i < spots.Length; i++) if (spots[i]) spots[i].SetActive((!photo || !photo.Active) && spotLevel > i % 3);
        }
        public void SetDevelopmentOverride(TwinVisualState state)
        {
            if (!Debug.isDebugBuild && !Application.isEditor) return;
            OverrideActive = true; Apply(state);
        }
        public void ReturnToLive() { OverrideActive = false; Refresh(); }
        void Unsubscribe() { if (store != null) { store.OnPlantUpdated -= Changed; store.OnConnectionChanged -= Refresh; } }
        void ClearIrrigation()
        {
            if (irrigation && irrigation.isPlaying) irrigation.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            irrigationLook?.Clear();
        }

        void OnDisable() => ClearIrrigation();

        void OnDestroy()
        {
            irrigationLook?.Dispose();
            if (ceramicPlanter) Destroy(ceramicPlanter);
            Unsubscribe();
            if (app) app.ServicesChanged -= ServicesChanged;
        }
    }
}
