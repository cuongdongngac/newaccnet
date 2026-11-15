# BÁO CÁO NGHIỆM THU KỸ THUẬT: TASK PRE-01
## BỎ FALLBACK GHI NHẦM VÀO `TEMPLATE.ACCDB` (BẢO VỆ CSDL SEED MẪU)

> **Ngày thực hiện:** 15/11/2026  
> **Người thực hiện:** Antigravity AI  
> **Tài liệu căn cứ:** `docs/KE_HOACH_P1_CHOT_KE_TOAN.md` (§1 PRE-01) & `docs/NEWACC_DEV_STANDARD.md`  

---

## 1. MỤC TIÊU & PHẠM VI

- **Mục tiêu:** Chặn đứng nguy cơ nhiễm bẩn dữ liệu nhập vào file CSDL mẫu `template.accdb` của hệ thống khi người dùng mở màn hình Office Studio mà chưa cấu hình CSDL làm việc.
- **Hiện trạng trước sửa:** 
  - Tại `NewaccNet.Wpf/AppSystem/AI/OfficeStudioWindow.xaml.cs:961-969`, phương thức `GetEffectiveDbPath()` tự động fallback trả về file `template.accdb` trong thư mục chạy khi chưa chọn DB.
  - Cả 6 điểm gọi nạp dữ liệu danh mục (Vật tư, Đối tác, Khoản mục CP, Nội dung công nợ, Đối tượng CP...) đều dùng đường dẫn này để ghi dữ liệu trực tiếp vào file template.
- **Phạm vi được sửa:** Đúng 1 file duy nhất `NewaccNet.Wpf/AppSystem/AI/OfficeStudioWindow.xaml.cs`.

---

## 2. NỘI DUNG XỬ LÝ KỸ THUẬT

1. **Sửa `GetEffectiveDbPath()`:**
   - Xóa bỏ hoàn toàn nhánh fallback trỏ vào `template.accdb`. Khi `_databasePath` và cấu hình hệ thống `AccessFilePath` đều trống/không tồn tại, phương thức trả về `string.Empty`.
2. **Bổ sung `TryGetEffectiveDbPath(out string dbPath)`:**
   - Kiểm tra đường dẫn CSDL hợp lệ.
   - Nếu chưa cấu hình, hiển thị cảnh báo `MessageBox` hỏi người dùng có muốn mở cửa sổ `DbConfigWindow` để chọn CSDL hay không.
   - Nếu người dùng hủy hoặc không chọn CSDL, dừng toàn bộ thao tác, trả về `false` (không ghi bất cứ dữ liệu nào).
3. **Cập nhật 6 điểm gọi nạp dữ liệu:**
   - Điểm 1: `BtnSaveCategory_Click` (nạp danh mục tổng quát).
   - Điểm 2: `BtnPushToCostElement_Click` (Khoản mục Chi phí).
   - Điểm 3: `BtnPushToDebtType_Click` (Nội dung Công nợ).
   - Điểm 4: `BtnPushToCostObject_Click` (Đối tượng Chi phí).
   - Điểm 5: `BtnPushToInventoryItem_Click` (Vật tư - Hàng hóa).
   - Điểm 6: `BtnPushToPartner_Click` (Đối tác).
   - Cả 6 điểm gọi đều chuyển sang `if (!TryGetEffectiveDbPath(out var dbPath)) return;`.

---

## 3. DANH SÁCH FILE THAY ĐỔI & DIFF-STAT

```text
 NewaccNet.Wpf/AppSystem/AI/OfficeStudioWindow.xaml.cs | 36 ++++++++++++++++++++++++++++++------
 1 file changed, 30 insertions(+), 6 deletions(-)
```

---

## 4. KẾT QUẢ KIỂM THỬ & NGHIỆM THU

1. **Biên dịch Solution:**
   - `dotnet build NewaccNet.Wpf/NewaccNet.Wpf.csproj -c Debug`: **0 Error(s)**, 635 Warnings (toàn bộ là warning cũ của WPF/LLBLGen).
2. **Kiểm thử tự động:**
   - `dotnet test NewaccNet.ArchitectureTests -c Debug`: **Passed! - Failed: 0, Passed: 43, Skipped: 0, Total: 43**.
3. **Bảo toàn CSDL:**
   - Mã băm SHA256 của `sampledb/mydata.accdb`: `52E6C07541B7EBBF8F7179AC9F293F58C3FB56970BECD51F546BD3D54491F01E` (**Khớp tuyệt đối 100% trước và sau test**).
   - File `template.accdb` hoàn toàn không bị chạm tới khi chưa cấu hình CSDL.
