# Sửa quét lại marker pot-04 — 07/12/2026

Trên Windows, tracker đã tải đúng cả hai ảnh nhưng có thể không tìm thấy chậu tiếp theo khi marker cũ vừa rời khung. Không có bằng chứng PNG bị hỏng. Đối chứng `control-same-harness/results.xml` giữ nguyên callback và cùng khung hình, chỉ bỏ thao tác dừng/chạy lại tracker: thất bại ở pot-04 sau 16 khung. `baseline.xml` là lỗi trước khi sửa.

`ArGardenRuntime.Targets.cs`: sau TargetLost, đợi hết các callback cùng frame. Chỉ cho tracker đang hoạt động dò lại nếu không còn marker nào đang được theo dõi. Không khởi động lại camera, session hoặc tải lại ảnh; không đổi tên marker, binding cây hay đường lệnh bơm. Không bật lại tracker khi session đang pause hoặc bị lỗi.

Unity 6000.6.0f1 / EasyAR thật, Windows, camera mô phỏng 720×540, marker 380 px. Giữ ngưỡng 16 khung/pha. Ba lượt độc lập `verify-1`, `verify-2`, `verify-3` đạt. `cold-pot04` đạt khi pot-04 xuất hiện trước. `suite-final/results.xml`: 28/28 PlayMode liên quan đạt; hai chuỗi pot-03/pot-04/pot-03 và pot-04/pot-03/pot-04 đều nhận đúng ID và đúng cây, xen kẽ mỗi lần bằng khung trống. `geometry`, `sampling` và `reacquire` là probe thăm dò, không phải bằng chứng nghiệm thu.

Không đổi ảnh đã phát, không cần in lại vì bản vá. SHA-256 PNG 03: `7da36b8c8972507dc79b4c18c2372a72f2c7e795db793c11dadbf0f1c32e48df`; PNG 04: `c8c06476cf58b0f412de143430971ba60ea5cc4e52b88b057d194ef136b49c54`. Không đổi model hoặc APK bàn giao. ADB chưa thấy Honor; chưa xác nhận trên camera thật. Bước kế: build APK thử riêng, dùng marker in 8 cm hiện có, quét lần lượt hai thứ tự và thử khi cả hai marker cùng trong khung.
