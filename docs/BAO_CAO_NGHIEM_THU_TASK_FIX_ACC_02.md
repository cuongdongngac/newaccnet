# BÁO CÁO NGHIỆM THU KỸ THUẬT: TASK FIX-ACC-02
## RULE HÀNH XỬ BẢO VỆ CHỨNG TỪ: CHỐNG XÓA CHỨNG TỪ ĐÃ GHI SỔ & THÊM CƠ CHẾ BỎ GHI SỔ (UNPOST)

> **Ngày thực hiện:** 15/11/2026  
> **Người thực hiện:** Antigravity AI  
> **Tài liệu căn cứ:** `docs/KE_HOACH_P1_CHOT_KE_TOAN.md` (§1 FIX-ACC-02) & `docs/NEWACC_DEV_STANDARD.md` (Rule R3)  

---

## 1. MỤC TIÊU & PHẠM VI

- **Mục tiêu:** Thiết lập quy tắc hành xử chuẩn kế toán (Rule R3) để bảo vệ số liệu, chống việc vô tình xóa mất chứng từ kế toán đã ghi sổ cái:
  1. Chứng từ đang ở trạng thái **Đã ghi sổ** (`Bookflag == true`): Chặn hành vi xóa trực tiếp trên cả danh sách chứng từ (`VoucherListView`) và màn hình chi tiết (`VoucherEntryWindow`). Nhắc nhở người dùng phải Bỏ ghi sổ trước khi muốn chỉnh sửa/xóa.
  2. Bổ sung cơ chế **Bỏ ghi sổ (Unpost) / Ghi sổ (Post)** linh hoạt: Người dùng có thể chuyển đổi trạng thái `Bookflag` ngay trên thanh công cụ của danh sách chứng từ (`VoucherListView`). Khi Ghi sổ (`Bookflag = true`), hệ thống bắt buộc kiểm tra tính cân đối Nợ = Có qua `VoucherValidator`.
  3. Cung cấp API `SetBookflag` và `SetBookflagAsync` tập trung tại `IVoucherPostingService` để tái sử dụng xuyên suốt toàn bộ hệ thống.
- **Phạm vi được sửa:**
  - `NewaccNet.Core/Posting/IVoucherPostingService.cs`
  - `NewaccNet.Wpf/AppSystem/Voucher/VoucherListView.xaml`
  - `NewaccNet.Wpf/AppSystem/Voucher/VoucherListView.xaml.cs`
  - `NewaccNet.Wpf/AppSystem/Voucher/VoucherEntryWindow.xaml.cs`
  - `NewaccNet.ArchitectureTests/VoucherValidatorTests.cs`

---

## 2. NỘI DUNG XỬ LÝ KỸ THUẬT

1. **Bổ sung `SetBookflag` trong `IVoucherPostingService`:**
   - Khai báo và cài đặt `SetBookflag(int voucherId, bool targetBookflag)` và bản bất đồng bộ `SetBookflagAsync`.
   - Nếu `targetBookflag == true` (Ghi sổ): Tự động nạp chứng từ và kiểm tra qua `VoucherValidator.ValidateEntity`. Nếu chưa cân Nợ/Có hoặc kỳ đã khóa $\rightarrow$ Từ chối và trả về lý do cụ thể.
   - Nếu `targetBookflag == false` (Bỏ ghi sổ): Chuyển `Bookflag = false` an toàn, rút chứng từ khỏi sổ cái và báo cáo tài chính.
2. **Cập nhật Giao diện Danh sách Chứng từ (`VoucherListView.xaml(.cs)`):**
   - Thêm nút **"Ghi sổ / Bỏ ghi sổ"** trên thanh công cụ (`ToolBarControl`).
   - Xử lý sự kiện `BtnTogglePost_Click`: Hỏi xác nhận và gọi `SetBookflag`, tự động cập nhật lại lưới hiển thị.
   - Xử lý `BtnDelete_Click`: Kiểm tra `selected.Bookflag`. Nếu `true`, bật cảnh báo và chặn xóa; chỉ cho phép xóa khi chứng từ đang ở trạng thái Chưa ghi sổ (`false`).
3. **Cập nhật Màn hình Nhập Chứng từ (`VoucherEntryWindow.xaml.cs`):**
   - Xử lý `BtnDeleteVoucher_Click`: Kiểm tra `_currentVoucher.Bookflag`. Nếu chứng từ đang ghi sổ, cảnh báo và chặn xóa khỏi lô nhập.

---

## 3. DANH SÁCH FILE THAY ĐỔI & DIFF-STAT

```text
 NewaccNet.ArchitectureTests/VoucherValidatorTests.cs         | 20 +++++++++++++++++
 NewaccNet.Core/Posting/IVoucherPostingService.cs             | 89 +++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++
 NewaccNet.Wpf/AppSystem/Voucher/VoucherEntryWindow.xaml.cs   | 14 ++++++++++++
 NewaccNet.Wpf/AppSystem/Voucher/VoucherListView.xaml         |  1 +
 NewaccNet.Wpf/AppSystem/Voucher/VoucherListView.xaml.cs      | 73 ++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++++
 5 files changed, 197 insertions(+)
```

---

## 4. KẾT QUẢ KIỂM THỬ TỰ ĐỘNG & BẢO TOÀN CSDL

1. **Biên dịch:**
   - Solution build: **0 Error(s)**.
2. **Bộ kiểm thử tự động:**
   - Đã bổ sung các unit tests kiểm chứng `SetBookflag`:
     - `SetBookflag_WhenVoucherIdInvalid_ShouldReturnError` (Pass).
     - `SetBookflag_WhenVoucherNotFound_ShouldReturnError` (Pass).
   - `dotnet test NewaccNet.ArchitectureTests`: **50/50 tests PASSED (100%)** (tăng từ 48 $\rightarrow$ 50).
3. **Bảo toàn CSDL mẫu:**
   - SHA256 `sampledb/mydata.accdb`: `52E6C07541B7EBBF8F7179AC9F293F58C3FB56970BECD51F546BD3D54491F01E` (khớp tuyệt đối).
