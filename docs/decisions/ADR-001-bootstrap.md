# ADR-001: Giữ EasyAR trên Honor

- **Trạng thái:** Chấp nhận — theo override AGENTS và yêu cầu người dùng
- **Ngày:** 2026-10-16
- **Phase phát sinh:** 01 (ghi nhận bootstrap; chưa triển khai SDK/asset)

## Bối cảnh
Honor Magic 7 Pro PTP-AN10 đã dùng EasyAR thành công; không có ARCore khả dụng.

## Quyết định
Dùng Unity 6000.6.0f1, URP 17.6 và EasyAR 4003.2 SDK có sẵn. Dùng image tracking pot-01/pot-02; không đưa cơ chế đặt bàn của bản cũ sang.

## Phương án đã cân nhắc
| Phương án | Ưu | Nhược |
|---|---|---|
| Làm theo override đã chốt | Phù hợp thiết bị và asset người dùng | Cần xác minh trực tiếp tại phase triển khai |
| Theo template cũ | Có sẵn hướng dẫn | Không đáp ứng yêu cầu hiện tại |

## Hệ quả
- Hợp đồng thay đổi: không có. Giữ REST, MQTT, WebSocket và định danh marker.
- Phase bị ảnh hưởng: 07, 09; xác minh SDK/asset và preview ở đúng phase.
- Chưa khẳng định chất lượng hình ảnh hay tương thích thiết bị trong bootstrap.
