using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SmartGarden.State;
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
    public partial class LeafPhotoRuntimeTests
    {
        ArGardenRuntime ManualRuntime(int height, out Camera camera, out RenderTexture output, out EventSystem events)
        {
            var runtime=Own(new GameObject("Manual leaf review")).AddComponent<ArGardenRuntime>();runtime.enabled=false;
#if UNITY_EDITOR
            Set(runtime,"font",UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/_Project/Art/Fonts/NotoSans SDF.asset"));
#endif
            Set(runtime,"store",new GardenStore());Call(runtime,"BuildHud");var hud=Get<Canvas>(runtime,"hud");objects.Add(hud.gameObject);
            Set(runtime,"selectedPlantId",Id);Set(runtime,"selectedTarget",0);ArTestProfile.Bind(runtime,Id);Set(runtime,"photoCapture",true);Set(runtime,"captureBuffer",Photograph("02_tomato_early_blight.jpg"));Call(runtime,"ProcessLeafPhoto");
            camera=Own(new GameObject("Manual leaf UI camera",typeof(Camera))).GetComponent<Camera>();camera.transform.position=new Vector3(0,0,-10);camera.orthographic=true;camera.orthographicSize=height*.5f;camera.cullingMask=1<<5;
            output=Own(new RenderTexture(1080,height,24));output.Create();camera.targetTexture=output;
            hud.renderMode=RenderMode.ScreenSpaceCamera;hud.worldCamera=camera;hud.planeDistance=1;hud.GetComponent<CanvasScaler>().enabled=false;hud.GetComponent<RectTransform>().sizeDelta=new Vector2(1080,height);
            foreach(var safe in hud.GetComponentsInChildren<SmartGarden.UI.SafeArea>()){safe.enabled=false;GardenAppView.Stretch((RectTransform)safe.transform);}
            foreach(var node in hud.GetComponentsInChildren<Transform>(true))node.gameObject.layer=5;
            events=Own(new GameObject("Manual review EventSystem",typeof(EventSystem))).GetComponent<EventSystem>();return runtime;
        }
        void ClickLeafUi(ArGardenRuntime runtime,Camera camera,EventSystem events,GameObject target,Vector2? normalized=null)
        {
            var rect=(RectTransform)target.transform;
            Vector2 local=normalized.HasValue?new Vector2((normalized.Value.x-rect.pivot.x)*rect.rect.width,(normalized.Value.y-rect.pivot.y)*rect.rect.height):rect.rect.center;
            var screen=RectTransformUtility.WorldToScreenPoint(camera,rect.TransformPoint(local));
            var scroll=Get<GameObject>(runtime,"photoReview").GetComponentInChildren<ScrollRect>(true);
            var viewport=scroll.viewport;
            if (!RectTransformUtility.RectangleContainsScreenPoint(viewport, screen, camera))
            {
                var content=scroll.content;
                float offset=content.rect.yMax-content.InverseTransformPoint(rect.TransformPoint(local)).y;
                float overrun=Mathf.Max(1,content.rect.height-viewport.rect.height);
                scroll.verticalNormalizedPosition=1-Mathf.Clamp01((offset-viewport.rect.height/2)/overrun);
                Canvas.ForceUpdateCanvases();
                screen=RectTransformUtility.WorldToScreenPoint(camera,rect.TransformPoint(local));
            }
            viewport.GetComponent<RectMask2D>().PerformClipping();
            Assert.That(target.activeInHierarchy, Is.True, "The intended control must be visible");
            Assert.That(RectTransformUtility.RectangleContainsScreenPoint(viewport,screen,camera),Is.True,"The actual click point must be visible inside the masked viewport");
            var pointer=new PointerEventData(events){position=screen,button=PointerEventData.InputButton.Left};var hits=new List<RaycastResult>();events.RaycastAll(pointer,hits);
            Assert.That(hits.Count,Is.GreaterThan(0));
            if(target.GetComponent<Button>())Assert.That(hits[0].gameObject.GetComponentInParent<Button>(),Is.EqualTo(target.GetComponent<Button>()),"Expected actual button hit at " + screen + ", got " + hits[0].gameObject.name);
            else Assert.That(hits[0].gameObject,Is.EqualTo(target),"Actual visible UI hit must reach the intended image");
            pointer.pointerPressRaycast=pointer.pointerCurrentRaycast=hits[0];ExecuteEvents.ExecuteHierarchy(hits[0].gameObject,pointer,ExecuteEvents.pointerClickHandler);
        }
        static List<int[]> ClosedRegions(Texture2D texture)
        {
            int w=texture.width,h=texture.height;var pixels=texture.GetPixels32();var seen=new bool[pixels.Length];var found=new List<int[]>();
            for(int start=0;start<pixels.Length;start++)
            {
                if(pixels[start].a!=0||seen[start])continue;var queue=new List<int>{start};seen[start]=true;bool border=false;
                for(int head=0;head<queue.Count;head++)
                {
                    int i=queue[head],x=i%w,y=i/w;if(x==0||x==w-1||y==0||y==h-1)border=true;
                    void Visit(int n){if(pixels[n].a==0&&!seen[n]){seen[n]=true;queue.Add(n);}}
                    if(x>0)Visit(i-1);if(x+1<w)Visit(i+1);if(y>0)Visit(i-w);if(y+1<h)Visit(i+w);
                }
                if(!border)found.Add(queue.ToArray());
            }
            return found.OrderByDescending(r=>r.Length).ToList();
        }
        void RenderManual(ArGardenRuntime runtime,Camera camera,RenderTexture output,string name)
        {
            Canvas.ForceUpdateCanvases();foreach(var text in Get<Canvas>(runtime,"hud").GetComponentsInChildren<TMP_Text>())text.ForceMeshUpdate();
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=output});Save(output,name);
        }
        [UnityTest] public IEnumerator ActualPointerRestoresRealLesionRegionsAndUndoSurvivesRotationAndPersist()
        {
            var runtime=ManualRuntime(1600,out var camera,out var output,out var events);yield return null;Canvas.ForceUpdateCanvases();
            var image=Get<RawImage>(runtime,"photoReviewImage");var texture=Get<Texture2D>(runtime,"pendingLeaf");var automatic=texture.GetPixels32();var regions=ClosedRegions(texture);
            Assert.That(regions.Select(r=>r.Length),Is.EqualTo(new[]{36,18}),"Use actual auto-mask regions, not an invented semantic ground-truth mask");
            string quality=Get<TMP_Text>(runtime,"photoReviewNote").text;Assert.That(quality,Does.Contain("kiểm kỹ bóng đổ"));
            File.WriteAllBytes(TestEvidence.PathFor("leaf-photo/manual-02-source.png"),Photograph("02_tomato_early_blight.jpg").EncodeToPNG());
            File.WriteAllBytes(TestEvidence.PathFor("leaf-photo/manual-02-auto-cutout.png"),texture.EncodeToPNG());RenderManual(runtime,camera,output,"manual-02-auto-review-1600.png");
            ClickLeafUi(runtime,camera,events,Get<Button>(runtime,"photoReviewEdit").gameObject);
            yield return null;
            Canvas.ForceUpdateCanvases();ClickLeafUi(runtime,camera,events,Get<Button>(runtime,"photoReviewRestore").gameObject);yield return null;Canvas.ForceUpdateCanvases();
            Assert.That(image.raycastTarget,Is.True);
            foreach(var region in regions)
            {
                int pixel=region[region.Length/2];var point=new Vector2((pixel%texture.width+.5f)/texture.width,(pixel/texture.width+.5f)/texture.height);
                ClickLeafUi(runtime,camera,events,image.gameObject,point);yield return null;Canvas.ForceUpdateCanvases();
                foreach(int i in region){var c=texture.GetPixels32()[i];Assert.That(c.a,Is.EqualTo(255));Assert.That(c.r,Is.EqualTo(automatic[i].r));Assert.That(c.g,Is.EqualTo(automatic[i].g));Assert.That(c.b,Is.EqualTo(automatic[i].b));}
            }
            Assert.That(Get<LeafPhotoRepairSession>(runtime,"leafRepair").UndoCount,Is.EqualTo(2));Assert.That(texture.GetPixels32().Count(c=>c.a==255),Is.EqualTo(automatic.Count(c=>c.a==255)+54));
            Assert.That(Get<TMP_Text>(runtime,"photoReviewNote").text,Is.EqualTo(quality));
            File.WriteAllBytes(TestEvidence.PathFor("leaf-photo/manual-02-after-manual-cutout.png"),texture.EncodeToPNG());RenderManual(runtime,camera,output,"manual-02-after-manual-review-1600.png");
            Call(runtime,"RotateLeafPhoto");Call(runtime,"UndoLeafRepair");var firstOnly=(Color32[])automatic.Clone();foreach(int i in regions[0])firstOnly[i].a=255;Array.Reverse(firstOnly);Assert.That(texture.GetPixels32(),Is.EqualTo(firstOnly));
            Call(runtime,"UndoLeafRepair");Assert.That(texture.GetPixels32(),Is.EqualTo(automatic.Reverse().ToArray()));Call(runtime,"RotateLeafPhoto");Assert.That(texture.GetPixels32(),Is.EqualTo(automatic));
            ClickLeafUi(runtime,camera,events,image.gameObject,new Vector2(.001f,.8f));Assert.That(Get<LeafPhotoRepairSession>(runtime,"leafRepair").UndoCount,Is.Zero);Assert.That(Get<TMP_Text>(runtime,"leafRepairStatus").text,Does.Contain("nền ngoài lá"));
            foreach(var region in regions){int pixel=region[0];ClickLeafUi(runtime,camera,events,image.gameObject,new Vector2((pixel%texture.width+.5f)/texture.width,(pixel/texture.width+.5f)/texture.height));Canvas.ForceUpdateCanvases();}
            Call(runtime,"SelectScreenPot",1);Assert.That(Get<string>(runtime,"selectedPlantId"),Is.EqualTo(Id));var expected=texture.EncodeToPNG();
            Directory.CreateDirectory(PhotoPath(Id)+".tmp");Call(runtime,"AcceptLeafPhoto");Assert.That(Get<TMP_Text>(runtime,"photoReviewNote").text,Does.Contain(quality));Assert.That(Get<LeafPhotoRepairSession>(runtime,"leafRepair").UndoCount,Is.EqualTo(2));Directory.Delete(PhotoPath(Id)+".tmp");
            Call(runtime,"AcceptLeafPhoto");var saved=Own(LeafPhotoStore.Load(Id));Assert.That(saved.EncodeToPNG(),Is.EqualTo(expected));Assert.That(LeafPhotoStore.Has(OtherId),Is.False);Assert.That(Get<bool>(runtime,"canRestoreSourceRgb"),Is.False);Assert.That(Get<LeafPhotoRepairSession>(runtime,"leafRepair"),Is.Null);output.Release();
        }
        [UnityTest] public IEnumerator CancelAndLegacyCapabilityKeepSavedPixelsAndOtherPlant()
        {
            var legacy=Cutout();var pixels=legacy.GetPixels32();for(int i=0;i<pixels.Length;i++)if(pixels[i].a==0)pixels[i]=new Color32(0,0,0,0);legacy.SetPixels32(pixels);legacy.Apply();
            LeafPhotoStore.Save(Id,legacy);LeafPhotoStore.Save(OtherId,legacy);byte[] before=File.ReadAllBytes(PhotoPath(Id)),other=File.ReadAllBytes(PhotoPath(OtherId));
            var runtime=ManualRuntime(1920,out var camera,out var output,out var events);yield return null;Canvas.ForceUpdateCanvases();ClickLeafUi(runtime,camera,events,Get<Button>(runtime,"photoReviewEdit").gameObject);
            yield return null;
            Canvas.ForceUpdateCanvases();ClickLeafUi(runtime,camera,events,Get<Button>(runtime,"photoReviewRestore").gameObject);
            var texture=Get<Texture2D>(runtime,"pendingLeaf");var region=ClosedRegions(texture)[0];int pixel=region[0];Canvas.ForceUpdateCanvases();ClickLeafUi(runtime,camera,events,Get<RawImage>(runtime,"photoReviewImage").gameObject,new Vector2((pixel%texture.width+.5f)/texture.width,(pixel/texture.width+.5f)/texture.height));
            Call(runtime,"CancelPhotoCapture");Assert.That(File.ReadAllBytes(PhotoPath(Id)),Is.EqualTo(before));Assert.That(File.ReadAllBytes(PhotoPath(OtherId)),Is.EqualTo(other));Assert.That(Get<bool>(runtime,"leafRestoreMode"),Is.False);Assert.That(Get<LeafPhotoRepairSession>(runtime,"leafRepair"),Is.Null);
            // Capability guard only: the product has no edit-saved-leaf mask route. Never infer a
            // legacy format/version from nonzero transparent RGB and never paint absent RGB black.
            var old=Own(LeafPhotoStore.Load(Id));Set(runtime,"pendingLeaf",old);Get<RawImage>(runtime,"photoReviewImage").texture=old;Call(runtime,"LayoutLeafReviewContent");
            Assert.That(Get<Button>(runtime,"photoReviewRestore").interactable,Is.False);Assert.That(Get<Button>(runtime,"photoReviewUndo").interactable,Is.False);Assert.That(Get<RawImage>(runtime,"photoReviewImage").raycastTarget,Is.False);Assert.That(Get<TMP_Text>(runtime,"leafRepairStatus").text,Does.Contain("Chụp mới"));
            Call(runtime,"ToggleLeafRestore");Assert.That(old.EncodeToPNG(),Is.EqualTo(before));output.Release();
            Call(runtime,"CancelPhotoCapture");yield return null;
            int count=Resources.FindObjectsOfTypeAll<Texture2D>().Count(t=>t.name=="Photographed leaf");
            for(int cycle=0;cycle<8;cycle++)
            {
                Set(runtime,"selectedPlantId",Id);Set(runtime,"selectedTarget",0);Set(runtime,"photoCapture",true);Call(runtime,"ProcessLeafPhoto");Call(runtime,"ToggleLeafRestore");
                var pending=Get<Texture2D>(runtime,"pendingLeaf");int point=ClosedRegions(pending)[0][0];Call(runtime,"RestoreLeafRegion",new Vector2((point%pending.width+.5f)/pending.width,(point/pending.width+.5f)/pending.height));
                Assert.That(Get<LeafPhotoRepairSession>(runtime,"leafRepair").UndoCount,Is.EqualTo(1));Call(runtime,"RetryLeafPhoto");Assert.That(Get<LeafPhotoRepairSession>(runtime,"leafRepair"),Is.Null);Assert.That(Get<bool>(runtime,"leafRestoreMode"),Is.False);Call(runtime,"CancelPhotoCapture");yield return null;
                Assert.That(Resources.FindObjectsOfTypeAll<Texture2D>().Count(t=>t.name=="Photographed leaf"),Is.EqualTo(count));
            }
            Assert.That(File.ReadAllBytes(PhotoPath(Id)),Is.EqualTo(before));Assert.That(File.ReadAllBytes(PhotoPath(OtherId)),Is.EqualTo(other));
        }
        [UnityTest] public IEnumerator BusyBackgroundCanBeOutlinedAndSavedOnlyAfterPreview()
        {
            var runtime = ManualRuntime(1600, out var camera, out var output, out var events);
            var source = Own(new Texture2D(256, 256, TextureFormat.RGB24, false));
            var pixels = new Color32[256 * 256];
            var leaf = new Color32(60, 135, 42, 255);
            for (int y = 0; y < 256; y++)
            for (int x = 0; x < 256; x++)
            {
                bool inside = Mathf.Abs(x - 128) / 71f + Mathf.Abs(y - 128) / 106f < 1;
                pixels[y * 256 + x] = inside ? leaf : (x / 12 + y / 12) % 2 == 0
                    ? new Color32(245, 210, 175, 255) : new Color32(31, 49, 80, 255);
            }
            source.SetPixels32(pixels);
            source.Apply();
            Assert.That(LeafPhotoExtractor.TryExtract(source, out _, out _), Is.False);
            Set(runtime, "captureBuffer", source);
            Call(runtime, "ProcessLeafPhoto");
            yield return null;
            Canvas.ForceUpdateCanvases();
            Assert.That(Get<bool>(runtime, "drawingLeafOutline"), Is.True);
            var preview = Get<RawImage>(runtime, "photoReviewImage");
            var confirm = Get<Button>(runtime, "photoReviewConfirm");
            Assert.That(preview.texture, Is.SameAs(source));
            Assert.That(confirm.interactable, Is.False);
            var outline = new[] { new Vector2(.5f, .13f), new Vector2(.74f, .5f), new Vector2(.5f, .87f), new Vector2(.26f, .5f) };
            foreach (var point in outline)
            {
                ClickLeafUi(runtime, camera, events, preview.gameObject, point);
                yield return null;
                Canvas.ForceUpdateCanvases();
            }
            Assert.That(confirm.interactable, Is.True);
            RenderManual(runtime, camera, output, "leaf-outline-points-1600.png");
            confirm.onClick.Invoke();
            Assert.That(LeafPhotoStore.Has(Id), Is.False);
            Assert.That(confirm.GetComponentInChildren<TMP_Text>().text, Is.EqualTo("Dùng lá này"));
            var cutout = Get<Texture2D>(runtime, "pendingLeaf");
            Assert.That(cutout.GetPixels32().Any(c => c.a == 0), Is.True);
            Assert.That(cutout.GetPixels32().Where(c => c.a == 255).All(c => c.Equals(leaf)), Is.True);
            yield return null;
            RenderManual(runtime, camera, output, "leaf-outline-cutout-1600.png");
            confirm.onClick.Invoke();
            Assert.That(LeafPhotoStore.Has(Id), Is.True);
            Assert.That(LeafPhotoStore.Has(OtherId), Is.False);
            output.Release();
        }

        [UnityTest] public IEnumerator MacroHoleRemainsAutomaticAlphaUntilActualUserRestoreAndUndoAt1920()
        {
            var runtime=ManualRuntime(1920,out var camera,out var output,out var events);var source=Own(new Texture2D(256,256,TextureFormat.RGB24,false));var pixels=new Color32[256*256];
            for(int y=0;y<256;y++)for(int x=0;x<256;x++)
            {
                bool leaf=Mathf.Pow((x-128)/57f,2)+Mathf.Pow((y-128)/96f,2)<1, hole=Mathf.Pow((x-130)/24f,2)+Mathf.Pow((y-120)/32f,2)<1;
                pixels[y*256+x]=leaf&&!hole?new Color32(65,120,45,255):new Color32(230,230,230,255);
            }
            source.SetPixels32(pixels);source.Apply();Set(runtime,"captureBuffer",source);Call(runtime,"ProcessLeafPhoto");yield return null;Canvas.ForceUpdateCanvases();
            var texture=Get<Texture2D>(runtime,"pendingLeaf");var automatic=texture.GetPixels32();var closed=ClosedRegions(texture);Assert.That(closed.Count,Is.EqualTo(1));Assert.That(closed[0].Length,Is.EqualTo(2393));
            foreach(int i in closed[0])Assert.That(automatic[i],Is.EqualTo(new Color32(230,230,230,0)),"Fresh cutout retains source RGB under alpha0");
            for(int x=0;x<texture.width;x++)Assert.That(automatic[x],Is.EqualTo(new Color32(0,0,0,0)),"Padding remains clear, not retained camera data");
            RenderManual(runtime,camera,output,"SYNTHETIC-manual-macrohole-auto-1920.png");ClickLeafUi(runtime,camera,events,Get<Button>(runtime,"photoReviewEdit").gameObject);
            yield return null;
            Canvas.ForceUpdateCanvases();ClickLeafUi(runtime,camera,events,Get<Button>(runtime,"photoReviewRestore").gameObject);yield return null;Canvas.ForceUpdateCanvases();
            int point=closed[0][closed[0].Length/2];ClickLeafUi(runtime,camera,events,Get<RawImage>(runtime,"photoReviewImage").gameObject,new Vector2((point%texture.width+.5f)/texture.width,(point/texture.width+.5f)/texture.height));yield return null;Canvas.ForceUpdateCanvases();
            Assert.That(texture.GetPixels32().Count(c=>c.a==255),Is.EqualTo(automatic.Count(c=>c.a==255)+2393));RenderManual(runtime,camera,output,"SYNTHETIC-manual-macrohole-after-user-restore-1920.png");
            ClickLeafUi(runtime,camera,events,Get<Button>(runtime,"photoReviewUndo").gameObject);Assert.That(texture.GetPixels32(),Is.EqualTo(automatic));Assert.That(Get<LeafPhotoRepairSession>(runtime,"leafRepair").UndoCount,Is.Zero);output.Release();
        }
    }
}
