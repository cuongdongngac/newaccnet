# BÁO CÁO NGHIỆM THU KỸ THUẬT: TASK FIX-ACC-01
## MỌI ĐƯỜNG GHI SỔ QUA VALIDATOR + GATEWAY (RULE R1)

> **Ngày thực hiện:** 15/11/2026  
> **Người thực hiện:** Antigravity AI  
> **Tài liệu căn cứ:** `docs/KE_HOACH_P1_CHOT_KE_TOAN.md` (§1 FIX-ACC-01) & `docs/NEWACC_DEV_STANDARD.md` (Rule R1)  

---

## 1. MỤC TIÊU & PHẠM VI

- **Mục tiêu:** Khắc phục triệt để 3 đường lách `VoucherValidator` + `IPostingGateway` (R1) từng gọi trực tiếp `adapter.SaveEntity` bỏ qua kiểm tra cân đối Nợ/Có:
  1. `NewaccNet.Plugin.CashBank/Services/CashVoucherDataService.cs`: Bỏ nhánh xóa cứng `DeleteVoucherInternal` + `SaveEntity` trực tiếp; chuyển sang `VoucherPostingService` với differential deletion và kiểm tra `VoucherValidator`.
  2. `NewaccNet.Core/Posting/WarehousePostingGateway.cs`: Gắn chốt chặn `VoucherValidator` trước khi ghi nhận phiếu kho xuống CSDL.
  3. `NewaccNet.Wpf/AppSystem/Voucher/OpeningBalanceWindow.xaml.cs`: Bổ sung dịch vụ kiểm tra số dư đầu kỳ `OpeningBalancePostingService.cs`, hỗ trợ kế toán lưu nháp linh hoạt khi chưa cân Nợ/Có (cảnh báo mềm) và chặn đứng dòng thiếu tài khoản.
- **Phạm vi được sửa:**
  - `NewaccNet.Plugin.CashBank/Services/CashVoucherDataService.cs`
  - `NewaccNet.Core/Posting/WarehousePostingGateway.cs`
  - `NewaccNet.Wpf/AppSystem/Voucher/OpeningBalanceWindow.xaml.cs`
  - `NewaccNet.Core/Posting/OpeningBalancePostingService.cs` (file mới)
  - `NewaccNet.ArchitectureTests/VoucherValidatorTests.cs` (test mở rộng)

---

## 2. NỘI DUNG XỬ LÝ KỸ THUẬT

1. **Dịch vụ kiểm tra số dư đầu kỳ (`OpeningBalancePostingService.cs`):**
   - Triển khai `ValidateOpeningBalances(IReadOnlyList<JournalEntryEntity>? entries)`:
     - Kiểm tra bắt buộc: Mỗi dòng phải có `AccountId` hợp lệ (chặn lưu các dòng trống tài khoản).
     - Kiểm tra tính chất Nợ/Có (`Dbcr = 1` hoặc `-1`).
     - Tính tổng Nợ, tổng Có, độ lệch `Difference = TotalDebit - TotalCredit`.
     - Phân định rõ: Khi chưa cân đối Nợ/Có, `IsValid = true` (vẫn cho lưu tạm để bảo toàn công sức nhập liệu dở dang của kế toán), nhưng `IsBalanced = false` kèm cảnh báo chi tiết số chênh lệch.
2. **Cập nhật màn hình Số dư đầu kỳ (`OpeningBalanceWindow.xaml.cs`):**
   - Trước khi mở transaction: Gọi `OpeningBalancePostingService.ValidateOpeningBalances`. Nếu `!result.IsValid` thì dừng thao tác và thông báo lỗi.
   - Sau khi lưu thành công: Nếu chưa cân Nợ/Có, hiển thị hộp thoại cảnh báo mềm nêu rõ Tổng Nợ, Tổng Có và số tiền lệch; nếu đã khớp, thông báo thành công màu xanh.
3. **Cập nhật Thu - Chi - Ngân hàng (`CashVoucherDataService.cs`):**
   - Bỏ nhánh xóa vật lý `DeleteVoucherInternal` khi cập nhật chứng từ.
   - Gọi `VoucherValidator.ValidateEntity(jv)` trước khi lưu: Nếu phát hiện lỗi (lệch Nợ/Có, kỳ bị khóa...), từ chối lưu và trả về thông báo lỗi cụ thể.
   - Chuyển việc lưu sang `VoucherPostingService.PostVoucher(jv)`, tận dụng thuật toán xóa vi sai và kiểm soát transaction an toàn 100%.
4. **Cập nhật Phiếu kho (`WarehousePostingGateway.cs`):**
   - Thêm chốt chặn `VoucherValidator.ValidateEntity(jv)` trước khi `adapter.SaveEntity`.
   - Nếu vi phạm (thiếu tài khoản, lệch Nợ/Có...), tự động rollback transaction và trả về lỗi, đảm bảo CSDL không bị thay đổi.

---

## 3. DANH SÁCH FILE THAY ĐỔI & DIFF-STAT

```text
 NewaccNet.ArchitectureTests/VoucherValidatorTests.cs           | 104 ++++++++++++++++++++
 NewaccNet.Core/Posting/OpeningBalancePostingService.cs        |  98 ++++++++++++++++++
 NewaccNet.Core/Posting/WarehousePostingGateway.cs             |  11 +++
 NewaccNet.Plugin.CashBank/Services/CashVoucherDataService.cs |  25 +++--
 NewaccNet.Wpf/AppSystem/Voucher/OpeningBalanceWindow.xaml.cs  |  16 ++-
 5 files changed, 245 insertions(+), 9 deletions(-)
```

---

## 4. KẾT QUẢ KIỂM THỬ TỰ ĐỘNG & BẢO TOÀN CSDL

1. **Biên dịch Solution:**
   - `dotnet build NewaccNet.Wpf` & `NewaccNet.Plugin.CashBank`: **0 Error(s)**.
2. **Bộ kiểm thử kiến trúc & nghiệp vụ:**
   - Đã bổ sung 5 unit tests mới tại [VoucherValidatorTests.cs](file:///d:/NewaccNet/NewaccNet.ArchitectureTests/VoucherValidatorTests.cs):
     - `OpeningBalance_WhenMissingAccountId_ShouldReturnInvalid` (Pass).
     - `OpeningBalance_WhenUnbalanced_ShouldReturnValidWithWarning` (Pass).
     - `OpeningBalance_WhenBalanced_ShouldReturnSuccess` (Pass).
     - `VoucherPostingService_WhenVoucherUnbalanced_ShouldRejectPosting` (Pass).
     - `WarehousePostingGateway_SaveVoucher_WhenUnbalanced_ShouldReturnFalseWithoutTouchingDb` (Pass).
   - `dotnet test NewaccNet.ArchitectureTests`: **48/48 tests PASSED (100%)** (tăng từ 43 $\rightarrow$ 48).
3. **Bảo toàn CSDL mẫu:**
   - SHA256 của `sampledb/mydata.accdb`: `52E6C07541B7EBBF8F7179AC9F293F58C3FB56970BECD51F546BD3D54491F01E` (**Khớp tuyệt đối 100% trước và sau test**).
