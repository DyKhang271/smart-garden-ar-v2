# Skill Unity UI — 02/11/2026

User bác bỏ thẩm mỹ AR hiện tại và yêu cầu tìm skill chuyên Unity UI. APK `75cacc066479e77407886fe84b54fda0984dae87f906c0d859a436e8691aec79` chỉ là checkpoint kỹ thuật, **chưa duyệt giao diện**. Implementation đã trả Unity/build/GPU cho manager và dừng chỉnh style theo brief cũ.

## Đã tìm, đọc và cài

Nguồn chính thức: [Unity-Technologies/skills](https://github.com/Unity-Technologies/skills), pin commit `089bedebab64e9e75943b19a364c7aec2162a7e7` (30/10/2026). Cài bằng script của skill-installer vào `C:/Users/DyK/.codex/skills/`. Đã đối chiếu từng byte của ba file với raw tại commit được pin và giữ bản LICENSE.md của Unity cạnh skill.

| Skill/file | Đường dẫn cài | SHA256 |
|---|---|---|
| [ui](https://github.com/Unity-Technologies/skills/blob/089bedebab64e9e75943b19a364c7aec2162a7e7/skills/ui/SKILL.md) — chọn đúng hệ UI | `C:/Users/DyK/.codex/skills/ui/SKILL.md` | `5dbdf432ca8beebf90a9bd2ce22958aac9b2622984f52292ebcccacb383e537b` |
| [ui-ugui](https://github.com/Unity-Technologies/skills/blob/089bedebab64e9e75943b19a364c7aec2162a7e7/skills/ui-ugui/SKILL.md) — Canvas, TMP, layout, interaction | `C:/Users/DyK/.codex/skills/ui-ugui/SKILL.md` | `dad98d97ecc224c65c9a38eec65e7a7be7018084a505f8d68470ff1a42ab950d` |
| ScrollView reference | `C:/Users/DyK/.codex/skills/ui-ugui/references/scrollview-setup.md` | `41d6a37cb5e78b632baea633583129e27b3bed353904ab6425cc954944873eaf` |

License: Unity Companion License for Unity-dependent projects. Không cài package/plugin/MCP hay dependency mới vào Unity. Skill được Codex nhận tự động từ lượt kế tiếp; các file đã được manager đọc trực tiếp trong lượt này.

Đã đọc thêm [Unity UI Design cộng đồng](https://github.com/pirate-608/codex-plugins/blob/51425e0eeafa4f8fc237b8dde6d774482c0009ab/plugins/unity-mcp/skills/unity-ui-design/SKILL.md). Bản đó khai báo phụ thuộc `unity-mcp`; công cụ này chưa có trong phiên, nên **không cài và không nhận là workflow đã hoạt động**. Quy trình chụp Game View/kiểm trạng thái có thể thực hiện bằng harness Unity hiện có. Không cần dựng thêm MCP chỉ để đổi style.

## Áp dụng cho dự án

- Đã kiểm mã `GardenAppView.cs`, `ArGardenRuntime.cs`, các partial Panels/Modern: runtime dùng Canvas/uGUI, TextMeshProUGUI và CanvasScaler ScaleWithScreenSize. Chọn `ui` → `ui-ugui`, không chuyển sang UI Toolkit.
- Đã xem ảnh Unity `modern-final-r2/fruit-photo/large-panel-50cm.png`. Các khối hướng dẫn/tab/nút lớn có trọng lượng gần nhau, thông tin trải dọc dài và vùng camera rất ít. Đây là đánh giá thiết kế của reviewer, không phải lỗi chức năng hoặc bằng chứng người dùng duyệt.
- Skill chính thức giúp tổ chức và kiểm chứng UI, **không tự bảo đảm thẩm mỹ đẹp**. Brief cũ xanh–kem/card không còn được coi là hướng đã duyệt. Cần một bố cục có phân cấp rõ: điều hướng gọn, bảng điều khiển lớn nhưng kiểm soát mật độ, trạng thái chính đọc ngay, hành động phụ tách khỏi hành động chụp chính. Giữ vùng camera có ích và giữ kích thước cây mặc định vừa phải.
- Trước sửa: đọc hierarchy/callback/layout thực tế, xác định token chữ/khoảng cách/bề mặt/trạng thái. Sửa theo từng nhóm rồi xem ảnh Unity thực; không chỉ đổi màu/bo góc và tự gọi là hoàn thiện.
- Giữ panel lớn và hit target ít nhất48dp, safe area, tiếng Việt, cuộn trên màn thấp. Không đổi plantID, capture exclusion, dữ liệu ảnh/số quả, điều kiện uncertain/advice, pump confirmation/STOP/cooldown/noONretry để phục vụ style.
- Quy tắc skill phải đối chiếu với API đang dùng: viewport hiện dùng RectMask2D; không thay bằng Mask/Image một cách máy móc hoặc phá clipping đang hoạt động. Giữ shader/font/model và mọi dirty work.
- Trước APK kế tiếp: xem preview Game View ở portrait mục tiêu và màn thấp, healthy/offline/loading/uncertain/error/pump-confirm/review ảnh; kiểm raycast/scroll và đường chụp chính. Test logic đạt không thay cho duyệt thị giác. Không gán số đo thiết bị/bằng chứng của APK cũ sang UI mới.

Lượt tìm skill này không sửa implementation, không chạy Unity/build/ADB, không cài APK và không đổi model bệnh. Mọi lượt implementation/review tiếp tục dùng gpt-6.1-sol/high. Heartbeat vẫn PAUSED.
