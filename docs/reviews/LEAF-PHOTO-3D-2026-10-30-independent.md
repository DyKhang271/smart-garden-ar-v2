# Kiểm chứng độc lập ảnh lá trên cây 3D — 30/10/2026

Reviewer độc lập `gpt-6.1-sol/high`. Kết luận trong phạm vi desktop Unity: **PASS**, không phát hiện lỗi mới có thể tái hiện. Review tổng thể và kiểm APK do manager giữ tại `LEAF-PHOTO-3D-2026-10-30-review.md`.

Reviewer tự chạy Unity 6000.6.0f1, batchmode có GPU Direct3D 12/NVIDIA RTX 3050 Laptop, không dùng `-nographics`:

| Kiểm chứng tự chạy | Kết quả |
|---|---|
| Toàn bộ EditMode | 144/144 PASS; 0 fail, 0 skip |
| Riêng `SmartGarden.PlayModeTests.LeafPhotoRuntimeTests` | 6/6 PASS; 0 fail, 0 skip |
| Lưu, tạo lại cảnh, cách ly cây, xóa, lỗi ghi và PNG hỏng | PASS trong sáu bài PlayMode |
| Thay ảnh tám lần rồi hủy cây | Số material/texture/mesh ổn định; trở về baseline khi hủy; không còn subscriber tạo tài nguyên sau hủy |
| LP5: viewport ảnh lá và chuyển cây/xóa ảnh | 510 px khi có ảnh; trả 610 px khi chuyển cây hoặc xóa; note có dòng riêng dưới chậu |

XML, log, ảnh reviewer tự render và kết quả có cấu trúc nằm trong [evidence độc lập](evidence/leaf-photo-20261030/independent/result.json). Reviewer đã xem dashboard, panel AR, màn duyệt ảnh và cây LOD: ảnh giữ màu/đốm thực, viền trong suốt; thân/chậu/quả V3 còn nguyên; disclaimer và các nút dùng/chụp lại/hủy đọc được, không thấy chồng nút. Cây minh họa từ một ảnh lá vẫn cần được phân biệt với tái dựng toàn cây thật.

122 file trong Scripts, Tests, Shaders và Resources/LeafPhoto giữ SHA nguyên trước/sau hai lượt chạy. SHA-256 của danh sách đường dẫn/hash đã sắp xếp là `71fd808b24fe20f0f654d7899625d372c205dc7b5119d4bb49ef41623f26461e`; danh sách từng file có trong `source-before.json` và `source-after.json`. Ba asset sinh bởi Unity được sao lưu byte trước kiểm, chỉ khôi phục đúng bản sao đó sau Unity thoát: font NotoSans SDF, URP Global Settings và ProjectSettings. SHA khôi phục khớp cả ba; không dùng git restore, không sửa implementation/tests. Đã nhả Unity/GPU, không còn Unity process.

Không chạy dịch vụ, ML, inference, bộ test mạng cần credential, ADB, cài điện thoại hoặc kích phần cứng. Ảnh JPEG release chỉ được đọc như fixture. Việc cài và kiểm camera/marker/Android thực tế được hoãn theo lựa chọn người dùng; render desktop không thay bằng chứng điện thoại. Review nguồn xác nhận nút hủy màn duyệt gọi `CancelPhotoCapture` để bỏ texture chưa lưu; lượt này không bổ sung test mới hay tự sửa mã.
