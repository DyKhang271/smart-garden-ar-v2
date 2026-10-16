# Phase 06 — Model server, kho tri thức bệnh, route chẩn đoán

> Phụ thuộc: Phase 04 (backend). Dùng model thật từ Phase 05, hoặc model giả nếu Phase 05 chưa xong. Lane: ML.
> Đầu vào: `AGENTS.md`, `docs/contracts/` (§4 Diagnosis, §8), `ml/artifacts/release/` hoặc model giả, handoff Phase 04 và 05.

## Vai trò
Bạn là kỹ sư MLOps. Bạn đưa model vào phục vụ qua HTTP với tiền xử lý **giống hệt** lúc train, nối model server vào backend, và xây kho tri thức hướng dẫn xử lý bệnh có ghi nguồn.

## Mục tiêu
1. Service `model-server` chạy trong compose, kèm `/predict`, `/model/info`, `/health`.
2. Backend có đủ `POST /plants/{id}/diagnose`, `GET /plants/{id}/diagnoses`, `GET /diseases/{label}`, thay thế các stub 501.
3. Có `backend/app/kb/diseases.vi.json` cho đủ 10 nhãn, mỗi mục có nguồn.
4. Có test parity: model server cho kết quả khớp `sample_predictions.json`.

## KHÔNG làm
Không train lại model. Không dùng LLM để sinh lời khuyên lúc chạy.

## Các bước

### Bước 1 — Model giả (để không phải chờ Phase 05)
- `model-server/tools/make_dummy_model.py` tạo một file ONNX nhỏ có đúng giao diện (`input` [N,3,224,224] → `logits` [N,10]).
- Kèm `labels.json`, `preprocess.json` (bản mặc định) và `model_version: "dummy-0"`.
- Khi đang dùng model giả, `/model/info` trả `"dummy": true`. App và backend vẫn chạy được toàn luồng.

### Bước 2 — `model-server/`
```
model-server/
├── app/main.py         # FastAPI
├── app/inference.py    # nạp ONNX, tiền xử lý theo preprocess.json, softmax, top-k
├── app/config.py       # MODEL_DIR=/models, ORT_THREADS=2
├── tests/
├── Dockerfile          # python:3.12-slim + onnxruntime + pillow + numpy, non-root
└── models/             # gitignored; mount volume khi chạy
```
- **Tiền xử lý đọc từ `preprocess.json`, không hard-code.**
  - Dùng PIL, áp `ImageOps.exif_transpose` để xoay ảnh đúng hướng, chuyển sang RGB.
  - Resize **cạnh ngắn** về 256 bằng bilinear, rồi center crop 224, đưa về float32 trong khoảng [0,1], normalize, đổi sang NCHW.
  - Viết test để chắc chắn phép resize giống `torchvision.transforms.Resize(256)`: cùng xử lý cạnh ngắn, cùng phép nội suy. Chênh lệch nhỏ do khác thư viện thì được phép, nhưng phải nằm trong ngưỡng test parity.
- Nạp `InferenceSession` **một lần** lúc khởi động. Đặt `intra_op_num_threads` theo config.
- `POST /predict`:
  - Nhận multipart field `file`, giới hạn 5 MB, chỉ nhận jpeg hoặc png. Ảnh hỏng thì trả 400.
  - Trả về theo schema `predict_response.json`, có `inference_ms` chỉ tính phần chạy model.
- Khởi động không tìm thấy model thì `/health` trả 503 và log rõ đường dẫn đang tìm.
- Thêm service vào compose:
  - Bỏ profile `app`.
  - Mount volume `../model-server/models:/models:ro`.
  - Healthcheck.
  - Khi dev **không publish cổng ra máy host**, trừ khi bật profile `debug`.

### Bước 3 — Test model server
- **Parity:** với 20 ảnh trong `ml/artifacts/release/samples/`, top-1 phải khớp và xác suất top-1 lệch không quá 1e-3 so với `sample_predictions.json`. Nếu đang dùng model giả thì bỏ qua test này (`skip`) kèm lý do.
- Contract: response validate được với schema.
- Lỗi: file rỗng, file không phải ảnh, file quá 5 MB.
- Đo độ trễ: 100 request tuần tự, ghi trung vị và p95 vào `docs/report/metrics/model_server_latency.csv`.

### Bước 4 — Kho tri thức `backend/app/kb/diseases.vi.json`
- Đủ 10 nhãn trong `labels.json`, đúng schema `disease_kb_entry.json`.
- Nội dung bằng tiếng Việt, ngắn gọn, thực tế cho người trồng cà chua ở nhà:
  - `summary`: 1–2 câu.
  - `symptoms`: 2–4 ý.
  - `actions`: 3–5 việc làm ngay, ví dụ cắt bỏ lá bệnh, tránh tưới lên lá, tăng thông thoáng, cách ly cây.
  - `prevention`: 2–4 ý.
  - `severity`: `none` cho lá khỏe.
- **Bắt buộc có `sources`** (tiêu đề và URL) từ nguồn uy tín: tài liệu khuyến nông, trung tâm khuyến nông của trường đại học, tổ chức bảo vệ thực vật. Mỗi nhãn ít nhất 1 nguồn. **Kiểm tra URL truy cập được.**
- **Không ghi tên thuốc cụ thể, liều lượng hay nồng độ.** Nếu cần dùng thuốc, ghi "tham khảo cán bộ khuyến nông hoặc bảo vệ thực vật địa phương".
- Bệnh virus (xoăn vàng lá, khảm) phải nói rõ là không chữa được, cần nhổ bỏ cây bệnh và kiểm soát côn trùng truyền bệnh.
- Có test đảm bảo mọi nhãn trong `labels.json` đều có mục trong KB.

### Bước 5 — Route trong backend (thay stub của Phase 04)
- `POST /plants/{id}/diagnose`:
  1. Validate kích thước và loại file.
  2. Lưu ảnh vào `IMAGE_STORE_DIR/YYYY/MM/<uuid>.jpg`. Kho ảnh này sau này dùng làm tập test thực tế cho báo cáo.
  3. Gọi `MODEL_SERVER_URL/predict` bằng `httpx` với timeout 10 giây. Lỗi kết nối hoặc 5xx thì trả 502 `MODEL_UNAVAILABLE`.
  4. Tính `uncertain` theo `CONF_THRESHOLD`.
  5. Lấy `label_vi` và `advice` từ KB. Khi `uncertain` thì `advice` là `null`.
  6. Insert vào `diagnoses`, broadcast WS `diagnosis`, trả 201.
- `GET /plants/{id}/diagnoses?limit=` sắp xếp mới nhất trước.
- `GET /diseases/{label}` trả mục KB.
- Health index (Phase 04) phải tự áp `disease_capped` khi có chẩn đoán bệnh mới. Viết integration test: gửi ảnh của một lớp bệnh từ `samples/`, kiểm tra `GET /plants/{id}` trả `health.value ≤ 0.6`. Bỏ qua test này nếu đang dùng model giả.
- Ghi vào `/health` của backend trạng thái `model_server` (ok/down) và `model_version`.

## Định nghĩa hoàn thành (DoD)
- [ ] `make up` có 4 service `healthy`. `GET /model/info` (qua `docker compose exec`) trả `model_version` thật (hoặc `dummy-0` kèm ghi chú).
- [ ] `curl -F image=@sample.jpg -H "X-API-Key: …" …/plants/plant-01/diagnose` trả 201, đúng schema.
- [ ] Test parity pass với model thật (hoặc được skip có lý do khi dùng model giả).
- [ ] KB đủ 10 nhãn, có nguồn, không có liều thuốc. Có test kiểm tra độ phủ.
- [ ] Có số đo độ trễ model server.
- [ ] Tắt model server thì `diagnose` trả 502 và các route khác vẫn chạy bình thường.

## Bàn giao
Ghi cho Phase 09 kích thước ảnh nên gửi lên (khuyến nghị cạnh ngắn ≥ 448 px, JPEG chất lượng 85) và thời gian phản hồi điển hình, để thiết kế màn hình chờ trong AR.
