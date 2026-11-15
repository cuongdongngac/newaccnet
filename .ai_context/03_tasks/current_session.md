# Bàn giao phiên 15/11/2026 (Hoàn thành PRE-01 & FIX-ACC-01 Chốt Cân Đối Kế Toán)
> Quy tắc file này: cuối mỗi phiên AI tự tóm tắt và ghi đè; đầu phiên sau đọc file này + `docs/NEWACC_DEV_STANDARD.md` trước, không quét lại toàn bộ repo.

## 1. Định hướng chỉ đạo từ Chủ dự án (15/11/2026)
- **Sản phẩm bình dân:** Giữ chi phí phát triển và tài nguyên phần cứng thấp nhất. Không chạy theo hoàn hảo thiết kế hay "bẫy kiến trúc" (over-engineering).
- **Thực dụng:** Tập trung cốt lõi vào sự đúng đắn của số liệu kế toán, không làm hỏng dữ liệu, dễ dùng, dễ bảo trì.
- **Linh hoạt thực chiến:** Phân biệt rõ Cảnh báo mềm (khi lưu tạm/nhập dở để kế toán không mất công gõ) và Chặn cứng (khi ghi sổ vào sổ cái/báo cáo tài chính).
- **Tuân thủ kỷ luật task:** Mỗi task 1 commit, 1 báo cáo, chỉ sửa đúng file cho phép.

## 2. Đã hoàn thành trong phiên này
1. **TASK-GIT (Gom commit phân tách working tree tồn đọng)**: Đã tạo 4 commits riêng biệt (`f5a211a`, `5b3adcf`, `d7a3a4f`, `bb1c7fe`), đưa repo về trạng thái sạch 100%.
2. **Task PRE-01 [KHẨN] (Bỏ fallback ghi nhầm vào `template.accdb`)**: Commit `3048775`. Nghiệm thu: `docs/BAO_CAO_NGHIEM_THU_TASK_PRE01.md`.
3. **Task FIX-ACC-01 [KHẨN] (Mọi đường ghi sổ qua validator + gateway - R1)**:
   - Tạo mới `NewaccNet.Core/Posting/OpeningBalancePostingService.cs` kiểm tra số dư đầu kỳ: Chặn dòng thiếu tài khoản, hỗ trợ lưu tạm khi chưa cân kèm cảnh báo mềm số tiền lệch.
   - Cập nhật `OpeningBalanceWindow.xaml.cs`: Kết nối dịch vụ kiểm tra trước khi ghi nhận.
   - Cập nhật `CashVoucherDataService.cs`: Bỏ xóa vật lý `DeleteVoucherInternal`, đưa việc ghi sổ qua `VoucherValidator` + `VoucherPostingService`.
   - Cập nhật `WarehousePostingGateway.cs`: Gắn chốt chặn `VoucherValidator` trước khi ghi nhận phiếu kho.
   - Bổ sung 5 unit tests vào `VoucherValidatorTests.cs`: Toàn bộ 48/48 tests PASSED (100%).
   - Nghiệm thu: `docs/BAO_CAO_NGHIEM_THU_TASK_FIX_ACC_01.md`.

## 3. Trạng thái Solution Hiện tại
- **Solution:** `NewaccNet.slnx` (19 projects).
- **Biên dịch:** **0 Error(s)**.
- **Kiểm thử tự động:** `NewaccNet.ArchitectureTests` $\rightarrow$ **48/48 tests PASSED (100%)**.
- **Bảo toàn CSDL:** SHA256 `sampledb/mydata.accdb` = `52E6C07541B7EBBF8F7179AC9F293F58C3FB56970BECD51F546BD3D54491F01E` (nguyên vẹn tuyệt đối).

## 4. Kế hoạch Tiếp theo (Lộ trình P1)
1. **`FIX-ACC-02` [KHẨN]**: Bỏ xóa vật lý chứng từ đã ghi sổ; thêm cơ chế Unpost / Bút toán đảo (Reverse/Void) tôn trọng `Bookflag` (Rule R3).
2. **`TASK-RVX`**: Vá tồn đọng tài liệu review 15/11 (đính chính NR-01, NR-03, NR-04, khử cảnh báo CS0618/CS8602 NR-07).
