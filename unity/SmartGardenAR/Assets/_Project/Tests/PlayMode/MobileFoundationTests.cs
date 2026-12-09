using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SmartGarden.Data;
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
    public sealed partial class SelfServicePlantsRuntimeTests
    {
        Camera mobileCamera;
        RenderTexture mobileOutput;
        void MobileProfile(int width, int height, bool inset = true)
        {
            if (!mobileCamera)
            {
                mobileCamera = Own(new GameObject("Mobile foundation evidence camera", typeof(Camera))).GetComponent<Camera>();
                mobileCamera.transform.position = new Vector3(0, 0, -10);
                mobileCamera.orthographic = true; mobileCamera.cullingMask = 1 << 5;
            }
            float factor = width / 1080f;
            mobileCamera.orthographicSize = height / factor / 2f;
            if (mobileOutput) mobileOutput.Release();
            mobileOutput = Own(new RenderTexture(width, height, 24)); mobileOutput.Create(); mobileCamera.targetTexture = mobileOutput;
            var canvas = view.GetComponentInChildren<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = mobileCamera; canvas.planeDistance = 1;
            canvas.GetComponent<CanvasScaler>().enabled = false;
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1080, height / factor);
            var safe = Node<RectTransform>("SafeArea"); safe.GetComponent<SmartGarden.UI.SafeArea>().enabled = false;
            safe.anchorMin = new Vector2(0, inset ? 72f / height : 0);
            safe.anchorMax = new Vector2(1, inset ? 1 - 84f / height : 1);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            Set(view, "previewWidthDp", width / 3f);
            foreach (Transform child in canvas.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = 5;
            Canvas.ForceUpdateCanvases(); Call(view, "RefreshMobileLayout"); Canvas.ForceUpdateCanvases();
        }
        Texture2D MobileCapture(string name, bool checkBottom = true)
        {
            Call(view, "RefreshMobileLayout"); Canvas.ForceUpdateCanvases();
            foreach (var text in view.GetComponentsInChildren<TMP_Text>()) text.ForceMeshUpdate();
            RenderPipeline.SubmitRenderRequest(mobileCamera, new UniversalRenderPipeline.SingleCameraRequest { destination = mobileOutput });
            var previous = RenderTexture.active; RenderTexture.active = mobileOutput;
            var image = Own(new Texture2D(mobileOutput.width, mobileOutput.height, TextureFormat.RGB24, false));
            image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0); image.Apply(); RenderTexture.active = previous;
            File.WriteAllBytes(TestEvidence.PathFor("mobile-foundation/" + name + ".png"), image.EncodeToPNG());
            if (!checkBottom) return image;
            var bottom = image.GetPixel(image.width / 2, 2);
            Assert.That(bottom.r, Is.EqualTo(Palette.Chrome.r).Within(.035f), "Bottom backdrop reaches the drawable app edge");
            Assert.That(bottom.g, Is.EqualTo(Palette.Chrome.g).Within(.035f));
            Assert.That(bottom.b, Is.EqualTo(Palette.Chrome.b).Within(.035f));
            return image;
        }
        void MobileHit(string name, bool click = false)
        {
            var rect = Node<RectTransform>(name);
            var safe = Node<RectTransform>("SafeArea"); var corners = new Vector3[4]; rect.GetWorldCorners(corners);
            Assert.That(corners.All(p => safe.rect.Contains(safe.InverseTransformPoint(p))), Is.True, name + " is inside the safe area");
            float unit = Field<float>(view, "mobileUnit");
            var canvas = (RectTransform)view.GetComponentInChildren<Canvas>().transform;
            var first = canvas.InverseTransformPoint(corners[0]); var opposite = canvas.InverseTransformPoint(corners[2]);
            Assert.That((opposite.y - first.y) / unit, Is.GreaterThanOrEqualTo(47.99f), name + " physical dp height");
            Assert.That((opposite.x - first.x) / unit, Is.GreaterThanOrEqualTo(47.99f), name + " physical dp width");
            var pointer = new PointerEventData(EventSystem.current) { position = mobileCamera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center)) };
            var hits = new List<RaycastResult>(); EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, name);
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.EqualTo(rect.gameObject),
                $"{name} at {pointer.position}: {string.Join(" > ", hits.Select(hit => hit.gameObject.name))}");
            if (!click) return;
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }
        [UnityTest] public IEnumerator MobileGardenBackgroundContinuesAcrossHeaderInBothThemes()
        {
            view.Navigate("Garden");
            MobileProfile(1080, 1920, inset: false);
            yield return new WaitForSecondsRealtime(.4f);
            var backdrop = Node<RectTransform>("BottomBackdrop");
            Assert.That(backdrop.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(backdrop.anchorMax, Is.EqualTo(Vector2.right));

            bool wasLight = Palette.IsLight;
            try
            {
                foreach (bool light in new[] { false, true })
                {
                    Call(view, "ChangeTheme", light);
                    var image = MobileCapture(light ? "header-light-1080x1920" : "header-dark-1080x1920");
                    var header = Node<RectTransform>("Header");
                    var atBottom = header.TransformPoint(new Vector2(header.rect.xMax, header.rect.yMin));
                    int y = Mathf.RoundToInt(mobileCamera.WorldToScreenPoint(atBottom).y);
                    int x = image.width - 8;
                    Color above = image.GetPixel(x, y + 2);
                    Color below = image.GetPixel(x, y - 2);
                    float jump = Mathf.Max(Mathf.Abs(above.r - below.r),
                        Mathf.Max(Mathf.Abs(above.g - below.g), Mathf.Abs(above.b - below.b)));
                    Assert.That(jump, Is.LessThanOrEqualTo(.025f), "The atmosphere must continue behind the header");
                }
            }
            finally { Call(view, "ChangeTheme", wasLight); }
        }

        [UnityTest] public IEnumerator MobileLiquidControlsKeepPumpSliderFillAndTouchInSync()
        {
            view.Navigate("Detail");
            MobileProfile(1080, 1920);
            yield return new WaitForSecondsRealtime(.4f);
            var detail = Node<ScrollRect>("Detail");
            detail.verticalNormalizedPosition = 1;
            Canvas.ForceUpdateCanvases();
            var sliderBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(detail.viewport, Node<RectTransform>("DurationSlider"));
            if (sliderBounds.min.y < detail.viewport.rect.yMin)
            {
                detail.content.anchoredPosition += Vector2.up * (detail.viewport.rect.yMin - sliderBounds.min.y + 12);
                Canvas.ForceUpdateCanvases();
            }

            var flag = typeof(SurfaceGraphic).GetProperty("IsLiquid", Flags);
            foreach (var button in view.GetComponentsInChildren<Button>(true))
                Assert.That(button.targetGraphic is SurfaceGraphic surface && (bool)flag.GetValue(surface), Is.True, button.name);

            var slider = Node<Slider>("DurationSlider");
            var thumb = slider.handleRect;
            var track = Node<RectTransform>("SliderTrack");
            var fill = slider.fillRect;
            Assert.That(slider.targetGraphic, Is.EqualTo(thumb.GetComponent<SurfaceGraphic>()));
            Assert.That(thumb.rect.width, Is.EqualTo(thumb.rect.height).Within(.1f));
            Assert.That(track.GetComponent<Graphic>().raycastTarget, Is.False);
            Assert.That(fill.GetComponent<Graphic>().raycastTarget, Is.False);

            var sliderRect = (RectTransform)slider.transform;
            Vector2 At(float x) => mobileCamera.WorldToScreenPoint(sliderRect.TransformPoint(new Vector2(x, sliderRect.rect.center.y)));
            var pointer = new PointerEventData(EventSystem.current) { position = At(sliderRect.rect.xMin + 5), button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(hits[0].gameObject, Is.EqualTo(slider.gameObject), "The invisible hit area extends beyond the visible rail.");
            pointer.pointerPressRaycast = hits[0];
            ExecuteEvents.Execute(slider.gameObject, pointer, ExecuteEvents.pointerDownHandler);
            Assert.That(slider.value, Is.EqualTo(1));
            float minimum = fill.rect.width;
            pointer.position = At(sliderRect.rect.xMax - 5);
            ExecuteEvents.Execute(slider.gameObject, pointer, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(slider.gameObject, pointer, ExecuteEvents.pointerUpHandler);
            Assert.That(slider.value, Is.EqualTo(30));
            Assert.That(fill.rect.width, Is.GreaterThan(minimum));
            Assert.That(fill.rect.width, Is.EqualTo(track.rect.width).Within(1));

            bool wasLight = Palette.IsLight;
            try
            {
                slider.value = 15;
                foreach (bool light in new[] { false, true })
                {
                    Call(view, "ChangeTheme", light);
                    Assert.That(fill.GetComponent<Graphic>().color, Is.EqualTo(Palette.Green));
                    Assert.That(Node<SurfaceGraphic>("PumpOff").color, Is.EqualTo(Palette.Danger));
                    MobileCapture(light ? "liquid-controls-light" : "liquid-controls-dark");
                }
            }
            finally { Call(view, "ChangeTheme", wasLight); }
        }

        [UnityTest] public IEnumerator MobileWateringRendersGlintsAtThePotWithoutDuplicateOverlay()
        {
            var plant = Json.Read<PlantSummary>(Resources.Load<TextAsset>("Fixtures/plant_summary.online").text);
            plant.Latest.PumpOn = true;
            plant.Latest.Time = System.DateTimeOffset.UtcNow;
            var plants = new List<PlantSummary> { plant, Plant(2) };
            store.ReplacePlants(plants);
            store.SetConnection(ConnectionMode.Mock);
            api.NextPlants = System.Threading.Tasks.Task.FromResult(SmartGarden.Net.ApiResult<List<PlantSummary>>.Success(plants));
            view.Select(plant.Id);
            MobileProfile(1080, 1920);
            yield return new WaitForSecondsRealtime(.85f);

            var twin = UnityEngine.Object.FindAnyObjectByType<TwinStage>().Selected;
            var drops = twin.GetComponentInChildren<ParticleSystem>();
            var ripple = twin.transform.Find("Soil water ripples").GetComponent<MeshRenderer>();
            var nozzle = twin.transform.Find("Irrigation nozzle").GetComponent<MeshRenderer>();
            Assert.That(nozzle.enabled, Is.True);
            Assert.That(drops.transform.localPosition.y, Is.InRange(.6f, .75f));
            Assert.That((drops.transform.localRotation * Vector3.forward).y, Is.LessThan(-.9f));
            Assert.That(twin.Watering, Is.True);
            Assert.That(drops.particleCount, Is.InRange(1, 24));
            Assert.That(ripple.enabled, Is.True);
            Assert.That(ripple.sharedMaterial.GetTexture("_BaseMap"), Is.Not.Null);
            var overlay = Node<WateringEffect>("TwinViewportWater");
            Assert.That(overlay.IsWatering, Is.True);
            var showOverlay = typeof(WateringEffect).GetProperty("DrawWater", Flags);
            Assert.That((bool)showOverlay.GetValue(overlay), Is.False);
            Assert.That(Node<WateringEffect>("V3Plantplant-02Water").IsWatering, Is.False);
            Node<ScrollRect>("Detail").verticalNormalizedPosition = 1;
            MobileCapture("watering-detail");

            var portrait = (RenderTexture)Node<RawImage>("TwinViewport").texture;
            var frame = Own(new Texture2D(portrait.width, portrait.height, TextureFormat.RGBA32, false));
            for (int i = 0; i < 12; i++)
            {
                var previous = RenderTexture.active;
                try
                {
                    RenderTexture.active = portrait;
                    frame.ReadPixels(new Rect(0, 0, portrait.width, portrait.height), 0, 0);
                    frame.Apply();
                    File.WriteAllBytes(TestEvidence.PathFor($"watering-preview/frame-{i:00}.png"), frame.EncodeToPNG());
                }
                finally { RenderTexture.active = previous; }
                yield return new WaitForSecondsRealtime(.083f);
            }

            plant.Latest.PumpOn = false;
            Call(view, "Render");
            twin.Refresh();
            yield return null;
            Assert.That(twin.Watering, Is.False);
            Assert.That(ripple.enabled, Is.False);
            Assert.That(nozzle.enabled, Is.False);
            Assert.That(drops.particleCount, Is.Zero);
            Assert.That(overlay.IsWatering, Is.False);
        }

        [UnityTest] public IEnumerator MobileModelTapOpensLive3DAndRestoresDetail()
        {
            var plant = Json.Read<PlantSummary>(Resources.Load<TextAsset>("Fixtures/plant_summary.online").text);
            plant.Id = "plant-03";
            plant.Name = "Cà chua 3";
            plant.DeviceId = "esp32-03";
            plant.MarkerId = "pot-03";
            plant.Latest.Time = System.DateTimeOffset.UtcNow;
            var plants = new List<PlantSummary> { plant, Plant(2) };
            store.ReplacePlants(plants);
            store.SetConnection(ConnectionMode.Mock);
            api.NextPlants = System.Threading.Tasks.Task.FromResult(SmartGarden.Net.ApiResult<List<PlantSummary>>.Success(plants));
            view.Select(plant.Id);
            MobileProfile(1080, 1920);
            yield return new WaitForSecondsRealtime(.45f);
            Assert.That(view.CurrentPage, Is.EqualTo("Detail"));
            Node<ScrollRect>("Detail").verticalNormalizedPosition = 1;
            Canvas.ForceUpdateCanvases();
            MobileHit("OpenModelViewer");
            MobileCapture("ceramic-plant-detail");
            ClickVisible("OpenModelViewer");
            yield return null;
            var viewer = Node<RectTransform>("ModelViewer");
            Assert.That(viewer.gameObject.activeInHierarchy, Is.True);
            Assert.That(Node<TMP_Text>("ModelViewerTitle").text, Is.EqualTo(store.Plant(view.SelectedPlant).Name));

            var stage = UnityEngine.Object.FindAnyObjectByType<TwinStage>();
            var twin = stage.Selected;
            var model = twin.GetComponentInChildren<RealisticTomatoVisual>();
            Assert.That(model, Is.Not.Null);
            Assert.That(model.Branches.Length, Is.EqualTo(23));
            Assert.That(model.LeafletCount, Is.EqualTo(143));
            Assert.That(twin.GetComponent<FruitPhotoAppearance>().RenderedCount, Is.Zero);
            var image = Node<RawImage>("ModelViewerImage");
            Assert.That(image.texture, Is.TypeOf<RenderTexture>());
            Assert.That(image.texture, Is.SameAs(Node<RawImage>("TwinViewport").texture));
            var inlineInput = Node<TwinViewportInput>("TwinViewport");
            Assert.That(inlineInput.enabled, Is.False);
            MobileCapture("ceramic-plant-viewer", checkBottom: false);

            var portraitCameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)
                .Where(c => c.name.StartsWith("V3PortraitCamera")).ToArray();
            var camera = portraitCameras.Single(c => c.targetTexture == image.texture);
            var otherCamera = portraitCameras.First(c => c != camera);
            float otherZoom = otherCamera.orthographicSize;
            float zoom = camera.orthographicSize;
            var drag = new PointerEventData(EventSystem.current)
            {
                position = mobileCamera.WorldToScreenPoint(image.rectTransform.TransformPoint(image.rectTransform.rect.center)),
                delta = new Vector2(140, 0)
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(drag, hits);
            Assert.That(hits, Is.Not.Empty);
            Assert.That(ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject), Is.EqualTo(image.gameObject));
            ExecuteEvents.Execute(image.gameObject, drag, ExecuteEvents.dragHandler);
            Assert.That(Quaternion.Angle(twin.transform.localRotation, Quaternion.identity), Is.GreaterThan(20));
            MobileHit("ModelViewerZoomIn");
            ClickVisible("ModelViewerZoomIn");
            Assert.That(camera.orthographicSize, Is.LessThan(zoom));
            Assert.That(otherCamera.orthographicSize, Is.EqualTo(otherZoom));
            yield return null;
            MobileCapture("ceramic-plant-viewer-rotated", checkBottom: false);
            MobileHit("ModelViewerReset");
            ClickVisible("ModelViewerReset");
            Assert.That(camera.orthographicSize, Is.EqualTo(zoom));
            Assert.That(Quaternion.Angle(twin.transform.localRotation, Quaternion.identity), Is.LessThan(.1f));
            ClickVisible("ModelViewerZoomIn");
            MobileProfile(960, 1920);
            yield return null;
            MobileCapture("ceramic-plant-viewer-narrow", checkBottom: false);
            MobileHit("ModelViewerZoomOut"); MobileHit("ModelViewerReset"); MobileHit("ModelViewerZoomIn");
            MobileHit("ModelViewerBack");
            ClickVisible("ModelViewerBack");
            Assert.That(viewer.gameObject.activeSelf, Is.False);
            Assert.That(inlineInput.enabled, Is.True);
            Assert.That(view.CurrentPage, Is.EqualTo("Detail"));
            Assert.That(view.SelectedPlant, Is.EqualTo("plant-03"));
            Assert.That(camera.orthographicSize, Is.EqualTo(zoom));
            Assert.That(Quaternion.Angle(twin.transform.localRotation, Quaternion.identity), Is.LessThan(.1f));
        }

        [UnityTest] public IEnumerator MobileFoundationProfilesKeepFormActionsSafeAndContentNatural()
        {
            // RenderTexture + canvas dimensions emulate mobile profiles. SafeArea/scaler are
            // explicitly simulated; this does not claim Android OS inset or IME validation.
            foreach (var profile in new[] { new Vector2Int(1080, 1600), new Vector2Int(1080, 1920), new Vector2Int(1080, 2400), new Vector2Int(960, 1920) })
            {
                view.Navigate("Garden"); MobileProfile(profile.x, profile.y);
                yield return new WaitForSecondsRealtime(.4f);
                Node<ScrollRect>("Garden").verticalNormalizedPosition = 1;
                MobileCapture("garden-" + profile.x + "x" + profile.y);
                MobileHit("AddPlant"); foreach (var tab in new[] { "Garden", "Detail", "AR", "Settings" }) MobileHit("Tab" + tab);
                Assert.That(Node<TMP_Text>("GardenCount").preferredWidth, Is.LessThanOrEqualTo(Node<RectTransform>("GardenCount").rect.width));
                float expectedGutter = profile.x == 960 ? 36 : 48;
                Assert.That(Node<RectTransform>("PlantRoster").anchoredPosition.x, Is.EqualTo(expectedGutter));
                var feature = Node<RectTransform>("PlantCardplant-01");
                var roster = Node<RectTransform>("PlantRoster");
                Assert.That(feature.rect.width, Is.EqualTo(roster.rect.width).Within(1), "Featured plant spans the roster");
                Assert.That(Node<RectTransform>("PlantCardplant-02").anchoredPosition.y, Is.LessThan(-feature.rect.height));
                bool sameRow = Mathf.Abs(Node<RectTransform>("PlantCardplant-02").anchoredPosition.y - Node<RectTransform>("PlantCardplant-03").anchoredPosition.y) < 1;
                Assert.That(sameRow, Is.EqualTo(profile.x != 960), "Narrow profile uses one column");
                MobileHit("PlantCardplant-01");
                view.OpenPlantForm(null); Node<TMP_InputField>("PlantNameInput").text = new string('Đ', 80);
                yield return null; MobileCapture("add-plant-" + profile.x + "x" + profile.y);
                MobileHit("SavePlantForm"); MobileHit("CancelPlantForm"); MobileHit("PlantFormBack"); MobileHit("PlantNameInput"); MobileHit("PlantDeviceChoice");
                Assert.That(Node<RectTransform>("PlantFormError").gameObject.activeSelf, Is.False);
                var scroll = Node<ScrollRect>("PlantFormScroll");
                Assert.That(Node<Button>("SavePlantForm").transform.IsChildOf(scroll.content), Is.False);
                var footer = Node<RectTransform>("PlantFormActions");
                var footerBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(Node<RectTransform>("PlantForm"), footer);
                var viewportBottom = Node<RectTransform>("PlantForm").InverseTransformPoint(scroll.viewport.TransformPoint(new Vector3(scroll.viewport.rect.xMin, scroll.viewport.rect.yMin))).y;
                Assert.That(viewportBottom, Is.EqualTo(footerBounds.max.y).Within(1));
                Call(view, "ShowPlantFormError", "Không lưu được cây. Hãy kiểm tra kết nối và bấm Lưu lại để kiểm tra cùng yêu cầu.");
                yield return null; yield return null;
                MobileCapture("add-plant-error-bottom-" + profile.x + "x" + profile.y);
                var errorBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, Node<RectTransform>("PlantFormError"));
                Assert.That(errorBounds.min.y, Is.GreaterThanOrEqualTo(scroll.viewport.rect.yMin + 24), "The final error is entirely above the action bar");
                MobileHit("SavePlantForm"); MobileHit("CancelPlantForm");
                ClickVisible("PlantFormBack");
                Assert.That(Node<RectTransform>("PlantForm").gameObject.activeSelf, Is.False);
                Assert.That(view.CurrentPage, Is.EqualTo("Garden"));
                view.OpenPlantForm("plant-03"); yield return null;
                MobileCapture("edit-plant-" + profile.x + "x" + profile.y);
                Assert.That(Node<TMP_Text>("PlantFormTitle").text, Is.EqualTo("Sửa cây"));
                Call(view, "Set", "PlantForm", false);
            }
            yield return null;
        }

        [UnityTest] public IEnumerator MobileSettingsKeyboardResizeKeepsFocusedFieldCaretAndDrafts()
        {
            view.Navigate("Settings"); MobileProfile(1080, 2400);
            yield return new WaitForSecondsRealtime(.4f);
            ClickVisible("EditConnection");
            yield return null; // Newly enabled Graphics can still have depth -1 in the opening frame.
            var scroll = Node<ScrollRect>("Settings");
            var url = Node<TMP_InputField>("URLInput");
            var key = Node<TMP_InputField>("KeyInput");
            string urlDraft = "https://garden.test:802", keyDraft = "fixture-key";
            url.text = urlDraft; key.text = keyDraft;

            foreach (var input in new[] { url, key })
            {
                scroll.verticalNormalizedPosition = 1; Canvas.ForceUpdateCanvases();
                MobileHit(input.name, click: true);
                var rect = (RectTransform)input.transform;
                float depth = scroll.viewport.rect.yMax - scroll.viewport.InverseTransformPoint(rect.TransformPoint(rect.rect.min)).y;
                input.caretBlinkRate = 0; // Sample visible caret independently of frame timing.
                yield return null;
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(input.gameObject), input.name);
                Assert.That(input.isFocused, Is.True, input.name);
                int at = (input == url ? urlDraft : keyDraft).Length - 1;
                input.stringPosition = at;

                // Simulate a Player resized by the IME, not a native keyboard overlay.
                MobileProfile(1080, 1080);
                yield return null; yield return null;
                Canvas.ForceUpdateCanvases();
                Assert.That(depth, Is.GreaterThan(scroll.viewport.rect.height), "Without scrolling the short viewport clips " + input.name);
                var row = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, rect);
                Assert.That(row.min.y, Is.GreaterThanOrEqualTo(scroll.viewport.rect.yMin - 1), input.name);
                Assert.That(row.max.y, Is.LessThanOrEqualTo(scroll.viewport.rect.yMax + 1), input.name);
                Assert.That(input.isFocused, Is.True, input.name);
                input.ProcessEvent(new Event { type = EventType.KeyDown, character = '0' });
                input.ForceLabelUpdate();
                if (input == url) urlDraft = urlDraft.Insert(at, "0"); else keyDraft = keyDraft.Insert(at, "0");
                store.SetConnection(input == url ? ConnectionMode.Offline : ConnectionMode.Mock);
                yield return null; Canvas.ForceUpdateCanvases();
                Assert.That(input.isFocused, Is.True, input.name);
                Assert.That(input.selectionStringAnchorPosition, Is.EqualTo(at + 1), input.name);
                Assert.That(input.stringPosition, Is.EqualTo(at + 1), input.name);
                var caret = input.GetComponentInChildren<TMP_SelectionCaret>();
                Assert.That(caret && !caret.canvasRenderer.cull, Is.True, input.name + " caret renderer");
                var mesh = caret.canvasRenderer.GetMesh();
                Assert.That(mesh && mesh.vertexCount == 4 && mesh.bounds.size.x > 0 && mesh.bounds.size.y > 0, Is.True, input.name + " caret quad");
                Assert.That(mesh.colors32.Any(c => c.a > 0), Is.True, input.name + " caret opacity");
                var center = input.textViewport.InverseTransformPoint(caret.transform.TransformPoint(mesh.bounds.center));
                Assert.That(input.textViewport.rect.Contains(center), Is.True, input.name + " caret is inside the text mask");
                Assert.That(url.text == urlDraft && key.text == keyDraft, Is.True, "Resize and store repaint must preserve both drafts");

                EventSystem.current.SetSelectedGameObject(null);
                MobileProfile(1080, 2400); yield return null;
                Assert.That(url.text == urlDraft && key.text == keyDraft, Is.True, "Dismissing the keyboard must not reload saved values");
            }
        }

        [UnityTest] public IEnumerator MobileThemePreferenceRepaintsWithoutLosingSettingsDraft()
        {
            const string preference = "sg.v2.theme";
            bool hadPreference = PlayerPrefs.HasKey(preference);
            int prior = PlayerPrefs.GetInt(preference, 0);
            var resetCache = typeof(Palette).GetMethod("ResetThemeCache", BindingFlags.Static | BindingFlags.NonPublic);
            var choices = new[] { "ThemeDark", "ThemeLight" };
            void AssertArColors(bool light)
            {
                var ar = Own(new GameObject("Theme-aware AR HUD test")).AddComponent<ArGardenRuntime>(); ar.enabled = false;
                Set(ar, "font", view.font); Call(ar, "BuildHud");
                var hud = Own(Field<Canvas>(ar, "hud").gameObject);
                Call(ar, "PromotePanelsToHud");
                var chrome = Field<RectTransform>(ar, "lensChrome").GetComponent<SurfaceGraphic>();
                Assert.That(chrome.color, Is.EqualTo(Palette.Hex(light ? "F2FAF4FA" : "102820FA")));
                var review = Field<GameObject>(ar, "fruitReview").GetComponent<Image>();
                Assert.That(review.color, Is.EqualTo(Palette.Hex(light ? "3D594BC4" : "081914F2")));
                hud.SetActive(false);
            }
            try
            {
                view.Navigate("Settings"); MobileProfile(960, 1920); yield return new WaitForSecondsRealtime(.4f);
                var url = Node<TMP_InputField>("URLInput");
                var key = Node<TMP_InputField>("KeyInput");
                var toggle = Node<Toggle>("MockToggle");
                url.text = "http://192.0.2.20:8002"; key.text = "test-draft"; toggle.isOn = !app.Config.useMock;
                foreach (var choice in choices)
                {
                    bool light = choice == "ThemeLight";
                    MobileHit(choice); ClickVisible(choice);
                    Assert.That(Palette.IsLight, Is.EqualTo(light));
                    Assert.That(PlayerPrefs.GetInt(preference, 0), Is.EqualTo(light ? 1 : 0));
                    Assert.That(Node<SurfaceGraphic>("Backdrop").color, Is.EqualTo(Palette.Hex(light ? "EAF3ED" : "0B1D18")));
                    Assert.That(Node<TMP_Text>("SettingsTitle").color, Is.EqualTo(Palette.Ink));
                    Assert.That(Node<IconGraphic>(choice + "Check").gameObject.activeInHierarchy, Is.True);
                    Assert.That(url.text, Is.EqualTo("http://192.0.2.20:8002"));
                    Assert.That(key.text, Is.EqualTo("test-draft"));
                    Assert.That(toggle.isOn, Is.Not.EqualTo(app.Config.useMock));
                    Assert.That(view.CurrentPage, Is.EqualTo("Settings"));
                    Assert.That(view.State, Is.SameAs(store));
                    resetCache.Invoke(null, null);
                    Assert.That(Palette.IsLight, Is.EqualTo(light), "A fresh theme preference read survives entering AR");
                    AssertArColors(light);
                    MobileCapture(light ? "settings-light-960x1920" : "settings-dark-960x1920");
                    yield return null;
                }
                Assert.That(Node<IconGraphic>("TabIconGarden").kind, Is.EqualTo(IconKind.Garden));
                Assert.That(Node<IconGraphic>("TabIconDetail").kind, Is.EqualTo(IconKind.Plant));
                Assert.That(Node<IconGraphic>("TabIconAR").kind, Is.EqualTo(IconKind.AR));
                Assert.That(Node<IconGraphic>("TabIconSettings").kind, Is.EqualTo(IconKind.Settings));
            }
            finally
            {
                if (hadPreference) PlayerPrefs.SetInt(preference, prior); else PlayerPrefs.DeleteKey(preference);
                PlayerPrefs.Save();
                resetCache.Invoke(null, null);
            }
        }

        [UnityTest] public IEnumerator MobileGardenFeaturesCriticalPlantAndKeepsItsPositionOnTelemetry()
        {
            var snapshot = new GardenStore();
            var plants = Enumerable.Range(1, 3).Select(i => Plant(i)).ToList();
            plants[0].Health.State = "warning";
            plants[2].Health.State = "critical";
            snapshot.ReplacePlants(plants);
            view.Preview(snapshot, "Garden");
            MobileProfile(1080, 1920); yield return null;
            Call(view, "FinishPageMotion");
            Node<ScrollRect>("Garden").verticalNormalizedPosition = 1; yield return null;
            var feature = Node<RectTransform>("PlantCardplant-03");
            Assert.That(feature.anchoredPosition.y, Is.EqualTo(0).Within(1));
            Assert.That(feature.rect.width, Is.EqualTo(Node<RectTransform>("PlantRoster").rect.width).Within(1));
            Assert.That(Node<RawImage>("V3Plantplant-03").texture, Is.Not.Null);
            MobileHit("PlantCardplant-03");
            plants[0].Health.State = "critical"; plants[2].Health.State = "healthy";
            snapshot.ReplacePlants(plants);
            view.Preview(snapshot, "Garden"); yield return null;
            Assert.That(Node<RectTransform>("PlantCardplant-03").anchoredPosition.y, Is.EqualTo(0).Within(1), "Telemetry must not move the featured card");
            Assert.That(Node<TMP_Text>("CardStatusplant-03").text, Is.EqualTo("Khỏe mạnh"));
        }

        [UnityTest] public IEnumerator MobileFoundationResizedViewportKeepsFocusedNameAndSaveReachable()
        {
            MobileProfile(1080, 1600); view.OpenPlantForm(null); yield return null;
            var input = Node<TMP_InputField>("PlantNameInput"); input.ActivateInputField(); yield return null;
            Assert.That(input.isFocused, Is.True);
            MobileProfile(1080, 1080);
            Node<ScrollRect>("PlantFormScroll").verticalNormalizedPosition = 0;
            Canvas.ForceUpdateCanvases();
            var clipped = RectTransformUtility.CalculateRelativeRectTransformBounds(Node<ScrollRect>("PlantFormScroll").viewport, input.transform);
            Assert.That(clipped.max.y, Is.GreaterThan(Node<ScrollRect>("PlantFormScroll").viewport.rect.yMax), "Test starts with the focused row clipped");
            yield return null;
            Call(view, "KeepPlantInputVisible"); Canvas.ForceUpdateCanvases();
            var scroll = Node<ScrollRect>("PlantFormScroll");
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, input.transform);
            Assert.That(bounds.min.y, Is.GreaterThanOrEqualTo(scroll.viewport.rect.yMin - 1));
            Assert.That(bounds.max.y, Is.LessThanOrEqualTo(scroll.viewport.rect.yMax + 1));
            input.DeactivateInputField(); MobileHit("SavePlantForm"); MobileHit("CancelPlantForm");
            MobileCapture("form-player-resize-simulation-1080x1080");
            Node<ScrollRect>("PlantFormScroll").verticalNormalizedPosition = 1;
            Call(view, "ShowPlantFormError", "Không lưu được cây. Hãy kiểm tra kết nối và thử lại.");
            yield return null; yield return null;
            var error = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, Node<RectTransform>("PlantFormError"));
            Assert.That(error.min.y, Is.GreaterThanOrEqualTo(scroll.viewport.rect.yMin));
            Assert.That(error.max.y, Is.LessThanOrEqualTo(scroll.viewport.rect.yMax));
            MobileCapture("form-player-resize-error-revealed-1080x1080");
        }

        [UnityTest] public IEnumerator MapShowsFullNamesDiseaseAndEditsChosenPlant()
        {
            var plants = Enumerable.Range(1, 2).Select(i => Plant(i)).ToList();
            plants[0].Name = "Cà chua bi đỏ hàng gần cửa nhà kính";
            var diagnosedAt = System.DateTimeOffset.UtcNow;
            plants[0].LastDiagnosis = new DiagnosisSummary { Label = "tomato_late_blight", LabelVi = "Mốc sương", CreatedAt = diagnosedAt };
            plants[1].LastDiagnosis = new DiagnosisSummary { Uncertain = true, CreatedAt = diagnosedAt };
            view.Preview(store, "Garden");
            store.ReplacePlants(plants);
            MobileProfile(960, 1920);
            yield return null;
            Node<ScrollRect>("Garden").verticalNormalizedPosition = 0; yield return null;
            var name = Node<TMP_Text>("MapName" + plants[0].Id);
            Assert.That(name.text, Is.EqualTo(plants[0].Name));
            Assert.That(name.preferredHeight, Is.LessThanOrEqualTo(name.rectTransform.rect.height));
            Assert.That(Node<TMP_Text>("MapHealth" + plants[0].Id).text, Is.EqualTo("Nghi bệnh: Mốc sương"));
            Assert.That(Node<TMP_Text>("MapHealth" + plants[1].Id).text, Is.EqualTo("Chưa rõ bệnh"));
            Call(view, "Set", "Toast", false);
            MobileCapture("garden-grid-disease");
            ClickVisible("EditMapPlant"); yield return null;
            ClickVisible("MapPlant" + plants[0].Id); yield return null;
            Assert.That(Node<TMP_InputField>("PlantNameInput").text, Is.EqualTo(plants[0].Name));
        }

        [UnityTest] public IEnumerator GardenMapCanMoveSwapAndRestore()
        {
            var plants = Enumerable.Range(91, 2).Select(i => Plant(i)).ToList();
            store.ReplacePlants(plants);
            view.Preview(store, "Garden");
            MobileProfile(960, 1920);
            yield return null;
            string scope = (string)typeof(GardenAppView).GetField("mapScope", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
            var saved = plants.ToDictionary(p => p.Id, p => PlayerPrefs.GetInt(scope + p.Id, -1));
            try
            {
                Node<ScrollRect>("Garden").verticalNormalizedPosition = 0;
                yield return null;
                ClickVisible("ArrangeMap"); yield return null;
                ClickVisible("MapPlant" + plants[0].Id); yield return null;
                var empty = Node<RectTransform>("MapPage0").Cast<RectTransform>().First(r => r.name.StartsWith("MapEmpty"));
                int target = int.Parse(empty.name.Substring("MapEmpty".Length));
                ClickVisible(empty.name); yield return null;
                Assert.That(PlayerPrefs.GetInt(scope + plants[0].Id), Is.EqualTo(target));
                int other = PlayerPrefs.GetInt(scope + plants[1].Id);
                ClickVisible("MapPlant" + plants[0].Id); yield return null;
                ClickVisible("MapPlant" + plants[1].Id); yield return null;
                Assert.That(PlayerPrefs.GetInt(scope + plants[0].Id), Is.EqualTo(other));
                Assert.That(PlayerPrefs.GetInt(scope + plants[1].Id), Is.EqualTo(target));
                MobileCapture("map-arrange");
                ClickVisible("ArrangeMap"); yield return null;
                Call(view, "RefreshMapLayout"); yield return null;
                var pin = Node<RectTransform>("MapPlant" + plants[1].Id);
                Assert.That(pin.anchoredPosition.x, Is.EqualTo(target % 2 * 480));
                ClickVisible(pin.name); yield return null;
                Assert.That(view.SelectedPlant, Is.EqualTo(plants[1].Id));
            }
            finally
            {
                foreach (var pair in saved)
                    if (pair.Value < 0) PlayerPrefs.DeleteKey(scope + pair.Key);
                    else PlayerPrefs.SetInt(scope + pair.Key, pair.Value);
                PlayerPrefs.Save();
            }
        }

        [UnityTest] public IEnumerator MobileFoundationNarrowInsetMapRowsDoNotOverlapAndKeep48Dp()
        {
            store.ReplacePlants(Enumerable.Range(1, 40).Select(i => Plant(i)).ToList());
            view.Preview(store, "Garden"); MobileProfile(960, 1920);
            var safe = Node<RectTransform>("SafeArea");
            safe.anchorMin = new Vector2(24f / 960, safe.anchorMin.y);
            safe.anchorMax = new Vector2(1 - 24f / 960, safe.anchorMax.y);
            Set(view, "previewWidthDp", 304f); Call(view, "RefreshMobileLayout");
            yield return null; Node<ScrollRect>("Garden").verticalNormalizedPosition = 0; yield return null;
            foreach (var pin in Node<RectTransform>("MapPage0").Cast<RectTransform>()) MobileHit(pin.name);
            MobileHit("MapPrevious"); MobileHit("MapNext");
            var pins = Node<RectTransform>("MapPage0").Cast<RectTransform>().ToArray();
            foreach (var upper in pins.Where(p => Mathf.Abs(p.anchoredPosition.y) < 1))
            {
                var lower = pins.Single(p => Mathf.Approximately(p.anchoredPosition.x, upper.anchoredPosition.x) && p.anchoredPosition.y < -1);
                Assert.That(-lower.anchoredPosition.y - upper.rect.height, Is.GreaterThanOrEqualTo(15.99f));
            }
            MobileCapture("garden-map-304dp-safe-width");
        }

        [UnityTest] public IEnumerator MobileTabIndicatorSlidesBothWaysAndCancelsPendingAr()
        {
            view.Navigate("Garden");
            MobileProfile(1080, 1600);
            yield return new WaitForSecondsRealtime(.4f);

            var indicator = Node<RectTransform>("TabSelection");
            float Center() => indicator.anchoredPosition.x + indicator.rect.width / 2;
            float TabCenter(string tab)
            {
                var bounds = Node<RectTransform>("Tab" + tab);
                return bounds.anchoredPosition.x + bounds.rect.width / 2;
            }
            void Sample(float elapsed)
            {
                Set(view, "tabStarted", Time.unscaledTime - elapsed);
                Call(view, "DrawTabSelection");
            }

            view.Navigate("Settings");
            Assert.That(Center(), Is.EqualTo(TabCenter("Garden")).Within(1));
            Sample(.18f);
            Assert.That(Center(), Is.InRange(TabCenter("Detail"), TabCenter("AR")));
            float beforeReverse = Center();
            view.Navigate("Garden");
            Assert.That(Center(), Is.EqualTo(beforeReverse).Within(1));
            Sample(.18f);
            Assert.That(Center(), Is.InRange(TabCenter("Garden"), beforeReverse));
            Sample(.5f);
            Assert.That(Center(), Is.EqualTo(TabCenter("Garden")).Within(1));

            Call(view, "OpenArTab");
            Assert.That(Field<bool>(view, "arTabPending"), Is.True);
            Sample(.18f);
            Assert.That(Center(), Is.EqualTo(TabCenter("Detail")).Within(1));
            view.Navigate("Detail");
            Assert.That(Field<bool>(view, "arTabPending"), Is.False);
            Sample(.5f);
            Assert.That(Center(), Is.EqualTo(TabCenter("Detail")).Within(1));
            MobileHit("TabDetail");
        }

        [UnityTest] public IEnumerator MobileFoundationLongGardenKeepsPositionWhenReturningFromDetail()
        {
            store.ReplacePlants(Enumerable.Range(1, 40).Select(i => Plant(i)).ToList());
            view.Preview(store, "Garden"); MobileProfile(1080, 1600); yield return null;
            var scroll = Node<ScrollRect>("Garden"); scroll.verticalNormalizedPosition = .42f;
            yield return null; scroll.StopMovement(); float before = scroll.content.anchoredPosition.y;
            view.Select("plant-03"); yield return null; view.Navigate("Garden"); yield return null;
            Assert.That(scroll.content.anchoredPosition.y, Is.EqualTo(before).Within(1));
            Assert.That(view.SelectedPlant, Is.EqualTo("plant-03"));
        }
    }
}
