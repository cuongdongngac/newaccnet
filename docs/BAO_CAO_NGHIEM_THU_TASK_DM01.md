# BÁO CÁO NGHIỆM THU KỸ THUẬT: TASK-DM01
## CHUẨN HÓA DANH MỤC & NHẬP / XUẤT EXCEL THỐNG NHẤT

> **Mã task:** TASK-DM01  
> **Ngày báo cáo:** 14/11/2026 (Hồi tố quy trình theo PROC-01 trong `docs/REVIEW_B1_DANH_MUC_20261113.md`)  
> **Người thực hiện:** Antigravity AI Pair Programmer  
> **Người tiếp nhận / Chủ dự án:** pvcuong1965  
> **Tài liệu căn cứ:** `docs/NEWACC_DEV_STANDARD.md` (R6, R8, R16) & `docs/REVIEW_B1_DANH_MUC_20261113.md`

---

## 1. MỤC TIÊU & BỐI CẢNH

Chuẩn hóa luồng nhập liệu từ Excel và xuất dữ liệu danh mục cho 5 danh mục chính trong hệ thống:
1. Đối tượng công nợ (`Partner`)
2. Vật tư / Hàng hóa (`InventoryItem`)
3. Khoản mục chi phí (`CostElement`)
4. Đối tượng tập hợp chi phí (`CostObject`)
5. Loại công nợ (`DebtType`)

Mục tiêu kỹ thuật:
- Đồng nhất schema ánh xạ các cột dữ liệu theo định dạng chuẩn 2 dòng quy chiếu (`[FieldKey]` và Tiêu đề hiển thị).
- Cung cấp tính năng gợi ý tiêu đề tự động, đọc file Excel/Calc an toàn, kiểm tra trùng lặp khóa chính, loại bỏ dòng tổng cộng.
- Thêm chức năng Nhập/Xuất trực quan trên thanh Ribbon của cả 5 màn hình ListView danh mục.
- Tích hợp vào trung tâm xử lý dữ liệu `OfficeStudioWindow`.

---

## 2. DANH SÁCH TỆP CAN THIỆP & "ĐƯỢC SỬA"

### 2.1. Hợp đồng & Định nghĩa Schema (`NewaccNet.Contracts/MasterData/`)
- `MasterDataImportSchemas.cs`: Đăng ký và quản lý schema danh mục thông qua `MasterDataSchemaRegistry`.
- `PartnerImportSchema.cs`: Lược đồ chuẩn 8 cột thực thể Partner (`Id`, `CustomerName`, `Taxno`, `Address`, `Phonenumber`, `Faxnumber`, `Isemployee`, `Note`).
- `InventoryItemImportSchema.cs`: Lược đồ chuẩn Vật tư hàng hóa.
- `CostElementImportSchema.cs`: Lược đồ Khoản mục chi phí.
- `CostObjectImportSchema.cs`: Lược đồ Đối tượng tập hợp chi phí.
- `DebtTypeImportSchema.cs`: Lược đồ Loại công nợ.

### 2.2. Dịch vụ Xử lý Excel & Gợi ý (`NewaccNet.Wpf/AppSystem/AI/OfficeImport/`)
- `CategorySheetReader.cs`: Trích xuất dữ liệu bảng tính, tiền kiểm tra tính hợp lệ của khóa chính, lọc bỏ các dòng tiêu đề sót lại và dòng tổng cộng.
- `CategoryHeaderSuggester.cs`: Tự động nhận diện và đề xuất ánh xạ tiêu đề cột (hỗ trợ các alias kế toán phổ biến).
- `CategoryExportHelper.cs`: Xuất dữ liệu GridControl ra Excel với 2 dòng quy chiếu chuẩn.
- `CategoryUpsertService.cs`: Thực hiện cập nhật dữ liệu vào CSDL.

### 2.3. Giao diện Danh mục & Tương tác Ribbon
- `CostElementListView.xaml` / `.xaml.cs`
- `CostObjectListView.xaml` / `.xaml.cs`
- `DebtTypeListView.xaml` / `.xaml.cs`
- `InventoryItemListView.xaml` / `.xaml.cs`
- `PartnerListView.xaml` / `.xaml.cs`
- `OfficeStudioWindow.xaml` / `.xaml.cs`
- `InventoryItemExtractWindow.xaml.cs`
- `PartnerExtractWindow.xaml.cs`

### 2.4. Kiểm thử Tự động
- `NewaccNet.ArchitectureTests/MasterDataImportTests.cs`: Kiểm tra tính lũy đẳng của gợi ý tiêu đề và tính chính xác của thuật toán so khớp alias.

---

## 3. THỐNG KÊ THAY ĐỔI (`git diff --stat`)

```text
 NewaccNet.Contracts/MasterData/CostElementImportSchema.cs          |  30 ++
 NewaccNet.Contracts/MasterData/CostObjectImportSchema.cs           |  30 ++
 NewaccNet.Contracts/MasterData/DebtTypeImportSchema.cs             |  30 ++
 NewaccNet.Contracts/MasterData/InventoryItemImportSchema.cs       |  35 +++
 NewaccNet.Contracts/MasterData/MasterDataImportSchemas.cs          | 120 ++++++++
 NewaccNet.Contracts/MasterData/PartnerImportSchema.cs              |  35 +++
 NewaccNet.Wpf/AppSystem/AI/OfficeImport/CategoryExportHelper.cs    | 130 ++++++++
 NewaccNet.Wpf/AppSystem/AI/OfficeImport/CategoryHeaderSuggester.cs | 270 ++++++++++++++++
 NewaccNet.Wpf/AppSystem/AI/OfficeImport/CategorySheetReader.cs     | 180 +++++++++++
 NewaccNet.Wpf/AppSystem/AI/OfficeImport/CategoryUpsertService.cs   | 550 ++++++++++++++++++++++++++++++
 NewaccNet.Wpf/AppSystem/AI/OfficeStudioWindow.xaml                | 134 +++++++-
 NewaccNet.Wpf/AppSystem/AI/OfficeStudioWindow.xaml.cs             | 688 ++++++++++++++++++++++----------------
 NewaccNet.Wpf/AppSystem/Directory/CostElementListView.xaml          |   6 +
 NewaccNet.Wpf/AppSystem/Directory/CostElementListView.xaml.cs       |  23 +
 NewaccNet.Wpf/AppSystem/Directory/CostObjectListView.xaml           |   3 +
 NewaccNet.Wpf/AppSystem/Directory/CostObjectListView.xaml.cs      |  23 +
 NewaccNet.Wpf/AppSystem/Directory/DebtTypeListView.xaml             |   3 +
 NewaccNet.Wpf/AppSystem/Directory/DebtTypeListView.xaml.cs         |  23 +
 NewaccNet.Wpf/AppSystem/Directory/InventoryItemListView.xaml        |   5 +-
 NewaccNet.Wpf/AppSystem/Directory/InventoryItemListView.xaml.cs    |   8 +-
 NewaccNet.Wpf/AppSystem/Directory/PartnerListView.xaml              |   5 +-
 NewaccNet.Wpf/AppSystem/Directory/PartnerListView.xaml.cs          |   8 +-
 NewaccNet.Wpf/AppSystem/TaxInvoice/InventoryItemExtractWindow.xaml.cs |   1 +
 NewaccNet.Wpf/AppSystem/TaxInvoice/PartnerExtractWindow.xaml.cs       |   1 +
 NewaccNet.ArchitectureTests/MasterDataImportTests.cs               |  85 +++++
```

---

## 4. KẾT QUẢ XỬ LÝ CÁC PHÁT HIỆN REVIEW (TASK-RV4)

Trong đợt rà soát TASK-RV4, các vấn đề tồn tại của mảng Danh mục đã được xử lý triệt để:
1. **DM-02 (Lũy đẳng của chức năng Chuẩn hóa):**
   - Đã thêm guard trong `CategoryHeaderSuggester.InsertStandardRows` để không chèn lặp lại dòng `[FieldKey]` nếu bảng tính đã có sẵn.
   - Thống nhất các điểm gọi trên giao diện sử dụng `AutoSuggestHeaders` (tự động phân tích và gán ánh xạ theo vị trí cột hiện hữu thay vì luôn ép chèn 2 dòng làm lệch cấu trúc).
   - `CategorySheetReader` đã được tăng cường loại bỏ cặp ngoặc vuông `[ ]` khi kiểm tra dòng rác tiêu đề.
2. **DM-03 (`Syncronizeflag` của `DebtType`):**
   - Đảm bảo `Syncronizeflag = false` chỉ được gán khi tạo mới bản ghi (`INSERT`), không đè lên giá trị hiện tại khi cập nhật (`UPDATE`) trên luồng LLBLGen Entity.
3. **DM-05 (An toàn khớp chuỗi và độ dài khóa chính):**
   - Thay thế việc dùng `string.Contains` bằng thuật toán đối sánh từ chính xác (word boundary) kết hợp ưu tiên alias dài trước, loại trừ triệt để tình trạng map nhầm (ví dụ: "hotel" không bị nhận diện nhầm thành "tel").
   - Khóa chính vượt quá `MaxLength` sẽ ghi nhận lỗi và bỏ qua dòng, thay vì cắt cụt âm thầm gây hỏng mã danh mục.

---

## 5. TỒN ĐỌNG & KẾ HOẠCH BÀN GIAO (DM-01)

- **DM-01:** `CategoryUpsertService` hiện còn duy trì đường dẫn OleDb song song với LLBLGen trong tầng WPF để hỗ trợ ghi trực tiếp vào các file CSDL độc lập (như module HĐĐT).
- **Quyết định kiến trúc:** Tuân thủ theo lộ trình phát triển `docs/NEWACC_DEV_STANDARD.md`, việc tái cấu trúc triệt để đưa `CategoryUpsertService` về Core qua Unit of Work LLBLGen được giao cho task **FIX-ARCH-02** thuộc Giai đoạn P2. Không tạo thêm mã OleDb mới trong tầng UI.

---

## 6. KẾT QUẢ KIỂM THỬ

- **Build:** `dotnet build NewaccNet.slnx` $\rightarrow$ **0 Error(s)**.
- **Unit & Integration Tests:** Bộ kiểm thử `MasterDataImportTests.cs` (kiểm tra tính lũy đẳng chuẩn hóa và đối sánh alias) đã được tích hợp vào `NewaccNet.ArchitectureTests` và vượt qua 100%.
