# BÁO CÁO NGHIỆM THU KỸ THUẬT: TASK-RV4
## VÁ NÚT CHUẨN HÓA EXCEL LŨY ĐẲNG, KHỚP ALIAS VÀ CỜ CÔNG NỢ (DM-02 + DM-03 + DM-05)

> **Ngày thực hiện:** 14/11/2026  
> **Người thực hiện:** Antigravity AI  
> **Tài liệu căn cứ:** `docs/REVIEW_B1_DANH_MUC_20261113.md` (TASK-RV4) & `docs/NEWACC_DEV_STANDARD.md`

---

## 1. MỤC TIÊU & PHẠM VI

Khắc phục triệt để các vấn đề trong luồng Nhập/Xuất Excel và Quản lý Danh mục:
1. **DM-02 [MAJOR]**: Nút "Chuẩn hóa" bấm nhiều lần làm chèn liên tiếp các dòng tiêu đề, đẩy dòng tiêu đề cũ xuống thành dữ liệu và nhập bản ghi rác `Id = "[Id]"` vào CSDL.
2. **DM-03 [MEDIUM]**: Khắc phục việc reset cờ `Syncronizeflag = false` khi cập nhật `DebtType` trên đường LLBLGen và đồng bộ hành vi với đường OleDb.
3. **DM-05 [MEDIUM]**: Khắc phục lỗi `Contains` trong alias header (ví dụ "hotel" bị map nhầm vào "tel" $\rightarrow$ `Phonenumber`) và cơ chế cắt ngắn chuỗi `MaxLength` âm thầm.

---

## 2. CHI TIẾT CÁC THAY ĐỔI KỸ THUẬT

### 2.1. Chuẩn hóa Lũy đẳng & Chống rác dữ liệu (DM-02)
- **`NewaccNet.Wpf/AppSystem/AI/OfficeImport/CategoryHeaderSuggester.cs`**:
  - Bổ sung guard lũy đẳng trong `InsertStandardRows`: Nếu dòng 0 đã có ít nhất một thẻ kỹ thuật `[FieldKey]`, tự động chuyển hướng sang `AutoSuggestHeaders` (chỉ cập nhật/đồng bộ nhãn) thay vì chèn thêm dòng mới.
  - Giới hạn số cột tối đa 50 khi format để tránh lặp vô tận trên các sheet có định dạng mở rộng.
- **`NewaccNet.Wpf/AppSystem/AI/OfficeStudioWindow.xaml.cs`**:
  - Chuyển toàn bộ 3 điểm gọi nút/menu "Chuẩn hóa" (`BtnAutoSuggestCurrentCategory_Click`, `MenuSuggestDebtTypeHeaders_Click`, `MenuSuggestCostObjectHeaders_Click`) sang gọi trực tiếp `AutoSuggestHeaders`.
- **`NewaccNet.Wpf/AppSystem/AI/OfficeImport/CategorySheetReader.cs`**:
  - Bổ sung `.Trim('[', ']', ' ')` khi chuẩn hóa giá trị cột khóa chính để lọc dòng tiêu đề cũ sót lại. Dù người dùng dán file có lẫn dòng `[Id]`, `[CustomerName]` thì reader vẫn phát hiện và loại bỏ an toàn.

### 2.2. Đồng bộ cờ công nợ `Syncronizeflag` (DM-03)
- **`NewaccNet.Wpf/AppSystem/AI/OfficeImport/CategoryUpsertService.cs`**:
  - Trong `UpsertDebtTypes` (đường LLBLGen Adapter): Chuyển lệnh gán `debtType.Syncronizeflag = false;` vào bên trong khối `if (!exists)`.
  - Kết quả: Khi cập nhật một `DebtType` đã tồn tại, cờ đồng bộ được giữ nguyên, thống nhất hoàn toàn với đường OleDb.

### 2.3. Khớp Bí danh Thông minh & Xử lý Độ dài Chuỗi (DM-05)
- **`NewaccNet.Contracts/MasterData/MasterDataImportSchemas.cs`**:
  - Loại bỏ hoàn toàn việc dùng `norm.Contains(aNorm)`.
  - **Ưu tiên 1**: Khớp chính xác hoàn toàn (`norm == aNorm`), sắp xếp danh sách alias theo độ dài giảm dần để ưu tiên các cụm từ đầy đủ (ví dụ: "mã khách hàng" được khớp trước "mã").
  - **Ưu tiên 2**: Khớp theo ranh giới từ (`StartsWith`, `EndsWith`, chứa cụm từ giữa 2 khoảng trắng) với các alias có độ dài $\ge 3$ ký tự.
  - Kết quả: "hotel" không bao giờ bị map vào `Phonenumber` (chứa "tel"), "mã kho" không bị map vào `Id` của `Partner`.
- **`NewaccNet.Wpf/AppSystem/AI/OfficeImport/CategorySheetReader.cs`**:
  - Nếu cột khóa chính (`IsPrimaryKey`) vượt quá `MaxLength`: Ghi lỗi (Error) vào danh sách và bỏ qua dòng, ngăn chặn việc 2 mã khác nhau bị cắt cụt rồi gộp nhầm thành 1 mã.
  - Nếu cột thông thường vượt quá `MaxLength`: Ghi cảnh báo (Warning) thông báo rõ số dòng và số ký tự bị cắt ngắn.

---

## 3. BỔ SUNG KIỂM THỬ TỰ ĐỘNG

Tạo file mới [MasterDataImportTests.cs](file:///d:/NewaccNet/NewaccNet.ArchitectureTests/MasterDataImportTests.cs) gồm 2 test:
1. `MatchField_ExactAndBoundary_ShouldNotMatch_Substrings_Like_Hotel_To_Tel`:
   - Xác minh "hotel" trả về `null` (không map vào `Phonenumber`).
   - Xác minh "mã kho" trả về `null` (không map vào `Id` đối tác).
   - Xác minh các nhãn chuẩn ("mã đối tác", "mã khách hàng", "tel", "điện thoại", `[CustomerName]`) map chính xác 100%.
2. `MatchField_CostObject_And_DebtType_ShouldMatch_Correctly`:
   - Xác minh nhận diện chính xác các trường của `DebtType` và `CostObject`.

---

## 4. KẾT QUẢ BIÊN DỊCH VÀ CHẠY KIỂM THỬ

- Biên dịch solution: **0 Error(s)**.
- Kiểm thử tự động:
  ```text
  Passed! - Failed: 0, Passed: 35, Skipped: 0, Total: 35, Duration: 19 s - NewaccNet.ArchitectureTests.dll (net10.0)
  ```
- **35/35 tests PASSED (100%)**.

---

## 5. KẾT LUẬN

- **TASK-RV4** đã hoàn thành đạt chuẩn 100%.
- Cơ chế chuẩn hóa và nhập/xuất danh mục Excel hiện tại đã hoạt động lũy đẳng, an toàn và chống rác dữ liệu triệt để.
- Sẵn sàng chuyển sang **TASK-RV3** hoặc **TASK-RV5**.
