# Model server — Phase06

FastAPI/ORT CPU, nội bộ8001, non-root10002,1worker. Compose mặc định mount **ml/artifacts/release:/models:ro**, giữ model/card/metadata/sample cùng nguồn05. ModelA `mnv3l-v1-20261016`, SHA256 `e2a20d86c131adbe6d1b8b68fbbd6f99361956bbd1985aad1e0ad30d559b7ce2`. Cần hydrate Git LFS trước khi chạy. Startup kiểm SHArelease, giao diệnONNX, metadata/preprocess rồi nạp đúng1session; không có artifact/hỏng→health503. Sửa artifact cần restart để nạp lại.

`GET /model/info` đúng shape contract, dummy=false. `POST /predict` multipart **file**, JPEG/PNG≤5MiB; backend public dùng **image**. Validate định dạng thực/loại khai báo, decode toàn ảnh, chặn rỗng/hỏng→400; sai loại→415; quá lớn→413. Tối đa8192 mỗi cạnh,20triệu pixel,tỉ lệ≤32:1 để giới hạn decode/resize; dùng ảnh1lá rõ nét, khuyến nghị cạnh ngắn≥448px/JPEG85. Không dùng tên file upload làm đường dẫn.

Đọc resize/crop/color/mean/std/layout từpreprocess.json. PIL exif_transpose→RGB→Resize cạnh ngắn bilinear (floor cạnh dài)→CenterCrop dùnground→float32/255→normalize→NCHW. inference_ms chỉ đo session.run; thời gian HTTP còn decode/tiền xử lý/serialize/mạng. ORT_THREADS mặc định2. HTTP dùng thread pool, không chặn event loop.

```powershell
# Từ rootrepo; Python3.12 cho môi trường local cùng bản container
python -m venv model-server/.venv
model-server/.venv/Scripts/python -m pip install -e 'model-server[test]'
python infra/manage.py up
model-server/.venv/Scripts/python -m pytest -c model-server/pyproject.toml model-server/tests -q
ml/.venv/Scripts/python model-server/tools/verify_torchvision.py
backend/.venv/Scripts/python model-server/tools/verify_http.py
backend/.venv/Scripts/python backend/tools/verify_kb_sources.py
backend/.venv/Scripts/python -m pytest -c backend/pyproject.toml backend/tests/test_diagnosis_live.py -q
backend/.venv/Scripts/python model-server/tools/verify_runtime.py
docker compose --env-file infra/.env -f infra/docker-compose.yml exec -T model-server python -c "import urllib.request; print(urllib.request.urlopen('http://localhost:8001/model/info').read().decode())"
```

Không publish model-server ra host; backend gọi bằngMODEL_SERVER_URL. Kiểm thử live06 tạm dừng model-server rồi khởi động lại; chạy tuần tự, không đồng thời reviewer. Tools ghi evidence/CSV kỹ thuật trongmodel-server/evidence, không thư mục report/PPT. make test dùngPYTHON có cả dependencybackend/model; pytestbackend vàmodel chạy process riêng do đều cópackageapp.

Giới hạn **N1/N2** giữ nguyên từ05: PV98.9518%, PlantDoc24/68=35.2941%; threshold0.6fallback,target_met=false,21accepted chỉ10correct. Confidence chưa calibration; chưa cófield/Honoraccuracy. Test được dùng chọnA/ngưỡng nên cóselectionbias. Parity/testHTTP đạt chỉ chứng minh tích hợp đúng artifact; không chứng nhận độ tin cậy thực địa. Modelcard gốc ởml/artifacts/release/model_card.md; runtimekhông thay threshold/không retrain/không tự điều khiển thuốc hoặc bơm.

Đối chiếu API ở source các bảnpin và tài liệu chính thức: [ORT InferenceSession](https://onnxruntime.ai/docs/api/python/api_summary.html), [FastAPI upload](https://fastapi.tiangolo.com/tutorial/request-files/), [HTTPX timeouts](https://www.python-httpx.org/advanced/timeouts/). KBsources/HTTPstatus thật ởevidence/kb-sources.json.
