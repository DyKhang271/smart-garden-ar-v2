using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SmartGarden.Core;
using SmartGarden.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    public sealed class NavigationRenderingTests
    {
        int previousMock; bool hadMock;
        GardenAppView View => UnityEngine.Object.FindFirstObjectByType<GardenAppView>();
        Button Button(string name) => View.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            hadMock = PlayerPrefs.HasKey("sg.v2.mock"); previousMock = PlayerPrefs.GetInt("sg.v2.mock", 1);
            PlayerPrefs.SetInt("sg.v2.mock", 1);
            NavigationState.MainPage = "Garden"; NavigationState.SelectedPlantId = "plant-01";
            SceneManager.LoadScene("Bootstrap"); yield return Ready("Main");
            Assert.That(ServiceLocator.App.Config.useMock, Is.True, "All tests must use mock; never actuate a real device.");
        }
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (ServiceLocator.App != null) UnityEngine.Object.Destroy(ServiceLocator.App.gameObject);
            if (hadMock) PlayerPrefs.SetInt("sg.v2.mock", previousMock); else PlayerPrefs.DeleteKey("sg.v2.mock");
            SceneManager.CreateScene("NavigationTestCleanup"); yield return null;
        }
        static IEnumerator Ready(string name)
        {
            float deadline = Time.realtimeSinceStartup + 15;
            while (SceneManager.GetActiveScene().name != name || UnityEngine.Object.FindFirstObjectByType<GardenAppView>() == null || ServiceLocator.App?.Store?.Plants.Count() != 2)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline), "Scene readiness timeout: " + name);
                yield return null;
            }
            yield return null; yield return null; yield return null;
        }
        void AssertModelVisible(string imageName)
        {
            var image = View.GetComponentsInChildren<RawImage>(true).Single(r => r.name == imageName);
            Assert.That(image.gameObject.activeInHierarchy, Is.True, imageName);
            Assert.That(image.color.a, Is.GreaterThan(.9f), imageName + " alpha");
            var texture = image.texture as RenderTexture;
            Assert.That(texture, Is.Not.Null, imageName + " RenderTexture"); Assert.That(texture.IsCreated(), Is.True);
            Assert.That(UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude).Count(c => c.name == "V3PortraitCamera"), Is.EqualTo(1));
            var old = RenderTexture.active; RenderTexture.active = texture;
            var readback = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
            readback.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0); readback.Apply(); RenderTexture.active = old;
            int green = readback.GetPixels32().Count(c => c.a > 30 && c.g > c.r * 1.15f && c.g > c.b * 1.15f);
            UnityEngine.Object.Destroy(readback);
            Assert.That(green, Is.GreaterThan(1000), imageName + " must contain rendered green leaves, not an empty GPU texture.");
        }
        [UnityTest]
        public IEnumerator MockPumpConfirmationEffectOffAndCooldownSurviveNavigation()
        {
            View.Select("plant-02"); yield return null;
            var slider = View.GetComponentsInChildren<Slider>(true).Single(s => s.name == "DurationSlider"); slider.value = 30;
            Button("PumpOn").onClick.Invoke(); yield return null;
            Assert.That(ServiceLocator.Store.LastCommand("plant-02"), Is.Null, "Confirmation must not send ON.");
            Button("ModalConfirm").onClick.Invoke();
            float until = Time.realtimeSinceStartup + 5;
            while (ServiceLocator.Store.LastCommand("plant-02")?.Status != "accepted") { Assert.That(Time.realtimeSinceStartup, Is.LessThan(until)); yield return null; }
            yield return new WaitForSeconds(.6f);
            var effects = View.GetComponentsInChildren<WateringEffect>(true);
            Assert.That(effects.Single(e => e.name == "V3Plantplant-02Water").IsWatering, Is.True);
            Assert.That(effects.Single(e => e.name == "V3Plantplant-01Water").IsWatering, Is.False);
            Assert.That(Button("PumpOn").interactable, Is.False); Assert.That(Button("PumpOff").interactable, Is.True);
            var duplicate = ServiceLocator.App.Pump("plant-02", "on", 1, System.Threading.CancellationToken.None);
            while (!duplicate.IsCompleted) yield return null;
            Assert.That(duplicate.Result.Ok, Is.False, "No duplicate ON while busy.");
            Button("PumpOff").onClick.Invoke();
            until = Time.realtimeSinceStartup + 5;
            while (ServiceLocator.Store.Plant("plant-02").Latest.PumpOn) { Assert.That(Time.realtimeSinceStartup, Is.LessThan(until)); yield return null; }
            yield return new WaitForSeconds(.6f);
            Assert.That(ServiceLocator.Store.RetryAfter("plant-02"), Is.InRange(55, 60));
            Assert.That(Button("PumpOn").interactable, Is.False); Assert.That(Button("PumpOff").interactable, Is.True);
            Button("TabAR").onClick.Invoke(); yield return Ready("AR"); Button("TabDetail").onClick.Invoke(); yield return Ready("Main");
            Assert.That(Button("PumpOn").interactable, Is.False, "Cooldown persists across scenes.");
            Assert.That(Button("PumpOff").interactable, Is.True, "OFF bypasses cooldown.");
            View.Select("plant-01"); yield return null;
            slider = View.GetComponentsInChildren<Slider>(true).Single(s => s.name == "DurationSlider"); slider.value = 1;
            Button("PumpOn").onClick.Invoke(); Button("ModalConfirm").onClick.Invoke();
            until = Time.realtimeSinceStartup + 6;
            while (ServiceLocator.Store.LastCommand("plant-01")?.Status != "done") { Assert.That(Time.realtimeSinceStartup, Is.LessThan(until)); yield return null; }
            Assert.That(ServiceLocator.Store.RetryAfter("plant-01"), Is.InRange(58, 60));
            View.Select("plant-02"); View.Select("plant-01"); View.Select("plant-02"); yield return new WaitForSeconds(.6f);
            Assert.That(ServiceLocator.Store.Readings("plant-02"), Is.Not.Null); Assert.That(View.SelectedPlant, Is.EqualTo("plant-02"));
            Debug.Log("MOCK_UI_PASS: confirmation, accepted/done, isolated effect, OFF while busy/cooldown, no duplicate ON, cooldown across AR, rapid plant selection.");
        }
        [UnityTest]
        public IEnumerator ArTabsReturnToMainWithModelsAndSelection()
        {
            var store = ServiceLocator.Store;
            AssertModelVisible("V3Plantplant-01"); AssertModelVisible("V3Plantplant-02");
            foreach (var destination in new[] { "Garden", "Detail", "Settings", "Garden" })
            {
                View.Select("plant-02"); yield return null;
                Button("TabAR").onClick.Invoke(); yield return Ready("AR");
                Assert.That(View.arPlaceholder, Is.True);
                Button("Tab" + destination).onClick.Invoke(); yield return Ready("Main");
                Assert.That(View.arPlaceholder, Is.False); Assert.That(View.CurrentPage, Is.EqualTo(destination));
                Assert.That(View.SelectedPlant, Is.EqualTo("plant-02")); Assert.That(ServiceLocator.Store, Is.SameAs(store));
                if (destination == "Garden") { AssertModelVisible("V3Plantplant-01"); AssertModelVisible("V3Plantplant-02"); AssertModelVisible("V3Mapplant-01"); AssertModelVisible("V3Mapplant-02"); }
                if (destination == "Detail") AssertModelVisible("TwinViewport");
            }
            Button("TabAR").onClick.Invoke(); yield return Ready("AR"); Button("ARBack").onClick.Invoke(); yield return Ready("Main");
            Assert.That(View.CurrentPage, Is.EqualTo("Garden")); AssertModelVisible("V3Plantplant-02");
            string path = Path.GetFullPath("../evidence/runtime-garden-after-ar.png"); ScreenCapture.CaptureScreenshot(path);
            for (int i = 0; i < 12; i++) yield return null;
            Debug.Log("NAVIGATION_RENDERING_PASS: Main/AR/Garden/Detail/Settings/ARBack; green GPU leaves and both map models; mock only.");
        }
    }
}
