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
        void Awake() { Application.targetFrameRate = 60; }
        public PlantTwinController Selected => twins?.FirstOrDefault(t => t.PlantId == View.SelectedPlant);
        public void Configure(PlantTwinController[] plants, Camera[] portraits) { twins = plants; cameras = portraits; }
        void Start() { viewport = View.GetComponentsInChildren<RawImage>(true).First(r => r.name == "TwinViewport"); }
        void LateUpdate()
        {
            if (!View || twins == null) return;
            for (int i = 0; i < twins.Length; i++)
            {
                bool selected = twins[i].PlantId == View.SelectedPlant;
                cameras[i].enabled = View.CurrentPage == "Garden" || View.CurrentPage == "Detail" && selected;
                if (selected && viewport) viewport.texture = cameras[i].targetTexture;
            }
            var light = transform.Find("SoftKey")?.GetComponent<Light>();
            if (light) light.color = Color.Lerp(light.color, Selected?.Target.IsNight == true ? new Color(.48f, .58f, .85f) : new Color(1, .98f, .94f), Time.unscaledDeltaTime * 2);
        }
        public void Rotate(float delta) { if (Selected) Selected.transform.Rotate(Vector3.up, delta, Space.Self); }
        public void Zoom(float delta)
        {
            if (cameras == null) return;
            foreach (var camera in cameras) camera.orthographicSize = Mathf.Clamp(camera.orthographicSize - delta, .62f, 1.1f);
        }
    }
}
