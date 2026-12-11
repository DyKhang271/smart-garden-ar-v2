using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Twin;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SmartGarden.PlayModeTests
{
    public class TwinRuntimeTests
    {
        GameObject root; PlantTwinController twin; GardenStore store; PlantSummary p;
        Scene isolated;
        static T Fixture<T>(string name) => Json.Read<T>(Resources.Load<TextAsset>("Fixtures/" + name).text);
        [UnitySetUp] public IEnumerator Setup()
        {
            // Adding an active scene alone leaves the previous application's navigation running.
            // Quiesce its roots before yielding, then unload only those inherited app scenes.
            var inherited = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .Where(scene => scene.isLoaded && (scene.name is "Bootstrap" or "Main" or "AR")).ToArray();
            foreach (var scene in inherited)
                foreach (var appRoot in scene.GetRootGameObjects()) appRoot.SetActive(false);
            if (ServiceLocator.App) UnityEngine.Object.Destroy(ServiceLocator.App.gameObject);

            isolated = SceneManager.CreateScene("TwinIsolatedScene_" + Guid.NewGuid());
            SceneManager.SetActiveScene(isolated);
            foreach (var scene in inherited) yield return SceneManager.UnloadSceneAsync(scene);
            Assert.That(inherited.All(scene => !scene.isLoaded), Is.True, "App navigation must be unloaded before running the twin fixture");
            root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Twins/PlantTwin"));
            Assert.That(root.scene, Is.EqualTo(isolated));
            twin = root.GetComponent<PlantTwinController>(); twin.AutoBind = false;
            store = new GardenStore(); store.SetConnection(ConnectionMode.Mock); p = Fixture<PlantSummary>("plant_summary.online");
            store.ReplacePlants(new List<PlantSummary> { p }); twin.Bind(store, p.Id); yield return null;
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            UnityEngine.Object.Destroy(root);
            yield return null;
            if (!isolated.IsValid() || !isolated.isLoaded) yield break;

            // Unity cannot unload its last loaded scene. Keep one neutral host for successive fixtures.
            var host = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt)
                .FirstOrDefault(scene => scene.isLoaded && scene != isolated);
            if (!host.IsValid()) host = SceneManager.CreateScene("TwinFixtureHost");
            Assert.That(SceneManager.SetActiveScene(host), Is.True);

            var unload = SceneManager.UnloadSceneAsync(isolated);
            Assert.That(unload, Is.Not.Null, "Unity must accept unloading the owned fixture scene");
            yield return unload;
            Assert.That(isolated.isLoaded, Is.False, "Cleanup must unload the owned fixture scene");
        }
        [UnityTest] public IEnumerator SmoothOfflineFreezeAndPlantIsolation()
        {
            p.Health.Components.Soil = 0; p.Health.Value = .2f; store.ReplacePlants(new List<PlantSummary> { p });
            yield return null; Assert.That(twin.CurrentDroop, Is.LessThan(.1f), "Must not snap to dry target");
            yield return new WaitForSeconds(1); float mid = twin.CurrentDroop; Assert.That(mid, Is.InRange(.1f, .85f));
            store.Apply(new DeviceEvent { PlantId = p.Id, Online = false });
            float frozen = twin.CurrentDroop; yield return new WaitForSeconds(1);
            Assert.That(twin.CurrentDroop, Is.EqualTo(frozen).Within(.0001f), "Offline freezes actual pose immediately");
            store.Apply(new ReadingEvent { PlantId = "plant-02", Online = true, Health = new Health { Value = 1, State = "healthy", Components = new HealthComponents { Soil = 1 } } });
            Assert.That(twin.Target.Greyed, Is.True);
            p.DeviceOnline = true; p.Health = Fixture<PlantSummary>("plant_summary.online").Health;
            store.ReplacePlants(new List<PlantSummary> { p }); yield return new WaitForSeconds(2);
            Assert.That(twin.CurrentDroop, Is.LessThan(frozen));
            UnityEngine.Object.Destroy(root); yield return null;
            Assert.DoesNotThrow(() => store.ReplacePlants(new List<PlantSummary> { p }), "Destroyed controller must unsubscribe");
        }
        [UnityTest] public IEnumerator LowPrefabWorksInEmptySceneAndWaterStopsOffline()
        {
            UnityEngine.Object.Destroy(root); root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Twins/PlantTwin_LOD")); twin = root.GetComponent<PlantTwinController>(); twin.AutoBind = false; twin.Bind(store, p.Id);
            p.Latest.PumpOn = true; store.ReplacePlants(new List<PlantSummary> { p }); yield return null;
            Assert.That(twin.Watering, Is.True); Assert.That(root.GetComponentsInChildren<MeshFilter>().Length, Is.GreaterThan(5));
            store.SetConnection(ConnectionMode.Offline); yield return null;
            Assert.That(twin.Watering, Is.False); Assert.That(twin.Target.HoldPose, Is.True);
            Assert.That(root.GetComponentsInChildren<Camera>().Length, Is.Zero, "Prefab must not carry dashboard camera");
        }
        [UnityTest] public IEnumerator MockPlant02DriesWatersAndRecoversThroughActualEvents()
        {
            using (var mock = new MockGardenApi())
            {
                var initial = mock.GetPlants(System.Threading.CancellationToken.None).Result;
                store.ReplacePlants(initial.Value); twin.Bind(store, "plant-02");
                mock.Event += store.Apply; mock.CommandChanged += store.Apply; mock.Start();
                yield return new WaitForSecondsRealtime(19);
                float dryDroop = twin.CurrentDroop; Color dryColor = twin.CurrentLeafColor;
                Assert.That(dryDroop, Is.GreaterThan(.5f));
                var request = mock.RequestPump("plant-02", "on", 5, System.Threading.CancellationToken.None).Result; Assert.That(request.Ok, Is.True);
                yield return new WaitForSecondsRealtime(.7f); Assert.That(twin.Watering, Is.True, "Accepted mock telemetry must start real particles");
                Assert.That(store.Plant("plant-01").Latest.PumpOn, Is.False);
                yield return new WaitForSecondsRealtime(7);
                Assert.That(twin.Watering, Is.False); Assert.That(twin.CurrentDroop, Is.LessThan(dryDroop * .4f));
                Assert.That(twin.CurrentLeafColor.g - twin.CurrentLeafColor.r, Is.GreaterThan(dryColor.g - dryColor.r));
                Assert.That(store.Plant("plant-02").Latest.Soil, Is.GreaterThan(40));
                File.WriteAllText(TestEvidence.PathFor("phase08/mock-cycle.json"), "{\"result\":\"passed\",\"mock_only\":true,\"observed_dry_droop\":" + dryDroop.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"observed_recovered_droop\":" + twin.CurrentDroop.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"water_particles_started_and_stopped\":true,\"plant01_pump_unchanged\":true}");
                mock.Event -= store.Apply; mock.CommandChanged -= store.Apply;
            }
        }
        [UnityTest] public IEnumerator RenderFourActualMappedStates()
        {
            var camera = new GameObject("TwinEvidenceCamera").AddComponent<Camera>();
            Assert.That(camera.gameObject.scene, Is.EqualTo(isolated));
            var light = new GameObject("TwinEvidenceKey").AddComponent<Light>(); light.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(42, -30, 0); light.intensity = 1.5f;
            light.color = new Color(1, .98f, .94f);
            var fill = new GameObject("TwinEvidenceFill").AddComponent<Light>(); fill.type = LightType.Directional; fill.transform.rotation = Quaternion.Euler(20, 145, 0); fill.intensity = .5f; fill.color = new Color(.91f, .95f, 1);
            RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.55f, .58f, .54f);
            var center = new Vector3(0, .73f, 0); camera.transform.position = center + new Vector3(2.4f, .65f, -3.3f); camera.transform.LookAt(center);
            camera.orthographic = true; camera.orthographicSize = .84f; camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.96f, .96f, .93f);
            var rt = new RenderTexture(768, 960, 24) { antiAliasing = 4 }; rt.Create(); camera.targetTexture = rt;
            foreach (string state in new[] { "fresh", "dry", "disease", "offline", "lod-fresh", "lod-dry", "lod-disease" })
            {
                if (state == "lod-fresh")
                {
                    UnityEngine.Object.Destroy(root);
                    root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("Twins/PlantTwin_LOD")); twin = root.GetComponent<PlantTwinController>(); twin.AutoBind = false; twin.Bind(store, p.Id);
                }
                p = Fixture<PlantSummary>("plant_summary.online");
                if (state.EndsWith("dry")) { p.Health.Value = .15f; p.Health.State = "critical"; p.Health.Components.Soil = 0; p.Health.Components.Temperature = .3f; p.Latest.Temperature = 35; p.Latest.Soil = 20; }
                if (state.EndsWith("disease")) { p.Health.Value = .6f; p.Health.State = "warning"; p.Health.DiseaseCapped = true; }
                store.ReplacePlants(new List<PlantSummary> { p });
                if (state.EndsWith("disease"))
                {
                    var d = Fixture<Diagnosis>("diagnosis.early_blight"); d.PlantId = p.Id; d.Advice.Severity = "high";
                    store.Apply(new DiagnosisEvent { PlantId = p.Id, Diagnosis = d });
                }
                if (state == "offline") store.Apply(new DeviceEvent { PlantId = p.Id, Online = false });
                yield return new WaitForSeconds(5); yield return null;
                Assert.That(isolated.isLoaded && camera, Is.True, "The evidence camera must survive until the " + state + " render.");
                Assert.That(root.scene, Is.EqualTo(isolated));
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
                var prior = RenderTexture.active; RenderTexture.active = rt;
                var image = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); image.Apply();
                var colors = image.GetPixels32(); Assert.That(colors.Count(c => c.g > c.r * 1.1f && c.g > c.b * 1.1f), Is.GreaterThan(state.EndsWith("dry") ? 5 : 100));
                File.WriteAllBytes(TestEvidence.PathFor("phase08/twin-" + state + ".png"), image.EncodeToPNG());
                UnityEngine.Object.Destroy(image); RenderTexture.active = prior;
            }
            camera.targetTexture = null; rt.Release(); UnityEngine.Object.Destroy(rt); UnityEngine.Object.Destroy(camera.gameObject); UnityEngine.Object.Destroy(light.gameObject); UnityEngine.Object.Destroy(fill.gameObject);
        }
    }
}
