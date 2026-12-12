using System.Linq;
using SmartGarden.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SmartGarden.Twin
{
    public sealed class TwinStage : MonoBehaviour
    {
        public GardenAppView View;
        [SerializeField] PlantTwinController[] twins;
        [SerializeField] Camera[] cameras;
        RawImage viewport;
        TwinViewportInput inlineInput;
        bool inspecting;
        WateringEffect viewportWater;
        SmartGarden.State.GardenStore boundStore;
        void Awake() { Application.targetFrameRate = 60; }
        public PlantTwinController Selected => twins?.FirstOrDefault(t => t.PlantId == View.SelectedPlant);
        Camera SelectedCamera
        {
            get
            {
                if (cameras == null || !Selected) return null;
                int index = System.Array.IndexOf(twins, Selected);
                return index >= 0 && index < cameras.Length ? cameras[index] : null;
            }
        }

        const float DefaultZoom = .79f;
        internal RenderTexture SelectedPortrait => SelectedCamera ? SelectedCamera.targetTexture : null;
        public void Configure(PlantTwinController[] plants, Camera[] portraits) { twins = plants; cameras = portraits; }
        void Start()
        {
            View.AttachPortraitStage(this);
            PreparePortraits();
            viewport = View.GetComponentsInChildren<RawImage>(true).First(r => r.name == "TwinViewport");
            inlineInput = viewport.GetComponent<TwinViewportInput>();
            viewportWater = viewport.GetComponentInChildren<WateringEffect>(true);
        }
        void LateUpdate()
        {
            if (!View || twins == null) return;
            if (View.State != null)
            {
                // Prioritize the visible portrait in Garden or Detail while preserving ID binding.
                string focus = View.CurrentPage == "Detail" ? View.SelectedPlant : View.FeaturedPlantId;
                var ids = View.State.Plants.OrderByDescending(p => p.Id == focus).Take(twins.Length).Select(p => p.Id).ToArray();
                for (int i = 0; i < twins.Length; i++)
                {
                    twins[i].AutoBind = false;
                    var id = i < ids.Length && View.State.Plant(ids[i]) != null ? ids[i] : string.Empty;
                    if (twins[i].PlantId != id || boundStore != View.State) twins[i].Bind(View.State, id);
                }
                boundStore = View.State;
                foreach (var image in View.GetComponentsInChildren<RawImage>(true).Where(r => r.name.StartsWith("V3Plant") || r.name.StartsWith("V3Map")))
                {
                    var id = image.name.Substring(image.name.StartsWith("V3Plant") ? 7 : 5);
                    int index = System.Array.FindIndex(twins, t => t.PlantId == id);
                    bool hadPortrait = image.texture;
                    image.texture = index < 0 ? null : cameras[index].targetTexture;
                    image.color = index < 0 ? Color.clear : Color.white;
                    if (index >= 0 || hadPortrait)
                        image.GetComponentInChildren<WateringEffect>(true)?.SetModelWatering(index >= 0 && twins[index].Target.Watering);
                    var icon = image.transform.parent.Find("PlantIcon" + id); if (icon) icon.gameObject.SetActive(index < 0);
                }
            }
            var current = Selected;
            var fruit = current ? current.GetComponent<FruitPhotoAppearance>() : null;
            string summary = View.State?.Plant(View.SelectedPlant) == null ? null :
                fruit?.DisplaySummary ?? "Chưa đếm quả · chưa có ảnh đếm";
            View.UpdateTwinPreviewNotes(summary, current && current.GetComponent<LeafPhotoAppearance>().Active);
            for (int i = 0; i < twins.Length; i++)
            {
                bool selected = twins[i].PlantId == View.SelectedPlant;
                cameras[i].enabled = !string.IsNullOrEmpty(twins[i].PlantId) && (View.CurrentPage == "Garden" || View.CurrentPage == "Detail" && selected);
                twins[i].AutoRotate = cameras[i].enabled && View.CurrentPage == "Detail";
                if (selected && viewport) { viewport.texture = cameras[i].targetTexture; viewport.color = Color.white; }
            }
            if (viewportWater) viewportWater.SetModelWatering(Selected?.Target.Watering == true);
            if (viewport && View.State?.Plant(View.SelectedPlant) == null) { viewport.texture = null; viewport.color = Color.clear; }
            var light = transform.Find("SoftKey")?.GetComponent<Light>();
            if (light) light.color = Color.Lerp(light.color, Selected?.Target.IsNight == true ? new Color(.48f, .58f, .85f) : new Color(1, .98f, .94f), Time.unscaledDeltaTime * 2);
        }
        void PreparePortraits()
        {
            if (cameras == null || twins == null) return;
            int layers = 0;
            for (int i = 0; i < cameras.Length && i < twins.Length; i++)
            {
                if (!cameras[i] || !twins[i]) continue;
                var target = twins[i].transform.position + Vector3.up * .69f;
                cameras[i].transform.position = target + new Vector3(1.95f, 1.28f, -3.70f);
                cameras[i].transform.LookAt(target);
                cameras[i].orthographicSize = DefaultZoom;
                layers |= cameras[i].cullingMask;
            }

            var key = transform.Find("SoftKey")?.GetComponent<Light>();
            if (key)
            {
                key.intensity = 1.55f;
                key.transform.rotation = Quaternion.Euler(45, -38, 0);
            }
            var fill = transform.Find("Fill")?.GetComponent<Light>();
            if (fill)
            {
                fill.intensity = .75f;
                fill.color = new Color(.92f, .99f, 1);
            }
            if (layers == 0) return;
            var rimObject = new GameObject("Portrait rim", typeof(Light));
            rimObject.transform.SetParent(transform, false);
            rimObject.transform.rotation = Quaternion.Euler(35, 154, 0);
            var rim = rimObject.GetComponent<Light>();
            rim.type = LightType.Directional;
            rim.intensity = .58f;
            rim.color = new Color(.89f, 1, .86f);
            rim.cullingMask = layers;
        }

        public void Rotate(float delta)
        {
            var twin = Selected;
            if (!twin) return;
            twin.PauseRotation();
            twin.transform.Rotate(Vector3.up, delta, Space.Self);
        }
        public void Zoom(float delta)
        {
            Selected?.PauseRotation();
            if (!inspecting)
            {
                if (cameras == null) return;
                foreach (var portrait in cameras)
                    portrait.orthographicSize = Mathf.Clamp(portrait.orthographicSize - delta, .62f, 1.1f);
                return;
            }

            var camera = SelectedCamera;
            if (camera) camera.orthographicSize = Mathf.Clamp(camera.orthographicSize - delta, .40f, 1.20f);
        }

        internal void SetInspection(bool open)
        {
            inspecting = open;
            if (inlineInput) inlineInput.enabled = !open;
            ResetInspection(pause: false);
        }

        internal void ResetInspection(bool pause = true)
        {
            var twin = Selected;
            if (twin)
            {
                if (pause) twin.PauseRotation();
                twin.transform.localRotation = Quaternion.identity;
            }
            var camera = SelectedCamera;
            if (camera) camera.orthographicSize = DefaultZoom;
        }
    }
}
