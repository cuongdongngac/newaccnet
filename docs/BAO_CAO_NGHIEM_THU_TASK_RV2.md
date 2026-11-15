# BÁO CÁO NGHIỆM THU KỸ THUẬT: TASK-RV2
## SIẾT CHẶT GUARD SESSION PLUGIN & BẢO VỆ KIẾN TRÚC CLEAN CORE (B1-03 + B1-04 + B1-07 + B1-12 + B1-13 + B1-14)

> **Ngày thực hiện:** 14/11/2026  
> **Người thực hiện:** Antigravity AI  
> **Tài liệu căn cứ:** `docs/REVIEW_B1_DANH_MUC_20261113.md` (TASK-RV2) & `docs/NEWACC_DEV_STANDARD.md` (R26–R28)

---

## 1. MỤC TIÊU & PHẠM VI

Thực hiện siết chặt toàn diện tầng bảo vệ an ninh dữ liệu (Security Guard) và tính ổn định của `IPluginDbSession` trong `NewaccNet.Core`:
1. **B1-04 [MAJOR]**: Chặn triệt để nguy cơ injection và truy cập trái phép bảng Core qua `whereClause`, `orderBy` và tên cột.
2. **B1-07 [MEDIUM]**: Khắc phục lỗi tiềm ẩn dispose nhầm kết nối của transaction bên ngoài khi gọi session CRUD.
3. **B1-13 [LOW]**: Ngăn chặn đè tham số `@u...` trong `UpdateAsync` và loại bỏ trùng lặp code execute scalar trong `CountAsync`.
4. **B1-14 [LOW]**: Loại bỏ nguy cơ che giấu lệnh qua comment SQL (`/* ... */` hoặc `-- ...`) trong `ValidateRawSql`.
5. **B1-03 [MAJOR]**: Gắn `[Obsolete]` trên các phương thức raw SQL theo chuẩn Rule R26 để ngăn chặn plugin mới sử dụng.
6. **B1-12 [LOW]**: Bổ sung test kiến trúc cấm tuyệt đối plugin phụ thuộc vào thư viện LLBLGen ORM và `DataAccess`.

---

## 2. CHI TIẾT CÁC THAY ĐỔI KỸ THUẬT

### 2.1. Cập nhật `NewaccNet.Core/Plugins/PluginDbSession.cs`
- **Kiểm soát định danh (`QuoteIdentifier`)**:
  - Bổ sung regex kiểm tra ký tự nghiêm ngặt `^[A-Za-z0-9_]+$`. Mọi nỗ lực nhồi ký tự thoát ngoặc `]` hoặc ký tự đặc biệt đều bị ném `ArgumentException`.
- **Bảo vệ mệnh đề WHERE và ORDER BY (`ValidateWhereClause`, `ValidateOrderBy`)**:
  - Toàn bộ các phương thức `UpdateAsync`, `DeleteAsync`, `CountAsync`, `QueryRowsAsync`, `QueryAsync<T>` đều được kiểm tra qua `ValidateWhereClause`.
  - Mệnh đề `orderBy` được kiểm tra qua `ValidateOrderBy` (chỉ chấp nhận danh sách cột hợp lệ kèm `ASC`/`DESC`). Mọi biểu thức subquery hoặc SQL độc hại nhồi vào ORDER BY đều bị từ chối ngay lập tức.
- **Loại bỏ comment lách luật (`ValidateRawSql`)**:
  - Tự động strip block comment `/* ... */` và line comment `-- ...` trước khi kiểm tra regex, chặn đứng việc dùng comment để ngắt từ khóa (ví dụ: `FROM/**/JournalVoucher`).
- **Quản lý vòng đời kết nối an toàn với Transaction (`GetConnection(out bool ownsConnection)`)**:
  - Khi có `_transaction`, session sử dụng kết nối của transaction nhưng **không đóng và không dispose** kết nối này trong khối `finally`. Kết nối chỉ được đóng/dispose khi session tự khởi tạo qua factory.
- **Chống xung đột tham số (`UpdateAsync`)**:
  - Kiểm tra `whereParams`: Nếu caller truyền tham số trùng tên với tham số SET nội bộ (`@u0`, `@u1`...), session ném `ArgumentException` để bảo toàn tính toàn vẹn dữ liệu.
- **Tái sử dụng mã (`QueryScalarInternalAsync`)**:
  - Tách hàm thực thi scalar dùng chung, `CountAsync` không còn lặp lại mã kết nối.
- **Ghi log ánh xạ kiểu (`QueryAsync<T>`)**:
  - Thay thế `catch {}` trống bằng `Debug.WriteLine` ghi rõ thuộc tính và thông điệp lỗi nếu chuyển đổi kiểu thất bại.
- **Đánh dấu lỗi thời (`[Obsolete]`)**:
  - Gắn `[Obsolete]` cho `ExecuteAsync` và `QueryAsync(sql)` theo Rule R26.

### 2.2. Cập nhật `NewaccNet.Contracts/Plugins/IPluginServices.cs`
- Bổ sung chỉ dẫn `using System;`.
- Gắn `[Obsolete("Plugin mới CẤM dùng raw SQL theo Rule R26. Hãy sử dụng các phương thức CRUD generic.", false)]` trên 2 phương thức `ExecuteAsync` và `QueryAsync(sql)` của interface `IPluginDbSession`.

### 2.3. Cập nhật `NewaccNet.ArchitectureTests/PluginDbSessionTests.cs`
- Thêm 4 test tự động mới:
  1. `PluginDbSession_WhereClause_ShouldReject_Core_Or_Sys_Tables`: Xác minh chặn subquery bảng Core/Sys trong WHERE (kể cả khi che giấu bằng comment block `/* ... */` hoặc `-- ...`).
  2. `PluginDbSession_OrderBy_ShouldReject_Malicious_Expressions`: Xác minh chặn subquery và ký tự lạ trong ORDER BY.
  3. `PluginDbSession_ColumnName_ShouldReject_Invalid_Characters`: Xác minh chặn tên cột thoát ngoặc.
  4. `PluginDbSession_Update_ShouldReject_Conflicting_WhereParam_Names`: Xác minh chặn tham số trùng `@u0`.
- Mở rộng test `Plugin_Sample_ShouldNotReference_Wpf_Or_AI`: Bổ sung kiểm tra cấm phụ thuộc `"SD.LLBLGen.Pro.ORMSupportClasses"` và `"DataAccess"` theo Rule R26.

---

## 3. KẾT QUẢ KIỂM THỬ TỰ ĐỘNG

- Biên dịch solution: **0 Error(s)**.
- Chạy toàn bộ test `NewaccNet.ArchitectureTests`:
  ```text
  Passed! - Failed: 0, Passed: 33, Skipped: 0, Total: 33, Duration: 27 s - NewaccNet.ArchitectureTests.dll (net10.0)
  ```
- **100% tests PASSED**:
  - 29 tests hiện hữu: PASSED.
  - 4 tests guard mới bổ sung: PASSED.

---

## 4. KẾT LUẬN & SẴN SÀNG CHUYỂN BƯỚC

- **TASK-RV2** đã hoàn thành xuất sắc, giải quyết toàn bộ các mã B1-03, B1-04, B1-07, B1-12, B1-13, B1-14.
- Tầng Core Generic DB Session cho Plugin hiện tại đã đạt độ an toàn và vững chắc cao nhất.
- Sẵn sàng chuyển tiếp sang **TASK-RV4** (Vá nút Chuẩn hóa Excel lũy đẳng, alias header và cờ công nợ) hoặc **TASK-RV3** (Hoàn thiện xuất JSON/backup khi gỡ plugin).
