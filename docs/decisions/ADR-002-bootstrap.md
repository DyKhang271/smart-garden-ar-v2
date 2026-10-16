# ADR-002: Dùng asset cà chua V3 đã cung cấp

- **Trạng thái:** Chấp nhận — theo override AGENTS và yêu cầu người dùng
- **Ngày:** 2026-10-16
- **Phase phát sinh:** 01 (ghi nhận bootstrap; chưa triển khai SDK/asset)

## Bối cảnh
Người dùng cung cấp asset thực trong ../asset-sources/SmartGarden_Tomato_Unity_V3.

## Quyết định
Phase 08 import mesh/material/pivot/controller có sẵn, sửa và tối ưu nếu cần; tách bản dashboard và LOD AR, kiểm tra thị giác trong Unity. Không thay cây bằng primitive.

## Phương án đã cân nhắc
| Phương án | Ưu | Nhược |
|---|---|---|
| Làm theo override đã chốt | Phù hợp thiết bị và asset người dùng | Cần xác minh trực tiếp tại phase triển khai |
| Theo template cũ | Có sẵn hướng dẫn | Không đáp ứng yêu cầu hiện tại |

## Hệ quả
- Hợp đồng thay đổi: không có. Giữ REST, MQTT, WebSocket và định danh marker.
- Phase bị ảnh hưởng: 08; xác minh SDK/asset và preview ở đúng phase.
- Chưa khẳng định chất lượng hình ảnh hay tương thích thiết bị trong bootstrap.
