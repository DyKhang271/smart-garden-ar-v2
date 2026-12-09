# APK Field Lens — 04/11/2026

**Đã build và inspect APK mới; chưa cài hoặc kiểm điện thoại. Bộ đếm vẫn dùng Laboro cũ, chưa chứng minh giảm lỗi lá/nền user gặp trên Unity desktop.**

## Artifact để cài sau

- APK: `unity/SmartGardenAR/Builds/SmartGarden-v2-field-lens-20261104.apk`
- SHA256: `227ae81a0c382233148bb925ff836440c776a2739a73bedb224c8ea07bb1977d`; 139.132.782 bytes.
- Package `com.smartgarden.ar.v2`, ARM64/IL2CPP, min SDK26, target SDK36; giữ cấu hình development/debuggable/cleartext của demo trước. Có camera/internet, không bắt buộc ARCore, không có quyền phone-state/legacy-storage.
- APK v2 signature PASS. Certificate SHA256 `f434f3715fb5031df606cfb5abde40b1bbd5f10d841e09a774a8ba2d43f224e0` khớp APK leaf-photo R2 (`ec23ec34…`) và fruit-count (`75cacc06…`). Giữ package/signing để hỗ trợ cài đè; chưa kiểm việc nâng cấp hoặc dữ liệu thực trên điện thoại.
- Unity6000.6.0f1 BuildReport: Succeeded, 0 errors, 148,728 giây. Native EasyAR preflight: license configured/matches Android đều true. Không thay package/license validation. Temporary license resource và meta đã được build method xóa.

## Source và kiểm chứng

Field Lens đã qua 13/13 PlayMode độc lập ngày03Nov; manager đăng preview trước khi cấp build ngày04Nov. Xem `docs/reviews/AR-FIELD-LENS-2026-11-03-independent.md`. Không gọi đây là duyệt mỹ thuật thay user.

Thay đổi Unity trong lượt04Nov chỉ gồm wrapper `Phase09Build.BuildFieldLens` dùng BuildTo hiện có và output riêng; hai `WaitForEndOfFrame` thực cho ảnh reference trong capture test. Không sửa runtime UI, detector, model release, API hoặc pump guard.

Ứng viên CamThink chạy 40 CPU forwards với score0,45/NMS0,45: TP tăng7→14 nhưng FP tăng1→3, precision giảm0,875→0,824. Hai model đều không có false alarm trên34 ảnh âm. Thiếu holdout/user case; metadata AGPL trái card MIT, nguồn train chưa rõ. **Không promote hoặc tune threshold.** Laboro source SHA giữ nguyên `0de233be5f31b89ab1482268ff7e72aca0ebb5917bf92afb500de79c0476a86a`, score0,45/NMS0,45. Xem `ml/experiments/fruit20261103/RESULT-2026-11-04.md` và `docs/reviews/FRUIT-QUALITY-2026-11-04-independent.md`.

ActualTakeCapture lượt02: 1/1 PlayMode PASS, nonbatch/D3D12/Gamma, 1080×1920. Đường thực EndOfFrame→ReadPixels620→Blit512 cho 25 điểm nội vùng có max RGB byte delta0. HUD magenta/twin cyan nhìn thấy trước chụp nhưng không có trong ảnh chụp. Token hủy trước ngăn neural forward; không review/lưu ảnh. Không suy kiểm này thành camera/field quality hoặc proof mọi pixel. Lượt01 FAIL do harness đọc reference ngoài drawing frame được giữ nguyên; chỉ sửa timing test. Pure tests23/23 PASS. Reviewer audit độc lập40 NPY/PNG/XML/source, không chạy lại NN.

## Bảo toàn và evidence

Evidence build: `unity/evidence/field-lens-build-20261104/`.

- `source-before.json` khóa2196 file Assets/ProjectSettings/Packages. Backup đúng dirty-current tại `.utmp/field-lens-build-1104-protected/`; không restore Git.
- `restoration.json`: Unity thay URP global và ProjectSettings, đã khôi phục đúng byte đầu lượt. 2196/2196 SHA khớp, không có file nguồn mới bất ngờ; sáu APK cũ giữ nguyên SHA.
- `apk-inspection.json`, `signature-continuity.json`, `build.json`, `process.json`, `final-source-audit.json`: artifact/source audit PASS.
- `license-log-audit.json`, `license-chunk-audit.json`: không tìm full private key hoặc các đoạn64 ký tự trong log; resource/meta riêng tư đều vắng mặt.
- `user-photos-before.json`/`user-photos-after.json`: bốn file fruit/leaf của plant01/02 trên desktop đều vắng mặt trước/sau. Không truy cập dữ liệu điện thoại hoặc sửa API key/preferences; build không chạy app.
- `unity.log` giữ log build thực. Không commit, stage, push hoặc reset; giữ toàn bộ dirty tree có sẵn.

Runner `.utmp/build-field-lens-1104.ps1` và `.utmp/verify-field-lens-1104.py` đã xong. Không còn Unity do agent sở hữu; trả Unity/build/GPU/CPU inference cho manager. Không ADB/install, services, hardware, heartbeat, train, disease, Task05 hoặc revision02. Heartbeat giữ PAUSED.

User còn cần kiểm camera/tracking/thị giác/latency trên Honor khi cài APK. Để sửa đúng lỗi nhận nhầm, cần ảnh desktop Unity thực có lá/nền bị khoanh thành quả, ưu tiên cả ảnh gốc trong review và ảnh có box. Bộ40 ảnh development chưa tái hiện trường hợp đó, nên chưa thể chốt bộ đếm đã đúng.
