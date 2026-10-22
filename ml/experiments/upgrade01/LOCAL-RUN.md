> **Checkpoint22/10:** Tài liệu bên dưới giữ bối cảnh lúc viết. Trạng thái hiện hành và cách chuyển máy: [START-HERE](../../../../docs/transfer/START-HERE.md). Tất cả feature work PAUSED;05/ML dừng riêng. Upgrade01 đã train local và QUALITY REJECTED do PV regression; baseline không đổi. Revision02 chưa chạy ML thực. Không thực thi lệnh train trong tài liệu này.

# Chạy local theo yêu cầu mới ngày 18/10/2026

Người dùng yêu cầu “chạy trên máy luôn đi”, thay lựa chọn Colab trước đó.
`run_local.py` thực thi các code cell của notebook đã review, giữ nguyên notebook
SHA256 `ce5273eaf8fb863acb9cb9e3f072066daa4e0743d3b0bd375213a2d5e704b2f7`
và source-id `572d6bb9925ed7835670484b39971625ebee9f265b69b07fdfe9be292741e4ec`.
Không đổi policy, sampler, augmentation, split, thứ tự chọn/khóa/test hoặc threshold.

Máy: RTX 3050 Laptop 4 GiB, môi trường `ml/.venv` có CUDA PyTorch đã cài.
Adapter chờ không có Unity/UnityShaderCompiler, RAM trống >=4 GiB, VRAM trống
>=3000 MiB và GPU utilization <=20% trước khi bắt đầu. Process ưu tiên thấp hơn
bình thường, 2 CPU threads, num_workers=0, CUDA allocator tối đa75% VRAM.
Không dừng hoặc sửa tiến trình khác. Giới hạn tài nguyên chỉ là kiểm tra tại
thời điểm bắt đầu, không bảo đảm task khác không sử dụng GPU trong tương lai.

Chỉ thay đường dẫn output/cache và thêm `ml/data` làm nguồn ảnh chỉ đọc.
`local_execution.json` ghi quyền local mới, phiên bản runtime, hash adapter và
notebook. Trường `local_full_training=false` trong source manifest cũ mô tả
snapshot chuẩn bị Colab; không dùng trường đó để phủ nhận lượt local mới.

```powershell
ml\.venv\Scripts\python.exe -X utf8 -B -u ml\experiments\upgrade01\run_local.py
```

Chỉ chạy một process. `outputs/local/process.lock` ngăn chạy trùng; file được bỏ
khi process kết thúc bình thường hoặc có exception. Nếu mất điện, kiểm tra PID
đã thoát trước khi xóa lock. Checkpoint `latest.pt` thuộc chính lượt này được
resume cuối epoch; không nạp checkpoint từ bên ngoài.

- Log tổng: `outputs/local/console.log`.
- Trạng thái tiến trình: `outputs/local/state.json`.
- Model/checkpoint/metrics:
  `outputs/local/runtime/sg-ml-upgrade01-572d6bb9925ed783/outputs/`.
- ZIP candidate: trong thư mục `sg-ml-upgrade01-572d6bb9925ed783/` cùng cấp outputs.

Lượt khởi động đầu gặp stdout cp1252 không in được tiếng Việt, trước training;
adapter đã chuyển stdout/stderr UTF-8. ZIP có status FAILED chỉ dùng chẩn đoán.
Chỉ ZIP status CANDIDATE_ONLY_NEEDS_INDEPENDENT_REVIEW mới là lượt hoàn tất.

Chưa tự thay release/service/backend/Unity. Quyền tự thực hiện của user không
thay bằng chứng chất lượng: vẫn so sánh test, PV guard, parity ONNX và review
độc lập trước tích hợp; giữ baseline để rollback và ghi N1/N2 trung thực.
