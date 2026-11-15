# Bàn giao phiên 15/11/2026 (Hoàn thành TASK-GIT & Task PRE-01 Chặn Ghi Đè Seed DB)
> Quy tắc file này: cuối mỗi phiên AI tự tóm tắt và ghi đè; đầu phiên sau đọc file này + `docs/NEWACC_DEV_STANDARD.md` trước, không quét lại toàn bộ repo.

## 1. Định hướng chỉ đạo từ Chủ dự án (15/11/2026)
- **Sản phẩm bình dân:** Giữ chi phí phát triển và tài nguyên phần cứng thấp nhất. Không chạy theo hoàn hảo thiết kế hay "bẫy kiến trúc" (over-engineering).
- **Thực dụng:** Tập trung cốt lõi vào sự đúng đắn của số liệu kế toán, không làm hỏng dữ liệu, dễ dùng, dễ bảo trì.
- **Tuân thủ kỷ luật task:** Mỗi task 1 commit, 1 báo cáo, chỉ sửa đúng file cho phép.

## 2. Đã hoàn thành trong phiên này
1. **TASK-GIT (Gom commit phân tách working tree tồn đọng)**:
   - Commit 1 `f5a211a`: `feat(plugin): B1 + RV1-RV3 clean-core plugin manager, generic db session, lifecycle tests and security guards`
   - Commit 2 `5b3adcf`: `feat(master-data): DM01 + RV4 master data 2-row reference Excel import standardization and sync`
   - Commit 3 `d7a3a4f`: `feat(ai-platform): Task A1 NewaccNet.AI.Platform core 8-step pipeline, openrouter gateway and test suite`
   - Commit 4 `bb1c7fe`: `docs: architecture standards, P1 accounting plan, review 15/11 and spec v5 updates`
   - Đưa working tree về trạng thái sạch 100% trước khi sửa code mới.
2. **Task PRE-01 [KHẨN] (Bỏ fallback ghi nhầm vào `template.accdb`)**:
   - Sửa đúng 1 file duy nhất `NewaccNet.Wpf/AppSystem/AI/OfficeStudioWindow.xaml.cs`.
   - `GetEffectiveDbPath()`: Xóa hoàn toàn nhánh fallback `template.accdb`, trả về `string.Empty` khi chưa cấu hình CSDL.
   - Thêm `TryGetEffectiveDbPath(out string dbPath)`: Bật cảnh báo và hỏi mở `DbConfigWindow` nếu chưa chọn CSDL.
   - Thay thế toàn bộ 6 điểm gọi nạp dữ liệu danh mục để ngắt thao tác ghi nếu chưa có CSDL hợp lệ.
   - Báo cáo: `docs/BAO_CAO_NGHIEM_THU_TASK_PRE01.md`.

## 3. Trạng thái Solution Hiện tại
- **Solution:** `NewaccNet.slnx` (19 projects).
- **Biên dịch:** **0 Error(s)**.
- **Kiểm thử tự động:** `NewaccNet.ArchitectureTests` $\rightarrow$ **43/43 tests PASSED (100%)**.
- **Bảo toàn CSDL:** SHA256 `sampledb/mydata.accdb` = `52E6C07541B7EBBF8F7179AC9F293F58C3FB56970BECD51F546BD3D54491F01E` (nguyên vẹn).

## 4. Kế hoạch Tiếp theo (Lộ trình P1)
1. **`TASK-RVX`**: Đính chính tài liệu báo cáo (NR-01, NR-03, NR-04), khử cảnh báo CS0618/CS8602 (NR-07), sửa regex PII (A1-N5b).
2. **`FIX-ACC-01` [KHẨN]**: Bịt 3 đường lách `VoucherValidator` + `IPostingGateway` (R1) tại CashBank, Warehouse và Số dư đầu kỳ.
