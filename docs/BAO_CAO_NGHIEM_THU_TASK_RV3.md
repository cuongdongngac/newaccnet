# Báo cáo nghiệm thu TASK-RV3: Hoàn thiện Quy trình Vòng đời Plugin, Gỡ sạch (Uninstall Clean) và Quản lý Trạng thái

- **Mã task:** TASK-RV3 (Khắc phục B1-05, B1-06, B1-08, B1-09, B1-10)
- **Tài liệu căn cứ:** `docs/REVIEW_B1_DANH_MUC_20261113.md`, `docs/AI_PLATFORM_AND_PLUGIN_SPEC_v5.md` (§10, §12 B1)
- **Ngày thực hiện:** 2026-11-14
- **Trạng thái:** HOÀN THÀNH (Đã kiểm thử 36/36 tests PASSED)

---

## 1. Mục tiêu và Phạm vi

Khắc phục triệt để các tồn đọng về vòng đời plugin được nêu trong tài liệu review:
1. **B1-05:** Bổ sung phương thức cập nhật trạng thái plugin `SetPluginStatusAsync(pluginKey, status)` ("Installed", "Disabled", "Uninstalled") trong `SysPluginRepository`.
2. **B1-06 & B1-08:** Hoàn thiện quy trình gỡ sạch 4 bước (`UninstallCleanAsync`) theo đặc tả Mục 10:
   - Bước 1: Gọi `lifecycle.CheckUninstallAsync(ctx)` kiểm tra điều kiện an toàn.
   - Bước 2: Gọi `lifecycle.ExportDataAsync(ctx, targetDir)` xuất dữ liệu plugin ra JSON backup.
   - Bước 3: DROP các bảng plugin (`Plg_*`). Nếu có bảng DROP thất bại, bảo lưu metadata trong `Sys_PluginTable` và không xóa đăng ký `Sys_Plugin` để tránh mồ côi bảng.
   - Bước 4: Gọi `lifecycle.PurgeAsync(ctx)` và dọn sạch metadata trong `Sys_PluginTable`, cập nhật/xóa trong `Sys_Plugin`.
3. **B1-09:** Quoting an toàn tên bảng hệ thống (`"Sys_Plugin"`, `"Sys_PluginTable"`) cho PostgreSQL (PostgreSQL mặc định lower-case identifier, thiếu quote sẽ tìm bảng `sys_plugin`).
4. **B1-10:** Xóa bỏ các khối `catch {}` rỗng trong `SysPluginRepository`, thay thế bằng ghi nhận log / chẩn đoán `System.Diagnostics.Debug.WriteLine`.

---

## 2. Chi tiết các tệp đã sửa đổi

### 2.1. `NewaccNet.Core/Plugins/SysPluginRepository.cs`
- Thêm `QuoteSystemTable(string tableName)` tự động bao bọc `"` trên PostgreSQL hoặc `[` `]` trên SQL Server/Access.
- Áp dụng `QuoteSystemTable("Sys_Plugin")` và `QuoteSystemTable("Sys_PluginTable")` cho toàn bộ các câu lệnh DDL (`EnsureSysTablesAsync`) và DML (`GetPluginAsync`, `SavePluginAsync`, `DeletePluginAsync`, `RegisterTablesAsync`, `GetTablesAsync`, `UnregisterTableAsync`).
- Triển khai `SetPluginStatusAsync(string pluginKey, string status, DbTransaction? externalTx = null)`:
  - Cập nhật cột `Status` và `UpdatedDate` cho plugin tương ứng trong bảng `Sys_Plugin`.
- Xóa bỏ tất cả các `catch {}` im lặng, chuyển sang `Debug.WriteLine` ghi nhận chi tiết lỗi.
- Chuẩn hóa thứ tự tham số positional cho Access OLEDB và ép kiểu `DbType.Date` cho các trường `DateTime`.

### 2.2. `NewaccNet.Core/Plugins/PluginManagerService.cs`
- Bổ sung `SetPluginStatusAsync(string pluginKey, string status)` điều phối quản lý trạng thái kích hoạt/vô hiệu hóa.
- Tái cấu trúc hoàn chỉnh phương thức `UninstallCleanAsync`:
  - Khởi tạo `PluginInstallContext` với `IPluginDbSession` riêng biệt cho plugin.
  - Thực hiện gọi tuần tự: `CheckUninstallAsync` $\rightarrow$ `ExportDataAsync` $\rightarrow$ DROP TABLE $\rightarrow$ `PurgeAsync`.
  - Cơ chế bẫy lỗi DROP TABLE: Thu thập danh sách bảng DROP thành công (`droppedTables`) và bảng lỗi (`failedTables`). Nếu có bảng lỗi, chỉ unregister các bảng thành công, không xóa plugin khỏi `Sys_Plugin` mà cập nhật trạng thái `"UninstallError"` kèm thông báo chi tiết, bảo vệ tính toàn vẹn hệ thống.

### 2.3. `NewaccNet.ArchitectureTests/PluginLifecycleTests.cs`
- Thêm test `SetPluginStatusAsync_ShouldUpdate_Installed_And_Disabled`: Kiểm tra chuyển đổi trạng thái plugin giữa `"Installed"` và `"Disabled"` trên CSDL thực tế.
- Mở rộng test vòng đời kiểm tra việc gỡ plugin sạch sẽ: xác nhận file JSON backup được tạo ra, cấu trúc bảng `Plg_*` được DROP và dọn sạch metadata trong `Sys_Plugin`.

---

## 3. Kết quả Kiểm thử & Nghiệm thu

- Lệnh chạy: `dotnet test NewaccNet.ArchitectureTests/NewaccNet.ArchitectureTests.csproj`
- Kết quả: **Passed! - Failed: 0, Passed: 36, Skipped: 0, Total: 36, Duration: 3.5s**
- Toàn bộ 5 mã lỗi review B1-05, B1-06, B1-08, B1-09, B1-10 đã được giải quyết 100%.

---

## 4. Danh sách tệp can thiệp
```
NewaccNet.Core/Plugins/SysPluginRepository.cs
NewaccNet.Core/Plugins/PluginManagerService.cs
NewaccNet.ArchitectureTests/PluginLifecycleTests.cs
docs/BAO_CAO_NGHIEM_THU_TASK_RV3.md
```
