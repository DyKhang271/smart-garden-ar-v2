using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using SmartGarden.Core;
using SmartGarden.Net;
using NUnit.Framework;
using SmartGarden.Data;
using SmartGarden.State;
using SmartGarden.Twin;
using SmartGarden.UI;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    public partial class FruitPhotoRuntimeTests
    {
        [UnityTest] public IEnumerator FieldLensHealthyPreviewKeepsToolsVisibleAndStopOutsideScrollingContent()
        {
            // Presentation harness only: public greenhouse background, store data and tracking are SIMULATED.
            // Background texture is outside Assets; no change to production camera/capture/detector.
            bool hadMock = PlayerPrefs.HasKey("sg.v2.mock"); int priorMock = PlayerPrefs.GetInt("sg.v2.mock", 1);
            string HashFile(string path) => File.Exists(path) ? Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(File.ReadAllBytes(path))) : "missing";
            var userPaths = new[]{"plant-01","plant-02"}.SelectMany(id=>new[]{FruitPhotoStore.PathFor(id),Path.Combine(Application.persistentDataPath,"leaf-photos-v1",id+".png")}).ToArray();
            var userHashes = userPaths.Select(HashFile).ToArray();
            PlayerPrefs.SetInt("sg.v2.mock", 1);
            try
            {
            Assert.That(ServiceLocator.App, Is.Null);
            var app = Own(new GameObject("REAL Mock AppBootstrap for Field Lens UI")).AddComponent<AppBootstrap>();
            float ready = Time.realtimeSinceStartup + 10;
            while (app.Store?.Plants.Count() != 2) { Assert.That(Time.realtimeSinceStartup, Is.LessThan(ready)); yield return null; }
            Assert.That(app.Config.useMock, Is.True); Assert.That(app.Api, Is.TypeOf<MockGardenApi>());
            var runtime = Runtime(); Set(runtime, "app", app); Set(runtime, "store", app.Store);
            if (!UnityEngine.EventSystems.EventSystem.current) Own(new GameObject("Field Lens events", typeof(UnityEngine.EventSystems.EventSystem)));
            var ui = Own(new GameObject("Field Lens portrait UI camera", typeof(Camera))).GetComponent<Camera>();
            var output = Asset(new RenderTexture(1080, 1920, 24)); output.Create(); ui.targetTexture = output; ConfigureUiCamera(runtime, ui);
            var modelOutput = Asset(new RenderTexture(1080, 1920, 24, RenderTextureFormat.ARGB32)); modelOutput.Create();
            var ar = Own(new GameObject("SIMULATED Field Lens camera", typeof(Camera))).GetComponent<Camera>();
            ar.fieldOfView = 60; ar.nearClipPlane = .01f; ar.aspect = 1080f / 1920; ar.cullingMask = 1 << ArTwinPresentation.Layer;
            ar.transform.position = new Vector3(0, .12f, -.5f); ar.clearFlags = CameraClearFlags.SolidColor; ar.backgroundColor = Color.clear; ar.allowHDR = false; ar.targetTexture = modelOutput; Set(runtime, "arCamera", ar);
            var store = Get<GardenStore>(runtime, "store"); var plant = Json.Read<PlantSummary>(Resources.Load<TextAsset>("Fixtures/plant_summary.online").text);
            plant.Id = "plant-01"; plant.Latest.Time = DateTimeOffset.UtcNow;
            var other = Json.Clone(plant); other.Id = "plant-02"; other.MarkerId = "pot-02"; other.Name = "Cà chua 2"; other.Latest.Soil = 32;
            store.ReplacePlants(new List<PlantSummary> { plant, other }); store.SetConnection(ConnectionMode.Mock);
            var targets = Get<Array>(runtime, "targets");
            for (int i = 0; i < 2; i++)
            {
                var marker = Own(new GameObject("SIMULATED 8cm marker " + i)); marker.transform.localScale = Vector3.one * .08f;
                var controller = Own(new GameObject("Disabled marker controller " + i)).AddComponent(targets.GetType().GetElementType()); ((Behaviour)controller).enabled = false; targets.SetValue(controller, i);
                ArTestProfile.Bind(runtime, "plant-0" + (i + 1), i, "pot-0" + (i + 1));
                marker.transform.position = new Vector3(i == 0 ? -.05f : .05f, .10f, .12f);
                var metric = ArMarkerSpace.CreateMetricRoot(marker.transform, .08f);
                Get<Transform[]>(runtime, "slotRoots")[i] = metric;
                Call(runtime, "BuildAnchor", i, "pot-0" + (i + 1), metric);
                var twin = Twin("PlantTwin_LOD", i == 0 ? "plant-01" : "plant-02"); twin.transform.SetParent(metric, false); ArTwinPresentation.Configure(twin.gameObject); twin.Bind(store, i == 0 ? "plant-01" : "plant-02");
                Get<GameObject[]>(runtime, "twins")[i] = twin.gameObject; Call(runtime, "BuildTwinControl", i); Get<bool[]>(runtime, "detailLoading")[i] = true;

            }
            ArTwinPresentation.AddLighting(runtime.transform, ar.transform);
            Call(runtime, "PromotePanelsToHud");
            var hud = Get<Canvas>(runtime, "hud");
            var background = Own(new GameObject("SIMULATED public photograph background", typeof(RectTransform), typeof(RawImage))); background.layer = 5;
            background.transform.SetParent(hud.transform, false); GardenAppView.Stretch((RectTransform)background.transform); background.transform.SetAsFirstSibling();
            var raw = Asset(new Texture2D(2, 2)); Assert.That(raw.LoadImage(File.ReadAllBytes(Fixture("raw_IMG_1246.png"))), Is.True);
            var photo = background.GetComponent<RawImage>(); photo.texture = raw; photo.raycastTarget = false; float uvWidth = (1080f / 1920) / ((float)raw.width / raw.height); photo.uvRect = new Rect((1 - uvWidth) / 2, 0, uvWidth, 1);
            var model = Own(new GameObject("SIMULATED V3 overlay", typeof(RectTransform), typeof(RawImage))); model.layer = 5; model.transform.SetParent(hud.transform, false); GardenAppView.Stretch((RectTransform)model.transform); model.transform.SetSiblingIndex(1);
            model.GetComponent<RawImage>().texture = modelOutput; model.GetComponent<RawImage>().raycastTarget = false;
            yield return null; Call(runtime, "Update"); Canvas.ForceUpdateCanvases();
            void Capture(string name)
            {
                Canvas.ForceUpdateCanvases(); RenderPipeline.SubmitRenderRequest(ar, new UniversalRenderPipeline.SingleCameraRequest { destination = modelOutput });
                RenderPipeline.SubmitRenderRequest(ui, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, name);
            }
            void ResizePortrait(int height)
            {
                output.Release();modelOutput.Release();output=Asset(new RenderTexture(1080,height,24));output.Create();ui.targetTexture=output;ui.orthographicSize=height*.5f;
                modelOutput=Asset(new RenderTexture(1080,height,24,RenderTextureFormat.ARGB32));modelOutput.Create();ar.targetTexture=modelOutput;ar.aspect=1080f/height;model.GetComponent<RawImage>().texture=modelOutput;
                hud.GetComponent<RectTransform>().sizeDelta=new Vector2(1080,height);uvWidth=(1080f/height)/((float)raw.width/raw.height);photo.uvRect=new Rect((1-uvWidth)/2,0,uvWidth,1);
                Call(runtime,"RefreshAll");Call(runtime,"Update");Canvas.ForceUpdateCanvases();
            }
            void CapturePair(string name)
            {
                Capture(name);ResizePortrait(1600);Capture(name.Replace(".png","-1080x1600.png"));
                foreach(var actionFooter in Get<RectTransform[]>(runtime,"reviewActionFooters").Where(f=>f&&f.gameObject.activeInHierarchy))
                    foreach(var button in actionFooter.GetComponentsInChildren<Button>())AssertHit(button);
                var stopButtons = Get<Button[]>(runtime, "stopButtons");
                Assert.That(stopButtons.Count(b => b), Is.EqualTo(2), "Both fixture plants have a STOP control");
                foreach (var stop in stopButtons.Where(b => b && b.gameObject.activeInHierarchy)) AssertHit(stop);
                if(Get<GameObject>(runtime,"captureControls").activeInHierarchy)
                {
                    foreach(var button in Get<GameObject>(runtime,"captureControls").GetComponentsInChildren<Button>())AssertHit(button);
                    var cropBounds=RectTransformUtility.CalculateRelativeRectTransformBounds(hud.transform,Get<RectTransform>(runtime,"captureFrame"));
                    var hintBounds=RectTransformUtility.CalculateRelativeRectTransformBounds(hud.transform,Get<RectTransform>(runtime,"lensChrome"));
                    var instructionBounds=RectTransformUtility.CalculateRelativeRectTransformBounds(hud.transform,Get<TMP_Text>(runtime,"leafCaptureGuide").transform);
                    Assert.That(cropBounds.max.y,Is.LessThanOrEqualTo(hintBounds.min.y-12),"The visible crop border must stay below camera feedback on the short portrait");
                    Assert.That(cropBounds.min.y,Is.GreaterThanOrEqualTo(instructionBounds.max.y+6),"Keep the crop border separate from the capture instruction");
                }
                ResizePortrait(1920);
            }
            Capture("field-lens-first-use-scanning.png");
            Assert.That(Get<Button[]>(runtime,"screenPotButtons").All(b=>!b.gameObject.activeInHierarchy),Is.True,"No floating selector before any marker is seen");
            var sheetToggle = Get<Button>(runtime, "sheetToggle");
            Assert.That(sheetToggle.gameObject.activeInHierarchy, Is.False, "No sheet action before tracking a plant");
            Call(runtime,"OnTracking",0,true);yield return null;Call(runtime,"Update");
            CapturePair("spatial-single-pot.png");
            // Also render two viewpoints on the same 8 cm reference, without the flat photo.
            // This illustrates parallax; the tracking signal remains simulated in this harness.
            var reference = Get<Transform[]>(runtime, "slotRoots")[0];
            var paper = Own(GameObject.CreatePrimitive(PrimitiveType.Quad));
            paper.layer = ArTwinPresentation.Layer;
            paper.transform.SetParent(reference, false);
            paper.transform.localScale = Vector3.one * .08f;
            paper.transform.localRotation = Quaternion.Euler(90, 0, 0);
            var ink = Asset(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            ink.mainTexture = Resources.Load<Texture2D>("Markers/pot-01");
            Assert.That(ink.mainTexture, Is.Not.Null);
            paper.GetComponent<Renderer>().sharedMaterial = ink;
            var originalPose = new Pose(ar.transform.position, ar.transform.rotation);
            var originalBackground = ui.backgroundColor;
            background.SetActive(false);
            ui.backgroundColor = new Color(.20f, .27f, .25f);
            var lookAt = reference.position + Vector3.up * .06f;
            foreach (int angle in new[] { -35, 35 })
            {
                ar.transform.position = lookAt + Quaternion.Euler(0, angle, 0) * new Vector3(0, .17f, -.32f);
                ar.transform.LookAt(lookAt);
                Call(runtime, "Update");
                Capture(angle < 0 ? "spatial-marker-left.png" : "spatial-marker-right.png");
            }
            paper.SetActive(false);
            ar.transform.SetPositionAndRotation(originalPose.position, originalPose.rotation);
            ui.backgroundColor = originalBackground;
            background.SetActive(true);
            Assert.That(Get<RectTransform>(runtime, "lensChrome").gameObject.activeSelf, Is.False);
            Assert.That(Get<Button>(runtime, "screenFocusButton").gameObject.activeSelf, Is.False);
            Assert.That(Get<RectTransform>(runtime, "lensHint").gameObject.activeSelf, Is.False);
            AssertHit(sheetToggle);
            Call(runtime,"OnTracking",1,true);Call(runtime,"Update");
            Assert.That(Get<bool>(runtime, "sheetCollapsed"), Is.True, "A newly tracked plant opens compact");
            var markerTransform = Get<Transform[]>(runtime, "slotRoots")[0].parent;
            var markerStart = markerTransform.position;
            var card = (RectTransform)sheetToggle.transform;
            float startingCardX = card.anchoredPosition.x;
            markerTransform.position += Vector3.right * .14f;
            Call(runtime, "Update");
            Assert.That(card.anchoredPosition.x, Is.GreaterThan(startingCardX + 20), "The compact card follows the reported marker pose");
            markerTransform.position = markerStart;
            var spatialTwin = Get<GameObject[]>(runtime, "twins")[0].transform;
            var scale = spatialTwin.lossyScale;
            var pose = spatialTwin.localPosition;
            var initialYaw = spatialTwin.localRotation;
            float started = Time.time;
            yield return new WaitForSeconds(.25f);
            var yaw = spatialTwin.localRotation;
            Assert.That(Quaternion.Angle(initialYaw, yaw), Is.EqualTo((Time.time - started) * 12f).Within(.2f));
            var initialCamera = ar.transform.position;
            markerTransform.rotation = Quaternion.Euler(0, 65, 10);
            ar.transform.position += Vector3.back * .2f;
            Call(runtime, "Update");
            Assert.That(Vector3.Angle(spatialTwin.up, markerTransform.up), Is.LessThan(.1f));
            Assert.That(Quaternion.Angle(spatialTwin.rotation, markerTransform.rotation * yaw), Is.LessThan(.1f));
            Assert.That(Vector3.Distance(spatialTwin.localPosition, pose), Is.LessThan(.0001f));
            Assert.That(Vector3.Distance(spatialTwin.lossyScale, scale), Is.LessThan(.0001f));
            markerTransform.rotation = Quaternion.identity;
            ar.transform.position = initialCamera;
            Call(runtime,"SelectScreenPot",0);yield return null;Call(runtime,"Update");
            Capture("field-lens-healthy-photograph-1080x1920.png");
            background.SetActive(false); ui.backgroundColor = new Color(.18f, .24f, .25f); Capture("field-lens-healthy-solid-1080x1920.png"); background.SetActive(true);
            void AssertHit(Button button)
            {
                var r=(RectTransform)button.transform;var point=ui.WorldToScreenPoint(r.TransformPoint(r.rect.center));var results=new List<UnityEngine.EventSystems.RaycastResult>();
                UnityEngine.EventSystems.EventSystem.current.RaycastAll(new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){position=point},results);
                Assert.That(results.Count,Is.GreaterThan(0));var top=results[0].gameObject;
                Assert.That(top==button.gameObject||top.transform.IsChildOf(button.transform),Is.True,button.name+" must be the topmost sorted hit, not behind a scrim; no Save/Accept invoked");
            }
            void AssertFruitTextLayout()
            {
                var note=Get<TMP_Text>(runtime,"fruitReviewNote");var count=Get<TMP_Text>(runtime,"fruitCount");var parent=note.transform.parent;
                Assert.That(note.rectTransform.rect.height,Is.GreaterThanOrEqualTo(note.GetPreferredValues(note.text,note.rectTransform.rect.width,Mathf.Infinity).y));
                var nb=RectTransformUtility.CalculateRelativeRectTransformBounds(parent,note.transform);var cb=RectTransformUtility.CalculateRelativeRectTransformBounds(parent,count.transform);
                Assert.That(cb.min.y-nb.max.y,Is.GreaterThanOrEqualTo(7),"The count and review note stay separate");
                Assert.That(Get<TMP_Text>(runtime,"fruitSelection").gameObject.activeInHierarchy, Is.False);

            }
            var footer = Get<RectTransform[]>(runtime, "screenFooters")[0]; var scroll = Get<ScrollRect[]>(runtime, "screenScrolls")[0];
            Assert.That(footer.GetComponentInParent<ScrollRect>(), Is.Null, "STOP must live outside scrolling content");
            var back = Get<Button>(runtime, "lensBackButton");
            var backRect = (RectTransform)back.transform;
            Assert.That(backRect.rect.width, Is.EqualTo(backRect.rect.height).Within(.1f));
            Assert.That(back.GetComponentInChildren<IconGraphic>().kind, Is.EqualTo(IconKind.Back));
            AssertHit(back); AssertHit(sheetToggle);
            var details = scroll.content.GetComponentsInChildren<Button>(true).Single(b => b.name == "Button Chi tiết");
            var tools = new[] { Get<Button[]>(runtime, "captureButtons")[0], Get<Button[]>(runtime, "fruitButtons")[0], details };
            Assert.That(scroll.content.GetComponentsInChildren<Button>(true).Count(b => b.GetComponentInChildren<TMP_Text>(true).text == "Chụp lá"), Is.EqualTo(1));
            foreach (var button in tools)
            {
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, button.transform);
                Assert.That(bounds.max.y, Is.LessThanOrEqualTo(scroll.viewport.rect.yMax + 1));
                if (bounds.min.y >= scroll.viewport.rect.yMin - 1) AssertHit(button);
            }
            var shortName=plant.Name;plant.Name=new string('a',100);Call(runtime,"RefreshAll");Call(runtime,"Update");yield return null;
            var nameLabel=Get<TMP_Text[]>(runtime,"anchorText")[0];nameLabel.ForceMeshUpdate();Assert.That(nameLabel.text,Does.EndWith("..."));Assert.That(nameLabel.GetPreferredValues(nameLabel.text).x,Is.LessThanOrEqualTo(nameLabel.rectTransform.rect.width));Assert.That(store.Plant("plant-01").Name.Length,Is.EqualTo(100),"Only the header display truncates; Details still receives the original plant ID/name");
            Assert.That(Get<Button[]>(runtime,"screenPotButtons").All(b=>!b.gameObject.activeInHierarchy),
                Is.True, "The open board hides the alternate marker buttons");
            CapturePair("field-lens-long-name-100chars.png");
            plant.Name=shortName;Call(runtime,"RefreshAll");Call(runtime,"Update");
            // Same reference width/density on a shorter 360x533dp-equivalent viewport.
            output.Release(); modelOutput.Release();
            output = Asset(new RenderTexture(1080,1600,24)); output.Create(); ui.targetTexture=output; ui.orthographicSize=800;
            modelOutput=Asset(new RenderTexture(1080,1600,24,RenderTextureFormat.ARGB32)); modelOutput.Create(); ar.targetTexture=modelOutput; ar.aspect=1080f/1600;
            model.GetComponent<RawImage>().texture=modelOutput; hud.GetComponent<RectTransform>().sizeDelta=new Vector2(1080,1600);
            uvWidth=(1080f/1600)/((float)raw.width/raw.height);photo.uvRect=new Rect((1-uvWidth)/2,0,uvWidth,1);
            yield return null; Call(runtime,"RefreshAll"); Call(runtime,"Update"); Canvas.ForceUpdateCanvases(); Capture("field-lens-healthy-1080x1600.png");
            foreach(var button in tools)
            {
                var bounds=RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport,button.transform);
                Assert.That(((RectTransform)button.transform).rect.height, Is.GreaterThanOrEqualTo(136),
                    "Short portrait retains the tap area in scrolling content");
            }
            output.Release(); modelOutput.Release(); output=Asset(new RenderTexture(1080,1920,24));output.Create();ui.targetTexture=output;ui.orthographicSize=960;
            modelOutput=Asset(new RenderTexture(1080,1920,24,RenderTextureFormat.ARGB32));modelOutput.Create();ar.targetTexture=modelOutput;ar.aspect=1080f/1920;model.GetComponent<RawImage>().texture=modelOutput;
            hud.GetComponent<RectTransform>().sizeDelta=new Vector2(1080,1920);uvWidth=(1080f/1920)/((float)raw.width/raw.height);photo.uvRect=new Rect((1-uvWidth)/2,0,uvWidth,1); yield return null; Call(runtime,"RefreshAll");Call(runtime,"Update");
            // Actual production confirmation/slider/cancel, actual Mock App/API; no command sent by cancel.
            Call(runtime,"ConfirmPump",0);Get<Slider>(runtime,"durationSlider").value=20;Call(runtime,"Update");yield return null;CapturePair("field-lens-pump-confirm-20s.png");
            Assert.That(Get<TMP_Text>(runtime,"dialogText").text,Does.Contain("20 giây").And.Contain(plant.Name));
            Call(runtime,"SelectScreenPot",1);Assert.That(Get<int>(runtime,"screenPot"),Is.Zero);
            Get<GameObject>(runtime,"pumpDialog").GetComponentsInChildren<Button>().Single(b=>b.name=="Button Hủy").onClick.Invoke();Assert.That(store.LastCommand("plant-01"),Is.Null);
            // Offline/stale/null are bound to the labels actually rendered.
            store.SetConnection(ConnectionMode.Offline); plant.Latest.Time=DateTimeOffset.UtcNow.AddMinutes(-10);plant.Latest.Soil=null;plant.Health=null;Call(runtime,"RefreshAll");Call(runtime,"Update");yield return null;CapturePair("field-lens-offline-stale-null.png");
            Assert.That(hud.GetComponentsInChildren<TMP_Text>(true).Single(t=>t.name=="Health value"&&t.transform.IsChildOf(Get<GameObject[]>(runtime,"anchors")[0].transform)).text,Is.EqualTo("—"));
            store.SetConnection(ConnectionMode.Mock);plant.Latest.Time=DateTimeOffset.UtcNow;plant.Latest.Soil=55;plant.Health=new Health{Value=1,State="healthy"};Call(runtime,"RefreshAll");
            // Real mock command, then uncertain timeout. All OFF/ON below can only reach MockGardenApi.
            var on=app.Pump("plant-01","on",30,app.Token,PumpBinding.From(store.Plant("plant-01")));while(!on.IsCompleted)yield return null;Assert.That(on.GetAwaiter().GetResult().Ok,Is.True);
            ready=Time.realtimeSinceStartup+5;while(store.LastCommand("plant-01")?.Status!="accepted"){Assert.That(Time.realtimeSinceStartup,Is.LessThan(ready));yield return null;}
            var timeout=Json.Clone(store.LastCommand("plant-01"));timeout.Status="timeout";store.Apply(timeout);
            store.SetAlerts("plant-01",new List<Alert>{new Alert{Id=8121,PlantId="plant-01",Kind="night_heat",CreatedAt=DateTimeOffset.UtcNow,Message="Nhiệt độ ban đêm cao kéo dài. Chuyển chậu tới nơi thoáng mát, tăng thông gió và kiểm tra độ ẩm đất trước khi tưới. Không tự tăng lượng nước khi đất còn ẩm. Kiểm tra trực tiếp cây vào sáng hôm sau."}},default);
            Call(runtime,"OnTracking",0,false);Call(runtime,"RefreshAll");Call(runtime,"Update");yield return null;CapturePair("field-lens-timeout-stop-lost-marker.png");
            scroll.verticalNormalizedPosition=0;yield return null;CapturePair("field-lens-long-alert-scrolled-stop-fixed.png");
            var stops=Get<Button[]>(runtime,"stopButtons");var footerBefore=RectTransformUtility.CalculateRelativeRectTransformBounds(hud.transform,stops[0].transform);
            Call(runtime,"SelectScreenPot",1);Call(runtime,"Update");yield return null;CapturePair("field-lens-selected2-stop-owner1.png");
            Assert.That(stops[0].gameObject.activeInHierarchy,Is.True);Assert.That(stops[0].GetComponentInChildren<TMP_Text>().text,Does.Contain(plant.Name));
            AssertHit(stops[0]);
            var toggleRect = (RectTransform)sheetToggle.transform;
            var togglePosition = toggleRect.anchoredPosition;
            var selectedScroll = Get<ScrollRect[]>(runtime, "screenScrolls")[1];
            selectedScroll.verticalNormalizedPosition = .4f; yield return null;
            var scrollPosition = selectedScroll.content.anchoredPosition;
            sheetToggle.onClick.Invoke(); Canvas.ForceUpdateCanvases();
            var frames = Get<RectTransform[]>(runtime, "screenFrames");
            Assert.That(frames.Count(f => f), Is.EqualTo(2));
            Assert.That(frames.Any(f => f && f.gameObject.activeSelf), Is.False);
            Assert.That(Get<int>(runtime, "screenPot"), Is.EqualTo(1));
            Assert.That(Get<TMP_Text>(runtime, "sheetToggleLabel").text, Is.EqualTo(other.Name));
            Assert.That(Get<TMP_Text>(runtime, "markerReading").text, Is.EqualTo("Mẫu · Ẩm đất " + store.Plant("plant-02").Latest.Soil.Value.ToString("0") + "%"));
            Assert.That(sheetToggle.GetComponentInChildren<TMP_Text>().text, Is.EqualTo(other.Name));
            Assert.That(sheetToggle.GetComponentInChildren<IconGraphic>().kind, Is.EqualTo(IconKind.ChevronUp));
            Assert.That(toggleRect.anchoredPosition, Is.Not.EqualTo(togglePosition));
            Assert.That(stops[0].gameObject.activeInHierarchy, Is.True);
            AssertHit(sheetToggle); AssertHit(stops[0]);
            Call(runtime, "OnApplicationPause", false);
            Call(runtime, "Update");
            var feedback = Get<RectTransform>(runtime, "lensHint");
            Assert.That(feedback.gameObject.activeInHierarchy, Is.False, "A visible tracked plant must suppress rescan prompts");
            CapturePair("field-lens-collapsed-with-stop.png");
            Call(runtime, "SetHud", "Chưa tải được dữ liệu.");
            Call(runtime, "Update");
            Assert.That(feedback.gameObject.activeInHierarchy, Is.True, "Actionable errors stay visible");
            Call(runtime, "OnApplicationPause", false);
            sheetToggle.onClick.Invoke(); Canvas.ForceUpdateCanvases();
            Assert.That(Get<RectTransform>(runtime, "screenPanelGroup").gameObject.activeSelf, Is.True);
            Assert.That(sheetToggle.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("Thu gọn"));
            Assert.That(sheetToggle.GetComponentInChildren<IconGraphic>().kind, Is.EqualTo(IconKind.ChevronDown));
            Assert.That(Get<int>(runtime, "screenPot"), Is.EqualTo(1));
            Assert.That(selectedScroll.content.anchoredPosition.y, Is.EqualTo(scrollPosition.y).Within(1f));
            // Repro RUI05: ON2 confirmation must never cover or hide critical STOP1.
            Call(runtime,"ConfirmPump",1);Call(runtime,"Update");yield return null;Assert.That(Get<GameObject>(runtime,"pumpDialog").activeSelf,Is.True);Assert.That(stops[0].gameObject.activeInHierarchy,Is.True);AssertHit(stops[0]);CapturePair("field-lens-confirm2-keeps-stop1.png");
            Assert.That(sheetToggle.gameObject.activeInHierarchy, Is.False);
            sheetToggle.onClick.Invoke();
            Assert.That(Get<bool>(runtime, "sheetCollapsed"), Is.False);
            Get<GameObject>(runtime,"pumpDialog").GetComponentsInChildren<Button>().Single(b=>b.name=="Button Hủy").onClick.Invoke();
            // Open inside the layout cooldown, as a tap can do in the frame immediately after another layout.
            var shutter = Get<GameObject>(runtime, "captureControls").GetComponentsInChildren<Button>(true).Single(b => b.name == "Button Chụp ảnh").GetComponentInChildren<TMP_Text>();
            var cameraTitle = Get<TMP_Text>(runtime, "lensModeTitle");
            Get<Button[]>(runtime, "captureButtons")[1].onClick.Invoke(); Call(runtime, "Update");
            Assert.That(cameraTitle.text, Is.EqualTo("Chụp lá"));
            Assert.That(shutter.text, Is.EqualTo("Chụp lá"));
            Set(runtime, "captureFeedback", "Nền còn nhiều chi tiết.");
            Call(runtime, "Update");
            Assert.That(Get<TMP_Text>(runtime, "leafCaptureGuide").text, Does.Contain("Nền còn nhiều"));
            Call(runtime, "CancelPhotoCapture");

            Set(runtime,"nextPanelLayout",Time.unscaledTime+10);
            Call(runtime,"BeginFruitPhoto",1);Call(runtime,"Update");yield return null;Assert.That(stops[0].gameObject.activeInHierarchy,Is.True);Assert.That(Get<TMP_Text>(runtime,"leafCaptureGuide").text,Does.Contain(other.Name));AssertHit(stops[0]);Capture("field-lens-framing-keeps-stop1.png");
            Assert.That(sheetToggle.gameObject.activeInHierarchy, Is.False);
            sheetToggle.onClick.Invoke();
            Assert.That(Get<bool>(runtime, "sheetCollapsed"), Is.False);
            Assert.That(cameraTitle.text, Is.EqualTo("Đếm quả"));
            Assert.That(shutter.text, Is.EqualTo("Chụp quả"));
            var framingGuide=Get<TMP_Text>(runtime,"leafCaptureGuide");framingGuide.ForceMeshUpdate();
            Assert.That(framingGuide.rectTransform.rect.height,Is.GreaterThanOrEqualTo(framingGuide.GetPreferredValues(framingGuide.text,framingGuide.rectTransform.rect.width,Mathf.Infinity).y),"New framing instructions must reflow on the first frame, before the layout throttle expires");
            Assert.That(framingGuide.isTextTruncated,Is.False,"Show the whole capture instruction rather than an ellipsis");
            CapturePair("field-lens-framing-full-instructions.png");
            photo.texture=Texture2D.whiteTexture;Capture("field-lens-framing-bright-feed.png");
            var crop=Get<RectTransform>(runtime,"captureFrame");var edgePoint=ui.WorldToScreenPoint(crop.TransformPoint(new Vector3(crop.rect.xMax,0,0)));
            var priorActive=RenderTexture.active;RenderTexture.active=output;var edgePixels=Asset(new Texture2D(17,17,TextureFormat.RGB24,false));edgePixels.ReadPixels(new Rect(Mathf.RoundToInt(edgePoint.x)-8,Mathf.RoundToInt(edgePoint.y)-8,17,17),0,0);edgePixels.Apply();RenderTexture.active=priorActive;
            Assert.That(edgePixels.GetPixels().Any(c=>c.r<.4f&&c.g<.4f&&c.b<.4f),Is.True,"Bright camera feeds need a dark backing beside the crop border");
            Assert.That(edgePixels.GetPixels().Any(c=>c.r>.85f&&c.g>.85f&&c.b>.85f),Is.True,"The crop border must retain a bright edge beside its backing");photo.texture=raw;
            Call(runtime,"HideCaptureOverlays");Assert.That(hud.gameObject.activeSelf,Is.False);Assert.That(stops[0].gameObject.activeInHierarchy,Is.False,"Actual ReadPixels interval hides every UI including STOP");hud.gameObject.SetActive(true);Call(runtime,"CancelPhotoCapture");
            var reviewTexture=Photo("raw_IMG_1246.png");Set(runtime,"selectedPlantId","plant-02");Set(runtime,"selectedTarget",1);Set(runtime,"pendingFruit",new FruitPhotoSnapshot{plantId="plant-02",capturedUtc=DateTime.UtcNow.ToString("o"),png=Convert.ToBase64String(reviewTexture.EncodeToPNG()),marks=ReadabilityCachedFruitMarks()});Set(runtime,"fruitReviewTexture",reviewTexture);Call(runtime,"ShowFruitReview");Call(runtime,"Update");yield return null;CapturePair("field-lens-fruit-review-cached-neural24-stop1.png");
            Assert.That(stops[0].gameObject.activeInHierarchy,Is.True);Assert.That(Get<TMP_Text>(runtime,"fruitReviewTitle").text,Does.Contain(other.Name));AssertFruitTextLayout();AssertHit(Get<Button>(runtime,"fruitConfirm"));AssertHit(stops[0]);
            AssertHit(Get<Button>(runtime, "fruitEdit"));
            var pending24=Get<FruitPhotoSnapshot>(runtime,"pendingFruit");pending24.marks=Enumerable.Range(0,512).Select(i=>new FruitMark{x=.5f,y=.5f,color=i%3,small=i%3==2}).ToList();Call(runtime,"RedrawFruitReview");AssertFruitTextLayout();CapturePair("field-lens-fruit-review-512-overlapped.png");
            Call(runtime,"SelectScreenPot",0);Assert.That(Get<int>(runtime,"screenPot"),Is.EqualTo(1));Call(runtime,"CancelPhotoCapture");
            var leaf=Asset(new Texture2D(2,2));
            var leafSamples=Environment.GetEnvironmentVariable("SG_TEST_LEAF_SAMPLE_DIR") ??
                Path.GetFullPath(Path.Combine(Application.dataPath,"../../../ml/artifacts/release/samples"));
            Assert.That(leaf.LoadImage(File.ReadAllBytes(Path.Combine(leafSamples,"08_tomato_septoria_leaf_spot.jpg"))),Is.True);
            Call(runtime, "BeginCapture", 1);
            Call(runtime, "PrepareLeafReview", leaf.EncodeToPNG());
            Assert.That(Get<GameObject>(runtime, "photoReview").activeSelf, Is.True);
            Call(runtime, "Update"); yield return null;
            CapturePair("field-lens-leaf-review-stop1.png");
            Assert.That(stops[0].gameObject.activeInHierarchy, Is.True);
            var editLeaf = Get<Button>(runtime, "photoReviewEdit");
            var leafRotate = Get<Button>(runtime, "photoReviewRotate");
            Assert.That(editLeaf.gameObject.activeInHierarchy, Is.True);
            Assert.That(leafRotate.gameObject.activeInHierarchy, Is.False);
            editLeaf.onClick.Invoke(); // Open tools on this same capture.
            Assert.That(leafRotate.gameObject.activeInHierarchy, Is.False);
            editLeaf.onClick.Invoke();
            Assert.That(leafRotate.gameObject.activeInHierarchy, Is.True);
            editLeaf.onClick.Invoke();
            Assert.That(leafRotate.gameObject.activeInHierarchy, Is.False);
            Assert.That(Get<RectTransform>(runtime,"lensChrome").gameObject.activeInHierarchy,Is.False);Assert.That(Get<RectTransform>(runtime,"lensHint").gameObject.activeInHierarchy,Is.False);
            Assert.That(Get<TMP_Text>(runtime,"photoReviewTitle").text,Does.Contain(other.Name));AssertHit(Get<Button>(runtime,"photoReviewConfirm"));AssertHit(stops[0]);
            stops[0].onClick.Invoke();ready=Time.realtimeSinceStartup+5;while(store.LastCommand("plant-01")?.Action!="off"||store.LastCommand("plant-01")?.Status!="done"){Assert.That(Time.realtimeSinceStartup,Is.LessThan(ready));yield return null;}
            Assert.That(store.LastCommand("plant-02"),Is.Null,"STOP while viewing pot2 must still send only OFF1");
            Assert.That(Get<GameObject>(runtime,"photoReview").activeSelf,Is.True);Assert.That(Get<string>(runtime,"selectedPlantId"),Is.EqualTo("plant-02"));Call(runtime,"CancelPhotoCapture");
            Call(runtime,"ShowDiagnosis",1,new Diagnosis{Id="field-lens-uncertain",Uncertain=true,Confidence=.4f});Call(runtime,"RefreshAll");Call(runtime,"Update");yield return null;CapturePair("field-lens-diagnosis-uncertain.png");
            var hierarchy = new JArray(hud.GetComponentsInChildren<RectTransform>(true).Select(r => new JObject { ["name"] = r.name, ["parent"] = r.parent ? r.parent.name : "", ["width"] = r.rect.width, ["height"] = r.rect.height, ["active"] = r.gameObject.activeInHierarchy }));
            File.WriteAllText(TestEvidence.PathFor("fruit-photo/field-lens-hierarchy.json"), hierarchy.ToString());
            File.WriteAllText(TestEvidence.PathFor("fruit-photo/field-lens-provenance.json"), new JObject { ["background"] = "Laboro raw_IMG_1246.png; CC BY-NC-SA4.0; development fixture outside Assets", ["tracking"] = "SIMULATED OnTracking signals, disabled native controller", ["sensor_data"] = "REAL Mock AppBootstrap/MockGardenApi; values overridden for presentation states; no hardware/network", ["phone_or_field_test"] = false }.ToString());
            Assert.That(userPaths.Select(HashFile).ToArray(),Is.EqualTo(userHashes),"Raycast-only review proof must preserve every existing leaf/fruit byte of plant01/02");
            File.WriteAllText(TestEvidence.PathFor("fruit-photo/user-photo-preservation.json"),new JObject{["plant01_02_files_unchanged"]=true,["save_or_accept_invoked"]=false,["mock_prefs_restored_in_finally"]=true}.ToString());
            output.Release(); modelOutput.Release();
            }
            finally { if(hadMock) PlayerPrefs.SetInt("sg.v2.mock",priorMock); else PlayerPrefs.DeleteKey("sg.v2.mock"); }
        }
    }
}
