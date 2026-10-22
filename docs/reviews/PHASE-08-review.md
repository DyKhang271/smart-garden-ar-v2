# Review Phase08 — digital twin V3

> **Cập nhật cuối 18/10/2026:** Phần R11 đã được sửa và reviewer xác minh độc lập; kết luận hiện hành là **PASS WITH NOTES**, xem mục “Kết luận cuối sau R11” ở cuối file. Các trạng thái “R11 đang mở/chưa nghiệm thu” phía dưới là lịch sử trước khi sửa.

- Reviewer độc lập: Codex manager, ngày18/10/2026. Implementation f1e32f5/09b1277; phone/instrumentation95a4875, baseline07=414833c.
- **Kết luận hiện tại: CHƯA NGHIỆM THU — R11 MAJOR đang mở.** Phần PC đã PASS; user sau đó đã cắmHonor và cho tự thao tác. FPS/drawcalls trên APK mới đã có số đo đạt, còn hoàn tất review handoff và sửa lỗi trộn nội dung mẫu khi đổi nguồn. Không mở09.
- Không sửa implementation để PASS, không rebuild khi108input nguồn và APK vẫn khớp snapshot; không dùng Honor07 thay08. Các kiểm dưới đây do reviewer chạy lại sau handoff ổn định, không tranh Unity/probe với implementer.

## DoD và kiểm chứng

| Mục | Reviewer kiểm chứng | Kết quả |
|---|---|---|
| Mapper/nullable/unknown/đêm/severity |98/98 EditMode, gồm19mapper; docs/reviews/evidence/PHASE-08/editmode.xml. Dùng health backend, không tính health/tuổi; severity cần detail đúngcây/label/thờiđiểm, uncertain không thêm đốm | PASS |
| Luồng mock khô→tưới→hồi phục |11/11 PlayMode,0skip,82,407s; playmode.xml. ActualMockGardenApi events: droop0,5820944→0,003481318; nước bật/tắt, cây01 không bị tưới; mock-cycle.json riêng reviewer | PASS |
| Freeze/recovery/subscriptions/an toàn07 | PlayMode kiểm freeze tức thời/offline tắt nước, recovery mượt, destroy unsubscribe, chọn đúngcây/RT/navigation và R9/R10 timeout/error perplant. Đọc diff: không retry ON hoặc gọi relay từ FX/override | PASS PC |
| Prefab LOD độc lập/API09 | LowPrefabWorksInEmptySceneAndWaterStopsOffline PASS; không camera/light/UI. Bind/AutoBind/PlantId/scale documented unity/TWIN_MAPPING.md | PASS PC |
| Hình ảnh bốn trạng thái | Đã xem7PNG Unity thật: dashboard tươi/khô/bệnh/offline và3LOD. Reviewer chạy lại RenderFourActualMappedStates, lưu PNG riêng trong thư mục evidence review; giữ nguyên byte ảnh handoff. Nhìn rõ rũ/đổi màu/đốm/xám, cây V3, không primitive | PASS thị giác PC; chưa là user duyệt08/ảnh phone |
| Asset/provenance | Tự chạy audit:33file nguồn/archiveSHA,34.604faceLOD giữ nguyên tọa độ/hướng,50fixtures byte-equal,358GUID unique sau test,0missing/orphan/duplicate | PASS |
| Contract/scope/secrets | Validator20schemas/50valid/15invalid/8vectors PASS. Diff414833c..HEAD và git-log keyword audit; không đổi network schema/backend/model/release, không phát hiện credential mới. Asset/SceneBuilder/mock/UI badge/FrameTiming nằm trong phạm vi08 | PASS |
| APK | Ban đầu tự kiểm eba164d2; bản đo mới7e09edef…78520923byte build212,735s/0errors.108source SHA khớp snapshot; reviewer tự hỏi ADB sha256sum của base.apk installed trên Honor khớp localAPK/inspection/preflight/runtime-summary. Diff mới chỉ bộ đo/helper/evidence/generatedrig. | PASS provenance; R11 ởUI vẫn mở |
| Profiler Honor ≥30FPS/drawcalls | Tính độc lập từ2capture60s lossless, số đo/CPU/GPU và counter đúng tên ở mục bổ sung. Garden60,250FPS/Standard354+Null1; Detail60,234FPS/178+1,0frame<30 cảhai. Counterlegacy0khôngdùng. | PASS máy thật |

## Findings và giới hạn

Phần PC đã kiểm trước phone không tìm thấy finding mới. Kiểm phone sau đó phát hiện R11 kế thừa UI07; giữ cổng08 trước09 cho đến khi sửa và review lại.

| ID | Mức | File:dòng | Bằng chứng/tái hiện | Yêu cầu |
|---|---|---|---|---|
| R11 | MAJOR, chặn chuyển09 — **CLOSED 18/10** | unity/SmartGardenAR/Assets/_Project/Scripts/UI/GardenAppView.cs:229 | Trước sửa, Mock→Live API unavailable giữ text/chỉ số cũ trong card/map. Sau sửa, reviewer independently reran the dedicated regressions and verified the exact installed APK on Honor. | CLOSED: 2→0 clears, 2→1 preserves only valid same-source plant and recovers, Mock→unavailable Live clears stale values without app/scene restart. See final section. |

### Phone bổ sung18/10 — chờ handoff cuối/reviewR11

APK đo **7e09edefb110c08633150a436e6ecc05bb307c1853a5fb19e06434f6a5169677**,78520923byte, build212,735s/0errors. Chỉ sửa bộ thu thập để lấy counter hiện hành Unity6.6 và frame interval đồng hồ monotonic; kết quảeba164d2 cũ giữ riêng, không áp sang bản mới.

Reviewer chốt đối chiếu commit95a4875: kiểm19captureSHA còn giữ local ignored,3gzipSHA+JSONSHA nguyên byte,108source và SHA APKinstalled hỏi trực tiếpADB đạt; báo cáo độc lập tại docs/reviews/evidence/PHASE-08/honor-independent-verification.json. Đã xem ảnh garden/detail/dry/watering/recovered/cooldown thực; chưatựthao tác lại nguyênchu kỳ vì đã có bằng chứng runtime và07 cần tiếpquảnphone sửaR11. API LAN08 không kết nối vớiorigin cũ, không giả kiểmlive thành công. R11 giao chat07 theo99-bugfix,08 đãidle/trảprobes,managerphase vẫn8.

Reviewer đã đọc và tự tính lại toàn bộ samples thực: Garden3616frames/60,016150s/mean60,250449FPS/worst50,124527FPS; Detail3615/60,016171s/mean60,233766FPS/worst38,563897FPS.0frame>33,333ms ở cảhai. Đúng nativecounter Standard Draw Calls Count median354/178 và Null Geometry Draw Calls Count1, validtrue; không suy từ mesh. GPU/CPU FrameTiming có samples thực, legacyDrawCallsCount0/RenderThreadRecorder thiếu được giữ rõ. Logs runtime-summary0UnityError/0fatal; photos24–28 reviewer đã xem, thấyFXplant02/49%hồi phục/cooldown/uncertain. Chưa gọi toànphase PASS khi R11 còn mở. Việc user đểphone sau trướcđây đã được yêu cầu cắm máy mới thay thế.

- N1: LOD dùng đốm tam giác giản lược; nhận diện trực quan ở kích thước marker cần kiểm09, chi phí thực vẫn cần Honor08. Preview disease minh họa, không tái hiện hình thái bệnh đã được hiệu chuẩn.
- N2: N1/N2 ML05 giữ nguyên (PlantDoc24/68=35,29%, threshold0,6chưa đạt, confidence chưa hiệu chuẩn/testselectionbias/thiếu field). Không biến đốm thành khẳng định bệnh chắc chắn.
- N3: Log Editor khi shutdown báo EasyAR Windows key trống, như môi trường test07;11tests vẫn PASS. Không coi đó là đã kiểm SDK tracking09 hoặc license Android. Có bước chạm3lần/pinch thật và quan sát toànUI08 trên Honor chưa kiểm.
- N4: Không flash/kíchrelay/bơm thật.03hardwareDEFERRED riêng; không miễnphone08. PlayerPrefsMVP kế thừa07.

## Kết luận cuối sau R11 — 18/10/2026

- Reviewer độc lập: Codex manager; snapshot nguồn `4f6705f3386282069411594a51bda7406ccda629`, R11 fix `fix(unity): clear stale plant UI on source changes`. Không sửa implementation trong quá trình review.
- **Kết luận: PASS WITH NOTES. R11 CLOSED; Phase09 được mở.**
- APK kiểm tra: `unity/SmartGardenAR/Builds/SmartGarden-v2-review-r11.apk`, SHA-256 `5bef36b097ed84d9cea85acbb72e01790a712237f91c4bf91e9666d481d17aea`, 78,523,854 bytes. Năm SHA trong `unity/evidence/review-r11/source-snapshot.json` đều khớp file nguồn; APK hash cũng khớp `adb shell sha256sum` của package `com.smartgarden.ar.v2` đang cài trên Honor PTP-AN10. Cài `-r`, dữ liệu ứng dụng giữ nguyên; app cũ `com.smartgarden.ar` không bị thay.
- Kiểm độc lập: EditMode **98/98 pass**. PlayMode **14/15 pass**; bài R11/navigation và TwinRuntime liên quan pass. Bài duy nhất không chạy thành công là `NetworkIntegrationTests.RealBackendRestWsFallbackRecoveryAndDispose`: dừng tại `NetworkIntegrationTests.cs:42` vì biến môi trường bảo vệ `SG07_API_KEY` không có trong tiến trình reviewer. Đây là kiểm chứng mạng chưa chạy trong lượt review này, không phải lỗi R11; network/LAN đã được kiểm trên Honor ở nghiệm thu07. Không ghi hoặc đưa credential vào log để vượt qua điều kiện này.
- Trên Honor, reviewer đối chiếu cấu hình endpoint/mock/key-hash trước/sau và xem bằng chứng live→offline: endpoint tạm thời đúng địa chỉ LAN hiện hành hiển thị hai cây từ API thật; sau chuyển sang proxy read-only `all_off`, card và detail hiển thị trạng thái thiếu dữ liệu, chỉ số gạch ngang, biểu đồ trống, không alert/history cũ. Đã khôi phục endpoint/mock và xác nhận không gửi lệnh bơm. Ảnh raw giữ local-only; hash và tóm tắt tại `unity/evidence/review-r11/phone/verification-summary.json`.
- Regression tests tái hiện trước sửa rồi pass sau sửa: populated 2→empty 0 xóa presentation; 2→1 xóa cây vắng mặt nhưng giữ cây cùng nguồn còn hợp lệ và phục hồi về sau; Mock→Live unavailable qua Settings không restart scene/app thì không còn ghost data. R9/R10, cảnh báo uncertain, navigation/RT và giới hạn lệnh bơm không bị thay đổi trong diff đã review.
- N5 (MINOR): khi offline dashboard báo `00 cây` / `0 cây cần chú ý` trong khi vẫn giữ hai slot placeholder có nhãn thiếu dữ liệu. Card/detail có chỉ dấu mất kết nối và không còn telemetry giả, nên không chặn chuyển phase; nên cân nhắc làm rõ số lượng placeholder ở một đợt UI tiếp theo.
- N1/N2 về chất lượng ML và hiệu chuẩn, N3 về tracking/license Android chưa thuộc Phase08 nghiệm thu; các ghi chú an toàn/hardware và PlayerPrefs vẫn giữ nguyên.

Lệnh: Unity6000.6.0f1 -batchmode -runTests -testPlatform EditMode/PlayMode (filter TwinRuntimeTests;NavigationRenderingTests); Python audit_twin_assets.py, inspect_apk.py --phase08, validate_contracts.py. Evidence reviewer: docs/reviews/evidence/PHASE-08/. Test có ghi preview/mock output vào thư mục implementer; reviewer đã lưu riêng rồi trả lại đúng byte handoff, không trộn provenance. Không commit/reset/stage/push.
