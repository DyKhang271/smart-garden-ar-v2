# Model server — Phase06

Compose mặc định nạp **MobileNetV3-Small bản A**, từ `ml/artifacts/disease-mobile-a`. Mô hình có bốn nhãn gồm đốm vi khuẩn, cháy lá sớm, mốc sương và lá khỏe. Ảnh RGB được xoay theo EXIF và resize trực tiếp 224 × 224. Model-server hiệu chỉnh xác suất với temperature trong metadata rồi trả ngưỡng hiển thị 0,6 cho backend. Ngưỡng hiệu chỉnh gốc 0,979038 được ghi riêng để đối chiếu. Khi dưới ngưỡng, backend lưu kết quả với trạng thái **Chưa chắc chắn** và ẩn lời khuyên.

Bản 10 nhãn nằm tại `ml/artifacts/release`. Để dùng lại, đặt `DIAGNOSIS_MODEL_DIR=../ml/artifacts/release` trong môi trường Compose và chạy lại dịch vụ model-server. Cả hai bản đều cần ONNX đã hydrate từ Git LFS. Startup kiểm SHA-256, metadata và giao diện ONNX rồi nạp một phiên suy luận CPU.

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

Giới hạn **N1/N2** giữ nguyên từ05: PV98.9518%, PlantDoc24/68=35.2941%; threshold0.6fallback,target_met=false,21accepted chỉ10correct. Confidence chưa calibration; chưa cófield/Honoraccuracy. Test được dùng chọnA/ngưỡng nên cóselectionbias. Parity/testHTTP đạt chỉ chứng minh tích hợp đúng artifact; không chứng nhận độ tin cậy thực địa. Các số liệu trên thuộc bản 10 nhãn. Bản A có metadata và số liệu riêng trong thư mục mô hình.

Đối chiếu API ở source các bảnpin và tài liệu chính thức: [ORT InferenceSession](https://onnxruntime.ai/docs/api/python/api_summary.html), [FastAPI upload](https://fastapi.tiangolo.com/tutorial/request-files/), [HTTPX timeouts](https://www.python-httpx.org/advanced/timeouts/). KBsources/HTTPstatus thật ởevidence/kb-sources.json.
