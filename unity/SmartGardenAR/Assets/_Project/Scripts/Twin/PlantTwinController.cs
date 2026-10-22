using System;
using System.Linq;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.State;
using UnityEngine;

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
        // Optional view policy. Dashboard/default mapping remains unchanged.
        public Func<PlantSummary, DateTime, Diagnosis, TwinVisualState> PresentationMapper { get; set; }
        [SerializeField] Transform growth;
        [SerializeField] Transform[] pivots = Array.Empty<Transform>();
        [SerializeField] Vector3[] directions = Array.Empty<Vector3>();
        [SerializeField] Renderer[] renderers = Array.Empty<Renderer>();
        [SerializeField] GameObject[] spots = Array.Empty<GameObject>();
        [SerializeField] ParticleSystem irrigation;
        struct Channel { public Renderer Renderer; public int Index; public Color Color; public bool Leaf, Soil; }
        Channel[] channels;
        MaterialPropertyBlock block;
        GardenStore store; AppBootstrap app;
        TwinVisualState target;
        float droop, curl, droopSpeed, curlSpeed, grey, greySpeed;
        Vector4 leaf = TwinStateMapper.Green, soil = new Color(.35f, .25f, .16f), leafSpeed, soilSpeed;
        public float CurrentDroop => droop;
        public float CurrentCurl => curl;
        public Color CurrentLeafColor => leaf;
        public TwinVisualState Target => target;
        public bool OverrideActive { get; private set; }
        public bool Watering => irrigation && irrigation.isPlaying && target.Watering;
        public void Configure(Transform stem, Transform[] branches, Vector3[] rays, Renderer[] surfaces, ParticleSystem water, GameObject[] lesions)
        { growth = stem; pivots = branches; directions = rays; renderers = surfaces; irrigation = water; spots = lesions; }
        void Awake() => CacheChannels();
        void CacheChannels()
        {
            block = new MaterialPropertyBlock();
            channels = renderers.Where(r => r).SelectMany(r => r.sharedMaterials.Select((m, i) => new Channel {
                Renderer = r, Index = i, Color = m && m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white,
                Leaf = m && (m.name.Contains("Leaf") || m.name.Contains("Vein")), Soil = m && m.name.Contains("Soil")
            })).ToArray();
        }
        void Update()
        {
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
                pivots[i].localRotation = Quaternion.AngleAxis(droop * limit, Vector3.Cross(Vector3.up, directions[i]));
                float shrink = 1 - .3f * curl; pivots[i].localScale = new Vector3(shrink, 1, shrink);
            }
            foreach (var c in channels)
            {
                Color color = c.Color;
                if (c.Leaf) color = (Color)leaf * new Color(c.Color.r / TwinStateMapper.Green.r, c.Color.g / TwinStateMapper.Green.g, c.Color.b / TwinStateMapper.Green.b, 1);
                if (c.Soil) color = (Color)soil;
                float luminance = color.r * .21f + color.g * .72f + color.b * .07f;
                color = Color.Lerp(color, new Color(luminance, luminance, luminance), grey);
                block.Clear(); block.SetColor("_BaseColor", color); c.Renderer.SetPropertyBlock(block, c.Index);
            }
            if (irrigation)
            {
                if (target.Watering && !irrigation.isPlaying) irrigation.Play();
                else if (!target.Watering && irrigation.isPlaying) irrigation.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }
        Vector4 Smooth(Vector4 value, Vector4 goal, ref Vector4 velocity, float dt)
        {
            for (int i = 0; i < 4; i++) { float v = velocity[i]; value[i] = Mathf.SmoothDamp(value[i], goal[i], ref v, SmoothSeconds, Mathf.Infinity, dt); velocity[i] = v; }
            return value;
        }
        void ServicesChanged() => Bind(app.Store, PlantId);
        public void Bind(GardenStore source, string plantId)
        {
            Unsubscribe(); store = source; PlantId = plantId; OverrideActive = false;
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
            if (spots != null && !state.HoldPose)
                for (int i = 0; i < spots.Length; i++) if (spots[i]) spots[i].SetActive(state.SpotLevel > i % 3);
        }
        public void SetDevelopmentOverride(TwinVisualState state)
        {
            if (!Debug.isDebugBuild && !Application.isEditor) return;
            OverrideActive = true; Apply(state);
        }
        public void ReturnToLive() { OverrideActive = false; Refresh(); }
        void Unsubscribe() { if (store != null) { store.OnPlantUpdated -= Changed; store.OnConnectionChanged -= Refresh; } }
        void OnDestroy() { Unsubscribe(); if (app) app.ServicesChanged -= ServicesChanged; }
    }
}
