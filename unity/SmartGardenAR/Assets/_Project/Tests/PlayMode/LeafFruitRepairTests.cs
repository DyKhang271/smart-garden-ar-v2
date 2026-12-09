using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartGarden.Twin;
using SmartGarden.UI;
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
        [UnityTest] public IEnumerator CachedTwentyFourMarkersKeepDataAndStayInsidePhotograph()
        {
            var runtime = Runtime();
            string path = Path.GetFullPath(Path.Combine(Environment.GetEnvironmentVariable("SG_TEST_PROJECT_ROOT") ?? Path.Combine(Application.dataPath, "../../.."), "unity/evidence/fruit-count-20261030/modern-final-r2/fruit-photo/raw_IMG_1246.png-candidates.json"));
            var marks = JObject.Parse(File.ReadAllText(path))["marks"].ToObject<List<FruitMark>>();
            string before = JsonUtility.ToJson(new FruitPhotoSnapshot { marks = marks });
            var snapshot = new FruitPhotoSnapshot { plantId = Id, marks = marks };
            Set(runtime, "pendingFruit", snapshot); Set(runtime, "fruitReviewTexture", Photo("raw_IMG_1246.png")); Call(runtime, "ShowFruitReview"); Get<Button>(runtime, "fruitEdit").onClick.Invoke();
            var camera = Own(new GameObject("Cached fruit evidence", typeof(Camera))).GetComponent<Camera>();
            var output = Asset(new RenderTexture(1080, 1920, 24)); output.Create(); camera.targetTexture = output; ConfigureUiCamera(runtime, camera);
            yield return null; Canvas.ForceUpdateCanvases();
            foreach (var t in Get<Canvas>(runtime, "hud").GetComponentsInChildren<TMP_Text>()) t.ForceMeshUpdate();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = output }); Save(output, "cached24-review.png");
            var image = Get<RawImage>(runtime, "fruitImage"); var buttons = Get<List<GameObject>>(runtime, "fruitMarkerObjects");
            var rects = buttons.Select(b => { var r = (RectTransform)b.transform; return new Rect(r.anchoredPosition.x, -r.anchoredPosition.y, r.rect.width, r.rect.height); }).ToArray();
            File.WriteAllText(TestEvidence.PathFor("fruit-photo/cached24-layout.json"), new JObject { ["source"] = path, ["cachedOnlyNoInference"] = true, ["count"] = marks.Count, ["imageWidth"] = image.rectTransform.rect.width, ["imageHeight"] = image.rectTransform.rect.height, ["labels"] = JArray.FromObject(rects.Select((r,i) => new { id=i+1,x=r.x,y=r.y,w=r.width,h=r.height })) }.ToString());
            Assert.That(marks.Count, Is.EqualTo(24)); Assert.That(JsonUtility.ToJson(new FruitPhotoSnapshot { marks = marks }), Is.EqualTo(before));
            for (int i = 0; i < rects.Length; i++)
            {
                Assert.That(rects[i].xMin, Is.GreaterThanOrEqualTo(4), "ID " + (i + 1)); Assert.That(rects[i].xMax, Is.LessThanOrEqualTo(image.rectTransform.rect.width-4), "ID " + (i + 1));
                Assert.That(rects[i].yMin, Is.GreaterThanOrEqualTo(4)); Assert.That(rects[i].yMax, Is.LessThanOrEqualTo(image.rectTransform.rect.height-4));
                for (int j = i + 1; j < rects.Length; j++) Assert.That(rects[i].Overlaps(rects[j]), Is.False, "IDs " + (i + 1) + "/" + (j + 1));
            }
            var events = Own(new GameObject("Repair raycast EventSystem",typeof(EventSystem))).GetComponent<EventSystem>();
            ClickMarker(runtime,camera,events,23); Assert.That(Get<int>(runtime,"selectedFruit"),Is.EqualTo(23));
            yield return null; Canvas.ForceUpdateCanvases(); foreach(var t in Get<Canvas>(runtime,"hud").GetComponentsInChildren<TMP_Text>())t.ForceMeshUpdate();
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=output}); Save(output,"cached24-selected24.png");
            Assert.That(JsonUtility.ToJson(new FruitPhotoSnapshot {marks=marks}),Is.EqualTo(before),"Selecting border ID never moves its source center/bbox");
            ClickMarker(runtime,camera,events,16); Assert.That(Get<int>(runtime, "selectedFruit"), Is.EqualTo(16));
            yield return null; Canvas.ForceUpdateCanvases(); ClickMarker(runtime,camera,events,15); Assert.That(Get<int>(runtime,"selectedFruit"),Is.EqualTo(15));
            yield return null; Canvas.ForceUpdateCanvases(); ClickMarker(runtime,camera,events,16);
            Call(runtime, "SetFruitColor", 1); Assert.That(marks[16].color, Is.EqualTo(1)); Assert.That(marks[16].automatic, Is.False);
            Call(runtime, "StepFruit", 1); Assert.That(Get<int>(runtime, "selectedFruit"), Is.EqualTo(17));
            Call(runtime, "RemoveFruit"); Assert.That(marks.Count, Is.EqualTo(23)); Call(runtime, "AddFruitAt", new Vector2(.98f,.5f)); Assert.That(marks.Count, Is.EqualTo(24));
            Assert.That(marks.Last().x, Is.EqualTo(.98f)); Assert.That(marks.Last().y, Is.EqualTo(.5f)); Assert.That(FruitPhotoStore.Load(Id), Is.Null);
            output.Release();
        }
        void ClickMarker(ArGardenRuntime runtime, Camera camera, EventSystem events, int index)
        {
            var target = Get<List<GameObject>>(runtime,"fruitMarkerObjects")[index]; var rect=(RectTransform)target.transform;
            var point=RectTransformUtility.WorldToScreenPoint(camera,rect.TransformPoint(rect.rect.center));
            var pointer=new PointerEventData(events) { position=point, button=PointerEventData.InputButton.Left };
            var hits=new List<RaycastResult>(); events.RaycastAll(pointer,hits);
            Assert.That(hits.Count,Is.GreaterThan(0));
            Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.EqualTo(target.GetComponent<Button>()),"Top actual raycast must hit ID "+(index+1));
            ExecuteEvents.Execute(hits[0].gameObject,pointer,ExecuteEvents.pointerClickHandler);
        }
        [UnityTest] public IEnumerator Dense512KeepsFullNumbersAndSelectedMarkerRaycast()
        {
            var runtime=Runtime(); Set(runtime,"pendingFruit",Snapshot(512)); Set(runtime,"fruitReviewTexture",Photo()); Call(runtime,"ShowFruitReview"); Get<Button>(runtime, "fruitEdit").onClick.Invoke();
            var camera=Own(new GameObject("Dense review camera",typeof(Camera))).GetComponent<Camera>();
            var output=Asset(new RenderTexture(1080,1920,24)); output.Create(); camera.targetTexture=output; ConfigureUiCamera(runtime,camera);
            var events=Own(new GameObject("Dense EventSystem",typeof(EventSystem))).GetComponent<EventSystem>();
            Call(runtime,"StepFruit",-1); yield return null; Canvas.ForceUpdateCanvases();
            var button=Get<List<GameObject>>(runtime,"fruitMarkerObjects")[511]; var label=button.GetComponentInChildren<TMP_Text>(); label.ForceMeshUpdate();
            Assert.That(label.text,Is.EqualTo("512")); Assert.That(label.GetPreferredValues(label.text).x,Is.LessThanOrEqualTo(label.rectTransform.rect.width));
            ClickMarker(runtime,camera,events,511); Assert.That(Get<int>(runtime,"selectedFruit"),Is.EqualTo(511));
            yield return null; Canvas.ForceUpdateCanvases(); foreach(var t in Get<Canvas>(runtime,"hud").GetComponentsInChildren<TMP_Text>())t.ForceMeshUpdate();
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=output}); Save(output,"SYNTHETIC-dense512-selected512.png");
            Call(runtime,"StepFruit",1); Assert.That(Get<int>(runtime,"selectedFruit"),Is.Zero); output.Release();
        }
    }

    public class LeafRepairProbeTests
    {
        [TestCase(256)][TestCase(512)] public void EnclosedMicroHoleBoundScalesWithoutFillingLargerRegions(int size)
        {
            int scale=size/256, side=4*scale; var source=new Texture2D(size,size,TextureFormat.RGB24,false); Texture2D cutout=null;
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++)
            {
                bool leaf=Mathf.Pow((x-128*scale)/(57f*scale),2)+Mathf.Pow((y-128*scale)/(96f*scale),2)<1;
                bool small=x>=100*scale&&x<100*scale+side&&y>=120*scale&&y<120*scale+side;
                bool larger=x>=140*scale&&x<140*scale+side&&y>=120*scale&&y<120*scale+side || x==140*scale+side&&y==120*scale;
                pixels[y*size+x]=leaf&&!small&&!larger?new Color32(65,120,45,255):new Color32(230,230,230,255);
            }
            source.SetPixels32(pixels);source.Apply();
            try {Assert.That(LeafPhotoExtractor.TryExtract(source,out cutout,out var reason),Is.True,reason); Assert.That(cutout.GetPixels32().Count(c=>c.a==255&&c.r==230&&c.g==230&&c.b==230),Is.EqualTo(side*side),"Fill bounded enclosed region, preserve the region one pixel above the bound");}
            finally {UnityEngine.Object.DestroyImmediate(source);if(cutout)UnityEngine.Object.DestroyImmediate(cutout);}
        }
        [TestCase("hole")][TestCase("shadow")][TestCase("shadow-noise")][TestCase("shadow-rgb-noise")][TestCase("shadow-colored")][TestCase("brown")][TestCase("black-lesion")][TestCase("speckled-brown")][TestCase("speckled-black")][TestCase("brown-edge")][TestCase("all-brown")][TestCase("green-paper")][TestCase("low-contrast")][TestCase("contact-edge")]
        public void SyntheticSeparationPreservesColorsAndRejectsAmbiguity(string kind)
        {
            const int size = 256;
            var source = new Texture2D(size, size, TextureFormat.RGB24, false); Texture2D cutout = null;
            var background = kind == "green-paper" ? new Color32(150,190,145,255) : new Color32(230,230,230,255);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                bool leaf = Mathf.Pow((x-128)/57f,2)+Mathf.Pow((y-128)/96f,2)<1;
                if (kind == "contact-edge") leaf = Mathf.Pow((x-128)/57f,2)+Mathf.Pow((y-80)/96f,2)<1;
                bool spot = Mathf.Pow((x-130)/24f,2)+Mathf.Pow((y-120)/32f,2)<1;
                var color = leaf ? new Color32(65,120,45,255) : background;
                if (kind == "all-brown" && leaf) color = new Color32(112,66,27,255);
                if (kind == "brown-edge" && leaf && x < 110) color = new Color32(110,60,25,255);
                if (kind == "low-contrast" && leaf) color = new Color32(222,229,220,255);
                if (kind == "brown" && spot) color = new Color32(110,60,25,255);
                if (kind == "black-lesion" && spot) color = new Color32(30,30,30,255);
                if(kind.StartsWith("speckled")&&spot)
                {
                    color=kind=="speckled-brown"?new Color32(110,60,25,255):new Color32(30,30,30,255);
                    if(x>=120&&x<=142&&y>=110&&y<=132&&x%10<3&&y%10<3) { byte value=(byte)((x/10+y/10)%2==0?230:210); color=new Color32(value,value,value,255); }
                }
                if (kind == "hole" && spot) color = background;
                if (kind.StartsWith("shadow") && !leaf && Mathf.Pow((x-153)/65f,2)+Mathf.Pow((y-135)/100f,2)<1)
                {
                    int noise = kind == "shadow-noise" ? ((x*17+y*31)%7)-3 : 0;
                    color = new Color32((byte)(170+noise),(byte)(kind=="shadow-colored"?180:170+noise),(byte)(170+noise),255);
                    if(kind=="shadow-rgb-noise") color=new Color32((byte)(167+(x*17+y*31)%7),(byte)(167+(x*11+y*19)%7),(byte)(167+(x*7+y*13)%7),255);
                }
                pixels[y*size+x]=color;
            }
            source.SetPixels32(pixels); source.Apply();
            try
            {
                File.WriteAllBytes(TestEvidence.PathFor("leaf-probes/SYNTHETIC-"+kind+"-source.png"),source.EncodeToPNG());
                bool accepted = LeafPhotoExtractor.TryExtract(source,out cutout,out var message);
                int backgroundOpaque = 0, shadowOpaque = 0, brownOpaque = 0, blackOpaque = 0, paleOpaque=0;
                if(cutout)
                {
                    File.WriteAllBytes(TestEvidence.PathFor("leaf-probes/SYNTHETIC-"+kind+"-cutout.png"),cutout.EncodeToPNG());
                    foreach(var c in cutout.GetPixels32().Where(c=>c.a>0)) { if(c.r==230&&c.g==230&&c.b==230) backgroundOpaque++; if(c.r==170&&c.g==170&&c.b==170) shadowOpaque++; if(c.r==110&&c.g==60&&c.b==25) brownOpaque++; if(c.r==30&&c.g==30&&c.b==30)blackOpaque++; if((c.r==210||c.r==230)&&c.g==c.r&&c.b==c.r)paleOpaque++; }
                }
                File.WriteAllText(TestEvidence.PathFor("leaf-probes/SYNTHETIC-"+kind+".json"),new JObject { ["synthetic"]=true,["accepted"]=accepted,["message"]=message,["backgroundOpaque"]=backgroundOpaque,["shadowOpaque"]=shadowOpaque,["brownOpaque"]=brownOpaque }.ToString());
                if(kind=="hole") { Assert.That(accepted,Is.True,message); Assert.That(backgroundOpaque,Is.Zero,"A physical hole must not become an opaque patch of background"); }
                if(kind=="shadow") Assert.That(shadowOpaque,Is.Zero,"Reject an ambiguous attached shadow rather than calling it leaf");
                if(kind=="shadow-noise"||kind=="shadow-rgb-noise") Assert.That(accepted,Is.False,"Neutral noisy shadow remains ambiguous and requires retake");
                if(kind=="shadow-colored") { Assert.That(accepted,Is.True,"Known color-separation limitation retained as an explicit warning"); Assert.That(message,Does.Contain("kiểm kỹ bóng đổ")); }
                if(kind=="brown") { Assert.That(accepted,Is.True,message); Assert.That(brownOpaque,Is.GreaterThan(2000)); }
                if(kind=="black-lesion") {Assert.That(accepted,Is.True,message); Assert.That(blackOpaque,Is.EqualTo(pixels.Count(c=>c.r==30&&c.g==30&&c.b==30)));}
                if(kind=="brown-edge") {Assert.That(accepted,Is.True,message); Assert.That(brownOpaque,Is.EqualTo(pixels.Count(c=>c.r==110&&c.g==60&&c.b==25)));}
                if(kind=="all-brown") Assert.That(accepted,Is.True,message);
                if(kind.StartsWith("speckled")) {Assert.That(accepted,Is.True,message); Assert.That(paleOpaque,Is.EqualTo(81),"Small enclosed pale/grey speckles retain source RGB and opacity");}
                if(kind=="green-paper") Assert.That(accepted,Is.True,message);
                if(kind=="low-contrast"||kind=="contact-edge") Assert.That(accepted,Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(source); if(cutout) UnityEngine.Object.DestroyImmediate(cutout); }
        }

        [Test] public void PackagedTwentyPhotographsExtractionAuditOnly()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath,"../../../ml/artifacts/release/samples"));
            var rows = new JArray();
            foreach(string path in Directory.GetFiles(root,"*.jpg").OrderBy(p=>p))
            {
                var source = new Texture2D(2,2); Texture2D cutout=null;
                try
                {
                    Assert.That(source.LoadImage(File.ReadAllBytes(path)),Is.True);
                    bool accepted = LeafPhotoExtractor.TryExtract(source,out cutout,out var reason);
                    int opaque = cutout ? cutout.GetPixels32().Count(c=>c.a==255) : 0;
                    rows.Add(new JObject { ["file"]=Path.GetFileName(path),["accepted"]=accepted,["status"]=accepted?(reason.StartsWith("Có vùng")?"warning":"accepted"):"rejected",["reason"]=reason,["opaquePixels"]=opaque,["cutoutWidth"]=cutout?cutout.width:0,["cutoutHeight"]=cutout?cutout.height:0 });
                    if(cutout) File.WriteAllBytes(TestEvidence.PathFor("leaf-matrix/"+Path.GetFileNameWithoutExtension(path)+"-cutout.png"),cutout.EncodeToPNG());
                }
                finally { UnityEngine.Object.DestroyImmediate(source); if(cutout)UnityEngine.Object.DestroyImmediate(cutout); }
            }
            File.WriteAllText(TestEvidence.PathFor("leaf-matrix/audit.json"),new JObject { ["scope"]="Extractor only, existing PlantVillage fixtures; no inference, no mask ground truth, no field quality claim",["images"]=rows }.ToString());
            Assert.That(rows.Count,Is.EqualTo(20));
        }
    }

    public partial class LeafPhotoRuntimeTests
    {
        [UnityTest] public IEnumerator RotationPersistsPixelsAndAlphaForOnlySelectedPlant()
        {
            var runtime=Own(new GameObject("Rotation review runtime")).AddComponent<ArGardenRuntime>(); runtime.enabled=false;
#if UNITY_EDITOR
            Set(runtime,"font",UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSans SDF.asset"));
#endif
            Set(runtime,"store",new SmartGarden.State.GardenStore()); Call(runtime,"BuildHud"); objects.Add(Get<Canvas>(runtime,"hud").gameObject);
            Set(runtime,"selectedPlantId",Id); Set(runtime,"selectedTarget",0); ArTestProfile.Bind(runtime,Id); Set(runtime,"photoCapture",true); Set(runtime,"captureBuffer",Photograph("02_tomato_early_blight.jpg")); Call(runtime,"ProcessLeafPhoto");
            var pending=Get<Texture2D>(runtime,"pendingLeaf"); Assert.That(pending,Is.Not.Null); var before=pending.GetPixels32();
            string quality=Get<TMP_Text>(runtime,"photoReviewNote").text; Assert.That(quality,Does.Contain("kiểm kỹ bóng đổ"));
            Call(runtime,"RotateLeafPhoto"); Assert.That(pending.GetPixels32(),Is.EqualTo(before.Reverse().ToArray()));
            Assert.That(Get<TMP_Text>(runtime,"photoReviewNote").text,Is.EqualTo(quality));
            Call(runtime,"RotateLeafPhoto"); Assert.That(pending.GetPixels32(),Is.EqualTo(before));
            Call(runtime,"RotateLeafPhoto"); var expected=pending.EncodeToPNG(); Directory.CreateDirectory(PhotoPath(Id)+".tmp"); Call(runtime,"AcceptLeafPhoto");
            Assert.That(Get<TMP_Text>(runtime,"photoReviewNote").text,Does.Contain(quality)); Assert.That(Get<Texture2D>(runtime,"pendingLeaf"),Is.EqualTo(pending));
            Directory.Delete(PhotoPath(Id)+".tmp"); Call(runtime,"AcceptLeafPhoto");
            var saved=Own(LeafPhotoStore.Load(Id)); Assert.That(saved.EncodeToPNG(),Is.EqualTo(expected)); Assert.That(LeafPhotoStore.Has(OtherId),Is.False); yield return null;
        }
        [UnityTest] public IEnumerator WarningReviewReflowsAtPortrait1920And1600()
        {
            var runtime=Own(new GameObject("Warning review runtime")).AddComponent<ArGardenRuntime>(); runtime.enabled=false;
#if UNITY_EDITOR
            Set(runtime,"font",UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSans SDF.asset"));
#endif
            var store=new SmartGarden.State.GardenStore();
            var plant=SmartGarden.Data.Json.Read<SmartGarden.Data.PlantSummary>(Resources.Load<TextAsset>("Fixtures/plant_summary.online").text); plant.Id=Id; plant.Name=string.Concat(Enumerable.Repeat("Cà chua ngoài vườn ",6)).Substring(0,100); plant.MarkerId="pot-01";
            store.ReplacePlants(new List<SmartGarden.Data.PlantSummary>{plant}); Set(runtime,"store",store); Call(runtime,"BuildHud"); var hud=Get<Canvas>(runtime,"hud"); objects.Add(hud.gameObject);
            Set(runtime,"selectedPlantId",Id); Set(runtime,"selectedTarget",0); ArTestProfile.Bind(runtime,Id); Set(runtime,"photoCapture",true); Set(runtime,"captureBuffer",Photograph("02_tomato_early_blight.jpg")); Call(runtime,"ProcessLeafPhoto");
            var camera=Own(new GameObject("Warning review camera",typeof(Camera))).GetComponent<Camera>(); camera.transform.position=new Vector3(0,0,-10); camera.orthographic=true; camera.cullingMask=1<<5;
            hud.renderMode=RenderMode.ScreenSpaceCamera; hud.worldCamera=camera; hud.planeDistance=1; hud.GetComponent<CanvasScaler>().enabled=false;
            foreach(var safe in hud.GetComponentsInChildren<SmartGarden.UI.SafeArea>()){safe.enabled=false;GardenAppView.Stretch((RectTransform)safe.transform);}
            foreach(var node in hud.GetComponentsInChildren<Transform>(true))node.gameObject.layer=5;
            foreach(int height in new[]{1920,1600})
            {
                var output=Own(new RenderTexture(1080,height,24)); output.Create(); camera.targetTexture=output; camera.orthographicSize=height*.5f; hud.GetComponent<RectTransform>().sizeDelta=new Vector2(1080,height);
                Call(runtime,"RotateLeafPhoto"); yield return null; Canvas.ForceUpdateCanvases();
                var note=Get<TMP_Text>(runtime,"photoReviewNote"); note.ForceMeshUpdate();
                var title=Get<TMP_Text>(runtime,"photoReviewTitle"); Assert.That(title.text,Does.Contain(plant.Name)); Assert.That(title.GetPreferredValues(title.text,912,Mathf.Infinity).y,Is.LessThanOrEqualTo(title.rectTransform.rect.height));
                Assert.That(-title.rectTransform.anchoredPosition.y+title.rectTransform.rect.height+8,Is.LessThanOrEqualTo(-note.rectTransform.anchoredPosition.y+.01f));
                Assert.That(note.text,Does.Contain("kiểm kỹ bóng đổ")); Assert.That(note.GetPreferredValues(note.text,912,Mathf.Infinity).y,Is.LessThanOrEqualTo(note.rectTransform.rect.height));
                var background=(RectTransform)Get<RawImage>(runtime,"photoReviewImage").transform.parent;
                Assert.That(-note.rectTransform.anchoredPosition.y+note.rectTransform.rect.height+24,Is.LessThanOrEqualTo(-background.anchoredPosition.y+.01f));
                foreach(var text in hud.GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate();
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=output}); Save(output,"warning-review-"+height+".png"); output.Release();
            }
            LeafPhotoStore.Save(Id,Get<Texture2D>(runtime,"pendingLeaf")); Call(runtime,"CancelPhotoCapture"); Call(runtime,"ConfirmResetPhoto",0); Canvas.ForceUpdateCanvases();
            var resetTitle=Get<TMP_Text>(runtime,"photoReviewTitle"); var resetNote=Get<TMP_Text>(runtime,"photoReviewNote");
            Assert.That(resetTitle.GetPreferredValues(resetTitle.text,912,Mathf.Infinity).y,Is.LessThanOrEqualTo(resetTitle.rectTransform.rect.height));
            Assert.That(-resetTitle.rectTransform.anchoredPosition.y+resetTitle.rectTransform.rect.height+8,Is.LessThanOrEqualTo(-resetNote.rectTransform.anchoredPosition.y+.01f));
            Assert.That(Get<RawImage>(runtime,"photoReviewImage").transform.parent.gameObject.activeSelf,Is.False);
        }
        [UnityTest] public IEnumerator RenderAcceptedRealAndSyntheticHoleOnBothV3Layouts()
        {
            var camera=Own(new GameObject("Leaf repair model camera",typeof(Camera))).GetComponent<Camera>();
            camera.transform.position=new Vector3(2.4f,1.38f,-3.3f); camera.transform.LookAt(new Vector3(0,.73f,0)); camera.orthographic=true; camera.orthographicSize=.84f;
            camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=new Color(.94f,.95f,.91f);
            var light=Own(new GameObject("Leaf repair model light",typeof(Light))).GetComponent<Light>(); light.type=LightType.Directional; light.transform.rotation=Quaternion.Euler(45,-30,0);
            var output=Own(new RenderTexture(1080,1600,24)); output.Create(); camera.targetTexture=output;
            foreach(string file in new[]{"18_tomato_healthy.jpg","08_tomato_septoria_leaf_spot.jpg","05_tomato_late_blight.jpg"})
            {
                Assert.That(LeafPhotoExtractor.TryExtract(Photograph(file),out var cutout,out var reason),Is.True,reason); Own(cutout); LeafPhotoStore.Save(Id,cutout);
                FruitPhotoStore.Save(new FruitPhotoSnapshot { plantId=Id,capturedUtc=DateTime.UtcNow.ToString("o"),png=Convert.ToBase64String(Photograph(file).EncodeToPNG()),method="manual-synthetic-fixture-no-inference",inferenceBackend="not-run-manual-fixture",marks=Enumerable.Range(0,6).Select(i=>new FruitMark {x=.2f+i*.1f,y=.5f,radius=.03f,color=i%3,small=i%3==2}).ToList() });
                foreach(string prefab in new[]{"PlantTwin","PlantTwin_LOD"})
                {
                    var twin=Twin(prefab,Id); twin.Apply(new TwinVisualState { LeafColor=Color.magenta, Curl=.8f, Droop=.35f, Greyed=true }); for(int frame=0;frame<12;frame++)yield return null;
                    Assert.That(twin.GetComponent<LeafPhotoAppearance>().LeafCount,Is.EqualTo(prefab=="PlantTwin"?143:94)); Assert.That(twin.GetComponent<FruitPhotoAppearance>().RenderedCount,Is.EqualTo(6));
                    var foliage=FoliageProperties(twin);
                    Assert.That(foliage.GetTexture("_PhotoMap"),Is.Not.Null);
                    Assert.That(foliage.GetFloat("_Grey"),Is.Zero);
                    RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=output}); Save(output,"SYNTHETIC-count6-leaf-"+Path.GetFileNameWithoutExtension(file)+"-"+prefab+".png");
                    LeafPhotoStore.Delete(Id); yield return null; Assert.That(twin.GetComponent<LeafPhotoAppearance>().Active,Is.False); Assert.That(twin.GetComponent<FruitPhotoAppearance>().RenderedCount,Is.EqualTo(6),"Reset leaf never changes fruit snapshot"); LeafPhotoStore.Save(Id,cutout); yield return null;
                    UnityEngine.Object.Destroy(twin.gameObject); yield return null;
                }
            }
            output.Release();
        }
        [UnityTest] public IEnumerator SyntheticHoleRendersAlphaAndBrownOnBothMeshSidesAndLayouts()
        {
            var source=Own(new Texture2D(256,256,TextureFormat.RGB24,false)); var pixels=new Color32[256*256];
            for(int y=0;y<256;y++)for(int x=0;x<256;x++)
            {
                bool blade=Mathf.Pow((x-128)/57f,2)+Mathf.Pow((y-128)/96f,2)<1;
                bool hole=Mathf.Pow((x-130)/24f,2)+Mathf.Pow((y-120)/32f,2)<1;
                pixels[y*256+x]=blade&&!hole?new Color32(112,66,27,255):new Color32(230,230,230,255);
            }
            source.SetPixels32(pixels); source.Apply(); Assert.That(LeafPhotoExtractor.TryExtract(source,out var cutout,out var reason),Is.True,reason); Own(cutout);
            File.WriteAllBytes(TestEvidence.PathFor("leaf-photo/SYNTHETIC-brown-hole-cutout.png"),cutout.EncodeToPNG());
            var mesh=Own(LeafPhotoAppearance.CreateMesh((float)cutout.width/cutout.height)); var material=Own(new Material(Resources.Load<Material>("LeafPhoto/PhotoLeaf"))); material.SetTexture("_BaseMap",cutout);
            var bladeObject=Own(new GameObject("Synthetic perforated blade",typeof(MeshFilter),typeof(MeshRenderer))); bladeObject.GetComponent<MeshFilter>().sharedMesh=mesh; bladeObject.GetComponent<MeshRenderer>().sharedMaterial=material;
            var camera=Own(new GameObject("Two-sided alpha camera",typeof(Camera))).GetComponent<Camera>(); camera.orthographic=true; camera.orthographicSize=.7f; camera.clearFlags=CameraClearFlags.SolidColor; camera.backgroundColor=Color.magenta;
            var output=Own(new RenderTexture(512,512,24)); output.Create(); camera.targetTexture=output;
            foreach(int side in new[]{-1,1})
            {
                camera.transform.position=new Vector3(0,.5f,side*2); camera.transform.LookAt(new Vector3(0,.5f,0)); yield return null;
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=output}); Save(output,"SYNTHETIC-hole-"+(side<0?"front":"back")+".png");
                var prior=RenderTexture.active; var read=Own(new Texture2D(512,512,TextureFormat.RGB24,false)); RenderTexture.active=output; read.ReadPixels(new Rect(0,0,512,512),0,0); read.Apply(); RenderTexture.active=prior;
                Assert.That(read.GetPixels32().Count(c=>Math.Abs(c.r-112)<4&&Math.Abs(c.g-66)<4&&Math.Abs(c.b-27)<4),Is.GreaterThan(15000),"Brown RGB visible on each side without health tint");
                var center=read.GetPixel(256,244); Assert.That(center.r,Is.GreaterThan(.95f)); Assert.That(center.g,Is.LessThan(.05f)); Assert.That(center.b,Is.GreaterThan(.95f),"Hole shows background, not opaque paper");
            }
            output.Release(); bladeObject.SetActive(false); LeafPhotoStore.Save(Id,cutout);
            camera.backgroundColor=new Color(.94f,.95f,.91f); camera.transform.position=new Vector3(2.4f,1.38f,-3.3f); camera.transform.LookAt(new Vector3(0,.73f,0)); camera.orthographicSize=.84f;
            var treeOutput=Own(new RenderTexture(1080,1600,24)); treeOutput.Create(); camera.targetTexture=treeOutput;
            foreach(string prefab in new[]{"PlantTwin","PlantTwin_LOD"})
            {
                var twin=Twin(prefab,Id); yield return null; RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest {destination=treeOutput}); Save(treeOutput,"SYNTHETIC-hole-"+prefab+".png");
                UnityEngine.Object.Destroy(twin.gameObject); yield return null;
            }
            treeOutput.Release();
        }
    }
}
