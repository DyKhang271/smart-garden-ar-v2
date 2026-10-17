using System;
using SmartGarden.Data;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SmartGarden.Twin
{
    // Development-only controls. Never write overrides to the store or call the pump API.
    public sealed class TwinDebugPanel : MonoBehaviour, IPointerClickHandler
    {
        public TwinStage Stage;
        int taps; float lastTap; bool open;
        float soil = 1, temp = 1, health = 1; bool disease, water, offline, night;
        public void OnPointerClick(PointerEventData e)
        {
            if (!Debug.isDebugBuild && !Application.isEditor) return;
            taps = Time.unscaledTime - lastTap < .8f ? taps + 1 : 1; lastTap = Time.unscaledTime;
            if (taps >= 3) { open = !open; taps = 0; }
        }
        void OnGUI()
        {
            if ((!Debug.isDebugBuild && !Application.isEditor) || !Stage || !Stage.Selected) return;
            var twin = Stage.Selected;
            var previous = GUI.matrix; GUI.matrix = Matrix4x4.Scale(Vector3.one * (Screen.width / 540f));
            if (twin.OverrideActive) GUI.Box(new Rect(16, 80, 508, 44), "DEBUG · ĐANG ÉP HÌNH MINH HỌA");
            if (open)
            {
                GUILayout.BeginArea(new Rect(20, 140, 500, 590), GUI.skin.box);
                GUILayout.Label("DEBUG · " + twin.PlantId + " · chỉ hình ảnh");
                GUILayout.Label("Soil score"); soil = GUILayout.HorizontalSlider(soil, 0, 1);
                GUILayout.Label("Temp score (35°C)"); temp = GUILayout.HorizontalSlider(temp, 0, 1);
                GUILayout.Label("Health từ backend (ép)"); health = GUILayout.HorizontalSlider(health, 0, 1);
                disease = GUILayout.Toggle(disease, "Minh họa bệnh"); water = GUILayout.Toggle(water, "Minh họa nước"); offline = GUILayout.Toggle(offline, "Offline"); night = GUILayout.Toggle(night, "Ban đêm");
                if (GUILayout.Button("Áp dụng hình minh họa", GUILayout.Height(55)))
                {
                    var p = new PlantSummary { Id = twin.PlantId, DeviceOnline = !offline, Health = new Health { State = offline ? "unknown" : "healthy", Value = health, Components = new HealthComponents { Soil = soil, Temperature = temp } }, Latest = new Latest { Soil = 20 + soil * 60, Temperature = 35, PumpOn = water } };
                    var state = TwinStateMapper.Map(p, DateTime.UtcNow.Date.AddHours(night ? 22 : 12)); state.SpotLevel = disease ? 3 : 0; twin.SetDevelopmentOverride(state);
                }
                if (GUILayout.Button("Về dữ liệu thật", GUILayout.Height(55))) { twin.ReturnToLive(); open = false; }
                if (GUILayout.Button("Đóng", GUILayout.Height(45))) open = false;
                GUILayout.EndArea();
            }
            GUI.matrix = previous;
        }
    }
}
