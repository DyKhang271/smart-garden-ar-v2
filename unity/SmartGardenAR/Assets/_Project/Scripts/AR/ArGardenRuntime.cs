using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using easyar;
using SmartGarden.Core;
using SmartGarden.Data;
using SmartGarden.Net;
using SmartGarden.State;
using SmartGarden.Twin;
using SmartGarden.Util;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SmartGarden.UI
{
    /// <summary>EasyAR image tracking and the AR-only garden interaction layer.</summary>
    [DefaultExecutionOrder(-50)]
    public sealed partial class ArGardenRuntime : MonoBehaviour
    {
        public const int MaxTrackedPlants = 4;
        const int CaptureEdge = LeafPhotoExtractor.CaptureEdge;
        const float MarkerMeters = 0.08f;
        readonly ImageTargetController[] targets = new ImageTargetController[MaxTrackedPlants];
        readonly GameObject[] anchors = new GameObject[MaxTrackedPlants];
        readonly ArAnchorStabilizer[] stabilizers = new ArAnchorStabilizer[MaxTrackedPlants];
        readonly ArTwinDragHandle[] twinDragHandles = new ArTwinDragHandle[MaxTrackedPlants];
        readonly CanvasGroup[] anchorGroups = new CanvasGroup[MaxTrackedPlants];
        readonly TMP_Text[] anchorText = new TMP_Text[MaxTrackedPlants];
        readonly TMP_Text[] anchorStatus = new TMP_Text[MaxTrackedPlants];
        readonly Button[] pumpButtons = new Button[MaxTrackedPlants];
        readonly Button[] stopButtons = new Button[MaxTrackedPlants];
        readonly Button[] captureButtons = new Button[MaxTrackedPlants];
        readonly Button[] sourceButtons = new Button[MaxTrackedPlants];
        readonly TMP_Text[] diagnosisBodies = new TMP_Text[MaxTrackedPlants];
        readonly ArDiagnosisLinks[] diagnosisLinks = new ArDiagnosisLinks[MaxTrackedPlants];
        readonly UnityEngine.UI.Image[] confidenceBars = new UnityEngine.UI.Image[MaxTrackedPlants];
        readonly GameObject[] confidenceTracks = new GameObject[MaxTrackedPlants];
        readonly GameObject[] diagnosisScrolls = new GameObject[MaxTrackedPlants];
        readonly Button[] doneButtons = new Button[MaxTrackedPlants];
        readonly GameObject[] twins = new GameObject[MaxTrackedPlants];
        readonly bool[] tracked = new bool[MaxTrackedPlants];
        readonly bool[] everTracked = new bool[MaxTrackedPlants];
        readonly string[] displayedDiagnosisIds = new string[MaxTrackedPlants];

        TMP_FontAsset font;
        Action back;
        Action<string> openDetails;
        float nextRefresh;
        AppBootstrap app;
        GardenStore store;
        ARSession session;
        ImageTrackerFrameFilter tracker;
        Camera arCamera;
        Canvas hud;
        RectTransform captureFrame;
        GameObject captureControls;
        TMP_Text hudStatus;
        RectTransform cameraStatusCard;
        float cameraStatusWidth;
        TMP_Text dialogText;
        GameObject pumpDialog;
        Slider durationSlider;
        Texture2D captureBuffer;
        RenderTexture capturedScreen;
        bool destroying;
        RenderTexture captureResize;
        RawImage capturePreview;
        Button captureShutter;
        string cameraProblem;
        string selectedPlantId;
        string pumpPlantId;
        PumpBinding pumpConfirmation;
        int selectedTarget = -1;
        bool capturing;
        CancellationTokenSource captureLifetime;
        CancellationTokenSource sceneLifetime;
        readonly bool[] detailLoading = new bool[MaxTrackedPlants];
        TaskCompletionSource<bool> frameWait;

        public void Initialize(TMP_FontAsset uiFont, Action returnToGarden, Action<string> showDetails)
        {
            font = uiFont;
            back = returnToGarden;
            openDetails = showDetails;
            app = ServiceLocator.App;
            store = ServiceLocator.Store;
            if (!app || store == null)
            {
                ShowFatal("Dịch vụ khu vườn chưa sẵn sàng. Hãy quay lại và thử lại.");
                return;
            }

            arCamera = Camera.main;
            if (!arCamera)
            {
                var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                cameraObject.tag = "MainCamera";
                arCamera = cameraObject.GetComponent<Camera>();
            }
            arCamera.clearFlags = CameraClearFlags.SolidColor;
            arCamera.backgroundColor = Color.black;
            arCamera.nearClipPlane = 0.01f;
            arCamera.farClipPlane = 20f;

            BuildHud();
            gameObject.AddComponent<TwinPerformanceCapture>();
            var license = EasyARSettings.Instance?.LicenseKey;
#if UNITY_ANDROID && !UNITY_EDITOR
            // Only the private build step provides this ignored resource. The key
            // never becomes part of the tracked settings or source.
            if (string.IsNullOrWhiteSpace(license))
            {
                var local = Resources.Load<TextAsset>("Phase09LocalLicense");
                if (local) { license = local.text.Trim(); Resources.UnloadAsset(local); }
            }
#endif
            if (string.IsNullOrWhiteSpace(license) || (!EasyARController.IsReady && !EasyARController.Initialize(license)))
            {
                ShowUnavailableCamera();
                return;
            }
            BuildSessionAndTargets();
            app.ServicesChanged += RebindStore;
            RebindStore();
            SetTrackingHint(IdleMarkerHint);
        }

        void RebindStore()
        {
            InvalidateCapture();
            ClosePumpConfirmation();
            DisconnectStore();
            DisposeMarkers();
            store = app.Store;
            sceneLifetime?.Cancel(); sceneLifetime?.Dispose();
            sceneLifetime = CancellationTokenSource.CreateLinkedTokenSource(app.Token);
            store.OnPlantUpdated += OnPlantChanged;
            store.OnDeviceStatus += OnPlantChanged;
            store.OnConnectionChanged += RefreshAll;
            store.OnDiagnosis += OnDiagnosisChanged;
            store.OnPumpEvent += OnPumpChanged;
            for (int i = 0; i < twins.Length; i++)
            {
                detailLoading[i] = false;
                if (twins[i]) twins[i].GetComponent<PlantTwinController>().Bind(store, string.Empty);
            }
            RefreshAll();
        }

        void BuildSessionAndTargets()
        {
            var sessionObject = ARSessionFactory.CreateSession(ARSessionFactory.ARSessionPreset.ImageTracking);
            sessionObject.name = "Smart Garden AR Session (EasyAR)";
            session = sessionObject.GetComponent<ARSession>();
            // FirstTarget can rebase the world when a marker is lost. A
            // fixed camera center keeps all filtered presentation poses coherent.
            session.CenterMode = ARSession.ARCenterMode.Camera;
            ArTwinPresentation.AddLighting(transform, arCamera.transform);
            session.AutoStart = true;
            var diagnostics = sessionObject.GetComponent<DiagnosticsController>();
            if (diagnostics)
            {
                // Keep SDK validation and an explicit development-only entrance.
                // Repeated product UI taps must not open diagnostics over the leaf.
                diagnostics.MessageOutput.SessionDump = DiagnosticsController.SessionDumpOutputMode.None;
                diagnostics.DeveloperModeSwitch = DiagnosticsController.DeveloperModeSwitchType.Custom;
                diagnostics.CustomDeveloperModeSwitch = () => Debug.isDebugBuild && !capturing &&
                    File.Exists(Path.Combine(Application.persistentDataPath, "phase09-diagnostics.request"));
            }
            session.StateChanged += state =>
            {
                Debug.Log("AR_SESSION: " + state);
                if (!destroying && state == ARSession.SessionState.Broken && cameraProblem == null)
                    ShowCameraProblem("Camera AR bị gián đoạn. Về Vườn rồi mở lại AR.");
            };
            tracker = sessionObject.GetComponentInChildren<ImageTrackerFrameFilter>(true);
            if (!tracker) throw new InvalidOperationException("EasyAR image tracker is missing.");
            tracker.SimultaneousNum = MaxTrackedPlants;

            var source = sessionObject.GetComponentInChildren<CameraDeviceFrameSource>(true);
            if (source)
            {
                source.CameraCandidate = arCamera;
                source.DesiredSize = new Vector2Int(1920, 1080);
                source.DeviceOpened += (opened, permission, message) =>
                {
                    HandleCameraOpened(opened, permission == PermissionStatus.Granted);
                    if (!opened) return;
                    var sizes = source.SupportedSize;
                    if (sizes.Count > 0) source.Size = sizes.OrderByDescending(size => (long)size.x * size.y).First();
                    Debug.Log("AR_CAMERA_SELECTED: " + source.Size.x + "x" + source.Size.y + "; display-oriented capture=512x512 JPEG85");
                };
            }
            ARSessionFactory.CreateOrigin();

            tracker.TargetLoad += MarkerLoaded;
            PromotePanelsToHud();
        }

        void BuildAnchor(int index, string markerId, Transform metricRoot)
        {
            if (slotPlantIds[index] == null && store?.ByMarker(markerId) is PlantSummary profile) { slotPlantIds[index] = profile.Id; slotMarkerIds[index] = markerId; }
            var root = new GameObject("AR Anchor " + markerId);
            root.transform.SetParent(metricRoot, false);
            root.transform.localPosition = new Vector3(0, 0.12f, 0.003f);
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;
            anchors[index] = root;
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = arCamera;
            canvas.sortingOrder = 20;
            var rect = root.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(800, 1260);
            root.transform.localScale = Vector3.one * 0.000225f;
            root.AddComponent<GraphicRaycaster>();
            anchorGroups[index] = root.AddComponent<CanvasGroup>();
            AddPanel(root.transform, 800, 1260, new Color(0.97f, 0.98f, 0.94f, 0.94f));
            anchorText[index] = AddText(root.transform, "Chậu chưa đăng ký: " + markerId, 32, 28, 36, 744, 54, true); anchorText[index].richText = false;
            anchorStatus[index] = AddText(root.transform, "Đang tìm chậu…", 26, 28, 104, 744, 520, false);
            var scrollObject = new GameObject("Diagnosis scroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D), typeof(UnityEngine.UI.Image));
            scrollObject.transform.SetParent(root.transform, false);
            var scrollRect = (RectTransform)scrollObject.transform;
            scrollRect.anchorMin = scrollRect.anchorMax = scrollRect.pivot = new Vector2(0, 1);
            scrollRect.anchoredPosition = new Vector2(28, -146); scrollRect.sizeDelta = new Vector2(744, 478);
            scrollObject.GetComponent<UnityEngine.UI.Image>().color = new Color(1, 1, 1, 0.01f);
            diagnosisBodies[index] = AddText(scrollObject.transform, "", 26, 0, 0, 720, 520, false);
            diagnosisBodies[index].overflowMode = TextOverflowModes.Overflow;
            diagnosisBodies[index].raycastTarget = true;
            diagnosisLinks[index] = diagnosisBodies[index].gameObject.AddComponent<ArDiagnosisLinks>();
            var fitter = diagnosisBodies[index].gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = scrollObject.GetComponent<ScrollRect>(); scroll.viewport = scrollRect;
            scroll.content = (RectTransform)diagnosisBodies[index].transform; scroll.horizontal = false;
            diagnosisScrolls[index] = scrollObject; scrollObject.SetActive(false);
            var confidenceTrack = new GameObject("Diagnosis confidence", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            confidenceTrack.transform.SetParent(root.transform, false);
            var confidenceRect = (RectTransform)confidenceTrack.transform;
            confidenceRect.anchorMin = confidenceRect.anchorMax = confidenceRect.pivot = new Vector2(0, 1);
            confidenceRect.anchoredPosition = new Vector2(28, -108); confidenceRect.sizeDelta = new Vector2(744, 16);
            confidenceTrack.GetComponent<UnityEngine.UI.Image>().color = new Color(0.8f, 0.84f, 0.79f);
            var confidenceFill = new GameObject("Confidence fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            confidenceFill.transform.SetParent(confidenceTrack.transform, false);
            var fillRect = (RectTransform)confidenceFill.transform; fillRect.anchorMin = Vector2.zero; fillRect.anchorMax = Vector2.one; fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            confidenceBars[index] = confidenceFill.GetComponent<UnityEngine.UI.Image>(); confidenceBars[index].color = new Color(0.2f, 0.45f, 0.28f);
            confidenceTracks[index] = confidenceTrack; confidenceTrack.SetActive(false);
            captureButtons[index] = AddButton(root.transform, "Chụp lá", new Vector2(28, 760), new Vector2(235, 100), () => BeginCapture(index));
            pumpButtons[index] = AddButton(root.transform, "Tưới thử", new Vector2(282, 760), new Vector2(235, 100), () => ConfirmPump(index));
            AddButton(root.transform, "Chi tiết", new Vector2(536, 760), new Vector2(235, 100), () => OpenDetails(index));
            stopButtons[index] = AddButton(root.transform, "Dừng", new Vector2(282, 645), new Vector2(235, 84), () => StopPump(index));
            sourceButtons[index] = AddButton(root.transform, "Nguồn", new Vector2(536, 645), new Vector2(235, 84), () => OpenDiagnosisSource(index));
            doneButtons[index] = AddButton(root.transform, "Xong", new Vector2(28, 645), new Vector2(235, 84), () => CloseDiagnosis(index));
            doneButtons[index].gameObject.SetActive(false); sourceButtons[index].gameObject.SetActive(false);
            BuildPhotoButtons(index, root.transform);
            BuildFruitButtons(index, root.transform);
            root.SetActive(false);
        }

        void BuildTwinControl(int index)
        {
            const float unitsPerMeter = 1f / .000225f;
            var handle = new GameObject("Rotate tree", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(ArTwinDragHandle));
            handle.transform.SetParent(anchors[index].transform, false);
            var rect = handle.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(0, .48f) * unitsPerMeter;
            rect.sizeDelta = new Vector2(.35f, .46f) * unitsPerMeter;
            handle.GetComponent<UnityEngine.UI.Image>().color = Color.clear;
            twinDragHandles[index] = handle.GetComponent<ArTwinDragHandle>();
            twinDragHandles[index].Bind(twins[index].transform, anchorGroups[index]);
            var hint = AddText(handle.transform, "Vuốt xoay 3D", 24, 0, rect.sizeDelta.y + 8, rect.sizeDelta.x, 44, true);
            hint.alignment = TextAlignmentOptions.Center; hint.color = Color.white;
        }

        void BuildHud()
        {
            var canvasObject = new GameObject("AR Interaction HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            hud = canvasObject.GetComponent<Canvas>();
            hud.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            var safeControls = new GameObject("AR safe controls", typeof(RectTransform));
            safeControls.transform.SetParent(canvasObject.transform, false);
            safeControls.AddComponent<SafeArea>();
            cameraStatusCard = BoardBox(safeControls.transform, "Camera status background", LensSurface);
            var statusGlass = cameraStatusCard.GetComponent<SurfaceGraphic>();
            statusGlass.SetFinish(SurfaceFinish.LiquidGlass, 44);
            cameraStatusCard.anchorMin = new Vector2(0, 1);
            cameraStatusCard.anchorMax = new Vector2(1, 1);
            cameraStatusCard.pivot = new Vector2(.5f, 1);
            cameraStatusCard.anchoredPosition = new Vector2(0, -36);
            cameraStatusCard.sizeDelta = new Vector2(-96, 144);
            hudStatus = AddText(cameraStatusCard, "Hướng camera vào marker của cây đã đồng bộ.", 36, 0, 0, 0, 0, false);
            hudStatus.alignment = TextAlignmentOptions.MidlineLeft;
            hudStatus.overflowMode = TextOverflowModes.Truncate;
            var backButton = AddButton(safeControls.transform, "Về khu vườn", Vector2.zero, new Vector2(1000, 95), () => { CancelPhotoCapture(); back?.Invoke(); });
            PlaceAtBottom((RectTransform)backButton.transform, 24, 95, 40);

            var frameObject = new GameObject("Leaf framing guide", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            frameObject.transform.SetParent(safeControls.transform, false);
            captureFrame = frameObject.GetComponent<RectTransform>();
            captureFrame.anchorMin = captureFrame.anchorMax = new Vector2(0.5f, 0.5f);
            captureFrame.pivot = new Vector2(0.5f, 0.5f);
            captureFrame.sizeDelta = new Vector2(620, 620);
            frameObject.GetComponent<UnityEngine.UI.Image>().color = new Color(0.25f, 0.8f, 0.45f, 0.04f);
            var outline = frameObject.AddComponent<Outline>();
            outline.effectColor = Color.white;
            outline.effectDistance = new Vector2(5, 5);
            captureControls = new GameObject("Capture controls", typeof(RectTransform));
            captureControls.transform.SetParent(safeControls.transform, false);
            var controlsRect = (RectTransform)captureControls.transform;
            controlsRect.anchorMin = Vector2.zero; controlsRect.anchorMax = Vector2.one;
            controlsRect.offsetMin = controlsRect.offsetMax = Vector2.zero;
            var captureLabel = AddText(captureControls.transform, "Đưa một lá vào khung, giữ yên", 26, 80, 1320, 920, 100, true);
            leafCaptureGuide = captureLabel;
            captureLabel.color = Color.white;
            captureLabel.alignment = TextAlignmentOptions.Center;
            PlaceAtBottom((RectTransform)captureLabel.transform, 260, 110, 80);
            captureShutter = AddButton(captureControls.transform, "Chụp ảnh", Vector2.zero, new Vector2(920, 100), TakeCapture);
            PlaceAtBottom((RectTransform)captureShutter.transform, 143, 100, 80);
            var cancelCapture = AddButton(captureControls.transform, "Hủy chụp", Vector2.zero, new Vector2(920, 80), CancelPhotoCapture);
            PlaceAtBottom((RectTransform)cancelCapture.transform, 385, 80, 80);
            captureControls.SetActive(false);
            frameObject.SetActive(false);
            var previewObject = new GameObject("Last leaf capture", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            previewObject.transform.SetParent(canvasObject.transform, false);
            var previewRect = (RectTransform)previewObject.transform;
            previewRect.anchorMin = previewRect.anchorMax = previewRect.pivot = new Vector2(1, 1);
            previewRect.anchoredPosition = new Vector2(-32, -180); previewRect.sizeDelta = new Vector2(180, 180);
            capturePreview = previewObject.GetComponent<RawImage>(); capturePreview.raycastTarget = false;
            previewObject.SetActive(false);
            BuildPhotoReview(safeControls.transform);
            BuildFruitReview(safeControls.transform);
            BuildFocusView(safeControls.transform);
            BuildPumpDialog(canvasObject.transform);
            StyleArSurfaces();
            foreach (var text in new[] { hudStatus, leafCaptureGuide, photoReviewTitle, fruitReviewTitle, focusNote }) if (text) text.richText = false;
        }

        static void PlaceAtBottom(RectTransform rect, float bottom, float height, float inset)
        {
            rect.anchorMin = Vector2.zero; rect.anchorMax = new Vector2(1, 0); rect.pivot = new Vector2(.5f, 0);
            rect.offsetMin = new Vector2(inset, bottom); rect.offsetMax = new Vector2(-inset, bottom + height);
        }

        void BuildPumpDialog(Transform parent)
        {
            pumpDialog = new GameObject("Pump confirmation", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            pumpDialog.transform.SetParent(parent, false);
            var rect = pumpDialog.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            pumpDialog.GetComponent<UnityEngine.UI.Image>().color = new Color(0, 0, 0, 0.55f);
            var card = new GameObject("Confirmation card", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            card.transform.SetParent(pumpDialog.transform, false);
            var cardRect = card.GetComponent<RectTransform>();
            cardRect.anchorMin = cardRect.anchorMax = new Vector2(0.5f, 0.5f); cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(960, 640);
            card.GetComponent<UnityEngine.UI.Image>().color = new Color(0.97f, 0.98f, 0.94f, 1);
            dialogText = AddText(card.transform, "Chỉ chế độ Dữ liệu mẫu gửi lệnh tưới thử.", 30, 50, 40, 860, 140, true);
            var sliderObject = new GameObject("Pump duration", typeof(RectTransform), typeof(Slider));
            sliderObject.transform.SetParent(card.transform, false);
            durationSlider = sliderObject.GetComponent<Slider>(); durationSlider.minValue = 1; durationSlider.maxValue = 30; durationSlider.wholeNumbers = true; durationSlider.value = 5;
            durationSlider.onValueChanged.AddListener(_ => UpdatePumpDialogText());
            var sliderRect = sliderObject.GetComponent<RectTransform>(); sliderRect.anchorMin = sliderRect.anchorMax = new Vector2(0.5f, 0.5f); sliderRect.anchoredPosition = new Vector2(0, -35); sliderRect.sizeDelta = new Vector2(820, 80);
            var track = BoardBox(sliderRect, "Track", LensRaised).GetComponent<SurfaceGraphic>();
            var travel = new GameObject("Handle Slide Area", typeof(RectTransform));
            travel.transform.SetParent(sliderRect, false);
            var thumb = BoardBox(travel.transform, "Handle", LensMint).GetComponent<SurfaceGraphic>();
            LiquidControls.Slider(durationSlider, track, thumb, LensRaised, LensMint);
            AddText(card.transform, "Thời lượng 1–30 giây · nghỉ 60 giây", 24, 50, 255, 860, 60, false);
            AddButton(card.transform, "Hủy", new Vector2(50, 470), new Vector2(400, 100), ClosePumpConfirmation);
            AddButton(card.transform, "Tưới thử", new Vector2(510, 470), new Vector2(400, 100), SendMockPump);
            pumpDialog.SetActive(false);
        }

        TMP_Text AddText(Transform parent, string value, int size, float x, float y, float width, float height, bool bold)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(width, height);
            var text = go.GetComponent<TextMeshProUGUI>(); text.font = font; text.text = value; text.fontSize = size;
            text.color = new Color(0.12f, 0.2f, 0.15f); text.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            text.textWrappingMode = TextWrappingModes.Normal; text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        Button AddButton(Transform parent, string label, Vector2 topLeft, Vector2 size, Action action)
        {
            var go = new GameObject("Button " + label, typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(topLeft.x, -topLeft.y); rect.sizeDelta = size;
            var image = go.GetComponent<UnityEngine.UI.Image>(); image.color = new Color(0.19f, 0.39f, 0.27f, 0.96f);
            var button = go.GetComponent<Button>();
            button.targetGraphic = RoundSurface(go, image.color, 44, true);
            LiquidControls.Style(button);
            button.onClick.AddListener(() => action?.Invoke());
            var text = AddText(go.transform, label, 26, 12, 0, size.x - 24, size.y, true);
            text.color = Color.white; text.alignment = TextAlignmentOptions.Center;
            return button;
        }

        void AddPanel(Transform parent, float width, float height, Color color)
        {
            var image = parent.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color; image.raycastTarget = false;
        }

        void OnTracking(int index, bool found)
        {
            Debug.Log("AR_TRACKING: " + MarkerId(index) + "; found=" + found);
            tracked[index] = found;
            UpdateCaptureTracking();
            if (found && scrollToDiagnosis[index] && (screenPot < 0 || screenPot == index) && !ScreenModalOpen)
            {
                screenPot = index;
                sheetCollapsed = false;
            }
            if (stabilizers[index]) stabilizers[index].SetTracked(found);
            everTracked[index] |= found;
            if (!anchors[index]) return;
            anchors[index].SetActive(!capturing);
            anchorGroups[index].alpha = found ? 1f : 0.4f;
            anchorGroups[index].interactable = anchorGroups[index].blocksRaycasts = found;
            if (twins[index]) twins[index].SetActive(found && !capturing);
            if (!found && pumpPlantId != null && pumpPlantId == LocalPlantId(index)) ClosePumpConfirmation();
            var markerId = MarkerId(index);
            var plant = store?.Plant(LocalPlantId(index));
            anchorStatus[index].text = found ? (plant == null ? "Chậu chưa đăng ký: " + markerId : "Đang tải trạng thái…") : "Đang tìm chậu…";
            bool showTrackingStatus = !ScreenModalOpen && !scrollToDiagnosis[index] &&
                (leafUpdateStatus == null || selectedTarget != index) &&
                (!screenPanels || screenPot < 0 || screenPot == index);
            if (!found) { if (showTrackingStatus) SetTrackingHint("Mất marker " + markerId + ". Hướng camera lại vào chậu."); }
            else
            {
                if (showTrackingStatus)
                {
                    if (plant == null) SetHud("Marker " + markerId + " chưa được ghép với cây.");
                    else SetTrackingHint("Đã nhận chậu " + plant.Name + ".");
                }
                if (plant != null && !detailLoading[index]) _ = LoadMarkerDetail(index, plant.Id);
            }
            RefreshPlant(index);
            UpdateScreenPanels();
        }

        async Task LoadMarkerDetail(int index, string id)
        {
            var generation = slotGenerations[index];
            detailLoading[index] = true;
            try { await app.LoadDetail(id, sceneLifetime.Token); }
            catch (OperationCanceledException) { }
            catch (Exception exception) { if (SameBinding(index, id, generation)) SetHud("Chưa tải đủ lịch sử và cảnh báo. Hãy thử lại khi có kết nối."); Debug.LogWarning("AR details failed: " + exception.GetType().Name); }
            finally { if (SameBinding(index, id, generation)) detailLoading[index] = false; }
        }

        void Update()
        {
            if (Time.unscaledTime >= nextRefresh) { nextRefresh = Time.unscaledTime + 1; RefreshAll(); }
            UpdateFocusView();
            if (!screenPanels && cameraStatusCard && cameraStatusCard.rect.width != cameraStatusWidth) LayoutCameraStatus();
            if (screenPanels) { UpdateScreenPanels(); return; }
            if (arCamera)
            {
                for (int i = 0; i < anchors.Length; i++)
                    if (anchors[i] && anchors[i].activeSelf)
                    {
                        float viewScale = ArTwinPresentation.ViewScale(arCamera, anchors[i].transform.parent.position);
                        // Balance the two columns around the marker and fit the
                        // portrait view. Marker dimensions/tracking stay in meters.
                        anchors[i].transform.position = ArTwinPresentation.PanelPosition(arCamera, anchors[i].transform.parent.position, viewScale);
                        anchors[i].transform.localScale = Vector3.one * (.000225f * viewScale);
                        var direction = anchors[i].transform.position - arCamera.transform.position;
                        direction.y = 0;
                        if (direction.sqrMagnitude > 0.000001f) anchors[i].transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
                        if (twins[i])
                        {
                            var handle = twinDragHandles[i];
                            if (handle) twins[i].transform.localScale = handle.BaseModelScale * viewScale;
                            ArTwinPresentation.Place(twins[i].transform, anchors[i].transform,
                                handle ? handle.Rotation : Quaternion.identity, handle ? handle.CenterInMeters : Vector3.zero, viewScale);
                        }
                    }
            }
        }

        void OnPlantChanged(string id) => RefreshAll();
        void OnPumpChanged(CommandStatus command)
        {
            if (command.Action == "off" && Array.IndexOf(slotPlantIds, command.PlantId) >= 0)
                ShowStopOutcome(store?.Plant(command.PlantId), command.Status);
            RefreshAll();
        }
        void OnDiagnosisChanged(string id) => RefreshAll();
        void RefreshAll()
        {
            if (pumpConfirmation != null && store?.MatchesPumpBinding(pumpPlantId, pumpConfirmation) != true)
            {
                ClosePumpConfirmation(); SetHud("Cảm biến của cây đã đổi. Hãy mở lại xác nhận tưới.");
            }
            ReconcileTargets(); nextPanelLayout = 0;
            RefreshRosterHint();
            for (int i = 0; i < targets.Length; i++) RefreshPlant(i);
        }

        void RefreshPlant(int index)
        {
            if (index < 0 || index >= targets.Length || !targets[index] || !anchorStatus[index]) return;
            var marker = MarkerId(index);
            var plant = store?.Plant(LocalPlantId(index));
            RefreshPhotoButtons(index, plant?.Id ?? LocalPlantId(index));
            RefreshFruitButtons(index, plant?.Id ?? LocalPlantId(index));
            if (plant == null)
            {
                anchorText[index].text = "Chậu chưa đăng ký: " + marker;
                if (tracked[index]) anchorStatus[index].text = "Chưa tải được cây của chậu này.\nKết nối máy chủ để xem số đo và chụp lá.";
                pumpButtons[index].interactable = false; captureButtons[index].interactable = false;
                stopButtons[index].interactable = false; sourceButtons[index].interactable = false;
                if (twins[index])
                {
                    var local = twins[index].GetComponent<PlantTwinController>();
                    if (local.PlantId != LocalPlantId(index)) local.Bind(store, LocalPlantId(index));
                    twins[index].SetActive(tracked[index] && !capturing );
                }
                CloseDiagnosis(index);
                return;
            }
            anchorText[index].text = plant.Name;
            var connected = store.Connection == ConnectionMode.Live || store.Connection == ConnectionMode.Polling || store.Connection == ConnectionMode.Mock;
            var plantOnline = plant.DeviceOnline && connected;
            var last = plant.Latest;
            var pump = last?.PumpOn == true;
            var diagnosis = plant.LastDiagnosis;
            string diagLine = diagnosis == null ? "Chưa có kết quả chẩn đoán." : diagnosis.Uncertain ? "Chưa chắc chắn · hãy chụp lại lá." : "Gợi ý: " + diagnosis.LabelVi + " · cần kiểm tra trực tiếp.";
            var retryAfter = store.RetryAfter(plant.Id);
            var command = store.LastCommand(plant.Id);
            var secondsLeft = command?.AckedAt.HasValue == true ? Mathf.Max(0, Mathf.CeilToInt((command.Duration ?? 0) - (float)(DateTimeOffset.UtcNow - command.AckedAt.Value).TotalSeconds)) : 0;
            var commandState = command == null ? "" : command.Status == "sent" ? "\nLệnh tưới: đang gửi" : command.Status == "accepted" ? "\nLệnh tưới: đã nhận" : command.Status == "done" ? "\nLệnh tưới: đã hoàn tất" : command.Status == "rejected" ? "\nLệnh tưới bị từ chối" : "";
            var openAlert = store.CareAlerts(plant.Id).FirstOrDefault(alert => !alert.ResolvedAt.HasValue);
            anchorStatus[index].text = (tracked[index] ? "Đã nhận marker" : "Đang tìm chậu…") +
                (connected ? plant.DeviceOnline ? " · Đã kết nối" : " · Cảm biến ngoại tuyến; số liệu cũ" : " · Mất kết nối máy chủ") + "\n" +
                "Đất " + Metric(last?.Soil, "%") + "   Nhiệt " + Metric(last?.Temperature, "°C") + "\n" +
                "Ẩm không khí " + Metric(last?.Humidity, "%") + "   Ánh sáng " + store.LightMetric(plant) + "\n" +
                "Sức khỏe " + (plant.Health?.Value.HasValue == true ? (plant.Health.Value.Value * 100f).ToString("0") + "% · " + HealthBadge.Label(plant.Health.State) : "chưa rõ") +
                "\n" + (store.PumpUncertain(plant.Id) ? "Chưa xác nhận bơm đã tắt. Có thể bấm Dừng; không tự gửi lại." : pump ? "Đang tưới · còn " + secondsLeft + " giây" : retryAfter > 0 ? "Bơm nghỉ · " + retryAfter + " giây" : diagLine) + commandState +
                (last == null ? "" : "\nCập nhật " + TimeFmt.Vietnam(last.Time)) +
                (openAlert == null ? "" : "\nCảnh báo: " + openAlert.Message);
            pumpButtons[index].interactable = tracked[index] && CanConfirmMockPump(plant);
            stopButtons[index].interactable = PumpBinding.From(plant) != null && NeedsStop(index) && !store.PumpPending(plant.Id, "off");
            captureButtons[index].interactable = tracked[index] && !CaptureOpen && cameraProblem == null && !LeafDiagnosisPending(index);
            var twinController = twins[index] ? twins[index].GetComponent<PlantTwinController>() : null;
            if (twinController && twinController.PlantId != plant.Id) twinController.Bind(store, plant.Id);
            if (twins[index] && !capturing) twins[index].SetActive(tracked[index]);
        }

        static string Metric(float? value, string unit) => value.HasValue ? value.Value.ToString("0.#") + unit : "—";

        void BeginCapture(int index)
        {
            if (CaptureOpen || cameraProblem != null || !tracked[index] || !targets[index] || LeafDiagnosisPending(index)) return;
            var plant = store.Plant(LocalPlantId(index));
            if (plant == null) { SetHud("Chậu này chưa đăng ký."); return; }
            CloseFocus();
            CaptureBinding(index);
            photoCapture = true;
            fruitCapture = false;
            BindLeafCapture();
            captureFrame.gameObject.SetActive(true);
            captureControls.SetActive(true);
            SetHud(LeafFramingHint);
        }

        async void TakeCapture()
        {
            if (capturing || !captureControls.activeSelf || PhotoReviewOpen || FruitReviewOpen || string.IsNullOrEmpty(selectedPlantId) || selectedTarget < 0) return;
            int attempt = captureAttempt;
            if (!OwnsCapture(attempt) || CaptureBlockMessage != null) return;
            capturing = true;
            captureFeedback = null;
            Canvas.ForceUpdateCanvases();
            LayoutScreenPanels(null, false, LensFeedbackText);
            RefreshAll();
            SetHud(fruitCapture ? "Đang chụp ảnh quả…" : "Đang chụp ảnh lá…");
            var frameCorners = new Vector3[4];
            captureFrame.GetWorldCorners(frameCorners);
            var bottomLeft = RectTransformUtility.WorldToScreenPoint(null, frameCorners[0]);
            var topRight = RectTransformUtility.WorldToScreenPoint(null, frameCorners[2]);
            var cropRect = new Rect(bottomLeft.x, bottomLeft.y, topRight.x - bottomLeft.x, topRight.y - bottomLeft.y);
            HideCaptureOverlays();
            bool gotFrame = false;
            try
            {
                await CaptureCameraFrame(attempt, cropRect);
                if (!OwnsCapture(attempt) || CaptureBlockMessage != null) return;
                captureBuffer.Apply(false, false);
                gotFrame = fruitCapture || LoadLeafSource(captureBuffer.EncodeToJPG(85));
            }
            catch (OperationCanceledException) { }
            catch (Exception exception)
            {
                if (OwnsCapture(attempt)) captureFeedback = "Không chụp được. Giữ máy yên rồi thử lại.";
                Debug.LogWarning("AR capture failed: " + exception.GetType().Name);
            }
            finally
            {
                if (OwnsCapture(attempt))
                {
                    RestoreCapturePresentation();
                    captureControls.SetActive(!gotFrame || fruitCapture);
                    captureFrame.gameObject.SetActive(!gotFrame || fruitCapture);
                    if (!gotFrame) capturing = false;
                }
            }
            if (!OwnsCapture(attempt)) return;
            if (gotFrame && fruitCapture)
            {
                await ProcessFruitPhoto();
                return;
            }
            capturing = false;
            if (gotFrame) ApplyCapturedLeaf();
            RefreshAll();
        }

        // Coroutine-based end-of-frame wait wrapped for the async capture flow.
        void HideCaptureOverlays()
        {
            CloseFocus(); // The inspection camera must never contribute fruit to a photograph.
            foreach (var anchor in anchors) if (anchor) anchor.SetActive(false);
            foreach (var twin in twins) if (twin) twin.SetActive(false);
            captureControls.SetActive(false); captureFrame.gameObject.SetActive(false); hud.gameObject.SetActive(false);
        }

        void RestoreCapturePresentation()
        {
            if (hud) hud.gameObject.SetActive(true);
            for (int i = 0; i < anchors.Length; i++)
            {
                if (anchors[i]) anchors[i].SetActive(everTracked[i]);
                if (twins[i]) twins[i].SetActive(tracked[i]);
            }
        }

        async Task CaptureCameraFrame(int attempt, Rect guidance)
        {
            var completion = new TaskCompletionSource<bool>();
            frameWait = completion;
            StartCoroutine(CaptureCameraFrameRoutine(attempt, guidance, completion));
            try { await completion.Task; }
            finally { if (ReferenceEquals(frameWait, completion)) frameWait = null; }
        }

        IEnumerator CaptureCameraFrameRoutine(int attempt, Rect guidance, TaskCompletionSource<bool> completion)
        {
            // Wait a frame after hiding the HUD even when the shutter is invoked late.
            yield return null;
            yield return new WaitForEndOfFrame();
            if (!OwnsCapture(attempt) || completion.Task.IsCompleted || CaptureBlockMessage != null)
            {
                completion.TrySetCanceled();
                yield break;
            }
            try
            {
                ReadCameraFrame(guidance);
                completion.TrySetResult(true);
            }
            catch (Exception exception) { completion.TrySetException(exception); }
        }

        void ReadCameraFrame(Rect guidance)
        {
            int width = Screen.width, height = Screen.height;
            int edge = Mathf.Min(Mathf.RoundToInt(Mathf.Min(guidance.width, guidance.height)), width, height);
            if (!ArCaptureCrop.TryFitSquare(guidance, edge, width, height, out var crop))
                throw new InvalidOperationException("Invalid AR capture crop.");
            if (capturedScreen && (capturedScreen.width != width || capturedScreen.height != height))
            {
                capturedScreen.Release();
                Destroy(capturedScreen);
                capturedScreen = null;
            }
            if (!capturedScreen) capturedScreen = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
            if (!capturedScreen.IsCreated()) capturedScreen.Create();
            if (!captureResize) captureResize = new RenderTexture(CaptureEdge, CaptureEdge, 0, RenderTextureFormat.ARGB32);
            if (!captureResize.IsCreated()) captureResize.Create();
            if (!captureBuffer) captureBuffer = new Texture2D(CaptureEdge, CaptureEdge, TextureFormat.RGB24, false, false);
            var prior = RenderTexture.active;
            try
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(capturedScreen);
                var scale = new Vector2(crop.width / width, crop.height / height);
                var offset = new Vector2(crop.x / width, crop.y / height);
                // The guide uses bottom-left screen pixels. Convert it to the screenshot's UV origin.
                if (SystemInfo.graphicsUVStartsAtTop)
                {
                    scale.y = -scale.y;
                    offset.y = 1f - offset.y;
                }
                Graphics.Blit(capturedScreen, captureResize, scale, offset);
                RenderTexture.active = captureResize;
                captureBuffer.ReadPixels(new Rect(0, 0, CaptureEdge, CaptureEdge), 0, 0, false);
            }
            finally { RenderTexture.active = prior; }
        }

        async Task Diagnose(byte[] jpg)
        {
            var owner = leafCaptureOwner;
            if (!OwnsLeafCapture(owner)) return;
            if (owner.Api == null)
            {
                SetLeafDiagnosisStatus("Chẩn đoán chưa gửi được. Kiểm tra kết nối.");
                return;
            }
            var requestLifetime = CancellationTokenSource.CreateLinkedTokenSource(app.Token);
            captureLifetime = requestLifetime;
            leafDiagnosisPending = true;
            requestLifetime.CancelAfter(TimeSpan.FromSeconds(60));
            var token = requestLifetime.Token;
            captureControls.SetActive(false);
            captureFrame.gameObject.SetActive(false);
            SetLeafDiagnosisStatus("Đang phân tích ảnh lá…");
            try
            {
                var result = await owner.Api.Diagnose(owner.PlantId, jpg, token);
                token.ThrowIfCancellationRequested();
                if (!OwnsLeafCapture(owner)) return;
                leafDiagnosisPending = false;
                if (!result.Ok || result.Value == null)
                {
                    if (result.Error?.Code == "INVALID_IMAGE")
                    {
                        string retake = string.IsNullOrWhiteSpace(result.Error.Message)
                            ? "Chụp lại một lá cà chua rõ, đủ sáng." : result.Error.Message;
                        SetLeafDiagnosisStatus(retake);
                        return;
                    }
                    SetLeafDiagnosisStatus(result.Error?.Code == "MODEL_UNAVAILABLE" ? "Dịch vụ chẩn đoán đang tạm thời không khả dụng." : "Chưa có kết quả chẩn đoán. Kiểm tra kết nối.");
                    return;
                }
                if (!string.IsNullOrEmpty(result.Value.PlantId) && result.Value.PlantId != owner.PlantId)
                {
                    SetLeafDiagnosisStatus("Kết quả chẩn đoán sai cây. Hãy thử lại.");
                    return;
                }
                result.Value.PlantId = owner.PlantId;
                owner.Store.Apply(new DiagnosisEvent { PlantId = owner.PlantId, Diagnosis = result.Value });
                if (!OwnsLeafCapture(owner)) return;
                ShowDiagnosis(owner.Target, result.Value);
                if (screenPanels)
                {
                    screenPot = owner.Target;
                    sheetCollapsed = !tracked[owner.Target];
                }
                SetLeafDiagnosisStatus(result.Value.Uncertain ? "Chẩn đoán chưa chắc chắn. Hãy chụp lại lá rõ." :
                    string.IsNullOrWhiteSpace(result.Value.LabelVi) ? "Đã có kết quả chẩn đoán." : "Gợi ý · " + result.Value.LabelVi);
                try { await app.Refresh(token); }
                catch (OperationCanceledException) { }
                catch (Exception exception) { Debug.LogWarning("AR diagnosis refresh failed: " + exception.GetType().Name); }
            }
            catch (OperationCanceledException)
            {
                if (OwnsLeafCapture(owner)) SetLeafDiagnosisStatus("Chưa có kết quả chẩn đoán. Kiểm tra kết nối.");
            }
            catch (Exception exception)
            {
                if (OwnsLeafCapture(owner)) SetLeafDiagnosisStatus("Chưa có kết quả chẩn đoán. Kiểm tra kết nối.");
                Debug.LogWarning("AR diagnosis failed: " + exception.GetType().Name);
            }
            finally
            {
                if (ReferenceEquals(captureLifetime, requestLifetime)) captureLifetime = null;
                requestLifetime.Dispose();
                if (OwnsLeafCapture(owner))
                {
                    leafDiagnosisPending = false;
                    capturing = false;
                    captureControls.SetActive(false);
                    captureFrame.gameObject.SetActive(false);
                    RefreshAll();
                }
            }
        }

        void ShowDiagnosis(int index, Diagnosis diagnosis)
        {
            if (diagnosis == null || index < 0 || index >= diagnosisBodies.Length) return;
            nextPanelLayout = 0;
            if (screenPanels) scrollToDiagnosis[index] = true;
            displayedDiagnosisIds[index] = diagnosis.Id;
            anchorStatus[index].gameObject.SetActive(false); diagnosisScrolls[index].SetActive(true);
            doneButtons[index].gameObject.SetActive(true); sourceButtons[index].gameObject.SetActive(true);
            sourceButtons[index].interactable = false;
            diagnosisLinks[index].Bind(null);
            confidenceTracks[index].SetActive(!diagnosis.Uncertain);
            confidenceBars[index].rectTransform.anchorMax = new Vector2(Mathf.Clamp01(diagnosis.Confidence), 1);
            diagnosisScrolls[index].GetComponent<ScrollRect>().verticalNormalizedPosition = 1;
            if (diagnosis.Uncertain)
            {
                diagnosisBodies[index].text = "Chưa chắc chắn\nChụp lại khi đủ sáng, chỉ một lá trong khung và ảnh không bị mờ.\n\nGợi ý tự động có thể sai. Hãy kiểm tra trực tiếp trước khi xử lý cây.";
                SetHud("Chưa chắc chắn. Hãy chụp lại một lá rõ và đủ sáng.");
                return;
            }
            var advice = diagnosis.Advice;
            var severity = advice?.Severity == "high" ? "cao" : advice?.Severity == "medium" ? "vừa" : advice?.Severity == "low" ? "thấp" : "chưa rõ";
            var severityColor = advice?.Severity == "high" ? "A32B24" : advice?.Severity == "medium" ? "8A5700" : "245B36";
            if (screenPanels) severityColor = advice?.Severity == "high" ? "FFB7AB" : advice?.Severity == "medium" ? "FFD193" : "8DDED2";
            var text = (diagnosis.LabelVi ?? "Kết quả chẩn đoán") + "\nĐộ tin cậy: " + (diagnosis.Confidence * 100).ToString("0") + "%\nMức độ: <color=#" + severityColor + ">" + severity + "</color>" +
                "\n" + (advice?.Summary ?? "Hãy kiểm tra trực tiếp tình trạng lá.") +
                "\n\nLàm ngay\n" + string.Join("\n", advice?.Actions ?? Array.Empty<string>()) +
                "\n\nPhòng ngừa\n" + string.Join("\n", advice?.Prevention ?? Array.Empty<string>()) +
                "\n\nGợi ý tự động có thể sai. Hãy kiểm tra trực tiếp trước khi xử lý cây.";
            var references = diagnosisLinks[index].Bind(advice?.Sources);
            if (screenPanels) references = references?.Replace("#256AAB", "#8DDED2");
            if (!string.IsNullOrEmpty(references)) text += "\n\nNguồn tham khảo\n" + references;
            diagnosisBodies[index].text = text;
            sourceButtons[index].interactable = advice?.Sources != null && advice.Sources.Length > 0;
            SetHud("Đã có gợi ý chẩn đoán. Hãy đối chiếu trực tiếp với cây.");
        }

        void OpenDiagnosisSource(int index)
        {
            var plant = store?.Plant(LocalPlantId(index));
            var diagnosis = plant == null ? null : store.Diagnoses(plant.Id).FirstOrDefault(item => item.Id == displayedDiagnosisIds[index]);
            var link = diagnosis?.Uncertain == false ? diagnosis.Advice?.Sources?.FirstOrDefault(source => ArDiagnosisLinks.IsWebUrl(source?.Url)) : null;
            if (link == null) { SetHud("Kết quả này chưa có nguồn tham khảo."); return; }
            Application.OpenURL(link.Url);
        }

        void CloseDiagnosis(int index)
        {
            nextPanelLayout = 0;
            scrollToDiagnosis[index] = false;
            diagnosisScrolls[index].SetActive(false); anchorStatus[index].gameObject.SetActive(!screenPanels);
            confidenceTracks[index].SetActive(false);
            doneButtons[index].gameObject.SetActive(false); sourceButtons[index].gameObject.SetActive(false);
        }

        bool CanConfirmMockPump(PlantSummary plant) =>
            app && app.Config && app.Config.useMock && app.Api is MockGardenApi && Connected(store) &&
            plant?.DeviceOnline == true && PumpBinding.From(plant) != null && TimeFmt.ReadingIsFresh(plant.Latest, DateTimeOffset.UtcNow) &&
            store.CanStartPump(plant.Id);

        void ConfirmPump(int index)
        {
            var plant = store?.Plant(LocalPlantId(index));
            var binding = PumpBinding.From(plant);
            if (!tracked[index] || !CanConfirmMockPump(plant))
            {
                SetHud("Tưới thử chỉ khả dụng ở chế độ Dữ liệu mẫu khi đã hết thời gian nghỉ.");
                return;
            }
            pumpPlantId = plant.Id;
            pumpConfirmation = binding;
            pumpDialog.transform.SetParent(anchors[index].transform, false);
            var dialogRect = (RectTransform)pumpDialog.transform;
            dialogRect.anchorMin = Vector2.zero; dialogRect.anchorMax = Vector2.one; dialogRect.offsetMin = dialogRect.offsetMax = Vector2.zero;
            pumpDialog.transform.GetChild(0).localScale = Vector3.one * 0.8f;
            if (screenPanels) PositionScreenPumpDialog();
            UpdatePumpDialogText();
            pumpDialog.SetActive(true);
            if (screenPanels) UpdateScreenPanels();
        }

        void ClosePumpConfirmation()
        {
            if (pumpDialog) pumpDialog.SetActive(false);
            pumpPlantId = null; pumpConfirmation = null;
        }

        void UpdatePumpDialogText()
        {
            if (!dialogText || !durationSlider || string.IsNullOrEmpty(pumpPlantId)) return;
            int duration = Mathf.Clamp(Mathf.RoundToInt(durationSlider.value), 1, 30);
            var name = store?.Plant(pumpPlantId)?.Name ?? "chậu đã chọn";
            dialogText.richText = false;
            dialogText.text = screenPanels ? name + "\n" + duration + " giây" :
                "Tưới thử cho " + name + " trong " + duration + " giây? Sau đó bơm nghỉ 60 giây. Không có bơm thật được điều khiển.";
        }

        async void SendMockPump()
        {
            if (!pumpDialog || !pumpDialog.activeSelf) return;
            var id = pumpPlantId; var binding = pumpConfirmation; var source = store;
            ClosePumpConfirmation();
            if (!app || !app.Config.useMock || !(app.Api is MockGardenApi) || app.Store != source) { SetHud("Chỉ chế độ Dữ liệu mẫu được phép tưới thử."); return; }
            if (!source.MatchesPumpBinding(id, binding)) { SetHud("Cảm biến của cây đã đổi. Hãy mở lại xác nhận tưới."); return; }
            var duration = Mathf.Clamp(Mathf.RoundToInt(durationSlider.value), 1, 30);
            if (!CanConfirmMockPump(source.Plant(id))) { SetHud("Chưa thể tưới. Kiểm tra số đo, kết nối và trạng thái bơm."); return; }
            SetHud("Đang gửi lệnh tưới thử…");
            try
            {
                var result = await app.Pump(id, "on", duration, app.Token, binding);
                if (!this || store != source || !source.MatchesPumpBinding(id, binding)) return;
                SetHud(result.Ok ? "Đã gửi lệnh tưới thử · " + source.Plant(id).Name : "Chưa tưới được. Kiểm tra kết nối và trạng thái bơm.");
                RefreshAll();
            }
            catch (OperationCanceledException) { }
        }

        async void StopPump(int index)
        {
            var source = store;
            var plant = source?.Plant(LocalPlantId(index));
            var binding = PumpBinding.From(plant);
            if (!app || app.Store != source || binding == null || !NeedsStop(index) || source.PumpPending(plant.Id, "off")) return;
            SetHud("Đang gửi lệnh dừng · " + plant.Name);
            try
            {
                var request = app.Pump(plant.Id, "off", 0, app.Token);
                RefreshAll();
                var result = await request;
                if (!this || store != source || !source.MatchesPumpBinding(plant.Id, binding)) return;
                if (!result.Ok)
                {
                    string advice = result.Error?.Code == "DEVICE_OFFLINE" ? "Thiết bị đang ngoại tuyến."
                        : !Connected(source) ? "Máy chủ đang ngoại tuyến."
                        : "Kiểm tra kết nối rồi bấm Dừng bơm lại.";
                    SetHud("Chưa dừng được · " + plant.Name + "\n" + advice);
                }
                else
                {
                    var command = source.LastCommand(plant.Id);
                    ShowStopOutcome(source.Plant(plant.Id), command?.CommandId == result.Value.CommandId ? command.Status : "sent");
                }
                RefreshAll();
            }
            catch (OperationCanceledException) { }
        }

        void ShowStopOutcome(PlantSummary plant, string status)
        {
            if (plant == null) return;
            string message = status switch
            {
                "done" => "Đã xác nhận lệnh dừng",
                "rejected" => "Lệnh dừng bị từ chối",
                "timeout" => "Chưa xác nhận bơm đã tắt",
                _ => "Đã gửi lệnh dừng · đang chờ xác nhận"
            };
            SetHud(message + " · " + plant.Name);
        }

        void OpenDetails(int index)
        {
            var plant = store?.Plant(LocalPlantId(index));
            if (plant == null) { SetHud("Chậu chưa được đăng ký."); return; }
            InvalidateCapture();
            NavigationState.SelectedPlantId = plant.Id;
            openDetails?.Invoke(plant.Id);
        }

        bool hudTrackingHint = true;
        string rosterHint;
        bool showingSavedRoster;

        void RefreshRosterHint()
        {
            if (store == null) return;
            bool hasPlants = store.Plants.Any();
            string hint = hasPlants ? null : store.Roster switch
            {
                RosterStatus.Synchronized => "Vườn chưa có cây. Về Vườn và chạm Thêm cây để nhận marker.",
                RosterStatus.Pending => "Đang tải danh sách cây…",
                _ => "Chưa tải được danh sách cây. Về Vườn để kiểm tra kết nối trong Cài đặt."
            };
            bool savedRoster = hasPlants && store.Roster == RosterStatus.Stale;
            if (rosterHint == hint && showingSavedRoster == savedRoster) return;
            rosterHint = hint;
            showingSavedRoster = savedRoster;
            if (hudTrackingHint || rosterHint != null) SetTrackingHint(IdleMarkerHint);
        }

        string RosterAwareTrackingHint(string message) =>
            rosterHint ?? (showingSavedRoster ? message + "\nDanh sách cây đã lưu." : message);

        void SetTrackingHint(string message)
        {
            if (cameraProblem != null) return;
            SetHud(RosterAwareTrackingHint(message));
            hudTrackingHint = true;
        }

        void SetHud(string message)
        {
            if (!hudStatus) return;
            hudTrackingHint = false;
            hudStatus.text = cameraProblem ?? message;
            if (!screenPanels) LayoutCameraStatus();
        }

        void HandleCameraOpened(bool opened, bool permissionGranted)
        {
            if (destroying) return;
            if (!opened)
            {
                ShowCameraProblem(permissionGranted
                    ? "Không mở được camera. Về Vườn rồi mở lại AR."
                    : "Chưa cấp quyền Camera. Bật quyền trong Cài đặt rồi mở lại AR.");
                return;
            }
            cameraProblem = null;
            SetTrackingHint(IdleMarkerHint);
        }

        void ShowCameraProblem(string message)
        {
            cameraProblem = message;
            InvalidateCapture();
            CloseFocus();
            ClosePumpConfirmation();
            SetHud(message);
            RefreshAll();
        }

        void LayoutCameraStatus()
        {
            cameraStatusWidth = cameraStatusCard.rect.width;
            const float padding = 36;
            float width = Mathf.Max(1, cameraStatusWidth - 2 * padding);
            float textHeight = Mathf.Ceil(hudStatus.GetPreferredValues(hudStatus.text, width, Mathf.Infinity).y);
            float height = Mathf.Max(144, textHeight + 2 * padding);
            cameraStatusCard.sizeDelta = new Vector2(cameraStatusCard.sizeDelta.x, height);
            PanelRect(hudStatus.rectTransform, padding, padding, width, height - 2 * padding);
        }

        void ShowUnavailableCamera()
        {
            var backdrop = BoardBox(hud.transform, "Unavailable camera backdrop", Palette.Paper);
            GardenAppView.Stretch(backdrop);
            backdrop.SetAsFirstSibling();
            backdrop.GetComponent<SurfaceGraphic>().SetFinish(SurfaceFinish.Atmosphere, 0);
            SetHud("Camera AR chưa khả dụng trên thiết bị này. Bạn vẫn có thể xem cây trong Vườn.");

            PlaceAtBottom((RectTransform)lensBackButton.transform, 24, 144, 48);
            var label = lensBackButton.GetComponentInChildren<TMP_Text>(true);
            label.gameObject.SetActive(true);
            ModernButton(lensBackButton);
            ((SurfaceGraphic)lensBackButton.targetGraphic).SetFinish(SurfaceFinish.LiquidGlass, 50);
            GardenAppView.Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(104, 12);
            label.rectTransform.offsetMax = new Vector2(-56, -12);
            label.alignment = TextAlignmentOptions.Center;
            label.overflowMode = TextOverflowModes.Truncate;
            lensBackIcon.rectTransform.anchorMin = lensBackIcon.rectTransform.anchorMax = new Vector2(0, .5f);
            lensBackIcon.rectTransform.anchoredPosition = new Vector2(74, 0);
        }

        void ShowFatal(string message)
        {
            if (!hud) BuildHud();
            SetHud(message);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused)
            {
                if (CaptureOpen || captureLifetime != null) InvalidateCapture();
            }
            else SetTrackingHint(IdleMarkerHint);
        }

        void OnDisable()
        {
            if (CaptureOpen || captureLifetime != null) InvalidateCapture();
        }

        void DisconnectStore()
        {
            if (store != null)
            {
                store.OnPlantUpdated -= OnPlantChanged;
                store.OnDeviceStatus -= OnPlantChanged;
                store.OnConnectionChanged -= RefreshAll;
                store.OnDiagnosis -= OnDiagnosisChanged;
                store.OnPumpEvent -= OnPumpChanged;
            }
        }

        void OnDestroy()
        {
            destroying = true;
            ++captureAttempt;
            DisposePhotoReview();
            CancelFruitInference();
            DisposeFruitPending();
            DisposeFocusView();
            DisconnectStore();
            if (app) app.ServicesChanged -= RebindStore;
            sceneLifetime?.Cancel(); sceneLifetime?.Dispose(); sceneLifetime = null;
            CancelDiagnosis();
            frameWait?.TrySetCanceled(); frameWait = null;
            if (tracker) tracker.TargetLoad -= MarkerLoaded;
            DisposeMarkers();
            foreach (var root in slotRoots) if (root) Destroy(root.gameObject);
            if (captureBuffer) Destroy(captureBuffer);
            captureBuffer = null;
            if (capturedScreen) { capturedScreen.Release(); Destroy(capturedScreen); }
            if (captureResize) { captureResize.Release(); Destroy(captureResize); }
            if (session) session.StopSession(false);
        }
    }

    public static class ArMarkerSpace
    {
        public static Transform CreateMetricRoot(Transform target, float markerMeters)
        {
            if (!target || markerMeters <= 0 || float.IsNaN(markerMeters) || float.IsInfinity(markerMeters))
                throw new ArgumentOutOfRangeException(nameof(markerMeters));
            // ImageTargetController.UpdateScale normalizes the image to width 1
            // and applies its physical width to the target Transform. Cancel that
            // inherited scale so child dimensions and offsets remain in meters.
            var root = new GameObject("Metric content").transform;
            root.SetParent(target, false);
            root.localScale = Vector3.one / markerMeters;
            return root;
        }
    }

    public static class ArCaptureCrop
    {
        public static bool TryFitSquare(Rect guidance, int edge, int screenWidth, int screenHeight, out Rect crop)
        {
            crop = default;
            if (edge <= 0 || screenWidth < edge || screenHeight < edge || guidance.width <= 0 || guidance.height <= 0) return false;
            var centerX = Mathf.Clamp(guidance.center.x, edge * 0.5f, screenWidth - edge * 0.5f);
            var centerY = Mathf.Clamp(guidance.center.y, edge * 0.5f, screenHeight - edge * 0.5f);
            crop = new Rect(centerX - edge * 0.5f, centerY - edge * 0.5f, edge, edge);
            return true;
        }

        public static bool TryClamp(Rect requested, int screenWidth, int screenHeight, out Rect crop)
        {
            crop = default;
            if (screenWidth <= 0 || screenHeight <= 0 || requested.width <= 0 || requested.height <= 0) return false;
            var left = Mathf.Clamp(requested.xMin, 0, screenWidth);
            var bottom = Mathf.Clamp(requested.yMin, 0, screenHeight);
            var right = Mathf.Clamp(requested.xMax, 0, screenWidth);
            var top = Mathf.Clamp(requested.yMax, 0, screenHeight);
            if (right <= left || top <= bottom) return false;
            crop = Rect.MinMaxRect(left, bottom, right, top);
            return true;
        }
    }
}
