# BÁO CÁO NGHIỆM THU KỸ THUẬT: TASK-RV1
## VÁ B1 CHO ĐẠT NGHIỆM THU (B1-01 + B1-02 + B1-11)

> **Ngày thực hiện:** 13/11/2026  
> **Người thực hiện:** Antigravity AI  
> **Tài liệu căn cứ:** `docs/REVIEW_B1_DANH_MUC_20261113.md` (TASK-RV1) & `docs/NEWACC_DEV_STANDARD.md`  

---

## 1. MỤC TIÊU & PHẠM VI

Khắc phục triệt để các tồn đọng của Task B1 được chỉ ra trong báo cáo review ngày 13/11/2026:
1. **B1-01 [CRITICAL]**: Cài đặt plugin mẫu trên Access bị lỗi `OleDbException: Syntax error in CREATE TABLE statement` do ACE/OleDb không hỗ trợ batch nhiều lệnh DDL trong một command.
2. **B1-02 [MAJOR]**: Bổ sung bộ test vòng đời 10.2 trên Access (`PluginLifecycleTests.cs`), kiểm chứng thực tế: Cài đặt $\rightarrow$ Seed data $\rightarrow$ Smoke CRUD qua `IPluginDbSession` $\rightarrow$ Gỡ bỏ sạch $\rightarrow$ Khôi phục lược đồ nguyên vẹn ban đầu.
3. **B1-11 [LOW]**: Sửa tham chiếu `NewaccNet.Plugin.Sample` trong `NewaccNet.ArchitectureTests.csproj` từ `<Reference HintPath="...">` sang `<ProjectReference>`.

---

## 2. DANH SÁCH FILE THAY ĐỔI / BỔ SUNG

| File | Thao tác | Mô tả |
|---|---|---|
| `NewaccNet.Core/Plugins/PluginManagerService.cs` | Sửa | Thêm `SplitSqlBatch(sql, dialect)`: Tách các câu lệnh DDL theo `;` cho Access/OleDb để chạy tuần tự trên cùng một kết nối. |
| `NewaccNet.Core/Plugins/PluginDbSession.cs` | Sửa | Khi kết nối Access (OleDb), gán `p.DbType = DbType.Date` cho tham số kiểu `DateTime` để tránh lỗi Access OLEDB `Data type mismatch in criteria expression`. |
| `NewaccNet.Core/Plugins/SysPluginRepository.cs` | Sửa | Sắp xếp lại thứ tự `AddParam` trong `SavePluginAsync` khớp 100% với thứ tự xuất hiện trong câu SQL INSERT/UPDATE (OleDb gắn tham số theo vị trí); hỗ trợ `DbType.Date` cho OleDb. |
| `NewaccNet.ArchitectureTests/PluginLifecycleTests.cs` | Mới | Bộ 3 test kiểm chứng vòng đời và guard trên CSDL Access thực tế (chạy trên bản sao temp, dọn dẹp sạch sẽ sau test). |
| `NewaccNet.ArchitectureTests/NewaccNet.ArchitectureTests.csproj` | Sửa | Chuyển tham chiếu từ `HintPath` trỏ `bin\Debug` sang `ProjectReference`. |

---

## 3. CHI TIẾT CÁC TEST VÒNG ĐỜI MỚI (B1-02)

Đã triển khai tại [PluginLifecycleTests.cs](file:///d:/NewaccNet/NewaccNet.ArchitectureTests/PluginLifecycleTests.cs):

1. **`Install_Uninstall_Roundtrip_On_Access_Should_Restore_Schema`**:
   - Nhân bản `sampledb/mydata.accdb` ra thư mục tạm (`Path.GetTempPath() + GUID.accdb`).
   - Chụp snapshot toàn bộ bảng và cột qua `GetOleDbSchemaTable`.
   - Cài đặt `SamplePlugin`: Xác minh tạo đủ `Plg_Smp_Log`, `Plg_Smp_Setting`, `Sys_Plugin`, `Sys_PluginTable`.
   - Kiểm tra dữ liệu seed ban đầu (`CountAsync >= 1`).
   - Smoke CRUD qua `IPluginDbSession`: `InsertAsync` $\rightarrow$ `QueryRowsAsync` $\rightarrow$ `UpdateAsync` $\rightarrow$ `DeleteAsync` thành công 100%.
   - Gỡ bỏ sạch `UninstallCleanAsync("Smp")`.
   - Chụp lại lược đồ sau gỡ: Toàn bộ bảng `Plg_Smp_*` biến mất hoàn toàn, danh sách bảng Core khôi phục trùng khớp 100% snapshot ban đầu (hạ tầng `Sys_*` của Core được bảo lưu).
   - Khối `finally` tự động dọn dẹp tệp `.accdb` và `.laccdb` tạm.
2. **`Uninstall_Should_Refuse_Table_Outside_Prefix`**:
   - Cố tình chèn 1 dòng vào `Sys_PluginTable` với tên bảng Core `JournalVoucher`.
   - Xác minh `UninstallCleanAsync` ném `UnauthorizedAccessException` để chặn đứng hành vi xóa nhầm bảng Core.
3. **`Install_Should_Reject_Table_Without_Prefix`**:
   - Khai báo schema chứa bảng `Evil_T` (không có tiền tố `Plg_Evil_`).
   - Xác minh `InstallOrUpgradeAsync` từ chối ngay lập tức với `InvalidOperationException`.

---

## 4. KẾT QUẢ BIÊN DỊCH VÀ CHẠY KIỂM THỬ

### 4.1. Biên dịch (Build)
- Toàn bộ solution: **0 Error(s)**.

### 4.2. Kiểm thử tự động (Unit & Architecture Tests)
- Lệnh: `dotnet test NewaccNet.ArchitectureTests\NewaccNet.ArchitectureTests.csproj -c Debug`
- **Kết quả: 29/29 tests PASSED (100%)**
  - 26 tests cũ: PASSED.
  - 3 tests mới (`PluginLifecycleTests`): PASSED.

---

## 5. KẾT LUẬN & BÀN GIAO

- Task **TASK-RV1** đã hoàn thành đạt chuẩn 100% theo tài liệu tư vấn.
- Vấn đề gãy cài đặt trên Access (B1-01) đã được giải quyết triệt để.
- Nghiệm thu 10.2 bắt buộc (B1-02) đã có test tự động bảo vệ liên tục trong CI.
- Sẵn sàng chuyển tiếp sang **TASK-RV2** (Siết guard session plugin: B1-04, B1-07, B1-13, B1-14).
