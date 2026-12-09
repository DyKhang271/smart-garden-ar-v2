using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Twin;
using SmartGarden.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SmartGarden.PlayModeTests
{
    public sealed partial class SelfServicePlantsRuntimeTests
    {
        ArGardenRuntime SetupAuditAr(Action exit = null, string photoNamespace = null, params PlantSummary[] plants)
        {
            if (photoNamespace != null)
            {
                store = new GardenStore(photoNamespace);
                store.SetConnection(ConnectionMode.Mock);
                Property(app, "Store", store);
            }
            var now = DateTimeOffset.UtcNow;
            if (plants.Length == 0) plants = new[] { Plant(3, "Cà chua sân trước"), Plant(4, "Cà chua sân sau") };
            foreach (var plant in plants)
            {
                plant.DeviceId = "fixture-sensor-" + plant.Id;
                plant.DeviceOnline = true;
                plant.Latest = new Latest { Time = now, ReceivedAt = now, Soil = 42f };
            }
            store.ReplacePlants(plants.ToList());
            foreach (var canvas in view.GetComponentsInChildren<Canvas>(true)) canvas.enabled = false;
            if (!EventSystem.current) Own(new GameObject("Audit EventSystem", typeof(EventSystem)));
            var runtime = Own(new GameObject("Audit AR signal fixture")).AddComponent<ArGardenRuntime>();
            runtime.enabled = false;
            Set(runtime, "font", view.font);
            Set(runtime, "store", store);
            Set(runtime, "app", app);
            Set(runtime, "back", exit);
            var camera = Own(new GameObject("Audit projected marker camera", typeof(Camera))).GetComponent<Camera>();
            camera.transform.position = new Vector3(0, .04f, -.6f);
            camera.enabled = false;
            Set(runtime, "arCamera", camera);
            Call(runtime, "BuildHud");
            Own(Field<Canvas>(runtime, "hud").gameObject);
            Call(runtime, "PromotePanelsToHud");
            Call(runtime, "RebindStore");
            var entries = Field<IDictionary>(runtime, "registeredMarkers");
            var entryType = typeof(ArGardenRuntime).GetNestedType("MarkerEntry", System.Reflection.BindingFlags.NonPublic);
            var targetType = Field<Array>(runtime, "targets").GetType().GetElementType();
            for (int i = 0; i < plants.Length; i++)
            {
                var plant = plants[i];
                var marker = Own(new GameObject("Simulated " + plant.MarkerId));
                marker.transform.localScale = Vector3.one * .08f;
                marker.transform.position = new Vector3(plants.Length == 4 ? 0f : i == 0 ? -.08f : .08f, .1f, .2f);
                var target = (Behaviour)marker.AddComponent(targetType);
                target.enabled = false;
                var entry = Activator.CreateInstance(entryType, true);
                entryType.GetField("PlantId").SetValue(entry, plant.Id);
                entryType.GetField("MarkerId").SetValue(entry, plant.MarkerId);
                entryType.GetField("Target").SetValue(entry, target);
                entries.Add(plant.MarkerId, entry);
                Field<bool[]>(runtime, "detailLoading")[i] = true;
            }
            TrackAuditMarker(runtime, plants[0].MarkerId, true);
            return runtime;
        }

        ArGardenRuntime FourTrackedMarkers()
        {
            Assert.That(ArGardenRuntime.MaxTrackedPlants, Is.EqualTo(4));
            var plants = Enumerable.Range(1, 4).Select(i => Plant(i)).ToArray();
            var runtime = SetupAuditAr(plants: plants);
            foreach (var plant in plants.Skip(1)) TrackAuditMarker(runtime, plant.MarkerId, true);
            Assert.That(Field<bool[]>(runtime, "tracked"), Is.EqualTo(new[] { true, true, true, true }));
            Assert.That(Field<string[]>(runtime, "slotPlantIds"), Is.EqualTo(plants.Select(p => p.Id)));
            Assert.That(Field<GameObject[]>(runtime, "twins").Select(t => t.GetComponent<PlantTwinController>().PlantId),
                Is.EqualTo(plants.Select(p => p.Id)));
            return runtime;
        }

        [UnityTest] public IEnumerator FourMarkersSimulatedSlotThreeCaptureRequiresOriginalMarkerAndKeepsDiagnosis()
        {
            var runtime = FourTrackedMarkers();
            yield return null;
            ClickAuditAr(Field<Button[]>(runtime, "screenPotButtons")[2]);
            Assert.That(Field<int>(runtime, "screenPot"), Is.EqualTo(2));
            Assert.That(Field<RectTransform[]>(runtime, "screenFrames")[2].gameObject.activeInHierarchy, Is.True);
            Field<Button[]>(runtime, "captureButtons")[2].onClick.Invoke();
            TrackAuditMarker(runtime, "pot-03", false);
            var shutter = Field<Button>(runtime, "captureShutter");
            Assert.That(shutter.IsInteractable(), Is.False);
            Assert.That((bool)Call(runtime, "SelectScreenPot", 3), Is.False);
            Assert.That(Field<string>(runtime, "selectedPlantId"), Is.EqualTo("plant-03"));
            TrackAuditMarker(runtime, "pot-04", false);
            TrackAuditMarker(runtime, "pot-04", true);
            Assert.That(shutter.IsInteractable(), Is.False, "Reacquiring a different marker cannot unlock capture");
            TrackAuditMarker(runtime, "pot-03", true);
            Assert.That(shutter.IsInteractable(), Is.True);
            Assert.That(Field<int>(runtime, "selectedTarget"), Is.EqualTo(2));

            var reply = new TaskCompletionSource<ApiResult<Diagnosis>>();
            api.NextDiagnosis = reply.Task;
            Set(runtime, "capturing", true); // Supply image bytes; no camera readback in this fixture.
            var diagnosing = (Task)Call(runtime, "Diagnose", new byte[] { 1 });
            Assert.That(api.DiagnosisPlant, Is.EqualTo("plant-03"));
            TrackAuditMarker(runtime, "pot-03", false);
            const string resultId = "diagnosis-slot-three";
            reply.SetResult(ApiResult<Diagnosis>.Success(new Diagnosis { Id = resultId, CreatedAt = DateTimeOffset.UtcNow }));
            yield return Await(diagnosing);
            foreach (var plant in store.Plants)
                Assert.That(store.Diagnoses(plant.Id).Any(d => d.Id == resultId), Is.EqualTo(plant.Id == "plant-03"), plant.Id);
        }

        [UnityTest] public IEnumerator FourMarkersSimulatedSlotFourStopKeepsOwnerAfterLossAndReacquisition()
        {
            var runtime = FourTrackedMarkers();
            yield return null;
            ClickAuditAr(Field<Button[]>(runtime, "screenPotButtons")[3]);
            Assert.That(Field<int>(runtime, "screenPot"), Is.EqualTo(3));
            Assert.That(Field<RectTransform[]>(runtime, "screenFrames")[3].gameObject.activeInHierarchy, Is.True);
            TrackAuditMarker(runtime, "pot-01", false);
            TrackAuditMarker(runtime, "pot-02", false);
            store.HoldPump("plant-04", 95, uncertain: true);
            TrackAuditMarker(runtime, "pot-04", false);
            Assert.That(Field<int>(runtime, "screenPot"), Is.EqualTo(2), "Only slot three remains visible");
            Assert.That(Field<bool[]>(runtime, "tracked"), Is.EqualTo(new[] { false, false, true, false }));
            var stop = Field<Button[]>(runtime, "stopButtons")[3];
            Assert.That(stop.GetComponentInChildren<TMP_Text>().text, Does.Contain(store.Plant("plant-04").Name));
            var ack = new TaskCompletionSource<ApiResult<CommandStatus>>();
            var binding = PumpBinding.From(store.Plant("plant-04"));
            const string command = "stop-slot-four";
            api.NextPump = Task.FromResult(ApiResult<PumpAccepted>.Success(new PumpAccepted { CommandId = command, Binding = binding, Status = "sent" }));
            api.NextCommand = ack.Task;
            yield return null;
            ClickAuditAr(stop);
            Assert.That(api.PumpRequests.Single(), Is.EqualTo(("plant-04", "off", (PumpBinding)null)));
            Assert.That(store.AwaitingStop("plant-04"), Is.True);
            TrackAuditMarker(runtime, "pot-04", true);
            Assert.That(Field<bool[]>(runtime, "tracked")[3], Is.True);
            Assert.That(Field<string[]>(runtime, "slotPlantIds")[3], Is.EqualTo("plant-04"));
            var now = DateTimeOffset.UtcNow;
            ack.SetResult(ApiResult<CommandStatus>.Success(new CommandStatus { CommandId = command, PlantId = "plant-04", Action = "off", Status = "done", Binding = binding, RequestedAt = now, DoneAt = now }));
            yield return AwaitUi(() => store.LastCommand("plant-04")?.Status == "done", "Missing slot four stop acknowledgement");
            Assert.That(store.PumpUncertain("plant-04"), Is.False);
            Assert.That(store.AwaitingStop("plant-04"), Is.False);
            Assert.That(store.Plants.Where(p => p.Id != "plant-04").All(p => store.LastCommand(p.Id) == null), Is.True);
            Assert.That(api.PumpRequests, Has.Count.EqualTo(1));
        }

        [UnityTest] public IEnumerator FourMarkersSimulatedOverlappingMarkersKeepFourStopButtonsHittableAndDistinct()
        {
            var runtime = FourTrackedMarkers();
            var roots = Field<Transform[]>(runtime, "slotRoots");
            Assert.That(roots.All(root => root.position == roots[0].position), Is.True, "All four markers project to the same point");
            var ids = Field<string[]>(runtime, "slotPlantIds").ToArray();
            foreach (string id in ids) store.HoldPump(id, 95, uncertain: true);
            yield return null;
            RefreshAuditAr(runtime);
            var alternates = Field<Button[]>(runtime, "screenPotButtons");
            var stops = Field<Button[]>(runtime, "stopButtons");
            var controls = new List<Rect>();
            void CheckBounds(Button button)
            {
                Assert.That(button.gameObject.activeInHierarchy && button.IsInteractable(), Is.True, button.name);
                var corners = new Vector3[4]; ((RectTransform)button.transform).GetWorldCorners(corners);
                var min = RectTransformUtility.WorldToScreenPoint(null, corners[0]);
                var max = RectTransformUtility.WorldToScreenPoint(null, corners[2]);
                var rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
                Assert.That(rect.width > 0 && rect.height > 0 && min.x >= -1 && min.y >= -1 &&
                    max.x <= Screen.width + 1 && max.y <= Screen.height + 1, Is.True, button.name + " outside viewport: " + rect);
                Assert.That(controls.Any(other => other.Overlaps(rect)), Is.False, button.name + " overlaps another control");
                controls.Add(rect);
            }
            CheckBounds(Field<Button>(runtime, "sheetToggle"));
            foreach (var alternate in alternates.Skip(1)) CheckBounds(alternate);
            foreach (var stop in stops) CheckBounds(stop);
            foreach (int slot in new[] { 3, 1, 2, 0 })
            {
                yield return null; // Let the newly visible selector enter the canvas raycaster.
                ClickAuditAr(alternates[slot]);
                Assert.That(Field<int>(runtime, "screenPot"), Is.EqualTo(slot));
                RefreshAuditAr(runtime);
                ClickAuditAr(Field<Button>(runtime, "sheetToggle"));
                RefreshAuditAr(runtime);
            }
            // Return a controlled rejection so every STOP stays present for all four raycasts.
            for (int i = 0; i < ids.Length; i++)
            {
                Assert.That(stops[i].GetComponentInChildren<TMP_Text>().text, Does.Contain(store.Plant(ids[i]).Name));
                api.NextPump = Task.FromResult(ApiResult<PumpAccepted>.Fail("DEVICE_OFFLINE", "Controlled rejection"));
                ClickAuditAr(stops[i]);
                Assert.That(api.PumpRequests[i], Is.EqualTo((ids[i], "off", (PumpBinding)null)));
                Assert.That(store.PumpUncertain(ids[i]), Is.True);
                RefreshAuditAr(runtime);
            }
            Assert.That(api.PumpRequests, Has.Count.EqualTo(4));
        }

        static void TrackAuditMarker(ArGardenRuntime runtime, string marker, bool found)
        {
            Call(runtime, "MarkerTracking", Field<IDictionary>(runtime, "registeredMarkers")[marker], found);
            RefreshAuditAr(runtime);
        }

        static void RefreshAuditAr(ArGardenRuntime runtime)
        {
            Canvas.ForceUpdateCanvases();
            Call(runtime, "RefreshAll");
            Call(runtime, "UpdateScreenPanels");
            Canvas.ForceUpdateCanvases();
        }

        static void LogAuditTarget(Button button, string phase)
        {
            var target = button.targetGraphic;
            var rect = target.rectTransform;
            var point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            var groups = target.GetComponentsInParent<CanvasGroup>()
                .Select(group => group.name + "=" + group.interactable + "/" + group.blocksRaycasts);
            Debug.Log($"AR audit {phase}: {button.name}, screen {Screen.width}x{Screen.height}, center {point}, " +
                $"rect {rect.rect.size}, depth {target.depth}, culled {target.canvasRenderer.cull}, raycast {target.raycastTarget}, " +
                $"groups [{string.Join(", ", groups)}]");
        }

        static void ClickAuditAr(Button button, bool interactable = true)
        {
            Assert.That(button.gameObject.activeInHierarchy, Is.True, button.name);
            Assert.That(button.IsInteractable(), Is.EqualTo(interactable), button.name);
            var rect = (RectTransform)button.transform;
            var point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
            var pointer = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, button.name + " has no pointer hit at " + point +
                $" in {Screen.width}x{Screen.height}; target depth {button.targetGraphic.depth}, culled {button.targetGraphic.canvasRenderer.cull}");
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), Is.EqualTo(button.gameObject),
                button.name + " was covered by " + hits[0].gameObject.name);
            ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
        }

        [UnityTest] public IEnumerator AuditCameraPermissionMessageSurvivesResumeAndBackIsHittable()
        {
            bool exit = false;
            var runtime = SetupAuditAr(() => exit = true);
            yield return null;
            Call(runtime, "HandleCameraOpened", false, false);
            Call(runtime, "OnApplicationPause", false);
            TrackAuditMarker(runtime, "pot-04", true);
            var feedback = Field<TMP_Text>(runtime, "lensFeedback");
            Assert.That(feedback.gameObject.activeInHierarchy, Is.True);
            Assert.That(feedback.text, Does.Contain("Chưa cấp quyền Camera").And.Contain("Cài đặt"));
            Assert.That(Field<GameObject>(runtime, "captureControls").activeInHierarchy, Is.False);
            Assert.That(Field<Button>(runtime, "sheetToggle").gameObject.activeInHierarchy, Is.False);
            ClickAuditAr(Field<Button>(runtime, "lensBackButton"));
            Assert.That(exit, Is.True);
        }

        [UnityTest] public IEnumerator AuditShutterBlocksOtherMarkerAndReacquiresOriginalBeforeCleanFrame()
        {
            var runtime = SetupAuditAr();
            yield return null;
            Call(runtime, "BeginFruitPhoto", 0);
            RefreshAuditAr(runtime);
            var shutter = Field<Button>(runtime, "captureShutter");
            var guide = Field<TMP_Text>(runtime, "leafCaptureGuide");
            TrackAuditMarker(runtime, "pot-03", false);
            Assert.That(shutter.IsInteractable(), Is.True, "A close-up can exclude the original marker.");
            TrackAuditMarker(runtime, "pot-04", true);
            Assert.That(guide.text, Does.Contain(store.Plant("plant-03").Name).And.Contain("Đang thấy pot-04").And.Contain("Quét lại pot-03"));
            Assert.That((bool)Call(runtime, "SelectScreenPot", 1), Is.False);
            LogAuditTarget(shutter, "before frame");
            yield return null;
            LogAuditTarget(shutter, "after frame");
            ClickAuditAr(shutter, interactable: false);
            Assert.That(Field<bool>(runtime, "capturing"), Is.False);
            Assert.That(Field<TaskCompletionSource<bool>>(runtime, "frameWait"), Is.Null);
            TrackAuditMarker(runtime, "pot-04", false);
            Assert.That(shutter.IsInteractable(), Is.False, "Looking away from a competing marker must not authorize the old target.");
            TrackAuditMarker(runtime, "pot-03", true);
            TrackAuditMarker(runtime, "pot-04", true);
            yield return null;
            ClickAuditAr(shutter);
            Assert.That(Field<bool>(runtime, "capturing"), Is.True);
            TrackAuditMarker(runtime, "pot-03", false);
            yield return null;
            RefreshAuditAr(runtime);
            Assert.That(Field<Texture2D>(runtime, "captureBuffer"), Is.Null, "The switched frame must never reach image readback.");
            Assert.That(Field<bool>(runtime, "capturing"), Is.False);
            Assert.That(Field<string>(runtime, "selectedPlantId"), Is.EqualTo("plant-03"));
            Assert.That(guide.text, Does.Contain("Quét lại pot-03"));
            var cancel = Field<GameObject>(runtime, "captureControls").GetComponentsInChildren<Button>(true)
                .Single(button => button.name == "Button Hủy chụp");
            yield return null;
            ClickAuditAr(cancel);
            Assert.That(Field<string>(runtime, "selectedPlantId"), Is.Null);
            // The fixture disables automatic Update while it feeds simulated marker callbacks.
            Call(runtime, "Update");
            int currentSlot = Field<int>(runtime, "screenPot");
            Assert.That(currentSlot, Is.GreaterThanOrEqualTo(0));
            Assert.That(Field<string[]>(runtime, "slotPlantIds")[currentSlot], Is.EqualTo("plant-04"));
        }

        [UnityTest] public IEnumerator AuditExitDuringDiagnosisAndFruitDiscardsDeferredResults()
        {
            int exits = 0;
            var runtime = SetupAuditAr(() => exits++);
            yield return null;
            Call(runtime, "BeginCapture", 0);
            Set(runtime, "capturing", true);
            var diagnosis = new TaskCompletionSource<ApiResult<Diagnosis>>();
            api.NextDiagnosis = diagnosis.Task;
            var diagnosing = (Task)Call(runtime, "Diagnose", new byte[] { 1 });
            RefreshAuditAr(runtime);
            var feedback = Field<TMP_Text>(runtime, "lensFeedback");
            Assert.That(api.DiagnosisPlant, Is.EqualTo("plant-03"));
            Assert.That(feedback.text, Does.Contain("pot-03").And.Contain("Đang phân tích ảnh lá"));
            var diagnoseLifetime = Field<CancellationTokenSource>(runtime, "captureLifetime");
            ClickAuditAr(Field<Button>(runtime, "lensBackButton"));
            Assert.That(diagnoseLifetime.IsCancellationRequested, Is.True);
            Assert.That(exits, Is.EqualTo(1));
            TrackAuditMarker(runtime, "pot-03", false);
            TrackAuditMarker(runtime, "pot-04", true);
            int nextSlot = Array.IndexOf(Field<string[]>(runtime, "slotPlantIds"), "plant-04");
            Call(runtime, "BeginFruitPhoto", nextSlot);
            Set(runtime, "captureBuffer", Own(new Texture2D(8, 8, TextureFormat.RGB24, false)));
            var fruit = new TaskCompletionSource<FruitDetectionResult>();
            CancellationToken fruitToken = default;
            Set(runtime, "detectFruit", (Func<Texture2D, CancellationToken, Task<FruitDetectionResult>>)((_, token) =>
            {
                fruitToken = token;
                return fruit.Task;
            }));
            var counting = (Task)Call(runtime, "ProcessFruitPhoto");
            diagnosis.SetResult(ApiResult<Diagnosis>.Success(new Diagnosis { Id = "delayed-pot-03" }));
            yield return Await(diagnosing);
            RefreshAuditAr(runtime);
            Assert.That(store.Diagnoses("plant-03"), Is.Empty);
            Assert.That(store.Diagnoses("plant-04"), Is.Empty);
            Assert.That(Field<bool>(runtime, "capturing"), Is.True, "Late diagnosis cannot finish the newer fruit operation.");
            Assert.That(feedback.text, Does.Contain("pot-04").And.Contain("Đang nhận diện quả"));
            ClickAuditAr(Field<Button>(runtime, "lensBackButton"));
            Assert.That(fruitToken.IsCancellationRequested, Is.True);
            Assert.That(exits, Is.EqualTo(2));
            fruit.SetResult(new FruitDetectionResult { Marks = new List<FruitMark>(), Backend = "controlled-fixture" });
            yield return Await(counting);
            Assert.That(Field<bool>(runtime, "capturing"), Is.False);
            Assert.That(Field<GameObject>(runtime, "fruitReview").activeSelf, Is.False);
            Assert.That(Field<FruitPhotoSnapshot>(runtime, "pendingFruit"), Is.Null);
        }

        [UnityTest] public IEnumerator AuditLiveModeStopKeepsOriginalPlantAndWaitsForDoneAfterAccepted()
        {
            var runtime = SetupAuditAr();
            store.SetConnection(ConnectionMode.Live);
            Assert.That(app.Api, Is.TypeOf<ControlledApi>());
            yield return null;
            TrackAuditMarker(runtime, "pot-04", true);
            store.HoldPump("plant-03", 95, uncertain: true);
            TrackAuditMarker(runtime, "pot-03", false);
            Assert.That(Field<int>(runtime, "screenPot"), Is.EqualTo(1));
            var stop = Field<Button[]>(runtime, "stopButtons")[0];
            Assert.That(stop.GetComponentInChildren<TMP_Text>().text, Does.Contain(store.Plant("plant-03").Name));

            var send = new TaskCompletionSource<ApiResult<PumpAccepted>>();
            var ack = new TaskCompletionSource<ApiResult<CommandStatus>>();
            api.NextPump = send.Task;
            api.NextCommand = ack.Task;
            LogAuditTarget(stop, "before frame");
            yield return null;
            LogAuditTarget(stop, "after frame");
            ClickAuditAr(stop);
            Assert.That(api.PumpRequests.Single(), Is.EqualTo(("plant-03", "off", (PumpBinding)null)));
            Assert.That(store.PumpPending("plant-03", "off"), Is.True);
            var accepted = new PumpAccepted { CommandId = "audit-stop-03", Status = "sent", Binding = PumpBinding.From(store.Plant("plant-03")) };
            send.SetResult(ApiResult<PumpAccepted>.Success(accepted));
            yield return null;
            RefreshAuditAr(runtime);
            var feedback = Field<TMP_Text>(runtime, "lensFeedback");
            Assert.That(feedback.text, Does.Contain("Đã gửi lệnh dừng").And.Contain("chờ xác nhận"));
            Assert.That(store.AwaitingStop("plant-03"), Is.True);
            Assert.That(store.PumpUncertain("plant-03"), Is.True);
            Assert.That(stop.IsInteractable(), Is.True, "OFF is still available while the device has not confirmed a stop.");

            var now = DateTimeOffset.UtcNow.AddMilliseconds(1);
            ack.SetResult(ApiResult<CommandStatus>.Success(new CommandStatus
            {
                CommandId = accepted.CommandId, PlantId = "plant-03", Binding = accepted.Binding, Action = "off",
                Status = "done", RequestedAt = now, DoneAt = now
            }));
            yield return null;
            RefreshAuditAr(runtime);
            Assert.That(feedback.text, Does.Contain("Đã xác nhận lệnh dừng").And.Contain(store.Plant("plant-03").Name));
            Assert.That(store.AwaitingStop("plant-03"), Is.False);
            Assert.That(store.PumpUncertain("plant-03"), Is.False);
            Assert.That(store.LastCommand("plant-03").Status, Is.EqualTo("done"));
            Assert.That(store.LastCommand("plant-04"), Is.Null);
            Assert.That(api.PumpRequests, Has.Count.EqualTo(1));

            store.HoldPump("plant-03", 95, uncertain: true);
            store.SetConnection(ConnectionMode.Offline);
            api.NextPump = Task.FromResult(ApiResult<PumpAccepted>.Fail("DEVICE_OFFLINE", "Thiết bị đang ngoại tuyến."));
            RefreshAuditAr(runtime);
            yield return null;
            ClickAuditAr(stop);
            RefreshAuditAr(runtime);
            Assert.That(api.PumpRequests, Has.Count.EqualTo(2));
            Assert.That(api.PumpRequests.All(request => request.id == "plant-03" && request.action == "off"), Is.True);
            Assert.That(feedback.text, Does.Contain("Chưa dừng được").And.Contain("ngoại tuyến"));
            Assert.That(store.PumpUncertain("plant-03"), Is.True);
            Assert.That(stop.IsInteractable(), Is.True);
        }

        [UnityTest] public IEnumerator AuditFruitManualEditAndSaveStayWithOriginalMarker()
        {
            string garden = new GardenCache("ar-audit-" + Guid.NewGuid(), "fixture", false).PhotoNamespace;
            var runtime = SetupAuditAr(photoNamespace: garden);
            yield return null;
            Call(runtime, "BeginFruitPhoto", 0);
            Set(runtime, "captureBuffer", Own(new Texture2D(8, 8, TextureFormat.RGB24, false)));
            Set(runtime, "detectFruit", (Func<Texture2D, CancellationToken, Task<FruitDetectionResult>>)((_, token) =>
            {
                token.ThrowIfCancellationRequested();
                return Task.FromResult(new FruitDetectionResult { Marks = new List<FruitMark>(), Backend = "controlled-fixture" });
            }));
            try
            {
                yield return Await((Task)Call(runtime, "ProcessFruitPhoto"));
                TrackAuditMarker(runtime, "pot-03", false);
                TrackAuditMarker(runtime, "pot-04", true);
                var review = Field<GameObject>(runtime, "fruitReview");
                Assert.That(review.activeInHierarchy, Is.True);
                Assert.That(Field<TMP_Text>(runtime, "fruitReviewTitle").text, Is.EqualTo(store.Plant("plant-03").Name));
                var scroll = review.GetComponentInChildren<ScrollRect>();
                scroll.verticalNormalizedPosition = 0;
                Canvas.ForceUpdateCanvases();
                yield return null;
                ClickAuditAr(Field<Button>(runtime, "fruitEdit"));

                scroll.verticalNormalizedPosition = 1;
                Canvas.ForceUpdateCanvases();
                yield return null;
                var image = Field<RawImage>(runtime, "fruitImage");
                void TapImageCenter()
                {
                    var rect = image.rectTransform;
                    var point = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center));
                    var pointer = new PointerEventData(EventSystem.current) { position = point, button = PointerEventData.InputButton.Left };
                    var hits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(pointer, hits);
                    Assert.That(hits, Is.Not.Empty);
                    Assert.That(hits[0].gameObject, Is.EqualTo(image.gameObject));
                    ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, pointer, ExecuteEvents.pointerClickHandler);
                }

                TapImageCenter();
                Assert.That(Field<FruitPhotoSnapshot>(runtime, "pendingFruit").marks, Is.Empty,
                    "A tap in edit mode must not add a fruit until the add button is pressed.");
                var add = Field<Button>(runtime, "fruitAdd");
                var addLabel = add.GetComponentInChildren<TMP_Text>();
                Assert.That(addLabel.text, Is.EqualTo("Thêm quả"));
                ClickAuditAr(add);
                Assert.That(addLabel.text, Is.EqualTo("Hủy thêm"));
                Canvas.ForceUpdateCanvases();
                yield return null;

                TapImageCenter();
                Assert.That(Field<FruitPhotoSnapshot>(runtime, "pendingFruit").marks, Has.Count.EqualTo(1));
                Assert.That(addLabel.text, Is.EqualTo("Thêm quả"));

                RefreshAuditAr(runtime);
                ClickAuditAr(Field<Button>(runtime, "fruitConfirm"));
                Assert.That(review.activeSelf, Is.False);
                Assert.That(FruitPhotoStore.Load("plant-03", garden)?.marks, Has.Count.EqualTo(1));
                Assert.That(FruitPhotoStore.Load("plant-04", garden), Is.Null);
            }
            finally
            {
                FruitPhotoStore.Delete("plant-03", garden);
                FruitPhotoStore.Delete("plant-04", garden);
            }
        }
    }
}
