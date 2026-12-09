using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Twin;
using SmartGarden.UI;
using SmartGarden.Util;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    public partial class FruitPhotoRuntimeTests
    {
        static bool BeforeReadability => Environment.GetEnvironmentVariable("SG_AR_READABILITY_BASELINE") == "1";

        [UnityTest]
        public IEnumerator ArReadabilityRendersMatchingProfilesWithCriticalStopAndFruitReview()
        {
            bool originalTheme = Palette.IsLight;
            const string themeKey = "sg.v2.theme";
            bool hadTheme = PlayerPrefs.HasKey(themeKey);
            var results = new JArray();
            try
            {
                foreach (var (height, density, screenDp) in new[] { (1600, 3.375f, 320), (1600, 3f, 360), (1920, 3.375f, 320), (1920, 3f, 360) })
                foreach (bool light in new[] { true, false })
                {
                    SetReadabilityTheme(light);
                    float fontScale = (light == (screenDp == 320)) ? 1.3f : 1f;
                    string profile = height + "-" + screenDp + "dp-" + (light ? "light" : "dark") + "-" + (fontScale > 1 ? "large" : "normal");
                    var runtime = Runtime();
                    var camera = Own(new GameObject("AR readability UI", typeof(Camera))).GetComponent<Camera>();
                    var output = Asset(new RenderTexture(1080, height, 24));
                    output.Create();
                    camera.targetTexture = output;
                    ConfigureUiCamera(runtime, camera);
                    var hud = Get<Canvas>(runtime, "hud");
                    PrepareReadabilityProfile(runtime, camera, height, density, fontScale);
                    var raw = Asset(new Texture2D(2, 2));
                    Assert.That(raw.LoadImage(File.ReadAllBytes(Fixture("raw_IMG_1246.png"))), Is.True);
                    var background = new GameObject("Simulated camera photograph", typeof(RectTransform), typeof(RawImage));
                    background.layer = 5;
                    background.transform.SetParent(hud.transform, false);
                    background.transform.SetAsFirstSibling();
                    GardenAppView.Stretch((RectTransform)background.transform);
                    var photo = background.GetComponent<RawImage>();
                    photo.texture = raw;
                    photo.raycastTarget = false;
                    float crop = (1080f / height) / ((float)raw.width / raw.height);
                    photo.uvRect = new Rect((1 - crop) * .5f, 0, crop, 1);
                    var modelOutput = Asset(new RenderTexture(1080, height, 24, RenderTextureFormat.ARGB32));
                    modelOutput.Create();
                    var ar = AddReadabilityCamera(runtime, height, modelOutput);
                    var model = new GameObject("Simulated 3D plant render", typeof(RectTransform), typeof(RawImage));
                    model.layer = 5;
                    model.transform.SetParent(hud.transform, false);
                    model.transform.SetSiblingIndex(1);
                    GardenAppView.Stretch((RectTransform)model.transform);
                    model.GetComponent<RawImage>().texture = modelOutput;
                    model.GetComponent<RawImage>().raycastTarget = false;
                    var store = Get<GardenStore>(runtime, "store");
                    var plants = AddReadabilityPlants(runtime, store);
                    var events = EventSystem.current ?? Own(new GameObject("AR readability event system", typeof(EventSystem))).GetComponent<EventSystem>();
                    Call(runtime, "PromotePanelsToHud");
                    ArTwinPresentation.AddLighting(runtime.transform, ar.transform);
                    Call(runtime, "OnTracking", 0, true);
                    Call(runtime, "SelectScreenPot", 0);
                    yield return null;
                    UpdateReadability(runtime);
                    var toggle = Get<Button>(runtime, "sheetToggle");
                    var stop = Get<Button[]>(runtime, "stopButtons")[0];
                    var stopText = stop.GetComponentInChildren<TMP_Text>();
                    var toggleText = Get<TMP_Text>(runtime, "sheetToggleLabel");
                    var capture = Get<Button[]>(runtime, "captureButtons")[0];
                    var safe = ReadabilityPixelRect((RectTransform)hud.transform.Find("AR safe controls"), camera);
                    var result = new JObject {
                        ["profile"] = profile, ["densityPixelsPerDp"] = density, ["fontScale"] = fontScale,
                        ["simulatedCamera"] = true, ["usedPlatformPreviewInput"] = !BeforeReadability,
                        ["safePixels"] = RectJson(safe)
                    };
                    toggleText.ForceMeshUpdate();
                    result["collapse"] = ReadabilityControl(toggle, toggleText, camera, density);
                    result["expandedSheet"] = RectJson(ReadabilityPixelRect(Get<RectTransform[]>(runtime, "screenFrames")[0], camera));
                    result["captureEntrance"] = RectJson(ReadabilityPixelRect((RectTransform)capture.transform, camera));
                    SaveReadability(camera, ar, output, modelOutput, profile + "-expanded");
                    if (!BeforeReadability)
                    {
                        Assert.That(toggleText.isTextTruncated, Is.False, profile);
                        Assert.That(toggleText.GetPreferredValues(toggleText.text).x, Is.LessThanOrEqualTo(toggleText.rectTransform.rect.width + .5f), profile);
                        AssertReadabilityHit(toggle, camera, events);
                        var boardTitle = Get<TMP_Text[]>(runtime, "anchorText")[0];
                        Assert.That(boardTitle.GetPreferredValues(plants[0].Name).x, Is.LessThan(boardTitle.rectTransform.rect.width));
                        Assert.That(boardTitle.text, Is.EqualTo(plants[0].Name), "Use the board's available width for plant identity.");
                    }

                    plants[0].Latest.PumpOn = true;
                    UpdateReadability(runtime);
                    stopText.ForceMeshUpdate();
                    result["runningStop"] = ReadabilityControl(stop, stopText, camera, density);
                    SaveReadability(camera, ar, output, modelOutput, profile + "-running-stop");
                    if (!BeforeReadability) AssertCriticalReadabilityStop(stop, plants[0], camera, events, density, safe);

                    plants[0].Latest.PumpOn = false;
                    store.Apply(new CommandStatus {
                        CommandId = Guid.NewGuid().ToString(), PlantId = plants[0].Id, Action = "on",
                        Status = "timeout", Duration = 30, RequestedAt = DateTimeOffset.UtcNow, AckedAt = DateTimeOffset.UtcNow,
                        Binding = PumpBinding.From(plants[0])
                    });
                    Call(runtime, "OnTracking", 0, false);
                    Call(runtime, "OnTracking", 1, true);
                    Call(runtime, "SelectScreenPot", 1);
                    UpdateReadability(runtime);
                    stopText.ForceMeshUpdate();
                    result["lostMarkerStop"] = ReadabilityControl(stop, stopText, camera, density);
                    SaveReadability(camera, ar, output, modelOutput, profile + "-lost-marker-stop");
                    if (!BeforeReadability)
                    {
                        AssertCriticalReadabilityStop(stop, plants[0], camera, events, density, safe);
                        var frames = Get<RectTransform[]>(runtime, "screenFrames");
                        Assert.That(frames[0].gameObject.activeInHierarchy, Is.False, "A lost marker cannot keep its own sheet open.");
                        Assert.That(frames[1].gameObject.activeInHierarchy, Is.True);
                        var tracking = frames[1].GetComponentsInChildren<TMP_Text>().Single(t => t.name == "Tracking state");
                        Assert.That(tracking.text, Does.Contain(plants[1].MarkerId));
                        Assert.That(Get<RectTransform[]>(runtime, "screenFooters")[0].GetComponentsInChildren<TMP_Text>()
                            .Single(t => t.name == "Pump message").text, Does.Contain("Chưa xác nhận"));
                    }

                    Call(runtime, "BeginFruitPhoto", 1);
                    UpdateReadability(runtime);
                    stopText.ForceMeshUpdate();
                    result["framingCrop"] = RectJson(ReadabilityPixelRect(Get<RectTransform>(runtime, "captureFrame"), camera));
                    SaveReadability(camera, ar, output, modelOutput, profile + "-framing-stop");
                    if (!BeforeReadability)
                    {
                        AssertCriticalReadabilityStop(stop, plants[0], camera, events, density, safe);
                        AssertReadabilityHit(Get<Button>(runtime, "captureShutter"), camera, events);
                    }

                    var marks = ReadabilityCachedFruitMarks();
                    var before = JsonUtility.ToJson(new FruitPhotoSnapshot { marks = marks });
                    Set(runtime, "pendingFruit", new FruitPhotoSnapshot { plantId = plants[1].Id, marks = marks });
                    Set(runtime, "fruitReviewTexture", Photo("raw_IMG_1246.png"));
                    Call(runtime, "ShowFruitReview");
                    Get<Button>(runtime, "fruitEdit").onClick.Invoke();
                    Call(runtime, "StepFruit", -1);
                    UpdateReadability(runtime);
                    stopText.ForceMeshUpdate();
                    var selection = Get<TMP_Text>(runtime, "fruitSelection");
                    selection.ForceMeshUpdate();
                    var photoPixels = ReadabilityPixelRect(Get<RawImage>(runtime, "fruitImage").rectTransform, camera);
                    var badgeObjects = Get<List<GameObject>>(runtime, "fruitMarkerObjects");
                    result["fruitSelection"] = new JObject {
                        ["text"] = selection.text, ["rect"] = RectJson(ReadabilityPixelRect(selection.rectTransform, camera)),
                        ["image"] = RectJson(photoPixels),
                        ["viewport"] = RectJson(ReadabilityPixelRect(Get<GameObject>(runtime, "fruitReview").GetComponentInChildren<ScrollRect>().viewport, camera)),
                        ["count"] = marks.Count,
                        ["visibleNumberedBadges"] = badgeObjects.Count(badge => badge.GetComponentInChildren<TMP_Text>().enabled)
                    };
                    SaveReadability(camera, ar, output, modelOutput, profile + "-fruit24-edit-stop");
                    if (!BeforeReadability)
                    {
                        AssertCriticalReadabilityStop(stop, plants[0], camera, events, density, safe);
                        Assert.That(selection.text, Does.Contain("Quả 24 / 24"));
                        var scroll = Get<GameObject>(runtime, "fruitReview").GetComponentInChildren<ScrollRect>();
                        Assert.That(safe.Contains(ReadabilityPixelRect(selection.rectTransform, camera).center));
                        Assert.That(selection.GetComponentInParent<ScrollRect>(), Is.Null);
                        Assert.That(ReadabilityPixelRect(selection.rectTransform, camera).yMin,
                            Is.GreaterThanOrEqualTo(ReadabilityPixelRect(scroll.viewport, camera).yMax));
                        AssertReadabilityHit(Get<Button>(runtime, "fruitPrevious"), camera, events);
                        AssertReadabilityHit(Get<Button>(runtime, "fruitNext"), camera, events);
                        if (photoPixels.width < 270)
                        {
                            Assert.That(badgeObjects.Count, Is.EqualTo(24));
                            Assert.That(badgeObjects.Count(badge => badge.GetComponentInChildren<TMP_Text>().enabled), Is.EqualTo(1),
                                "A crowded 24-fruit photo should show only the selected number.");
                            var selectedBadge = badgeObjects[23].GetComponent<Button>();
                            Assert.That(selectedBadge.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("24"));
                            AssertReadabilityHit(selectedBadge, camera, events);
                            RaycastReadabilityClick(ReadabilityPixelRect((RectTransform)selectedBadge.transform, camera).center, events);
                            Assert.That(Get<int>(runtime, "selectedFruit"), Is.EqualTo(23));
                        }
                    }
                    Assert.That(JsonUtility.ToJson(new FruitPhotoSnapshot { marks = marks }), Is.EqualTo(before));
                    results.Add(result);
                    File.WriteAllText(TestEvidence.PathFor("ar/profile-metrics.json"), results.ToString());
                    hud.gameObject.SetActive(false);
                    runtime.gameObject.SetActive(false);
                    camera.gameObject.SetActive(false);
                    ar.gameObject.SetActive(false);
                    output.Release();
                    modelOutput.Release();
                }
            }
            finally
            {
                SetReadabilityTheme(originalTheme);
                if (!hadTheme) PlayerPrefs.DeleteKey(themeKey);
            }
        }

        [UnityTest]
        public IEnumerator ArReadabilityNearbyFruitTapsSelectAdjacentFruitAndAddOnlyWhenArmed()
        {
            if (BeforeReadability) Assert.Ignore("The baseline capture has no nearest-fruit selection.");
            var runtime = Runtime();
            var camera = Own(new GameObject("Precise fruit tap camera", typeof(Camera))).GetComponent<Camera>();
            var output = Asset(new RenderTexture(1080, 1600, 24));
            output.Create();
            camera.targetTexture = output;
            ConfigureUiCamera(runtime, camera);
            PrepareReadabilityProfile(runtime, camera, 1600, 3.375f, 1.3f);
            var events = EventSystem.current ?? Own(new GameObject("Precise fruit tap events", typeof(EventSystem))).GetComponent<EventSystem>();
            var fixture = ReadabilityCachedFruitMarks();
            var closePair = (from a in Enumerable.Range(0, fixture.Count)
                             from b in Enumerable.Range(a + 1, fixture.Count - a - 1)
                             let distance = (FruitCenter(fixture[a]) - FruitCenter(fixture[b])).sqrMagnitude
                             where distance > .0001f
                             orderby distance
                             select new[] { a, b }).First();
            var dense = Enumerable.Range(0, 510).Select(i => new FruitMark {
                x = .37f + .6f * (i % 30) / 29, y = .10f + .8f * (i / 30) / 16,
                radius = .018f, color = i % 3
            }).ToList();
            dense.InsertRange(0, new[] {
                new FruitMark { x = .17f, y = .60f, radius = .025f, color = 2 },
                new FruitMark { x = .19f, y = .62f, radius = .025f, color = 0 }
            });
            var observations = new JArray();
            foreach (var scenario in new[] { (name: "cached24", marks: fixture, pair: closePair), (name: "dense512", marks: dense, pair: new[] {0, 1}) })
            {
                var before = JsonUtility.ToJson(new FruitPhotoSnapshot { marks = scenario.marks });
                Set(runtime, "pendingFruit", new FruitPhotoSnapshot { plantId = Id, marks = scenario.marks });
                Set(runtime, "fruitReviewTexture", Photo("raw_IMG_1246.png"));
                Call(runtime, "ShowFruitReview");
                if (scenario.marks.Count == 24)
                {
                    for (int i = 0; i < scenario.pair.Length; i++)
                    {
                        yield return null;
                        Canvas.ForceUpdateCanvases();
                        int index = scenario.pair[i];
                        var badge = Get<List<GameObject>>(runtime, "fruitMarkerObjects")[index].GetComponent<Button>();
                        AssertReadabilityHit(badge, camera, events);
                        RaycastReadabilityClick(ReadabilityPixelRect((RectTransform)badge.transform, camera).center, events);
                        Assert.That(Get<int>(runtime, "selectedFruit"), Is.EqualTo(index), "A visible badge must select its own fruit before and during editing.");
                    }
                }
                else Get<Button>(runtime, "fruitEdit").onClick.Invoke();
                yield return null;
                Canvas.ForceUpdateCanvases();
                var image = Get<RawImage>(runtime, "fruitImage").rectTransform;
                var imageRect = ReadabilityPixelRect(image, camera);
                Vector2 a = FruitCenter(scenario.marks[scenario.pair[0]]);
                Vector2 b = FruitCenter(scenario.marks[scenario.pair[1]]);
                float separation = Vector2.Scale(b - a, imageRect.size).magnitude;
                Assert.That(separation / 3.375f, Is.LessThan(20), "The pair must be close in the rendered photo.");
                var taps = new JArray();
                for (int i = 0; i < 2; i++)
                {
                    // Both taps are deliberately off-center and remain close to both competing fruits.
                    Vector2 offsetTap = Vector2.Lerp(a, b, i == 0 ? .20f : .80f);
                    Vector2 pixel = ReadabilityImagePoint(image, camera, offsetTap);
                    RaycastReadabilityClick(pixel, events);
                    Assert.That(Get<int>(runtime, "selectedFruit"), Is.EqualTo(scenario.pair[i]), scenario.name);
                    Assert.That(Get<TMP_Text>(runtime, "fruitSelection").text,
                        Does.Contain($"Quả {scenario.pair[i] + 1} / {scenario.marks.Count}"));
                    taps.Add(new JObject { ["xPx"] = pixel.x, ["yPx"] = pixel.y, ["selected"] = scenario.pair[i] + 1 });
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                }
                int selected = Get<int>(runtime, "selectedFruit");
                var next = Get<Button>(runtime, "fruitNext");
                RaycastReadabilityClick(ReadabilityPixelRect((RectTransform)next.transform, camera).center, events);
                Assert.That(Get<int>(runtime, "selectedFruit"), Is.EqualTo((selected + 1) % scenario.marks.Count));
                var previous = Get<Button>(runtime, "fruitPrevious");
                RaycastReadabilityClick(ReadabilityPixelRect((RectTransform)previous.transform, camera).center, events);
                Assert.That(Get<int>(runtime, "selectedFruit"), Is.EqualTo(selected));
                Assert.That(JsonUtility.ToJson(new FruitPhotoSnapshot { marks = scenario.marks }), Is.EqualTo(before));
                SaveReadability(camera, null, output, null, "taps-" + scenario.name);
                var observed = new JObject {
                    ["input"] = scenario.name, ["originalCount"] = scenario.marks.Count, ["nearestTapCount"] = scenario.marks.Count,
                    ["separationDp"] = separation / 3.375f, ["taps"] = taps, ["imagePixels"] = RectJson(imageRect),
                    ["screenPixelOrigin"] = "bottom-left"
                };
                observations.Add(observed);
                if (scenario.marks.Count == 24)
                {
                    // A missed selection is inert. An intentional addition then works within the same radius as selection.
                    Vector2 blank = ReadabilityImagePoint(image, camera, new Vector2(.04f, .1f));
                    RaycastReadabilityClick(blank, events);
                    Assert.That(scenario.marks, Has.Count.EqualTo(24));
                    var add = Get<Button>(runtime, "fruitAdd");
                    RaycastReadabilityClick(ReadabilityPixelRect((RectTransform)add.transform, camera).center, events);
                    Assert.That(Get<bool>(runtime, "addingFruit"), Is.True);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    SaveReadability(camera, null, output, null, "adding-cached24");
                    Vector2 near = Vector2.Lerp(a, b, .2f);
                    RaycastReadabilityClick(ReadabilityImagePoint(image, camera, near), events);
                    Assert.That(scenario.marks, Has.Count.EqualTo(25));
                    Assert.That(FruitCenter(scenario.marks[24]).x, Is.EqualTo(near.x).Within(.001f));
                    Assert.That(FruitCenter(scenario.marks[24]).y, Is.EqualTo(near.y).Within(.001f));
                    Assert.That(Get<bool>(runtime, "addingFruit"), Is.False);
                    observed["countAfterExplicitNearAdd"] = scenario.marks.Count;
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    RaycastReadabilityClick(ReadabilityPixelRect((RectTransform)add.transform, camera).center, events);
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    var badge = (RectTransform)Get<List<GameObject>>(runtime, "fruitMarkerObjects")[scenario.pair[0]].transform;
                    var badgeTap = ReadabilityPixelRect(badge, camera).center;
                    Assert.That(TopReadabilityHit(badgeTap, events).gameObject, Is.EqualTo(image.gameObject),
                        "Armed addition must reach the image through an existing numbered badge.");
                    RaycastReadabilityClick(badgeTap, events);
                    Assert.That(scenario.marks, Has.Count.EqualTo(26));
                    Assert.That(JsonUtility.ToJson(new FruitPhotoSnapshot { marks = scenario.marks.Take(24).ToList() }), Is.EqualTo(before));
                    observed["countAfterArmedBadgeTap"] = scenario.marks.Count;
                }
                Call(runtime, "CancelPhotoCapture");
                Set(runtime, "selectedPlantId", Id);
                Set(runtime, "selectedTarget", 0);
            }
            File.WriteAllText(TestEvidence.PathFor("ar/near-taps.json"), observations.ToString());
            output.Release();
        }

        [UnityTest]
        public IEnumerator ArReadabilityTopmostStopAfterMarkerLossSendsOnlyMockOffToItsOwner()
        {
            if (BeforeReadability) Assert.Ignore("The baseline profile capture separately verifies the old stop geometry.");
            const string mockKey = "sg.v2.mock";
            bool hadMock = PlayerPrefs.HasKey(mockKey);
            int originalMock = PlayerPrefs.GetInt(mockKey, 1);
            PlayerPrefs.SetInt(mockKey, 1);
            try
            {
                Assert.That(ServiceLocator.App, Is.Null);
                var app = Own(new GameObject("AR readability Mock App")).AddComponent<AppBootstrap>();
                float deadline = Time.realtimeSinceStartup + 10;
                while (app.Store?.Plants.Count() != 2)
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline));
                    yield return null;
                }
                Assert.That(app.Config.useMock, Is.True);
                Assert.That(app.Api, Is.TypeOf<MockGardenApi>());
                var runtime = Runtime();
                Set(runtime, "app", app);
                Set(runtime, "store", app.Store);
                var camera = Own(new GameObject("Mock stop rendered controls", typeof(Camera))).GetComponent<Camera>();
                var output = Asset(new RenderTexture(1080, 1600, 24));
                output.Create();
                camera.targetTexture = output;
                ConfigureUiCamera(runtime, camera);
                PrepareReadabilityProfile(runtime, camera, 1600, 3.375f, 1.3f);
                AddReadabilityCamera(runtime, 1600, output);
                var plants = AddReadabilityPlants(runtime, app.Store, "plant-01", "plant-02");
                var events = EventSystem.current ?? Own(new GameObject("Mock stop events", typeof(EventSystem))).GetComponent<EventSystem>();
                Call(runtime, "PromotePanelsToHud");
                Call(runtime, "OnTracking", 0, true);
                Call(runtime, "SelectScreenPot", 0);
                UpdateReadability(runtime);
                Call(runtime, "ConfirmPump", 0);
                Assert.That(app.Store.LastCommand(plants[0].Id), Is.Null, "Opening confirmation cannot start the pump.");
                var dialog = Get<GameObject>(runtime, "pumpDialog");
                Assert.That(dialog.activeInHierarchy, Is.True);
                var slider = Get<Slider>(runtime, "durationSlider");
                Assert.That(slider.maxValue, Is.EqualTo(30));
                slider.value = 30;
                var confirm = dialog.GetComponentsInChildren<Button>().Single(b => b.name == "Button Tưới thử");
                confirm.onClick.Invoke();
                deadline = Time.realtimeSinceStartup + 5;
                while (app.Store.LastCommand(plants[0].Id)?.Status != "accepted")
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline));
                    yield return null;
                }
                var uncertain = Json.Clone(app.Store.LastCommand(plants[0].Id));
                uncertain.Status = "timeout";
                app.Store.Apply(uncertain);
                Call(runtime, "OnTracking", 0, false);
                Call(runtime, "OnTracking", 1, true);
                Call(runtime, "SelectScreenPot", 1);
                Call(runtime, "BeginFruitPhoto", 1);
                yield return null;
                UpdateReadability(runtime);
                SaveReadability(camera, null, output, null, "mock-stop-before-off");
                var stop = Get<Button[]>(runtime, "stopButtons")[0];
                AssertCriticalReadabilityStop(stop, plants[0], camera, events, 3.375f,
                    ReadabilityPixelRect((RectTransform)Get<Canvas>(runtime, "hud").transform.Find("AR safe controls"), camera));
                RaycastReadabilityClick(ReadabilityPixelRect((RectTransform)stop.transform, camera).center, events);
                deadline = Time.realtimeSinceStartup + 5;
                while (app.Store.LastCommand(plants[0].Id)?.Action != "off" || app.Store.LastCommand(plants[0].Id)?.Status != "done")
                {
                    Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline));
                    yield return null;
                }
                Assert.That(app.Store.LastCommand(plants[1].Id), Is.Null);
                Assert.That(app.Store.CanStartPump(plants[0].Id), Is.False);
                Assert.That(Get<string>(runtime, "selectedPlantId"), Is.EqualTo(plants[1].Id));
                output.Release();
            }
            finally
            {
                if (hadMock) PlayerPrefs.SetInt(mockKey, originalMock);
                else PlayerPrefs.DeleteKey(mockKey);
            }
        }

        static void SetReadabilityTheme(bool light)
        {
            typeof(Palette).GetMethod("SaveTheme", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                .Invoke(null, new object[] { light });
        }

        static Vector2 FruitCenter(FruitMark mark) => new Vector2(mark.x, mark.y);

        static Vector2 ReadabilityImagePoint(RectTransform image, Camera camera, Vector2 point)
        {
            var rect = image.rect;
            var local = new Vector2(Mathf.Lerp(rect.xMin, rect.xMax, point.x), Mathf.Lerp(rect.yMin, rect.yMax, point.y));
            return camera.WorldToScreenPoint(image.TransformPoint(local));
        }

        static List<FruitMark> ReadabilityCachedFruitMarks()
        {
            string root = Environment.GetEnvironmentVariable("SG_TEST_PROJECT_ROOT") ?? Path.Combine(Application.dataPath, "../../..");
            string path = Path.Combine(root, "unity/evidence/fruit-count-20261030/modern-final-r2/fruit-photo/raw_IMG_1246.png-candidates.json");
            var marks = JObject.Parse(File.ReadAllText(path))["marks"].ToObject<List<FruitMark>>();
            Assert.That(marks.Count, Is.EqualTo(24));
            return marks;
        }

        void PrepareReadabilityProfile(ArGardenRuntime runtime, Camera camera, int height, float density, float fontScale)
        {
            var hud = Get<Canvas>(runtime, "hud");
            camera.orthographicSize = height * .5f;
            ((RectTransform)hud.transform).sizeDelta = new Vector2(1080, height);
            foreach (var safe in hud.GetComponentsInChildren<SmartGarden.UI.SafeArea>(true))
            {
                var rect = (RectTransform)safe.transform;
                rect.offsetMin = new Vector2(0, 16 * density);
                rect.offsetMax = new Vector2(0, -24 * density);
            }
            typeof(ArGardenRuntime).GetField("previewDensity", Flags)?.SetValue(runtime, density);
            typeof(ArGardenRuntime).GetField("previewFontScale", Flags)?.SetValue(runtime, fontScale);
            Canvas.ForceUpdateCanvases();
        }

        Camera AddReadabilityCamera(ArGardenRuntime runtime, int height, RenderTexture output)
        {
            var camera = Own(new GameObject("Simulated AR tracking camera", typeof(Camera))).GetComponent<Camera>();
            camera.enabled = false;
            camera.fieldOfView = 60;
            camera.nearClipPlane = .01f;
            camera.aspect = 1080f / height;
            camera.cullingMask = 1 << ArTwinPresentation.Layer;
            camera.transform.position = new Vector3(0, .12f, -.5f);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = false;
            camera.targetTexture = output;
            Set(runtime, "arCamera", camera);
            return camera;
        }

        PlantSummary[] AddReadabilityPlants(ArGardenRuntime runtime, GardenStore store, string firstId = Id, string secondId = OtherId)
        {
            var plant = Json.Read<PlantSummary>(Resources.Load<TextAsset>("Fixtures/plant_summary.online").text);
            plant.Id = firstId;
            plant.MarkerId = "pot-01";
            plant.Name = "Cà chua bên ban công phía đông";
            plant.Latest.Time = DateTimeOffset.UtcNow;
            var other = Json.Clone(plant);
            other.Id = secondId;
            other.MarkerId = "pot-02";
            other.Name = "Cà chua bên ban công phía tây";
            other.DeviceId = "esp32-02";
            store.ReplacePlants(new List<PlantSummary> { plant, other });
            store.SetConnection(ConnectionMode.Mock);
            var targets = Get<Array>(runtime, "targets");
            for (int i = 0; i < 2; i++)
            {
                string id = i == 0 ? firstId : secondId;
                string markerId = "pot-0" + (i + 1);
                var marker = Own(new GameObject("Simulated " + markerId));
                marker.transform.localScale = Vector3.one * .08f;
                marker.transform.position = new Vector3(i == 0 ? -.03f : .05f, .20f, .12f);
                var controller = Own(new GameObject("Disabled controller " + markerId)).AddComponent(targets.GetType().GetElementType());
                ((Behaviour)controller).enabled = false;
                targets.SetValue(controller, i);
                ArTestProfile.Bind(runtime, id, i, markerId);
                var metric = ArMarkerSpace.CreateMetricRoot(marker.transform, .08f);
                Get<Transform[]>(runtime, "slotRoots")[i] = metric;
                Call(runtime, "BuildAnchor", i, markerId, metric);
                var twin = Twin("PlantTwin_LOD", id);
                twin.transform.SetParent(metric, false);
                ArTwinPresentation.Configure(twin.gameObject);
                twin.Bind(store, id);
                Get<GameObject[]>(runtime, "twins")[i] = twin.gameObject;
                Call(runtime, "BuildTwinControl", i);
                Get<bool[]>(runtime, "detailLoading")[i] = true;
            }
            return new[] { plant, other };
        }

        static void UpdateReadability(ArGardenRuntime runtime)
        {
            Set(runtime, "nextPanelLayout", 0f);
            Call(runtime, "RefreshAll");
            Call(runtime, "Update");
            Canvas.ForceUpdateCanvases();
        }

        static Rect ReadabilityPixelRect(RectTransform rect, Camera camera)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(camera.WorldToScreenPoint(corners[0]).x, camera.WorldToScreenPoint(corners[0]).y,
                camera.WorldToScreenPoint(corners[2]).x, camera.WorldToScreenPoint(corners[2]).y);
        }

        static JObject RectJson(Rect rect) => new JObject {
            ["x"] = rect.x, ["y"] = rect.y, ["width"] = rect.width, ["height"] = rect.height
        };

        static JObject ReadabilityControl(Button control, TMP_Text label, Camera camera, float density)
        {
            var rect = ReadabilityPixelRect((RectTransform)control.transform, camera);
            return new JObject {
                ["rect"] = RectJson(rect), ["widthDp"] = rect.width / density, ["heightDp"] = rect.height / density,
                ["label"] = label.text, ["truncated"] = label.isTextTruncated,
                ["labelRect"] = RectJson(ReadabilityPixelRect(label.rectTransform, camera)),
                ["preferredLabelWidth"] = label.GetPreferredValues(label.text).x
            };
        }

        static void AssertCriticalReadabilityStop(Button stop, PlantSummary plant, Camera camera, EventSystem events, float density, Rect safe)
        {
            Assert.That(stop.gameObject.activeInHierarchy, Is.True);
            Assert.That(stop.interactable, Is.True);
            var label = stop.GetComponentInChildren<TMP_Text>();
            label.ForceMeshUpdate();
            Assert.That(label.text, Does.Contain("Dừng bơm").And.Contain(plant.Name));
            Assert.That(label.isTextOverflowing, Is.False);
            var rect = ReadabilityPixelRect((RectTransform)stop.transform, camera);
            Assert.That(rect.width / density, Is.GreaterThanOrEqualTo(48 - .1f));
            Assert.That(rect.height / density, Is.GreaterThanOrEqualTo(48 - .1f));
            Assert.That(rect.width, Is.GreaterThan(safe.width * .75f), "The primary stop occupies most of the safe width.");
            Assert.That(rect.xMin, Is.GreaterThanOrEqualTo(safe.xMin));
            Assert.That(rect.xMax, Is.LessThanOrEqualTo(safe.xMax));
            Assert.That(rect.yMin, Is.GreaterThanOrEqualTo(safe.yMin));
            Assert.That(rect.yMax, Is.LessThanOrEqualTo(safe.yMax));
            AssertReadabilityHit(stop, camera, events);
        }

        static RaycastResult TopReadabilityHit(Vector2 position, EventSystem events)
        {
            var hits = new List<RaycastResult>();
            events.RaycastAll(new PointerEventData(events) { position = position }, hits);
            Assert.That(hits, Is.Not.Empty, $"No UI raycast at {position}");
            return hits[0];
        }

        static void AssertReadabilityHit(Button button, Camera camera, EventSystem events)
        {
            var hit = TopReadabilityHit(ReadabilityPixelRect((RectTransform)button.transform, camera).center, events);
            Assert.That(hit.gameObject.GetComponentInParent<Button>(), Is.EqualTo(button), $"The topmost raycast must reach {button.name}.");
        }

        static void RaycastReadabilityClick(Vector2 position, EventSystem events)
        {
            var hit = TopReadabilityHit(position, events);
            var pointer = new PointerEventData(events) {
                position = position, button = PointerEventData.InputButton.Left,
                pointerPressRaycast = hit, pointerCurrentRaycast = hit
            };
            Assert.That(ExecuteEvents.ExecuteHierarchy(hit.gameObject, pointer, ExecuteEvents.pointerClickHandler), Is.Not.Null);
        }

        static void SaveReadability(Camera camera, Camera ar, RenderTexture output, RenderTexture model, string name)
        {
            Canvas.ForceUpdateCanvases();
            if (ar) RenderPipeline.SubmitRenderRequest(ar, new UniversalRenderPipeline.SingleCameraRequest { destination = model });
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output });
            var previous = RenderTexture.active;
            var screenshot = new Texture2D(output.width, output.height, TextureFormat.RGB24, false);
            try
            {
                RenderTexture.active = output;
                screenshot.ReadPixels(new Rect(0, 0, output.width, output.height), 0, 0);
                screenshot.Apply();
                File.WriteAllBytes(TestEvidence.PathFor("ar/SIMULATED-" + name + ".png"), screenshot.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(screenshot);
            }
        }
    }
}
