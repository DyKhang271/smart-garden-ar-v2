# Review Phase09 — kiểm tra handoff ban đầu

> Cập nhật20/10/2026 (UTC19/10): license/build đã gỡ; kết luận hiện hành vẫn **CHƯA NGHIỆM THU — thiếu DoD vật lý**, xem mục cuối. Trạng thái license-blocked và snapshot34tệp phía dưới là lịch sử.

- Reviewer: Codex manager, ngày18/10/2026. HEAD `4f6705f3386282069411594a51bda7406ccda629`; implementation09 là working tree chưa commit, snapshot `unity/evidence/phase09-source-snapshot.json` lúc06:33:43UTC.
- **Kết luận hiện tại: BLOCKED / CHƯA NGHIỆM THU. Không mở10.** Đây là kiểm tra handoff và nguồn ban đầu; chưa phải review runtime đầy đủ.

## Bằng chứng đã tự đối chiếu

Reviewer đọc handoff/checkpoint/source AR và hook build. Toàn bộ34 tệp trong snapshot khớp SHA256 hiện tại. XML implementer ghi103/103EditMode,11/11navigation và1/1finalHUD(10vòng); reviewer đã đọc metadata XML, **chưa tự chạy lại các tests này**. Không dùng chúng làm bằng chứng tracking/capture/camera thật.

`unity/evidence/phase09-build.json` ghi `licenseConfigured=true`, `androidLicenseMatches=false`, package `com.smartgarden.ar.v2`, variant `community`, kết quả `Blocked`. Reviewer đối chiếu hook `Phase09Build.cs`: dùng native `Engine.isLicenseKeyMatched` cho Android trước BuildPipeline; `errors=0,seconds=0` không phải build thành công. License vẫn tồn tại private; nguyên nhân chi tiết binding package/platform/variant chưa xác định chỉ từ giá trị bool. Reviewer không đọc/in nội dung khóa, không tự chạy lại Unity/native preflight.

Source hiện dùng EasyAR target `pot-01/pot-02` với scale0.08m, panel world-space/LOD V3; capture từ frame đã render, ẩn UI/twin trước ReadPixels/crop512JPEG85. Phương án này còn cần kiểm đúng hướng/vùng ngắm trên Honor. Nhánh uncertain xóa advice/links; nguồn chỉ mở URL được kiểm. Các đường gửi bơm trong source AR đang khóa bằng cả config mock và kiểu MockGardenApi, dùng pump state hiện có; chưa có quyền gửi hardware.

## Cổng DoD còn thiếu

| Mục | Hiện trạng |
|---|---|
| License/build APK09 và provenance installed | Native check chưa khớp; không có APK09 |
| Hai marker 30–80cm,10lần đo detect, bám/panel/touch/góc nghiêng | Chưa có bằng chứng máy thật |
| Camera/capture ≥448px, hướng/crop, ảnh debug | Chưa có bằng chứng máy thật |
| Diagnosis trong AR/disease/healthy/uncertain,10lần latency | Chưa có bằng chứng máy thật; N1/N2/OOD vẫn áp dụng |
| Vòng bơm mock trong AR, pause/resume,10scene/memoryProfiler/video60–90s | Desktop navigation không thay các mục phone |

Implementer đã trả handoff/idle. Chưa phát sinh kết luận source PASS; reviewer sẽ tiếp tục kiểm nhánh bất đồng bộ/store/tracking. License blocker đã thông báo user một lần; không lặp yêu cầu nếu chưa có thay đổi. ADB không hiện thiết bị theo handoff, nhưng chưa yêu cầu cắm lại trong khi license còn chặn build. Không stage/commit/reset/push hoặc thay implementation để tự PASS.

## Reviewer chạy độc lập sau handoff

Ngày18/10, sau khi xác nhận chat09 idle và không có tiến trình Unity, reviewer chạy CLI `unity test unity/SmartGardenAR --mode EditMode` vào `docs/reviews/evidence/PHASE-09/editmode.xml`: **103/103 PASS**, 0skip. Sau đó chạy riêng `SmartGarden.PlayModeTests.NavigationRenderingTests` vào `navigation.xml`: **11/11 PASS**, 0skip; gồm ca HUD10vòng. Không chạy suite network cần key/service trong lượt này. Đây là desktop runtime độc lập cho crop/navigation/safety regressions, chưa kiểm các nhánh EasyAR tracking, camera hoặc tương tác panel thật. Toàn bộ34 SHA snapshot vẫn khớp sau các tests. Cổng license/phone ở trên vẫn giữ nguyên, chưa đủ PASS toàn09.

## Review handoff cuối — 20/10/2026 (UTC19/10)

**CHƯA NGHIỆM THU09; không mở10.** Task09 đã chốt và trả sharedprobes/GPU/Unity/network/ADB; không còn giữ lượt chạy độc quyền trong lúc chờ marker in8cm và các DoD thiếu. Manager không sửa implementation.

Reviewer tự đối chiếu toàn bộ68 SHA nguồn/evidence của snapshot16:59:42UTC: khớp. APK local `SmartGarden-v2-phase09.apk` 78.584.892byte SHA `af8fc7fad5525090bcac2f88fd716ae4900f11c6076f8e9c44556145e5c11387` khớp snapshot/inspection/installrecord. Đã đọc signature/ARM64/IL2CPP/manifest evidence, không gán rằng reviewer tự cài/chạy lại điện thoại trong lượt này.

Reviewer độc lập chạy trên nguồn hiện hành sau handoff: **103/103EditMode PASS,12/12NavigationRenderingTests PlayMode PASS**,0skip. Kết quả riêng `docs/reviews/evidence/PHASE-09/final-editmode.xml`, `final-navigation.xml`. Có regression world-panel/capture controls trong nguồn kiểm; không dùng PlayMode làm tracking thật. Test có ghi PNG vào nơi implementer; reviewer lưu output riêng, sau đó khôi phục đúng byte PNG handoff từ backup đã kiểm SHA. Toàn bộ68SHA vẫn khớp sau tests. Không chạy lại network/service inference hoặc đo phone.

Reviewer tự hash và xem ảnh `phone/raw/capture-clean-final.jpg`:512×512,49.375byte,SHA `554a7421b84301ebe622b877624ba31c6838cff7b4a3182f0487d255885e9769`; ảnh đúng chiều chữPC, không thấy ARHUD/twin/SDKoverlay. Vẫn là ảnh màn hìnhPC cómarker, không phải lá; UI của mànPC trong crop là nội dung camera thật, không phảiARoverlay. Đã đọc clean-capture/backend record hai kết quả uncertain0,3553/0,3683 trên đúngfinalartifact; không kết luận OOD/fieldaccuracy từ hai ảnh này.

Lifecycle record đúngSHAfinalartifact:10cycles,cùngPID13636,10 Runningtimestamps tăng; PSS555381→528603KiB. Chỉ xác minh record/logic, chưa reviewer replayphone; AndroidPSS không thay Unityheap/textureleakproof. Configrestoration ghi URL/key giữ nguyên/mock về0 và khônghardwarepump. Rawprefs/key không đọc hoặc đưa vào review.

Profile nềnAR60s thuộc **7eb25e7f…**, không thuộcaf8fc7fa; draw0 không dùng. Pause/resume bảncũ không áp choAPKcuối. Nhận2marker từ mànPC là functional evidence, không thay bảnin8cm30–80cm/10lầndetect/độbámgócnghiêng/touch đúngđiềukiện. Các mục còn thiếu: ảnh lá thật/cropcamera, disease/healthy/uncertainadvice,10latencysamples, chuỗibơmMockARđủtrạngthái, pause/resume finalAPK, Profilerheap/texture/performancecómarkerpanelcapture vàvideo60–90s. GiữN1/N2ML, khônghardwarepump.

Không tìm thêm sourcefindingchặnbước smokeML trong review desktop này; chưa đủ cổngfull09. Chờ user cómarker/điềukiệnphone mới thực hiện phần còn thiếu, khônghỏilặp khi chưađổi. Trong lúc đó tài nguyên trảmanager để phối hợp MLrevision02driver/smoke riêng; không đồng nghĩa09PASS/phase10start. Không chạy lại những kiểmđãđạt nếu nguồn/bằngchứng khôngđổi.

## Review bổ sung21/10/2026 — luồng bơm Mock desktop

Reviewer đối chiếu72/72SHA snapshot và hash APK af8fc7fa… không đổi. Đọc test mới ArPumpButtonsCompleteMockCycleAndStopUncertainWithoutOnRetry: gọi listener nút AR với MockGardenApi, controller SDK disabled và tracking synthetic; kiểm cancel/confirm, sent/accepted/countdown, hiệu ứng đúng cây, timeout không retry ON, OFF qua khóa bảo thủ, natural done/cooldown60s, config guard và store qua scene. Reviewer tự chạy riêng test bằng Unity PlayMode:1/1PASS,0failed/skip; XML docs/reviews/evidence/PHASE-09/ar-pump-21oct.xml. Sau chạy72SHA vẫn khớp. Không sửa runtime hoặc rebuild.

Đây là kiểm desktop, không chứng minh raycast/chạm/marker/camera thật. Implementer preflight21Oct báo ADB không códevice; chưa replay điện thoại. Pause/resume finalAPK, Profiler heap/texture/performance, markerin8cm/láthật/10latency/video và chuỗi Mock bằng chạm thật còn thiếu. Giữ09 CHƯA NGHIỆM THU, không mở10. Task05/ML giữ dừng theo user; tài nguyên đã trả manager.

## Review handoff phone21/10/2026

Reviewer đối chiếu82/82SHA snapshot và local APK af8fc7fa… khớp. Runtime/APK giữ nguyên. Tự tính lại3615mẫu từ ar-flow-profile-21oct.json:60,004792738s,60,2451877FPS callback, median16,65599ms/p9520,347213ms/max25,566302ms; hash nguồn066d3363… khớp summary. Audit riêng docs/reviews/evidence/PHASE-09/phone-profile-21oct-audit.json. Draw toàn0 là unavailable; không suy cameraFPS, capture/diagnosis performance hoặc memory từ lượt này. Điều kiện: screen markers/panel/V3/Mock tưới và screenrecord đồng thời.

Reviewer xem trực tiếp frame flow-21oct-28.png: thông báo đã dừng bơm thử, command hoàn tất và nghỉ59giây hiện trên panel2. Đọc pause-resume record cùngPID29077/nativefound hai marker, config-restoration record nguyênprefs/mock0/oldapp/hash; chưa reviewer replayphone, không đọc prefs/keyprivate. User đã xác nhận thao tác Hủy/tưới/Dừng trong chat09. Các record này không chứng minh Hủy không gửi command, naturaldone/timeoutphone hoặc WSreconnect.

UnityProfiler record no_player_frames, connectionEditor, samples rỗng: không có chứng minh Unityheap/texture/leak. **Chưa nghiệm thu09; không mở10.** Còn bảnin8cm/30–80cm/10detect, lá thật/luồngkếtquả/10latency, naturaldone/timeoutphone, WSreconnect và memory/captureperformance. User trực tiếp bỏ yêu cầu video toàn luồng (message01a15ee5-436a-78d2-9b49-019915b7c608); video không còn cổng nghiệmthu, không yêu cầu quay thêm. Task05/ML vẫn dừng; tài nguyên trảmanager.

## BảnUI mới và hoãn thực tế theo user21/10

Manager đốichiếu142/142SHA snapshot và APK local2a28fd5bf0e05b75a8481d213f18bb9fe5236cc57fa16f8bae5596eb24cf1c6d khớp. Đọc install/userobservation free3D; user xácnhận Đúng kiểu xoay3D rồi. Chưa reviewer chạy lại runtime của thayđổi smoothing/lighting/diseaseoffline/layout/rotation; khônggán103/12 hoặc60.245FPS cũ sang bảnmới. Review mới tiếp tục khi khôngtranhprobes10.

User trực tiếp message01a15f47-da5f-70d3-917f-1f3d80e1a5d7 yêu cầu hoãn thực tế và chuyển10. P09-1…5 lưu checklist riêng DEFERRED, khôngfullPASS09. Task10 đãactive theo quyền useroverride, khôngphải cổng09 đãđủ. Task05 vẫn dừng; video waived.
