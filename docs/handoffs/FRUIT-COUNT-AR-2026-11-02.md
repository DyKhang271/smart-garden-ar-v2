# Bàn giao đếm quả từ ảnh và bảng AR — 02/11/2026

Triển khai gpt-6.1-sol/high. Đây là **checkpoint phần mềm**, không phải nghiệm thu UI hay bản cuối user đã duyệt. User giữ yêu cầu bảng lớn nhưng **đã bác bỏ hướng thẩm mỹ hiện tại**, yêu cầu manager tìm/đọc skill chuyên Unity UI trước khi giao brief mới. Dừng sửa/chốt thẩm mỹ, giữ mọi chức năng/source hiện tại. APK đã build và kiểm package/chữ ký/tài sản, chưa cài. Các kết quả test/audit dưới đây chỉ là kiểm chứng kỹ thuật của implementation; reviewer độc lập chưa nghiệm thu.

## Artifact bàn giao

`unity/SmartGardenAR/Builds/SmartGarden-v2-fruit-count-20261102.apk` — **118.559.245bytes**, SHA256 **75cacc066479e77407886fe84b54fda0984dae87f906c0d859a436e8691aec79**. Unity6000.6, ARM64/IL2CPP, package `com.smartgarden.ar.v2`, minSDK26/target36, development/cleartext như baseline. Build712,4giây/0error. Signaturev2 và camera/internet/noARCore/noPhoneState/noLegacyStorage đạt. CertificateSHA256 **f434f3715fb5031df606cfb5abde40b1bbd5f10d841e09a774a8ba2d43f224e0** trùng leaf-photo-r2, không chạy migration/install.

Evidence `unity/evidence/fruit-count-20261030/build/`: build.json, apk-inspection.json, certificate-continuity.json, release-audit.json, source-before-build.json/source-after-build.json. Có model/provenance/AGPL/datasetnotice/PhotoLeafshader trong serialized player data; không tên ảnh rawfixture. Private license tạm và meta đã xóa; không thấy full privatekey trong logs/Assets đã quét. APK leafr2 vẫn **79.126.940bytes**, SHA256 **ec23ec3436c8c0c749b3f6f1d38e7316ab0c8bc35b340f0a459c4ce7f7bdf05d**.

822file source snapshot:821giữ nguyên byte trước/sau build. Một thay đổi do package khi build Android là thêm `SENTIS_ANALYTICS_ENABLED` (đã có ở Standalone); audit xác minh **toàn bộ** ProjectSettings trước/sau bằng chuỗi kỳ vọng, không bỏ qua các thay đổi khác. File URPGlobal chỉ đổi CRLF→LF, đã đối chiếu nội dung và hash sạch trước rồi khôi phục đúng line endings. Giữ release-audit-initial.json/source-after-build-initial.json để thấy phát hiện ban đầu; audit cuối không có thay đổi nguồn bất ngờ. Không sửa CS/mesh/model/UI sau lượt kiểm cuối.

## Hành vi cuối

- Chụp một góc quả, chạy bộ nhận diện cà chua offline, đánh số gợi ý ngay trên ảnh. Chạm số hoặc Trước/Sau để chọn quả kể cả khi marker chồng, đổi đỏ/vàng/xanh, thêm/bỏ, chỉ **Lưu số đã kiểm** mới thay snapshot của đúng cây. Chụp lại/hủy/lỗi/thoát không ghi đè ảnh cũ. Retry giữ ID đã chọn khi mất marker. Review cuộn được; nút xóa và ghi chú cục bộ nằm cuối nội dung cuộn.
- Số0 đã xác nhận khác chưa đếm. Xóa ảnh đếm đưa về chưa đếm; giữ riêng ảnh lá/sensor/chẩn đoán. PNG và marks nằm trong một file thay nguyên tử `persistentDataPath/fruit-photos-v1/plant-NN.json`. Giới hạn512marks/ảnh và envelope4MiB được báo rõ, không cắt ngầm.
- AR/dashboard ẩn toàn bộ quả trang trí V3, vẽ đúng số đã xác nhận từ mesh V3. Xanh nhỏ, vàng vừa, đỏ lớn; parent AboveSoil/đổi offset đúng để theo pose thân. Phân bố quả3D là minh họa từ số/màu, không khôi phục vị trí thật hay đo kích thước.
- Theo đính chính user: bảng điều khiển chiếm88% safe area, cây mặc định gọn. Hai chậu chọn rõ, một bảng hiện tại. Thẻ sức khỏe,4sensor2×2, timestamp/freshness, connection/alert/pump notice lấy trực tiếp typed store; thiếu số đo hiện—, offline/cũ không hiện healthy giả. Card, typography, icon và màu dùng primitives/Palette sẵn có của Main, không đổi Main hay thêm asset UI.
- View cây riêng có xoay/zoom/reset, đúng tỷ lệ0,75, ngọn/chậu đủ ở mặc định. Tắt focus/model/camera/anchors/toànHUD trước ReadPixels. Marker EasyAR vẫn0,08m và2marker. Camera bệnh/ảnh lá/ảnh quả loại trừ nhau.
- Các control cũ được tái dùng với callback gốc. Khóa đổi chậu khi framing/processing/review/pump confirm; pumpPlantId và thời lượng prompt khớp command. Modal tưới ở safeHUD ngoài mask/scroll, live slider5→20→30, chỉ Mock. Mất marker giữ bảng/OFF khi API/device/chế độ cho phép; không retarget hay tự retry ON.

## Model và chất lượng quan sát được

HSV/component/Hough bị loại vì quá nhiều gợi ý sai; bản thử giữ trong `unity/evidence/fruit-count-20261030/rejected-classical-cv/`, không đóng gói làm bộ đếm. Dùng pretrained LaboroTomatoYOLOv8 ONNX pin `2ae85999b9db203a6403549d991d7e9123fea2fe`, SHA256 `0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a`,44.739.449bytes. Không train/fine-tune, không `.pt` pickle, không gọi dịch vụ trả phí hoặc model bệnh. Unity AI Inference2.6.1 (2.4.1 không tương thích analyzer Unity6000.6; không sửa cache/tắt analyzer).

Input RGBNCHW640 letterbox114/255;6class b/l_full/half/green gộp3màu, score0,45/NMS class-agnosticIoU0,45. GPUCompute khi dùng được, CPU fallback sản phẩm có ghi backend/reason. Thử GPU cuối yêu cầu strictGPU và assert actualGPUCompute trước khi ghi nhãn, không đổi nhãn CPU fallback thành GPU.

`modern-final-r2/neural-evidence-audit.json`: CPU/GPU thực trên RTX3050/D3D12 đều6/24. Ghép tâm1-1 trong52,195px với tham chiếu của manager:6/6khớp/0bỏ sót;22/22khớp/0bỏ sót,2gợi ý chưa khớp số17/24 (có trái cắt biên cần xem). MaxCPU/GPUcenter≈1e-7, confidence<9,6e-7. Hash tensor cuối khớp đúng buffer đã kiểm ONNXRuntime cùng input (`pretrained-model/identical-input-parity.json`), không ép pipeline PILraw640 bằng pipeline chụp512.

Đây chỉ là2ảnh development công khai, có thể trùng train. Tâm tham chiếu xấp xỉ, không có GT nhãn chín, không tuyên bố accuracy ngoài vườn. Ảnh review chỉnh tay6quả chỉ chứng minh UI/lưu/render. Giấy phép: ONNX metadata AGPL-3.0, model card GPLv3, dataset CC BY-NC-SA4.0; giữ nguyên card/provenance/full license/NOTICE trong Resources/FruitDetector. Fixture Laboro ngoài Assets/APK, chỉ cho review học tập phi thương mại. Xem [ADR007](../decisions/ADR-007-visible-fruit-photo-count.md).

## Kiểm chứng implementation

Evidence gốc: `unity/evidence/fruit-count-20261030/`.

| Lượt cuối | Kết quả | Nội dung |
|---|---:|---|
| modern-final-edit-r2.xml |152/152|Toàn EditMode; store/image guard/NMS/mesh/assets/notices và regression có sẵn|
| modern-final-r2.xml |35/35|FruitPhotoRuntimeTests, LeafPhotoRuntimeTests, NavigationRenderingTests, TwinRuntimeTests|
| contracts.txt |20schemas/51valid/16invalid/8vectors|Không đổi API/schema|

Play kiểm đường production ProcessFruitPhoto với ảnh raw thực, strict CPU/GPU, cancel sau schedule/scene exit, review sửa/lưu/reset/isolation, đủ512geometry/markerlabels,2LOD/AboveSoil, unknown/zero/leaf+fruit viewport, intent/captureoverlay, portrait30/50/80cm, visible null/offline/pot-switch cards, longalert/uncertain, actual Mock pump confirm/cancel/20→30/frozenID/noONretry/OFFloss/timeout và scene lifecycle10lần. Giữ assertion pixel và raycast, không thay bằng assert text đơn thuần.

Các log thất bại cũ giữ nguyên: CV đầu, package2.4.1, r2offscreen harness, modal rootHUDlayer, modern-final-play34/35 (footer95/shutter144), modern-final-edit151/152 (`-nographics` không mở được GameView). Lượt cuối sửa đúng cấu hình/source tương ứng, không hạ assertion để qua.

Preview cuối ở `modern-final-r2/fruit-photo/`: `large-panel-{30,50,80}cm.png`, `large-panel-metrics.json`, `large-panel-scrolled-actions.png`, `large-panel-timeout-heat.png`, `modern-panel-offline.png`, `modern-panel-diagnosis-uncertain.png`, `large-panel-pump-confirm-20s.png`, `raw_IMG_1246.png-automatic-review.png`, `modern-focus-default.png`, cả2LOD và dashboard fruit-only/leaf/zero/reset. Panel950,4px/1080=88%; nút147,3px≈49,1dp **theo DPI giả định của harness360dp**, không gọi screenshotpx là Androiddp hoặc Honor usabilityPASS. Tracking trong harness là tín hiệu tổng hợp, không nhận marker camera thật.

## File và review fixes

Các partial `ArGardenRuntime.{FruitPhoto,Focus,Panels,Modern}.cs`, FruitPhotoDetector/Store/Appearance, Resources/FruitDetector+FruitPhoto, baked V3 mesh và tests mới. ArGardenRuntime/LeafPhoto/TwinStage/PlantTwinController tích hợp giữ feature ảnh lá cũ. Packages/asmdef thêm inference, ProjectSettings Android thêm APP_UI_EDITOR_ONLY/SENTIS_ANALYTICS_ENABLED theo dependency; không thay baseline disease/backend.

FC1 bỏ CV/NN class-agnosticNMS; FC2 AboveSoil; FC3 PNG/IHDR/finally/envelope; FC4 unknown≠0; FC5 cache summary không alias pending; FC6 tracked-priority; FC7aspect; FC8viewport notes; FC9Bind-before-Awake; FC10captureintentlabel; FC11retrylostmarker; FC12labels512/cycling; FC13largeHUD; FC14actualbackendstrict; FC15singlefocusentry; FC16live duration/frozenplant. Manager/reviewer quyết định đóng finding độc lập.

## Giới hạn và quyền tài nguyên

Chưa cài/ADB theo lựa chọn user. Chưa kiểm Honor camera/tracking2marker/FPS/latency/modelGPU/CPUfallback/độ chính xác ảnh vườn hay bơm thật. Không claim full physicalAR/P09 hoặc field accuracy. Không services/flash/hardware/heartbeat/stage/commit/push. Giữ APK leafr2 và mọi dirty/untracked trước feature; chỉ hoàn nguyên cache2font đã xác minh sạch trước lượt sửa, có font-cache-hygiene.json.

Build/audit đã kết thúc; implementation xác nhận trả quyền Unity/build/GPU về manager trong tin bàn giao cuối. Không sửa style thêm cho tới khi manager tìm/đọc skill Unity UI rồi giao brief phù hợp. Chỉ manager cấp lượt reviewer/disease kế tiếp, implementation không tự chạy thêm. Disease upgrade agent/source là công việc riêng, baseline bệnh trong app không thay.
