using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using easyar;
using SmartGarden.Data;
using SmartGarden.Twin;
using TMPro;
using UnityEngine;

namespace SmartGarden.UI
{
    public sealed partial class ArGardenRuntime
    {
        sealed class MarkerEntry
        {
            public string PlantId, MarkerId, LoadError;
            public ImageTargetController Target;
            public Texture2D Texture;
            public bool TrackerLoaded, Loading;
            public float RetryAt;
        }
        readonly Dictionary<string, MarkerEntry> registeredMarkers = new Dictionary<string, MarkerEntry>();
        readonly string[] slotPlantIds = new string[MaxTrackedPlants], slotMarkerIds = new string[MaxTrackedPlants];
        readonly int[] slotGenerations = new int[MaxTrackedPlants];
        readonly Transform[] slotRoots = new Transform[MaxTrackedPlants];
        int captureGeneration, captureAttempt;
        bool reacquireAfterLoss;
        string captureConflictingMarker;
        string MarkerId(int index) => index >= 0 && index < slotMarkerIds.Length ? slotMarkerIds[index] : null;
        string LocalPlantId(int index) => index >= 0 && index < slotPlantIds.Length ? slotPlantIds[index] : null;
        bool SameBinding(int index, string id, int generation) => this && index >= 0 && index < MaxTrackedPlants && slotPlantIds[index] == id && slotGenerations[index] == generation && store?.Plant(id) != null;
        bool CaptureBindingValid => SameBinding(selectedTarget, selectedPlantId, captureGeneration);
        bool OwnsCapture(int attempt) => this && captureAttempt == attempt && CaptureBindingValid;
        void CaptureBinding(int index)
        {
            ++captureAttempt;
            CancelDiagnosis();
            leafCaptureOwner = null;
            leafUpdateStatus = leafOutcomeNote = null;
            captureFeedback = captureConflictingMarker = null;
            selectedTarget = index; selectedPlantId = LocalPlantId(index); captureGeneration = slotGenerations[index];
            UpdateCaptureTracking();
        }

        void UpdateCaptureTracking(string detectedMarker = null)
        {
            if (!CaptureBindingValid) return;
            if (tracked[selectedTarget])
            {
                captureConflictingMarker = null;
                return;
            }

            // Framing a close-up may move the selected marker out of view. Once another
            // marker appears without it, require the original marker before another shot.
            detectedMarker ??= Enumerable.Range(0, tracked.Length)
                .Where(i => i != selectedTarget && tracked[i]).Select(MarkerId).FirstOrDefault();
            if (string.IsNullOrEmpty(detectedMarker) || detectedMarker == MarkerId(selectedTarget)) return;
            captureConflictingMarker = detectedMarker;
            frameWait?.TrySetCanceled();
        }

        void ReconcileTargets()
        {
            if (!tracker || store == null || sceneLifetime == null) return;
            var roster = store.Plants.Where(p => !string.IsNullOrEmpty(p.MarkerId)).ToArray();
            foreach (var entry in registeredMarkers.Values.ToArray())
                if (!roster.Any(p => p.Id == entry.PlantId && p.MarkerId == entry.MarkerId)) RemoveMarker(entry);
            foreach (var p in roster)
            {
                if (!registeredMarkers.TryGetValue(p.MarkerId, out var entry))
                {
                    entry = new MarkerEntry { PlantId = p.Id, MarkerId = p.MarkerId };
                    registeredMarkers.Add(p.MarkerId, entry);
                }
                if (!entry.Target && !entry.Loading && Time.unscaledTime >= entry.RetryAt) _ = LoadMarker(entry);
                if (entry.Target && entry.Target.IsTracked) MarkerTracking(entry, true);
            }
        }
        bool OwnsMarker(MarkerEntry entry) => !destroying && this &&
            registeredMarkers.TryGetValue(entry.MarkerId, out var current) && current == entry;

        async Task LoadMarker(MarkerEntry entry)
        {
            entry.Loading = true;
            try
            {
                var result = await app.Marker(entry.PlantId, false, sceneLifetime.Token);
                if (!OwnsMarker(entry)) return;
                if (!result.Ok)
                {
                    entry.LoadError = result.Error?.Code == "INVALID_MARKER_PNG"
                        ? "Ảnh mã không hợp lệ · đang thử lại" : "Chưa tải được ảnh mã · đang thử lại";
                    entry.RetryAt = Time.unscaledTime + 10;
                    return;
                }
                var texture = MarkerPng.Decode(result.Value);
                if (!texture)
                {
                    entry.LoadError = "Ảnh mã không hợp lệ · đang thử lại";
                    entry.RetryAt = Time.unscaledTime + 10;
                    return;
                }
                // LoadImage may choose ARGB32 on Windows/Android despite the constructor.
                // EasyAR accepts RGB24, but not ARGB32. Preserve the decoded RGB bytes.
                if (texture.format != TextureFormat.RGB24)
                {
                    var pixels = texture.GetPixels32(); int width = texture.width, height = texture.height;
                    texture.Reinitialize(width, height, TextureFormat.RGB24, false);
                    texture.SetPixels32(pixels); texture.Apply(false, false);
                }
                entry.Texture = texture;
                // Source is configured synchronously before this new component's Start.
                var node = new GameObject("Tracked marker " + entry.MarkerId); node.transform.SetParent(transform, false);
                var target = entry.Target = node.AddComponent<ImageTargetController>();
                target.ActiveController.enabled = false;
                target.Source = new ImageTargetController.Texture2DSourceData { Texture = texture, Name = entry.MarkerId, Scale = MarkerMeters };
                target.TargetDataLoad += success =>
                {
                    if (!ReferenceEquals(entry.Target, target)) return;
                    if (entry.Texture) Destroy(entry.Texture);
                    entry.Texture = null;
                    if (OwnsMarker(entry) && !success) RetryMarker(entry, "AR không đọc được ảnh mã · đang thử lại");
                };
                target.TargetFound += () => { if (ReferenceEquals(entry.Target, target)) MarkerTracking(entry, true); };
                target.TargetLost += () => { if (ReferenceEquals(entry.Target, target)) MarkerTracking(entry, false); };
                target.Tracker = tracker;
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                if (OwnsMarker(entry)) RetryMarker(entry, "Chưa nạp được mã vào AR · đang thử lại");
                Debug.LogWarning("Marker load failed: " + error.GetType().Name);
            }
            finally { entry.Loading = false; }
        }
        void MarkerLoaded(ImageTargetController target, bool success)
        {
            var entry = registeredMarkers.Values.FirstOrDefault(e => ReferenceEquals(e.Target, target)); if (entry == null) return;
            entry.TrackerLoaded = success;
            if (!success) RetryMarker(entry, "Chưa nạp được mã vào AR · đang thử lại");
            else
            {
                entry.LoadError = null;
                if (hudTrackingHint && !CaptureOpen && !registeredMarkers.Values.Any(e => e.Target && e.Target.IsTracked))
                    SetTrackingHint(IdleMarkerHint);
            }
        }
        void RetryMarker(MarkerEntry entry, string message)
        {
            int slot = Array.IndexOf(slotMarkerIds, entry.MarkerId);
            if (slot >= 0) ClearMarkerSlot(slot);
            var target = entry.Target;
            entry.Target = null;
            entry.TrackerLoaded = false;
            entry.LoadError = message;
            entry.RetryAt = Time.unscaledTime + 15;
            if (target) { target.Tracker = null; Destroy(target.gameObject); }
            if (entry.Texture) Destroy(entry.Texture);
            entry.Texture = null;
        }
        void LateUpdate()
        {
            if (!reacquireAfterLoss) return;
            reacquireAfterLoss = false;
            // EasyAR may keep searching the last image after loss. Restart only its tracker,
            // after all found/lost callbacks for this frame, never while another marker is visible.
            if (destroying || !tracker || !tracker.isActiveAndEnabled ||
                (session && session.State != ARSession.SessionState.Running) ||
                registeredMarkers.Values.Any(e => e.Target && e.Target.IsTracked)) return;
            tracker.enabled = false;
            tracker.enabled = true;
        }
        void MarkerTracking(MarkerEntry entry, bool found)
        {
            if (destroying || !this || !registeredMarkers.TryGetValue(entry.MarkerId, out var current) || current != entry || store?.Plant(entry.PlantId) == null) return;
            int index = Array.IndexOf(slotMarkerIds, entry.MarkerId);
            if (!found) { reacquireAfterLoss = true; if (index >= 0) OnTracking(index, false); return; }
            UpdateCaptureTracking(entry.MarkerId);
            if (index >= 0) { if (!tracked[index]) OnTracking(index, true); return; }
            // A fifth marker waits if every lost slot still owns a capture, focus view or unsafe pump.
            index = Enumerable.Range(0, MaxTrackedPlants).Where(i => !tracked[i] && !NeedsStop(i) && !(CaptureOpen && selectedTarget == i)
                && !(focusView && focusView.activeSelf && focusTarget == i))
                .OrderBy(i => everTracked[i] ? 1 : 0).ThenBy(i => i == screenPot ? 1 : 0).DefaultIfEmpty(-1).First();
            if (index < 0) return;
            BindMarkerSlot(index, entry.PlantId, entry.MarkerId, entry.Target);
            OnTracking(index, true);
        }
        void BindMarkerSlot(int index, string plantId, string markerId, ImageTargetController target)
        {
            ClearMarkerSlot(index);
            targets[index] = target; slotPlantIds[index] = plantId; slotMarkerIds[index] = markerId; ++slotGenerations[index];
            // A release after slot reuse must not click the new owner's STOP.
            var retiredStop = stopButtons[index];
            if (retiredStop)
            {
                var stop = stopButtons[index] = Instantiate(retiredStop, retiredStop.transform.parent, false);
                stop.name = retiredStop.name;
                stop.onClick = new UnityEngine.UI.Button.ButtonClickedEvent();
                stop.onClick.AddListener(() => StopPump(index));
                retiredStop.onClick.RemoveAllListeners();
                retiredStop.gameObject.SetActive(false);
                Destroy(retiredStop.gameObject);
            }
            EnsurePresentationSlot(index, target);
            if (slotRoots[index])
            {
                slotRoots[index].SetParent(target.transform, false); slotRoots[index].localPosition = Vector3.zero;
                slotRoots[index].localRotation = Quaternion.identity; slotRoots[index].localScale = Vector3.one / MarkerMeters; slotRoots[index].gameObject.SetActive(true);
                stabilizers[index].Bind(target.transform, arCamera.transform);
            }
            if (twins[index]) twins[index].GetComponent<PlantTwinController>().Bind(store, plantId);
            if (screenPotButtons[index]) screenPotButtons[index].GetComponentInChildren<TMP_Text>(true).text = markerId;
            if (screenPot < 0) screenPot = index;
        }
        void EnsurePresentationSlot(int index, ImageTargetController target)
        {
            if (slotRoots[index]) return;
            var metric = slotRoots[index] = ArMarkerSpace.CreateMetricRoot(target.transform, MarkerMeters);
            stabilizers[index] = metric.gameObject.AddComponent<ArAnchorStabilizer>();
            stabilizers[index].Bind(target.transform, arCamera.transform);
            BuildAnchor(index, MarkerId(index), metric);
            var prefab = Resources.Load<GameObject>("Twins/PlantTwin_LOD");
            if (prefab)
            {
                twins[index] = Instantiate(prefab, metric, false); twins[index].name = "Tomato presentation slot " + index;
                var controller = twins[index].GetComponent<PlantTwinController>(); controller.AutoBind = false;
                ArTwinPresentation.Configure(twins[index]); BuildTwinControl(index);
                ArTwinPresentation.Place(twins[index].transform, anchors[index].transform, Quaternion.identity, twinDragHandles[index].CenterInMeters);
            }
            if (screenPanels) { PromotePanelSlot(index); nextPanelLayout = 0; }
        }
        void ClearMarkerSlot(int index)
        {
            if (selectedTarget == index) InvalidateCapture();
            if (focusTarget == index) CloseFocus();
            if (pumpPlantId != null && pumpPlantId == slotPlantIds[index]) ClosePumpConfirmation();
            ++slotGenerations[index]; slotPlantIds[index] = slotMarkerIds[index] = null;
            targets[index] = null; tracked[index] = everTracked[index] = false; displayedDiagnosisIds[index] = null;
            if (diagnosisScrolls[index]) CloseDiagnosis(index);
            detailLoading[index] = false;
            if (stabilizers[index]) stabilizers[index].SetTracked(false);
            if (slotRoots[index]) { slotRoots[index].SetParent(transform, true); slotRoots[index].gameObject.SetActive(false); }
            if (twins[index]) { twins[index].GetComponent<PlantTwinController>().Bind(store, string.Empty); twins[index].SetActive(false); }
            if (anchors[index]) anchors[index].SetActive(false);
            if (screenFrames[index]) screenFrames[index].gameObject.SetActive(false);
            if (screenFooters[index]) screenFooters[index].gameObject.SetActive(false);
            if (screenPot == index) screenPot = -1;
        }
        void InvalidateCapture()
        {
            ++captureAttempt;
            CancelDiagnosis(); CancelFruitInference();
            var interruptedFrame = frameWait; frameWait = null; interruptedFrame?.TrySetCanceled();
            capturing = false;
            selectedPlantId = null; selectedTarget = -1; photoCapture = fruitCapture = false;
            leafCaptureOwner = null;
            leafUpdateStatus = leafOutcomeNote = null;
            captureFeedback = captureConflictingMarker = null;
            DisposeFruitPending(); DisposePhotoReview();
            if (photoReview) photoReview.SetActive(false); if (fruitReview) fruitReview.SetActive(false);
            if (captureControls) captureControls.SetActive(false); if (captureFrame) captureFrame.gameObject.SetActive(false);
            if (capturePreview) capturePreview.gameObject.SetActive(false);
            RestoreCapturePresentation();
        }
        void CancelDiagnosis()
        {
            var request = captureLifetime;
            captureLifetime = null;
            leafDiagnosisPending = false;
            request?.Cancel();
        }
        void RemoveMarker(MarkerEntry entry)
        {
            int slot = Array.IndexOf(slotMarkerIds, entry.MarkerId);
            if (!destroying && slot >= 0) ClearMarkerSlot(slot);
            registeredMarkers.Remove(entry.MarkerId);
            if (entry.Target) { entry.Target.Tracker = null; Destroy(entry.Target.gameObject); }
            if (entry.Texture) Destroy(entry.Texture);
        }
        void DisposeMarkers()
        {
            reacquireAfterLoss = false;
            foreach (var entry in registeredMarkers.Values.ToArray()) RemoveMarker(entry);
        }
    }
}
