# Smart Garden AR v2

Checkpoint chuyển máy ngày22/10/2026. Repository private, nhánh `main`.

**Bắt đầu tại [hướng dẫn chuyển máy](docs/transfer/START-HERE.md)** để clone, lấy dữ liệu riêng, khôi phục Docker/SDK và tiếp tục công việc.

- [Đã làm, còn thiếu, giới hạn](docs/transfer/STATUS-AND-NEXT.md)
- [Cài máy mới](docs/transfer/MACHINE-SETUP.md) · [Khôi phục dữ liệu riêng](docs/transfer/PRIVATE-FILES.md)
- [Prompt tiếp tục cho chat mới](docs/transfer/CONTINUE-PROMPT.md)
- [Task hiện hành](TASKS.md) · [Chỉ dẫn agent](AGENTS.md) · [Contract](docs/contracts/README.md)
- [Handoff10](docs/handoffs/PHASE-10.md) · [Physical09 deferred](docs/handoffs/PHASE-09-PHYSICAL-CHECKLIST.md) · [Reviews](docs/reviews/)

01/02/04 PASS;03 softwarePASS/hardwareDEFERRED;05/06/07/08 PASS WITH NOTES.09đã có AR/UI nhưng physicaldeferred, không fullPASS.10WIP,11/12chưa bắt đầu. Toàn bộ feature work/heartbeat đang PAUSED theo user; chỉ đóng gói Git được cho phép. **Task05/ML giữ dừng riêng**. Baseline model đã có trong GitLFS; không train lại để chạy app.

Git giữ source, scene/assets, Markdown và evidence đã lọc. Private Release giữ archive mã hóa của SDK/license/config/data/APK/volumes; khóa tách riêng cần mang từ máy cũ. Cache và venv tạo lại. Không chứa token đăng nhập GitHub.

Kiểm clone không khởi chạy dịch vụ:

```powershell
git lfs install
git lfs pull
python scripts/transfer/verify_checkout.py
```

Unity6000.6.0f1/URP17.6/EasyAR4003.2 trên Honor; không ARCore. Pump chỉ mock/simulator, không kích phần cứng thật. Các kết quả test/performance lịch sử phải đối chiếu đúng artifact, không coi checkpoint này là release đã nghiệm thu.
