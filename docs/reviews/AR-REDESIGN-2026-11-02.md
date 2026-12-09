# AR redesign — 02/11/2026

User tiếp tục bác bỏ giao diện và **cho phép đập đi xây lại bố cục**, tìm thêm skill để làm hiện đại/đẹp hơn. Quyền mới thay giới hạn chỉ chỉnh style của brief trước. Không đổi hành vi nghiệp vụ, dữ liệu, API, model cây hay baseline bệnh. APK75cacc06 chỉ là checkpoint cũ. Mục tiêu lượt này: có **preview Unity thật mới** để đánh giá trước APK.

## Skill đang áp dụng

Ngoài `ui`/`ui-ugui` chính thức Unity đã ghi ở UNITY-UI-SKILLS-2026-11-02.md, đã đọc/cài thêm bằng skill-installer:

| Skill | Nguồn pin | Vai trò |
|---|---|---|
| frontend-design | anthropics/skills `ca45fc496a3436251f191354091d557da31c15b5`, `skills/frontend-design` | Hướng thị giác có chủ đích, token chữ/màu/bố cục, tự phê bình trước và sau code |
| design-critique | anthropics/knowledge-work-plugins `2574e29377c7173d0cecffef29a6ecbd7f8ccb5d`, `design/skills/design-critique` | Reviewer độc lập kiểm first impression, usability, hierarchy, consistency và accessibility từ screenshot |
| ui-ux-pro-max | nextlevelbuilder/ui-ux-pro-max-skill `3a13158ff1f32156cbe144108de48eda2ecaed9a`, `.claude/skills/ui-ux-pro-max` | Native/mobile pro-rules, khoảng cách, touch, safe area, contrast và trạng thái |

Đường dẫn cài `C:/Users/DyK/.codex/skills/<name>/SKILL.md`. Skill mới được nhận tự động lượt kế tiếp; agent lượt này đọc trực tiếp file. Không có npm/web framework/MCP/package mới trong Unity. frontend-design có LICENSE.txt đi kèm; hai skill kia có bản upstream LICENSE lưu cạnh skill.

UIPro search `plant care mobile dashboard` khớp product nhưng trả landing Hero/Testimonials; retry `sensor monitoring mobile` trả General/SaaS. **Không có layout AR/Unity được xác minh từ database; không dùng/persist các recommendation landing đó.** Native pro-rules áp dụng theo suy xét, không nhận là Unity stack có sẵn. Search `destructive action confirmation` và `sticky content overlap` có kết quả tương ứng; search Be Vietnam Pro có subset Vietnamese nhưng chưa import font mới. Không để tool tự quyết định thẩm mỹ hoặc thay quy tắc STOP bằng confirm cho ON.

## Hướng thiết kế: Field Lens

Giao diện như một công cụ quan sát/chăm cây qua camera: camera thật còn một vùng liên tục phía trên, thông tin trong **một mặt bảng lớn** phía dưới. Không phủ toàn màn bằng chuỗi card/pill xanh-kem cùng kích thước. Không làm cây mặc định lớn hơn.

- Portrait: top bar nhỏ với back/tên chế độ; vùng camera liên tục khoảng30% safe height. Sheet chiếm phần còn lại, rộng92–100% safe width. Trên màn thấp giữ camera ít nhất22%, thông tin cuộn; không co hit target dưới48dp.
- Sheet header: tên cây rõ và selector2chậu có nhãn/hit rộng. Tracking và connection/freshness là các trạng thái riêng, không dùng một chip thành công chung cho mọi thứ.
- Health row gọn và4sensor2×2 trên cùng mặt sheet, dùng divider thay4card nổi. Value/label/unit có phân cấp; không có biểu đồ giả hoặc suy health mới.
- Hành động chụp lá chính, Đếm quả/Ảnh lá/Chi tiết dễ thấy cùng vùng công cụ; không chôn sâu dưới đoạn giải thích dài. Nội dung dài và nguồn bệnh mở trong vùng cuộn/chi tiết, không bỏ uncertain/advice-null.
- Pump lane cố định ngoài ScrollRect, giữ Tưới thử/cooldown và STOP nhìn thấy khi running/pending/uncertain, kể cả sau mất marker hoặc đổi phần nội dung. OFF không phải cuộn tìm.
- Modal tưới và review ảnh đồng bộ token nhưng ảnh vẫn là trọng tâm, có footer lưu/hủy rõ và cuộn thích hợp. Những modal không cho thao tác nền.

Token màu đề xuất: sheet petrol `#122C34`, main `#F1F8F8`, secondary `#A8C0C7`, divider `#33535B`, primary mint `#8DDED2` + on-primary `#102F35`. Warning và error/STOP dùng semantic amber/red riêng, có nhãn chứ không chỉ đổi màu. Đo contrast thực; không dùng alpha mỏng trên camera khiến chữ mất tương phản. Chỉ một accent chính, không bloom/blur/particle trang trí.

Typography: một font sans hỗ trợ Việt hiện có, regular/medium/semibold theo vai trò. 24–26sp title,22–24sp sensor value,14–16sp body/control,12–13sp helper là điểm bắt đầu, phải đối chiếu render thực. Không all-caps dài hoặc bold mọi nhãn. Spacing4/8dp, gutter16–20, gap8–12, section16–24. Sheet top radius20dp; control8–12dp/chip6–8dp. Các giá trị dp/sp là mục tiêu cảm nhận; chuyển đúng qua Canvas/dpi, không gọi48canvasunit là48dp.

## Giữ hành vi và kiểm chứng

Cho phép tái cấu trúc presentation; cache/reparent control có callback hiện có hoặc thay có nối reference đầy đủ, không Destroy gây dangling refs. Giữ frozen plantID cho ảnh/lệnh, intent loại trừ nhau, hide toàn UI trước ReadPixels, lưu/0/unknown/512fruit, source/advice-null, cảnh báo/offline và toàn pump guard. Không tự thêm retryON hoặc bơm thật. Không sửa Main UI ngoài tài sản/token dùng chung thực sự cần.

Preview Unity1080×1920 và màn thấp: healthy, offline/stale/null, timeout+long alert với STOP fixed, uncertain, pump confirm20s, fruit review với ảnh thật development và leaf review. Kiểm raycast/scroll/back/change-pot/capture route sau thay đổi. Preview chỉ mô phỏng runtime, không phải Honor hay field quality. Giữ checkpoint APK/ảnh/evidence cũ; không build APK mới trước visual review.

Implementation `/root/fruit_count_ar` và reviewer `/root/ar_redesign_critique`, đều gpt-6.1-sol/high. Implementer độc quyền Unity/build/GPU đến handoff; disease candidate chưa được grant, không chạy ML cạnh Unity. Manager chỉ đọc/review; không ADB/install/realpump/services/heartbeat/commit/push. Heartbeat vẫn PAUSED.

## Review preview r2 — chưa chốt

Author chạy riêng target preview1/1 PASS. Manager và reviewer độc lập đã xem photograph/solid trong `unity/evidence/fruit-count-20261030/field-lens-20261102/preview-r2/fruit-photo/`. Đây là Game View render từ UI production, ảnh Laboro background runtime ngoài Assets, tracking/controller/data **mô phỏng**; không phải ảnh Honor/marker camera thật. Hierarchy cải thiện rõ: có vùng camera liên tục, tên cây→health→sensor→CTA, công cụ chính thấy trước cuộn. Chưa gọi đây là user duyệt hoặc full runtime acceptance.

| ID | File tại lúc review | Tái hiện / finding | Trạng thái |
|---|---|---|---|
| RUI-01 | ArGardenRuntime.Modern.cs, ToolButton/BoardIcon | Icon primary và nền cùng LensMint, icon biến mất. | Author sửa OnMint; manager đã thấy icon tương phản trong r2. |
| RUI-02 | ArGardenRuntime.Modern.cs:114 | Ảnh healthy r2: divider ngang quá sát chân55/25; divider dọc kết thúc giữa số hàng dưới. | Đã gửi sửa khoảng cách/chiều dài. |
| RUI-03 | ArGardenRuntime.Panels.cs:100 | Selected Chậu1 có mảng mint48dp cạnh tranh primary chụp. Giữ hit48dp nhưng giảm visual weight. | Đã gửi polish. |
| RUI-04 | ArGardenRuntime.Modern.cs, BindModernBoard; Panels footer | Fixture có storeMock nhưng không có AppController/MockAPI đầy đủ: Tưới thử disabled mất fill mà chữ sáng; helper chỉdùngmẫu khó giải thích. Cần actualMock preview và helper/disabled theo lý do thật. | Đã gửi sửa/kiểm actualMock. |
| RUI-05 | ArGardenRuntime.Panels.cs:129, safetyVisible | Source tắt safety lane khi pumpDialog mở. Cần tái hiện actualMock Chậu1 đang chạy/uncertain→Chậu2 mở confirmON để kiểm STOP1 có biến mất. | Đã gửi tái hiện và sửa; chưa chạy độc lập. |

Palette opaque đã tính độc lập: main/sheet13,60:1, secondary/sheet7,68:1, on-primary/mint9,13:1; main trên STOP#B93334=5,44:1. Divider1,76:1 chỉ cho phân cách trang trí, không làm ranh giới duy nhất cho control/state. Tương phản trên camera phải có chrome/scrim kín gọn; token opaque không tự chứng minh chữ đọc được trên mọi camera feed.

## Review r3

Manager và reviewer đã xem healthy1080×1920, healthy1080×1600, offline/stale/null, pump-confirm20s, confirm2-keeps-stop1, fruit-review và leaf-review. Author XML `preview-r3.xml` đạt1/1; đây **một scenario nhiều bước**, không phải13test độc lập. Harness dùng AppBootstrap/MockGardenApi thật, ghi đè số đo để mô phỏng, controller tracking bị tắt. Có assert commandOFF đúng cây1 và cây2 không nhận command, khóa đổi cây khi modal, hide toànHUD, raycastSTOP sau mất marker; cached neural24 chỉ dùng review UI, không chạy/thẩm định lại độ đúng model.

RUI02–04 được sửa tốt trên ảnh/source: bỏ line ngang, selector visual nhẹ có underline nhưng giữ hit, button/helper disabled rõ. RUI05 đã được tác giả tái hiện/sửa: giữ STOP1 trên modalconfirm2; manager/reviewer đã thấy ảnh đúng context. Chưa gọi là root runtime rerun.

**RUI06 MAJOR — overlay review lá**: `ArGardenRuntime.Panels.cs:60,135` tạo title sau modal và bật hint khi review; `ArGardenRuntime.LeafPhoto.cs:104` mở review không nâng sibling. Repro ảnh `preview-r3/fruit-photo/field-lens-leaf-review-stop1.png`: chữ Quan sát cây đè title Lá của cây minh họa, và hướng dẫn chụp quả cũ đè note lá. Đã gửi author sửa visibility/order, thêm context cây đích và kiểm raycast review. Chưa chốt visual chung khi lỗi này còn.

Fruit review có Save bị cắt tại đáy viewport khi safety lane đang hiện. Scroll có thể đưa control vào view, nhưng cần kiểm reveal/raycast Save/Hủy; brief ưu tiên footer review cố định để người dùng không phải tìm hành động kết thúc. Màn thấp camera region22% còn bao gồm chrome; ảnh preview không chứng minh usable viewfinder22% thuần camera.

## Tiếp tục 03/11 — checkpoint r5 và finding framing

User yêu cầu tiếp tục, đồng thời nâng bộ đếm để giảm lá/nền bị nhận thành trái. UI và fruit quality được điều phối riêng, gpt-6.1-sol/high. Hai agent02/11 bị usage-limit, không có final handoff; không coi đây là nghiệm thu. Sau kiểm không có Unity process cũ, `/root/ar_ui_finish_1103` được cấp Unity/GPU để hoàn tất. Manager chỉ đọc đến handoff.

Manager đọc XML r5: **2/2PASS do tác giả**, gồm `FieldLensHealthyPreviewKeepsToolsVisibleAndStopOutsideScrollingContent` và `ReviewLabelsThrough512FitAndCyclingReachesOverlappedMarkers`. Đã xem lại ảnh healthy, fruit-review24, leaf-review và framing r5. RUI06 leaf-review không còn chrome đè chữ; Save/Hủy đã thành footer riêng; RUI07 note quả không còn đè selection. Chưa thay cho lượt Unity độc lập hoặc user duyệt mỹ thuật.

Finding tiếp theo được tái hiện trong phiên03/11:

| ID | File | Tái hiện | Trạng thái |
|---|---|---|---|
| RUI08 | `ArGardenRuntime.Panels.cs:85,133` | Mở chụp quả ngay trong cooldown layout0,25giây: hướng dẫn mới giữ rect thấp, bị ellipsis. Test ép nextPanelLayout tương lai rồi mở framing FAIL tại `repro-framing-throttle.xml`; ảnh r5 cũng mất dòng sau tên cây. | Giao author sửa invalidation theo nội dung/trạng thái, chờ recheck. |
| RUI09 | Capture frame Image/Outline | Outline bị nhân alpha Image0,04 nên gần như chìm trên ảnh sáng. Root xem framing r5 xác nhận khó nhìn vùng chụp. | Giao author giữ nền trong/outline rõ, không phủ trắng ảnh hoặc đổi vùng crop ngầm. |

Reviewer fruit độc lập đã kiểm20ảnhlá mẫu hiện có đúng là negative chỉlá/nền, chỉ dùng regression development; chưa chạy nhận diện. Các số24gợi ý trong preview là cached từ model cũ, không phải kết quả cải thiện model mới. Theo user mới, chỉ áp dụng release fruit khi review chất lượng có cả negative và positive; xem `FRUIT-QUALITY-2026-11-03.md`.
