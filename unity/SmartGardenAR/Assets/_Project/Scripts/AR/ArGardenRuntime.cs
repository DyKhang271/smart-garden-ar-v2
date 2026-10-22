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
    public sealed class ArGardenRuntime : MonoBehaviour
    {
        const int CaptureEdge = 512;
        const float MarkerMeters = 0.08f;
        readonly ImageTargetController[] targets = new ImageTargetController[2];
        readonly GameObject[] anchors = new GameObject[2];
        readonly ArAnchorStabilizer[] stabilizers = new ArAnchorStabilizer[2];
        readonly ArTwinDragHandle[] twinDragHandles = new ArTwinDragHandle[2];
        readonly CanvasGroup[] anchorGroups = new CanvasGroup[2];
        readonly TMP_Text[] anchorText = new TMP_Text[2];
        readonly TMP_Text[] anchorStatus = new TMP_Text[2];
        readonly Button[] pumpButtons = new Button[2];
        readonly Button[] stopButtons = new Button[2];
        readonly Button[] captureButtons = new Button[2];
        readonly Button[] sourceButtons = new Button[2];
        readonly TMP_Text[] diagnosisBodies = new TMP_Text[2];
        readonly ArDiagnosisLinks[] diagnosisLinks = new ArDiagnosisLinks[2];
        readonly UnityEngine.UI.Image[] confidenceBars = new UnityEngine.UI.Image[2];
        readonly GameObject[] confidenceTracks = new GameObject[2];
        readonly GameObject[] diagnosisScrolls = new GameObject[2];
        readonly Button[] doneButtons = new Button[2];
        readonly GameObject[] twins = new GameObject[2];
        readonly bool[] tracked = new bool[2];
        readonly bool[] everTracked = new bool[2];
        readonly string[] displayedDiagnosisIds = new string[2];
        readonly Action[] foundHandlers = new Action[2];
        readonly Action[] lostHandlers = new Action[2];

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
        TMP_Text dialogText;
        GameObject pumpDialog;
        Slider durationSlider;
        Texture2D captureBuffer;
        Texture2D captureSource;
        RenderTexture captureResize;
        RawImage capturePreview;
        string selectedPlantId;
        string pumpPlantId;
        int selectedTarget = -1;
        bool capturing;
        CancellationTokenSource captureLifetime;
        CancellationTokenSource sceneLifetime;
        readonly bool[] detailLoading = new bool[2];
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
                SetHud("Chưa thể mở camera AR trên thiết bị này. Hãy quay lại khu vườn.");
                return;
            }
            BuildSessionAndTargets();
            app.ServicesChanged += RebindStore;
            RebindStore();
            SetHud("Hướng camera vào marker pot-01 hoặc pot-02.");
        }

        void RebindStore()
        {
            DisconnectStore();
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
            // FirstTarget can rebase the world when either marker is lost. A
            // fixed camera center keeps both filtered presentation poses coherent.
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
                if (state == ARSession.SessionState.Broken) SetHud("Camera AR bị gián đoạn. Hãy quay lại khu vườn rồi thử mở lại.");
            };
            tracker = sessionObject.GetComponentInChildren<ImageTrackerFrameFilter>(true);
            if (!tracker) throw new InvalidOperationException("EasyAR image tracker is missing.");
            tracker.SimultaneousNum = 2;

            var source = sessionObject.GetComponentInChildren<CameraDeviceFrameSource>(true);
            if (source)
            {
                source.CameraCandidate = arCamera;
                source.DesiredSize = new Vector2Int(1920, 1080);
                source.DeviceOpened += (opened, permission, message) =>
                {
                    if (!opened) { SetHud("Không mở được camera. Hãy kiểm tra quyền camera rồi quay lại."); return; }
                    var sizes = source.SupportedSize;
                    if (sizes.Count > 0) source.Size = sizes.OrderByDescending(size => (long)size.x * size.y).First();
                    Debug.Log("AR_CAMERA_SELECTED: " + source.Size.x + "x" + source.Size.y + "; display-oriented capture=512x512 JPEG85");
                };
            }
            ARSessionFactory.CreateOrigin();

            var definitions = new[] { "pot-01", "pot-02" };
            var twinPrefab = Resources.Load<GameObject>("Twins/PlantTwin_LOD");
            for (int i = 0; i < definitions.Length; i++)
            {
                var marker = Resources.Load<Texture2D>("Markers/" + definitions[i]);
                if (!marker)
                {
                    SetHud("Thiếu ảnh marker " + definitions[i] + ". Hãy đồng bộ asset marker trong Unity.");
                    continue;
                }
                var targetObject = new GameObject("Marker " + definitions[i]);
                targets[i] = targetObject.AddComponent<ImageTargetController>();
                targets[i].ActiveController.OverrideStrategy = ActiveController.Strategy.ActiveAfterFirstTracked;
                targets[i].Source = new ImageTargetController.Texture2DSourceData
                {
                    Texture = marker,
                    Name = definitions[i],
                    Scale = MarkerMeters
                };
                targets[i].Tracker = tracker;
                var captured = i;
                targets[i].TargetDataLoad += loaded =>
                {
                    Debug.Log("AR_TARGET_LOAD: " + definitions[captured] + "; loaded=" + loaded);
                    if (!loaded) SetHud("Không tải được marker " + definitions[captured] + ".");
                };
                foundHandlers[i] = () => OnTracking(captured, true);
                lostHandlers[i] = () => OnTracking(captured, false);
                targets[i].TargetFound += foundHandlers[i];
                targets[i].TargetLost += lostHandlers[i];
                var metricRoot = ArMarkerSpace.CreateMetricRoot(targets[i].transform, MarkerMeters);
                stabilizers[i] = metricRoot.gameObject.AddComponent<ArAnchorStabilizer>();
                stabilizers[i].Bind(targets[i].transform, arCamera.transform);
                BuildAnchor(i, definitions[i], metricRoot);
                if (twinPrefab)
                {
                    twins[i] = Instantiate(twinPrefab, metricRoot, false);
                    twins[i].name = "Tomato LOD " + definitions[i];
                    ArTwinPresentation.Configure(twins[i]);
                    BuildTwinControl(i);
                    ArTwinPresentation.Place(twins[i].transform, anchors[i].transform, Quaternion.identity, twinDragHandles[i].CenterInMeters);
                }
            }
        }

        void BuildAnchor(int index, string markerId, Transform metricRoot)
        {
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
            rect.sizeDelta = new Vector2(800, 920);
            root.transform.localScale = Vector3.one * 0.000225f;
            root.AddComponent<GraphicRaycaster>();
            anchorGroups[index] = root.AddComponent<CanvasGroup>();
            AddPanel(root.transform, 800, 920, new Color(0.97f, 0.98f, 0.94f, 0.94f));
            anchorText[index] = AddText(root.transform, "Chậu chưa đăng ký: " + markerId, 32, 28, 36, 744, 54, true);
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
            stopButtons[index] = AddButton(root.transform, "Dừng", new Vector2(282, 645), new Vector2(235, 84), () => StopMockPump(index));
            sourceButtons[index] = AddButton(root.transform, "Nguồn", new Vector2(536, 645), new Vector2(235, 84), () => OpenDiagnosisSource(index));
            doneButtons[index] = AddButton(root.transform, "Xong", new Vector2(28, 645), new Vector2(235, 84), () => CloseDiagnosis(index));
            doneButtons[index].gameObject.SetActive(false); sourceButtons[index].gameObject.SetActive(false);
            root.SetActive(false);
        }

        void BuildTwinControl(int index)
        {
            const float unitsPerMeter = 1f / .000225f;
            var handle = new GameObject("Rotate tree", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(ArTwinDragHandle));
            handle.transform.SetParent(anchors[index].transform, false);
            var rect = handle.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(-.19f, -.01f) * unitsPerMeter;
            rect.sizeDelta = new Vector2(.19f, .19f) * unitsPerMeter;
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
            var statusBackground = new GameObject("Camera status background", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            statusBackground.transform.SetParent(canvasObject.transform, false);
            var backgroundRect = (RectTransform)statusBackground.transform;
            backgroundRect.anchorMin = backgroundRect.anchorMax = backgroundRect.pivot = new Vector2(0, 1);
            backgroundRect.anchoredPosition = new Vector2(24, -48); backgroundRect.sizeDelta = new Vector2(1032, 142);
            statusBackground.GetComponent<UnityEngine.UI.Image>().color = new Color(0.07f, 0.12f, 0.08f, 0.9f);
            statusBackground.GetComponent<UnityEngine.UI.Image>().raycastTarget = false;
            var top = AddText(canvasObject.transform, "Hướng camera vào marker pot-01 hoặc pot-02", 28, 40, 70, 1000, 90, true);
            top.color = Color.white;
            top.alignment = TextAlignmentOptions.Center;
            hudStatus = top;
            var safeControls = new GameObject("AR safe controls", typeof(RectTransform));
            safeControls.transform.SetParent(canvasObject.transform, false);
            safeControls.AddComponent<SafeArea>();
            var backButton = AddButton(safeControls.transform, "Về khu vườn", Vector2.zero, new Vector2(1000, 95), () => back?.Invoke());
            PlaceAtBottom((RectTransform)backButton.transform, 24, 95, 40);

            var frameObject = new GameObject("Leaf framing guide", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            frameObject.transform.SetParent(canvasObject.transform, false);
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
            var captureLabel = AddText(captureControls.transform, "Đưa một lá vào khung, giữ yên", 26, 80, 1320, 920, 72, true);
            captureLabel.color = Color.white;
            captureLabel.alignment = TextAlignmentOptions.Center;
            PlaceAtBottom((RectTransform)captureLabel.transform, 260, 72, 80);
            var captureButton = AddButton(captureControls.transform, "Chụp ảnh lá", Vector2.zero, new Vector2(920, 100), TakeCapture);
            PlaceAtBottom((RectTransform)captureButton.transform, 143, 100, 80);
            captureControls.SetActive(false);
            frameObject.SetActive(false);
            var previewObject = new GameObject("Last leaf capture", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            previewObject.transform.SetParent(canvasObject.transform, false);
            var previewRect = (RectTransform)previewObject.transform;
            previewRect.anchorMin = previewRect.anchorMax = previewRect.pivot = new Vector2(1, 1);
            previewRect.anchoredPosition = new Vector2(-32, -180); previewRect.sizeDelta = new Vector2(180, 180);
            capturePreview = previewObject.GetComponent<RawImage>(); capturePreview.raycastTarget = false;
            previewObject.SetActive(false);
            BuildPumpDialog(canvasObject.transform);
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
            var sliderRect = sliderObject.GetComponent<RectTransform>(); sliderRect.anchorMin = sliderRect.anchorMax = new Vector2(0.5f, 0.5f); sliderRect.anchoredPosition = new Vector2(0, -35); sliderRect.sizeDelta = new Vector2(820, 80);
            var trackObject = new GameObject("Track", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image));
            trackObject.transform.SetParent(sliderObject.transform, false);
            var trackRect = trackObject.GetComponent<RectTransform>(); trackRect.anchorMin = new Vector2(0, 0.5f); trackRect.anchorMax = new Vector2(1, 0.5f); trackRect.sizeDelta = new Vector2(0, 12);
            trackObject.GetComponent<UnityEngine.UI.Image>().color = new Color(0.72f, 0.78f, 0.7f);
            var fillArea = new GameObject("Fill Area", typeof(RectTransform)); fillArea.transform.SetParent(sliderObject.transform, false);
            var fillAreaRect = fillArea.GetComponent<RectTransform>(); fillAreaRect.anchorMin = Vector2.zero; fillAreaRect.anchorMax = Vector2.one; fillAreaRect.offsetMin = new Vector2(12, 0); fillAreaRect.offsetMax = new Vector2(-12, 0);
            var fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image)); fill.transform.SetParent(fillArea.transform, false);
            var fillRect = fill.GetComponent<RectTransform>(); fillRect.anchorMin = new Vector2(0, 0.5f); fillRect.anchorMax = new Vector2(0, 0.5f); fillRect.sizeDelta = new Vector2(24, 12);
            fill.GetComponent<UnityEngine.UI.Image>().color = new Color(0.19f, 0.39f, 0.27f);
            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform)); handleArea.transform.SetParent(sliderObject.transform, false);
            var handleAreaRect = handleArea.GetComponent<RectTransform>(); handleAreaRect.anchorMin = Vector2.zero; handleAreaRect.anchorMax = Vector2.one; handleAreaRect.offsetMin = new Vector2(12, 0); handleAreaRect.offsetMax = new Vector2(-12, 0);
            var handle = new GameObject("Handle", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.Image)); handle.transform.SetParent(handleArea.transform, false);
            var handleRect = handle.GetComponent<RectTransform>(); handleRect.sizeDelta = new Vector2(42, 42);
            var handleImage = handle.GetComponent<UnityEngine.UI.Image>(); handleImage.color = new Color(0.19f, 0.39f, 0.27f);
            durationSlider.fillRect = fillRect; durationSlider.handleRect = handleRect; durationSlider.targetGraphic = handleImage;
            AddText(card.transform, "Thời lượng 1–30 giây · nghỉ 60 giây", 24, 50, 255, 860, 60, false);
            AddButton(card.transform, "Hủy", new Vector2(50, 470), new Vector2(400, 100), () => pumpDialog.SetActive(false));
            AddButton(card.transform, "Tưới thử", new Vector2(510, 470), new Vector2(400, 100), SendMockPump);
            pumpDialog.SetActive(false);
        }

        TMP_Text AddText(Transform parent, string value, int size, float x, float y, float width, float height, bool bold)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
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
            var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = new Vector2(0, 1); rect.pivot = new Vector2(0, 1);
            rect.anchoredPosition = new Vector2(topLeft.x, -topLeft.y); rect.sizeDelta = size;
            var image = go.GetComponent<UnityEngine.UI.Image>(); image.color = new Color(0.19f, 0.39f, 0.27f, 0.96f);
            var button = go.GetComponent<Button>(); button.targetGraphic = image; button.onClick.AddListener(() => action?.Invoke());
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
            Debug.Log("AR_TRACKING: pot-0" + (index + 1) + "; found=" + found);
            tracked[index] = found;
            if (stabilizers[index]) stabilizers[index].SetTracked(found);
            everTracked[index] |= found;
            if (!anchors[index]) return;
            anchors[index].SetActive(!capturing);
            anchorGroups[index].alpha = found ? 1f : 0.4f;
            anchorGroups[index].interactable = anchorGroups[index].blocksRaycasts = found;
            if (twins[index]) twins[index].SetActive(found && !capturing);
            if (!found && pumpDialog && pumpDialog.transform.parent == anchors[index].transform) pumpDialog.SetActive(false);
            var markerId = "pot-0" + (index + 1);
            var plant = store?.ByMarker(markerId);
            anchorStatus[index].text = found ? (plant == null ? "Chậu chưa đăng ký: " + markerId : "Đang tải trạng thái…") : "Đang tìm chậu…";
            bool showTrackingStatus = !capturing && !(captureControls && captureControls.activeSelf);
            if (!found) { if (showTrackingStatus) SetHud("Mất marker " + markerId + ". Hướng camera lại vào chậu."); }
            else
            {
                if (showTrackingStatus) SetHud(plant == null ? "Marker " + markerId + " chưa được ghép với cây." : "Đã nhận chậu " + plant.Name + ".");
                if (plant != null && !detailLoading[index]) _ = LoadMarkerDetail(index, plant.Id);
            }
            RefreshPlant(index);
        }

        async Task LoadMarkerDetail(int index, string id)
        {
            detailLoading[index] = true;
            try { await app.LoadDetail(id, sceneLifetime.Token); }
            catch (OperationCanceledException) { }
            catch (Exception exception) { if (this) SetHud("Chưa tải đủ lịch sử và cảnh báo. Hãy thử lại khi có kết nối."); Debug.LogWarning("AR details failed: " + exception.GetType().Name); }
            finally { detailLoading[index] = false; }
        }

        void Update()
        {
            if (Time.unscaledTime >= nextRefresh) { nextRefresh = Time.unscaledTime + 1; RefreshAll(); }
            if (arCamera)
            {
                for (int i = 0; i < anchors.Length; i++)
                    if (anchors[i] && anchors[i].activeSelf)
                    {
                        float viewScale = ArTwinPresentation.ViewScale(arCamera, anchors[i].transform.parent.position);
                        // Balance the two columns around the marker and fit the
                        // portrait view. Marker dimensions/tracking stay in meters.
                        anchors[i].transform.position = anchors[i].transform.parent.position +
                            arCamera.transform.right * (.07f * viewScale) + arCamera.transform.up * (.12f * viewScale) + arCamera.transform.forward * .003f;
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
        void OnPumpChanged(CommandStatus command) => RefreshAll();
        void OnDiagnosisChanged(string id) => RefreshAll();
        void RefreshAll() { for (int i = 0; i < targets.Length; i++) RefreshPlant(i); }

        void RefreshPlant(int index)
        {
            if (index < 0 || index >= targets.Length || !targets[index] || !anchorStatus[index]) return;
            var marker = "pot-0" + (index + 1);
            var plant = store?.ByMarker(marker);
            if (plant == null)
            {
                anchorText[index].text = "Chậu chưa đăng ký: " + marker;
                if (tracked[index]) anchorStatus[index].text = "Chưa có cây gắn với marker này.";
                pumpButtons[index].interactable = false; captureButtons[index].interactable = false;
                stopButtons[index].interactable = false; sourceButtons[index].interactable = false;
                if (twins[index]) twins[index].SetActive(false);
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
            var openAlert = store.Alerts(plant.Id).FirstOrDefault(alert => !alert.ResolvedAt.HasValue);
            anchorStatus[index].text = (tracked[index] ? "Đã nhận marker" : "Đang tìm chậu…") +
                (connected ? plant.DeviceOnline ? " · Đã kết nối" : " · Cảm biến ngoại tuyến; số liệu cũ" : " · Mất kết nối máy chủ") + "\n" +
                "Đất " + Metric(last?.Soil, "%") + "   Nhiệt " + Metric(last?.Temperature, "°C") + "\n" +
                "Ẩm không khí " + Metric(last?.Humidity, "%") + "   Ánh sáng " + Metric(last?.Light, " lux") + "\n" +
                "Sức khỏe " + (plant.Health?.Value.HasValue == true ? (plant.Health.Value.Value * 100f).ToString("0") + "% · " + HealthBadge.Label(plant.Health.State) : "chưa rõ") +
                "\n" + (store.PumpUncertain(plant.Id) ? "Chưa xác nhận bơm đã tắt. Có thể bấm Dừng; không tự gửi lại." : pump ? "Đang tưới · còn " + secondsLeft + " giây" : retryAfter > 0 ? "Bơm nghỉ · " + retryAfter + " giây" : diagLine) + commandState +
                (last == null ? "" : "\nCập nhật " + TimeFmt.Vietnam(last.Time)) +
                (openAlert == null ? "" : "\nCảnh báo: " + openAlert.Message);
            bool mockOnly = app && app.Config && app.Config.useMock && app.Api is MockGardenApi;
            pumpButtons[index].interactable = tracked[index] && plantOnline && mockOnly && !pump && store.CanStartPump(plant.Id);
            stopButtons[index].interactable = plantOnline && mockOnly && (pump || store.Busy(plant.Id) || store.PumpUncertain(plant.Id)) && !store.PumpPending(plant.Id, "off");
            // Diagnosis needs the backend connection, not an online sensor/pump.
            captureButtons[index].interactable = tracked[index] && connected && !capturing;
            var twinController = twins[index] ? twins[index].GetComponent<PlantTwinController>() : null;
            if (twinController && twinController.PlantId != plant.Id) twinController.Bind(store, plant.Id);
            if (twins[index] && !capturing) twins[index].SetActive(tracked[index]);
        }

        static string Metric(float? value, string unit) => value.HasValue ? value.Value.ToString("0.#") + unit : "—";

        void BeginCapture(int index)
        {
            if (capturing || !tracked[index] || !targets[index]) return;
            var plant = store.ByMarker("pot-0" + (index + 1));
            if (plant == null) { SetHud("Chậu này chưa đăng ký."); return; }
            selectedTarget = index;
            selectedPlantId = plant.Id;
            captureFrame.gameObject.SetActive(true);
            captureControls.SetActive(true);
            SetHud("Đưa một lá vào khung, giữ yên.");
        }

        async void TakeCapture()
        {
            if (capturing || string.IsNullOrEmpty(selectedPlantId) || selectedTarget < 0) return;
            capturing = true;
            RefreshAll();
            SetHud("Đang chụp ảnh lá…");
            var frameCorners = new Vector3[4];
            captureFrame.GetWorldCorners(frameCorners);
            var bottomLeft = RectTransformUtility.WorldToScreenPoint(null, frameCorners[0]);
            var topRight = RectTransformUtility.WorldToScreenPoint(null, frameCorners[2]);
            var cropRect = new Rect(bottomLeft.x, bottomLeft.y, topRight.x - bottomLeft.x, topRight.y - bottomLeft.y);
            foreach (var anchor in anchors) if (anchor) anchor.SetActive(false);
            foreach (var twin in twins) if (twin) twin.SetActive(false);
            captureControls.SetActive(false);
            captureFrame.gameObject.SetActive(false);
            hud.gameObject.SetActive(false);
            byte[] jpg = null;
            try
            {
                CaptureSizeGuard();
                await Task.Yield();
                await EndOfFrame();
                frameWait = null;
                if (!this) return;
                if (!captureBuffer) captureBuffer = new Texture2D(CaptureEdge, CaptureEdge, TextureFormat.RGB24, false, false);
                var sourceEdge = Mathf.Min(Mathf.RoundToInt(Mathf.Min(cropRect.width, cropRect.height)), Screen.width, Screen.height);
                if (!ArCaptureCrop.TryFitSquare(cropRect, sourceEdge, Screen.width, Screen.height, out cropRect))
                    throw new InvalidOperationException("Capture frame is outside the screen.");
                if (!captureSource) captureSource = new Texture2D(sourceEdge, sourceEdge, TextureFormat.RGB24, false, false);
                else if (captureSource.width != sourceEdge) captureSource.Reinitialize(sourceEdge, sourceEdge);
                captureSource.ReadPixels(cropRect, 0, 0, false); captureSource.Apply(false, false);
                if (!captureResize) { captureResize = new RenderTexture(CaptureEdge, CaptureEdge, 0, RenderTextureFormat.ARGB32); captureResize.Create(); }
                var previous = RenderTexture.active;
                try
                {
                    Graphics.Blit(captureSource, captureResize);
                    RenderTexture.active = captureResize;
                    captureBuffer.ReadPixels(new Rect(0, 0, CaptureEdge, CaptureEdge), 0, 0, false);
                }
                finally { RenderTexture.active = previous; }
                captureBuffer.Apply(false, false);
                jpg = captureBuffer.EncodeToJPG(85);
                if (Debug.isDebugBuild)
                {
                    var debug = Path.Combine(Application.persistentDataPath, "debug");
                    Directory.CreateDirectory(debug);
                    File.WriteAllBytes(Path.Combine(debug, "last.jpg"), jpg);
                    capturePreview.texture = captureBuffer; capturePreview.gameObject.SetActive(true);
                }
            }
            catch (Exception exception)
            {
                SetHud("Không chụp được ảnh. Hãy thử lại khi camera đã ổn định.");
                Debug.LogWarning("AR capture failed: " + exception.GetType().Name);
            }
            finally
            {
                if (this)
                {
                    hud.gameObject.SetActive(true);
                    for (int i = 0; i < anchors.Length; i++)
                    {
                        if (anchors[i]) anchors[i].SetActive(everTracked[i]);
                        if (twins[i]) twins[i].SetActive(tracked[i]);
                    }
                    captureControls.SetActive(true);
                    captureFrame.gameObject.SetActive(true);
                }
            }
            if (!this) return;
            if (jpg == null) { capturing = false; RefreshAll(); return; }
            await Diagnose(jpg);
            if (!this) return;
            capturing = false;
            captureControls.SetActive(false);
            captureFrame.gameObject.SetActive(false);
            RefreshAll();
        }

        // Coroutine-based end-of-frame wait wrapped for the async capture flow.
        Task EndOfFrame()
        {
            var completion = new TaskCompletionSource<bool>();
            frameWait = completion;
            StartCoroutine(EndOfFrameRoutine(completion));
            return completion.Task;
        }

        static IEnumerator EndOfFrameRoutine(TaskCompletionSource<bool> completion)
        {
            yield return new WaitForEndOfFrame();
            completion.TrySetResult(true);
        }

        static void CaptureSizeGuard() { if (Screen.width < CaptureEdge || Screen.height < CaptureEdge) throw new InvalidOperationException("Screen is smaller than capture size."); }

        async Task Diagnose(byte[] jpg)
        {
            var plantId = selectedPlantId;
            var targetIndex = selectedTarget;
            if (app == null || store == null || string.IsNullOrEmpty(plantId)) return;
            captureLifetime?.Cancel(); captureLifetime?.Dispose();
            var requestLifetime = CancellationTokenSource.CreateLinkedTokenSource(app.Token);
            captureLifetime = requestLifetime;
            requestLifetime.CancelAfter(TimeSpan.FromSeconds(60));
            var token = requestLifetime.Token;
            SetHud("Đang phân tích ảnh lá…");
            if (selectedTarget >= 0) diagnosisBodies[selectedTarget].text = "Đang phân tích…";
            try
            {
                var result = await app.Api.Diagnose(plantId, jpg, token);
                token.ThrowIfCancellationRequested();
                if (!result.Ok || result.Value == null)
                {
                    SetHud(result.Error?.Code == "MODEL_UNAVAILABLE" ? "Dịch vụ chẩn đoán đang tạm thời không khả dụng." : "Không gửi được ảnh. Kiểm tra kết nối rồi thử lại.");
                    if (selectedTarget >= 0) diagnosisBodies[selectedTarget].text = "Chưa có kết quả. Hãy thử lại khi có kết nối.";
                    return;
                }
                result.Value.PlantId = plantId;
                store.Apply(new DiagnosisEvent { PlantId = plantId, Diagnosis = result.Value });
                ShowDiagnosis(targetIndex, result.Value);
                await app.Refresh(token);
            }
            catch (OperationCanceledException)
            {
                if (this) SetHud("Yêu cầu chẩn đoán đã hết giờ hoặc bị hủy.");
            }
            catch (Exception exception)
            {
                if (this) SetHud("Không thể hoàn tất chẩn đoán. Hãy kiểm tra kết nối rồi thử lại.");
                Debug.LogWarning("AR diagnosis failed: " + exception.GetType().Name);
            }
            finally
            {
                if (ReferenceEquals(captureLifetime, requestLifetime)) captureLifetime = null;
                requestLifetime.Dispose();
            }
        }

        void ShowDiagnosis(int index, Diagnosis diagnosis)
        {
            if (diagnosis == null || index < 0 || index >= diagnosisBodies.Length) return;
            displayedDiagnosisIds[index] = diagnosis.Id;
            anchorStatus[index].gameObject.SetActive(false); diagnosisScrolls[index].SetActive(true);
            doneButtons[index].gameObject.SetActive(true); sourceButtons[index].gameObject.SetActive(true);
            sourceButtons[index].interactable = false;
            diagnosisLinks[index].Bind(null);
            confidenceTracks[index].SetActive(!diagnosis.Uncertain);
            confidenceBars[index].rectTransform.anchorMax = new Vector2(Mathf.Clamp01(diagnosis.Confidence), 1);
            captureButtons[index].GetComponentInChildren<TMP_Text>().text = diagnosis.Uncertain ? "Chụp lại" : "Chụp lá";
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
            var text = (diagnosis.LabelVi ?? "Kết quả chẩn đoán") + "\nĐộ tin cậy: " + (diagnosis.Confidence * 100).ToString("0") + "%\nMức độ: <color=#" + severityColor + ">" + severity + "</color>" +
                "\n" + (advice?.Summary ?? "Hãy kiểm tra trực tiếp tình trạng lá.") +
                "\n\nLàm ngay\n" + string.Join("\n", advice?.Actions ?? Array.Empty<string>()) +
                "\n\nPhòng ngừa\n" + string.Join("\n", advice?.Prevention ?? Array.Empty<string>()) +
                "\n\nGợi ý tự động có thể sai. Hãy kiểm tra trực tiếp trước khi xử lý cây.";
            var references = diagnosisLinks[index].Bind(advice?.Sources);
            if (!string.IsNullOrEmpty(references)) text += "\n\nNguồn tham khảo\n" + references;
            diagnosisBodies[index].text = text;
            sourceButtons[index].interactable = advice?.Sources != null && advice.Sources.Length > 0;
            SetHud("Đã có gợi ý chẩn đoán. Hãy đối chiếu trực tiếp với cây.");
        }

        void OpenDiagnosisSource(int index)
        {
            var plant = store?.ByMarker("pot-0" + (index + 1));
            var diagnosis = plant == null ? null : store.Diagnoses(plant.Id).FirstOrDefault(item => item.Id == displayedDiagnosisIds[index]);
            var link = diagnosis?.Uncertain == false ? diagnosis.Advice?.Sources?.FirstOrDefault(source => ArDiagnosisLinks.IsWebUrl(source?.Url)) : null;
            if (link == null) { SetHud("Kết quả này chưa có nguồn tham khảo."); return; }
            Application.OpenURL(link.Url);
        }

        void CloseDiagnosis(int index)
        {
            diagnosisScrolls[index].SetActive(false); anchorStatus[index].gameObject.SetActive(true);
            confidenceTracks[index].SetActive(false);
            doneButtons[index].gameObject.SetActive(false); sourceButtons[index].gameObject.SetActive(false);
        }

        void ConfirmPump(int index)
        {
            var plant = store?.ByMarker("pot-0" + (index + 1));
            if (!app || !app.Config.useMock || !(app.Api is MockGardenApi) || plant == null || !store.CanStartPump(plant.Id))
            {
                SetHud("Tưới thử chỉ khả dụng ở chế độ Dữ liệu mẫu khi đã hết thời gian nghỉ.");
                return;
            }
            pumpPlantId = plant.Id;
            pumpDialog.transform.SetParent(anchors[index].transform, false);
            var dialogRect = (RectTransform)pumpDialog.transform;
            dialogRect.anchorMin = Vector2.zero; dialogRect.anchorMax = Vector2.one; dialogRect.offsetMin = dialogRect.offsetMax = Vector2.zero;
            pumpDialog.transform.GetChild(0).localScale = Vector3.one * 0.8f;
            dialogText.text = "Tưới thử cho " + plant.Name + " trong " + durationSlider.value.ToString("0") + " giây? Sau đó bơm nghỉ 60 giây. Không có bơm thật được điều khiển.";
            pumpDialog.SetActive(true);
        }

        async void SendMockPump()
        {
            pumpDialog.SetActive(false);
            var id = pumpPlantId;
            if (!app || !app.Config.useMock || !(app.Api is MockGardenApi) || string.IsNullOrEmpty(id)) { SetHud("Chỉ chế độ Dữ liệu mẫu được phép tưới thử ở Phase 09."); return; }
            var duration = Mathf.Clamp(Mathf.RoundToInt(durationSlider.value), 1, 30);
            if (!store.CanStartPump(id)) { SetHud("Bơm đang tưới, đang nghỉ hoặc cần xác nhận trạng thái."); return; }
            SetHud("Đang gửi lệnh tưới thử…");
            var result = await app.Pump(id, "on", duration, app.Token);
            if (!this) return;
            if (!result.Ok) SetHud("Không bắt đầu được: " + result.Error?.Message);
            RefreshAll();
        }

        async void StopMockPump(int index)
        {
            var plant = store?.ByMarker("pot-0" + (index + 1));
            if (!app || !app.Config.useMock || !(app.Api is MockGardenApi) || plant == null || !plant.DeviceOnline) return;
            SetHud("Đang gửi lệnh dừng thử…");
            var result = await app.Pump(plant.Id, "off", 0, app.Token);
            if (!this) return;
            SetHud(result.Ok ? "Đã dừng bơm thử trong dữ liệu mẫu." : "Chưa dừng được: " + result.Error?.Message);
            RefreshAll();
        }

        void OpenDetails(int index)
        {
            var plant = store?.ByMarker("pot-0" + (index + 1));
            if (plant == null) { SetHud("Chậu chưa được đăng ký."); return; }
            NavigationState.SelectedPlantId = plant.Id;
            openDetails?.Invoke(plant.Id);
        }

        void SetHud(string message) { if (hudStatus) hudStatus.text = message; }

        void ShowFatal(string message)
        {
            if (!hud) BuildHud();
            SetHud(message);
        }

        void OnApplicationPause(bool paused)
        {
            if (!paused) SetHud("Camera tiếp tục. Hướng lại vào marker pot-01 hoặc pot-02.");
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
            DisconnectStore();
            if (app) app.ServicesChanged -= RebindStore;
            sceneLifetime?.Cancel(); sceneLifetime?.Dispose(); sceneLifetime = null;
            captureLifetime?.Cancel(); captureLifetime?.Dispose(); captureLifetime = null;
            frameWait?.TrySetCanceled(); frameWait = null;
            for (int i = 0; i < targets.Length; i++)
            {
                var target = targets[i];
                if (!target) continue;
                if (foundHandlers[i] != null) target.TargetFound -= foundHandlers[i];
                if (lostHandlers[i] != null) target.TargetLost -= lostHandlers[i];
                target.Tracker = null;
            }
            if (captureBuffer) Destroy(captureBuffer);
            captureBuffer = null;
            if (captureSource) Destroy(captureSource);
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
