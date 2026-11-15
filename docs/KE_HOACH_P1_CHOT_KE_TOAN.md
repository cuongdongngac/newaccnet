# KẾ HOẠCH P1 — CHỐT KẾ TOÁN (ĐỦ DÙNG CHO APP KẾ TOÁN)
> **Ngày:** 15/11/2026 · **Người lập:** Muse Code (vai trò tư vấn/review) theo yêu cầu chủ dự án
> **Mục tiêu:** sau khi xong toàn bộ task trong tài liệu này, NewaccNet đạt mức **"đủ dùng"** cho một ứng dụng kế toán:
> mọi ghi sổ qua validator + gateway, không xóa vật lý chứng từ đã ghi, có khóa kỳ, không trùng số chứng từ,
> tài khoản đối ứng phải tồn tại và là TK lá, không nhiễm dữ liệu vào file seed.
> Mọi chi tiết kỹ thuật dưới đây đã được đối chiếu với code hiện tại (ghi rõ file + dòng).

## 0. Cách dùng tài liệu này (AI-coding đọc trước)

1. Làm **theo đúng thứ tự** từ trên xuống dưới, mỗi task **1 owner, 1 báo cáo, 1 commit riêng**. Không gộp task.
2. Mỗi task ghi **Mức** ([KHẨN] / [ƯU TIÊN] / [THƯỜNG]), **Được sửa** (danh sách đóng — ngoài danh sách là vi phạm),
   **Các bước** và **Nghiệm thu**. Thấy vấn đề ngoài phạm vi → ghi vào báo cáo, CẤM tiện tay sửa.
3. Mọi task kế toán/bảo mật **PHẢI có test đi kèm** (không test = chưa xong). Test chạm DB thật thì chạy trên **bản sao
   temp** của `sampledb/mydata.accdb` (copy ra temp, dọn trong `finally`), CẤM trỏ file gốc — theo mẫu
   `NewaccNet.ArchitectureTests/PluginLifecycleTests.cs`.
4. **Nộp task = báo cáo nghiệm thu** `docs/BAO_CAO_NGHIEM_THU_<MÃ>.md` (phạm vi, file đổi + `git diff --stat` của đúng
   commit task đó, kết quả build/test, checklist §5, câu hỏi mở) + **báo cho reviewer (Muse)** để review đối chiếu
   trước khi sang task kế. **Dừng sau mỗi task**, không tự chuyển task.
5. Quy tắc nền: `docs/NEWACC_DEV_STANDARD.md` (R1–R28), `AGENTS.md`. Riêng mảng AI/Plugin: spec v5 thắng khi mâu thuẫn.
6. CẤM tuyệt đối trong mọi task P1: sửa `dataaccess/` (sinh bởi LLBLGen), sửa `template.accdb`/`sampledb`,
   đổi chữ ký interface đã có (chỉ thêm mới), stored procedure nghiệp vụ, WinForms, SQL thô/OleDb mới trong UI.

## 1. Bản đồ task (thứ tự bắt buộc)

| # | Mã | Mức | Việc | Vì sao ở mức này |
|---|---|---|---|---|
| 0 | TASK-GIT | BẮT BUỘC ĐẦU TIÊN | Commit phân task cho working tree hiện tại (B1→A1) | Không làm thì không kiểm được "Được sửa" của task mới |
| 1 | PRE-01 | [KHẨN] | Bỏ fallback ghi nhầm vào `template.accdb` | Nhiễm dữ liệu vào file seed của mọi DB mới |
| 2 | FIX-ACC-01 | [KHẨN] | Mọi đường ghi sổ qua validator + gateway | Sai định khoản lọt vào sổ (R1) |
| 3 | FIX-ACC-02 | [KHẨN] | Bỏ xóa vật lý CT đã ghi; bút toán đảo/unpost | Mất chứng từ đã ghi sổ (R3) |
| 4 | FIX-ARCH-01 | [KHẨN] | Plugin ghi sổ qua `IDraftPostingService` | Plugin SaveEntity thẳng, không kiểm tra gì (N2/R1) |
| 5 | FIX-ACC-05A | [ƯU TIÊN] | Validator: chống trùng số CT + kiểm tra TK lá | Trùng số CT, hạch toán vào TK cha/TK không tồn tại |
| 6 | FIX-ACC-03 | [ƯU TIÊN] | Khóa kỳ kế toán (`lockDate`) | Sửa/xóa kỳ đã chốt BCTC |
| 7 | FIX-ACC-04 | [ƯU TIÊN] | Chặn New/Navigate khi lệch + cân số dư đầu kỳ | Lệch Nợ/Có lọt qua thao tác (R2) |
| 8 | FIX-ACC-05B | [ƯU TIÊN] | Bỏ mọi TK/kho mặc định gán cứng | Số liệu bịa âm thầm khi thiếu cấu hình |
| 9 | FIX-TEST-02 | [ƯU TIÊN] | Test vòng đời ghi sổ trên DB sao chép | Khóa các task trên bằng test đầu-cuối |
| 10 | FIX-ARCH-04 | [THƯỜNG] | Test kiến trúc còn thiếu (§10.1) | Ngăn tái phạm bằng máy |
| 11 | TASK-RVX | [THƯỜNG] | Tồn đọng review 15/11 (NR, trừ NR-02/NR-05a) | Vệ sinh tài liệu/test/warning |

Không task nào trong danh sách được chạy song song (nhiều task chạm trùng file — xem "Được sửa" từng task).
Ngoại lệ duy nhất: TASK-RVX song song được với bất kỳ task nào từ số 5 trở đi (không trùng file).

---

## TASK-GIT — Gom commit phân task (làm ĐẦU TIÊN, không sửa code)
- **Mức:** BẮT BUỘC ĐẦU TIÊN · **Ước lượng:** 0.5 ngày.
- **Hiện trạng:** toàn bộ công việc B1 → RV1 → RV2 → RV3 → RV4 → DM01 → A1 đang nằm chưa commit trên HEAD `c453b5a`,
  không thể tách diff từng task để kiểm "Được sửa".
- **Được sửa:** không sửa code — chỉ `git add`/`git commit` (CẤM `push` khi chủ dự án chưa duyệt).
- **Các bước:**
  1. `git status --short` + đối chiếu danh sách file trong từng báo cáo `docs/BAO_CAO_NGHIEM_THU_TASK_*.md`.
  2. Commit riêng từng task theo đúng thứ tự B1 → RV1 → RV2 → RV3 → RV4 → DM01 → A1 (+ commit docs/spec/review).
     File nào không gán được cho đúng 1 task thì gom vào commit "B1→A1 (gộp phần không tách được)" và ghi rõ trong message.
  3. Mỗi commit message ghi mã task + 1 dòng mô tả tiếng Việt (VD: `RV1: tách batch DDL Access + test vòng đời plugin`).
- **Nghiệm thu:** `git log --oneline` thể hiện từng task; `git status` sạch (trừ file của task kế tiếp khi bắt đầu).
- **Báo cáo:** không cần file báo cáo — trả lời ngắn: danh sách commit (hash + message) + file nào phải gộp.

## PRE-01 — Bỏ fallback ghi nhầm vào `template.accdb`
- **Mức:** [KHẨN] · **Ước lượng:** 0.5 ngày.
- **Hiện trạng (đã kiểm chứng):** `NewaccNet.Wpf/AppSystem/AI/OfficeStudioWindow.xaml.cs:961-969`
  `GetEffectiveDbPath()` fallback về `template.accdb` trong thư mục app khi chưa cấu hình DB; 6 điểm gọi
  (dòng 933, 1117, 1186, 1255, 1300, 1347) dùng đường dẫn này để **ghi** → nhiễm dữ liệu nhập vào file seed mẫu.
- **Được sửa:** đúng 1 file `NewaccNet.Wpf/AppSystem/AI/OfficeStudioWindow.xaml.cs` (hàm `GetEffectiveDbPath` +
  6 điểm gọi + mở màn hình cấu hình nếu có sẵn lời gọi).
- **KHÔNG:** đụng các hàm đọc/ghi Excel khác; không thêm màn hình mới (dùng màn hình cấu hình DB đã có).
- **Các bước:**
  1. Xóa nhánh fallback `template.accdb`; khi không có DB hợp lệ thì trả `string.Empty`.
  2. Cả 6 điểm gọi: nếu rỗng → báo lỗi "Chưa cấu hình CSDL làm việc. Hãy chọn CSDL trước khi đẩy dữ liệu.",
     mở màn hình cấu hình DB (nếu gọi được bằng 1–3 dòng, không thì chỉ báo lỗi) và **dừng thao tác** (không ghi gì cả).
- **Nghiệm thu:** build 0 error; test tay — chưa cấu hình DB + bấm "đẩy vào CSDL" → chỉ thấy thông báo lỗi,
  `template.accdb` (hash file) không đổi; đã cấu hình DB → thao tác như cũ.
- **Test tự động:** không bắt buộc (logic nằm trong code-behind); nếu tách được hàm thuần thì thêm unit test.

## FIX-ACC-01 — Mọi đường ghi sổ qua validator + gateway (R1)
- **Mức:** [KHẨN] · **Ước lượng:** 2–3 ngày.
- **Hiện trạng (đã kiểm chứng):** 3 đường **lách** `VoucherValidator` + `IPostingGateway`:
  1. `NewaccNet.Plugin.CashBank/Services/CashVoucherDataService.cs:255-393` — `SaveVoucher` dựng entity rồi
     `adapter.SaveEntity(jv, true, true)` ở dòng 384, không kiểm cân/khóa/trùng; nhánh update xóa vật lý + insert lại
     (dòng 282-285). Callers: `CashReceiptWindow.xaml.cs:373`, `CashPaymentWindow.xaml.cs:385`, `CashTransferWindow.xaml.cs:144`.
  2. `NewaccNet.Core/Posting/WarehousePostingGateway.cs:762` — `SaveVoucher` tương tự (`SaveEntity` dòng 1107),
     gọi qua wrapper plugin `WarehouseVoucherDataService.SaveVoucher` (`WarehouseVoucherDataService.cs:29-30`).
  3. `NewaccNet.Wpf/AppSystem/Voucher/OpeningBalanceWindow.xaml.cs:249` — `SaveData` ghi thẳng adapter, không validator.
     Lưu ý: số dư đầu kỳ là `JournalEntry` rời (`JournalVoucherId = null`), không phải voucher → cần cửa riêng (bước 3).
- **Được sửa:** 3 file trên + **file mới** `NewaccNet.Core/Posting/OpeningBalancePostingService.cs` (nếu cần) +
  test (`NewaccNet.ArchitectureTests/VoucherValidatorTests.cs` mở rộng hoặc file test mới).
  Giữ nguyên chữ ký `SaveVoucher(p, out err, out id)` và `SaveData(bool)` để không chạm callers/UI.
- **KHÔNG:** sửa `dataaccess/`; sửa `IPostingGateway.cs`/`IVoucherPostingService.cs` (dành cho FIX-ACC-02);
  sửa `IVoucherValidator.cs` (dành cho FIX-ACC-05A/03 — ở task này chỉ **gọi** validator hiện có).
- **Các bước:**
  1. Cash + Warehouse: sau khi dựng xong đồ thị entity trên RAM, gọi `VoucherValidator.ValidateBatch/ValidateEntity`;
     có Error → return false + `errorMessage` (không chạm DB). Đạt → lưu qua `VoucherPostingService.PostVoucher/PostBatch`
     (kế thừa transaction + differential deletion trong `IVoucherPostingService.cs:142-264`) thay vì `SaveEntity` trực tiếp.
     Bỏ nhánh "xóa vật lý + insert lại" khi update — để posting service lo differential deletion.
  2. Mapping `PostingResult` → `(bool, errorMessage, savedVoucherId)` hiện có; message lỗi giữ tiếng Việt, nêu mã lỗi validator.
  3. Số dư đầu kỳ: thêm `ValidateOpeningBalances(IReadOnlyList<JournalEntryEntity>)` **vào file mới**
     `OpeningBalancePostingService.cs` (kiểm tra: mỗi dòng có `AccountId`; tổng Nợ = tổng Có toàn bảng);
     `SaveData` gọi kiểm tra trước, lỗi thì báo và không ghi; đạt thì giữ logic ghi hiện tại trong transaction đã có.
     (Kiểm tra TK lá cho số dư đầu kỳ làm ở FIX-ACC-05A bước 2b — không viết helper TK riêng ở đây.)
  4. Test: mỗi đường 2 case (lệch → bị chặn + DB không đổi; cân → ghi thành công). Đường Cash/Warehouse test được
     trên bản sao accdb temp; số dư đầu kỳ test phần kiểm tra bằng unit thuần.
- **Nghiệm thu:** build 0 error; test xanh; grep `SaveEntity` trong 3 file → hết gọi trực tiếp
  (lưu chuyển qua posting service); test tay Thu/Chi/Nhập kho/Số dư đầu kỳ như cũ khi dữ liệu đúng.

## FIX-ACC-02 — Bỏ xóa vật lý chứng từ đã ghi; bút toán đảo/unpost (R3)
- **Mức:** [KHẨN] · **Ước lượng:** 3–4 ngày.
- **Hiện trạng (đã kiểm chứng):** các điểm xóa vật lý KHÔNG kiểm `Bookflag`/khóa kỳ:
  1. `NewaccNet.Core/Posting/IVoucherPostingService.cs:91-101` — vòng `deletedVouchers` trong `PostBatch` xóa thẳng.
  2. `NewaccNet.Wpf/AppSystem/Voucher/VoucherListView.xaml.cs:247-270` — nút Xóa `adapter.DeleteEntity` thẳng từ UI.
  3. `VoucherEntryWindow` — `_deletedVouchersInBatch` (xóa trong lô, xem `BtnDeleteVoucher_Click` dòng 1106+).
  4. `CashVoucherDataService.DeleteVoucher/DeleteVoucherInternal` (dòng 442-476).
  5. `WarehousePostingGateway.DeleteVoucherInternal` (gọi ở dòng 782).
  - Entity `JournalVoucher` **không có** cột Void/Status — điểm mở rộng hợp lệ: cột `ExtData` (JSON), `Text1-5`, `Flag/Flag1/Flag2`
    (xác nhận từ `dataaccess/.../JournalVoucherEntity.cs`). `Bookflag = true` = đã ghi sổ
    (quy ước hiện hành: `VoucherEntryWindow.xaml.cs:730` gán true cho CT mới).
- **Được sửa:** `NewaccNet.Core/Posting/IVoucherPostingService.cs` (thêm method + guard),
  `VoucherListView.xaml.cs` (chỉ nút Xóa + menu liên quan), `VoucherEntryWindow.xaml.cs` (chỉ vùng xóa trong lô),
  `CashVoucherDataService.cs` (chỉ `DeleteVoucher*`), `WarehousePostingGateway.cs` (chỉ điểm gọi xóa),
  dialog mới `VoucherReverseDialog.xaml(.cs)` (chỉ nếu chưa có dialog nhập lý do sẵn có — kiểm tra ở bước 1),
  test mới `NewaccNet.ArchitectureTests/VoucherPostingLifecycleTests.cs` (mới).
- **KHÔNG:** sửa schema/entity (dùng `ExtData` JSON, KHÔNG thêm cột); sửa logic Save các đường (việc của ACC-01/05B).
- **Các bước (quy tắc đã chốt — không tự chế thêm trạng thái):**
  1. Core — thêm vào `IVoucherPostingService` (chỉ thêm, không đổi chữ ký cũ):
     `ReverseVoucherAsync(int voucherId, string reason, ct)` — tạo CT đảo (cùng dòng, `Dbcr` đảo dấu, cùng tổng tiền;
     `Contents` thêm tiền tố "Đảo bút toán của \<số CT\>"; `ExtData` 2 chiều `{reversesVoucherId}/{reversedByVoucherId, reason}`);
     ghi cả cặp qua gateway trong **1 transaction**; `UnpostVoucherAsync(int voucherId, ct)` — hạ `Bookflag` true→false
     (kiểm tra `CanUpdateVoucher` hiện có + `// TODO(FIX-ACC-03)` bổ sung kiểm tra `lockDate` — FIX-ACC-03 sẽ gắn nốt 1 dòng).
  2. Core — guard trong `PostBatch`: phần tử `deletedVouchers` nào có `Bookflag == true` → **từ chối toàn bộ batch**
     với message "Chứng từ \<số\> đã ghi sổ — không được xóa, hãy dùng Đảo bút toán". Chỉ cho xóa vật lý khi
     `Bookflag == false` (+ kiểm tra `lockDate` do FIX-ACC-03 gắn nốt — để sẵn TODO).
  3. UI/plugin — rewiring 4 điểm (2–5): nút Xóa kiểm tra `Bookflag`: chưa ghi → xóa vật lý như cũ (sau confirm);
     đã ghi → mở hộp chọn "Đảo bút toán / Hạ ghi sổ (Unpost)" + nhập lý do, gọi method Core; CẤM `DeleteEntity` trực tiếp.
  4. Test (`VoucherPostingLifecycleTests.cs`, chạy trên bản sao accdb temp): (a) xóa CT đã ghi → bị chặn, sổ cái không đổi;
     (b) đảo CT → cặp CT cân, số dư các TK liên quan về đúng trước khi ghi CT gốc;
     (c) unpost → hạ cờ, xóa tiếp được; (d) xóa CT chưa ghi → vẫn được.
- **Nghiệm thu:** build 0 error; test xanh; mọi xóa `JournalVoucher` trong 5 file đều đi qua guard `Bookflag`/kỳ ở tầng service
  (không còn `DeleteEntity` trực tiếp từ UI); Bảng cân đối phát sinh trước/sau đảo 1 CT: các TK liên quan về đúng số dư cũ.

## FIX-ARCH-01 — Plugin ghi sổ qua `IDraftPostingService` (N2/R1)
- **Mức:** [KHẨN] · **Ước lượng:** 3–4 ngày. **Phụ thuộc:** sau FIX-ACC-01 + FIX-ACC-02 (trùng file plugin).
- **Hiện trạng (đã kiểm chứng):**
  1. `NewaccNet.Plugin.ErpWarehouse/Services/ErpInventoryIngestionService.cs:92` — `adapter.SaveEntity(jv, true, true)`
     thẳng, tự sinh số CT (`yyMMddHHmmss`, không kiểm trùng), gán `Bookflag = true` thẳng, TK fallback cứng
     ("156"/"331"/"642"/"152"/"632"). **Lưu ý:** quét 4 project không thấy caller của `ProcessSilently` — bước 1 kiểm tra lại
     toàn repo; nếu đúng là chưa ai gọi thì vẫn phải chuyển (đây là API nạp ngầm đã công bố), và ghi nhận vào báo cáo.
  2. `CashVoucherDataService.cs:384` — sau FIX-ACC-01 đã qua gateway entity-level; task này chuyển tiếp lên draft-level.
  3. `IDraftPostingService` + `IDraftService` **đã tồn tại** trong `NewaccNet.Contracts/Plugins/IPluginServices.cs:15-26`
     nhưng **chưa có implementation, chưa đăng ký ở đâu** (quét toàn repo). `PluginHost.Instance` + `RegisterService<T>` +
     `IPluginContext.GetService<T>` đã có (`NewaccNet.Wpf/AppSystem/Plugins/PluginHost.cs`, `NewaccNet.Contracts/IPluginContext.cs`).
  4. `DraftVoucherBuilderFactory.GetBuilder` **chỉ biết `PurchaseInvoice`**, các `DraftType` khác đều throw
     (`NewaccNet.Core/Posting/IDraftVoucherBuilder.cs`). Enum đã có sẵn `CashReceipt/CashPayment/BankReceipt/BankPayment/
     GeneralJournal` (`VoucherDraftModels.cs:18-27`) — kho/ERP dùng `GeneralJournal`, KHÔNG thêm enum vội.
- **Được sửa (đóng):** file mới `NewaccNet.Core/Posting/DraftPostingService.cs` (implement `IDraftPostingService`),
  file mới `NewaccNet.Core/Posting/CashVoucherDraftBuilder.cs` + `GeneralJournalDraftBuilder.cs`,
  `NewaccNet.Core/Posting/IDraftVoucherBuilder.cs` (chỉ đăng ký 2 builder mới vào factory),
  `NewaccNet.Wpf/AppSystem/Plugins/PluginHost.cs` + file khởi động (chỉ thêm dòng `RegisterService<IDraftPostingService>`),
  `ErpInventoryIngestionService.cs`, `CashVoucherDataService.cs` (chỉ `SaveVoucher` + mapper sang draft),
  test (`VoucherPostingLifecycleTests.cs` mở rộng hoặc file mới).
- **KHÔNG:** đổi chữ ký `SaveVoucher/ProcessSilently` (giữ để không chạm 3 window Thu/Chi/Chuyển + caller ERP);
  sửa `IPluginServices.cs` (interface đã đủ); sửa builder `PurchaseInvoice`.
- **Các bước:**
  1. Quét caller `ProcessSilently` toàn repo (trừ `obj/bin`), ghi kết quả vào báo cáo.
  2. `DraftPostingService.PostDraftAsync`: nhận `VoucherDraft` → đặt `Status = Approved` + audit `AutoApprovedByPlugin`
     (quyết định đã chốt: plugin là caller nội bộ tin cậy, giữ nguyên hành vi ghi thẳng hiện tại nhưng có validator;
     KHÔNG áp quy trình duyệt tay ở đây) → gọi `PostingGateway.PostDraftAsync` → map sang `DraftPostingResult`.
     Đăng ký 1 dòng vào `PluginHost` nơi khởi tạo hiện có.
  3. 2 builder mới dựng `JournalVoucherEntity` từ `VoucherDraft` (chuyển logic dựng entity từ 2 hàm plugin sang,
     KHÔNG copy đúp — hàm plugin sau đó chỉ còn map DTO→draft + gọi service). Thiếu TK đối ứng → để trống + issue
     (validator chặn ở gateway), CẤM fallback cứng (xem FIX-ACC-05B).
  4. Viết lại ruột `ProcessSilently` (map `ErpInventoryVoucherDto`→draft `GeneralJournal`) và `SaveVoucher`
     (map `CashVoucherSaveParams`→draft Cash*/Bank*, riêng CKT→`GeneralJournal`): lấy service qua
     `IPluginContext.GetService<IDraftPostingService>()` (window/plugin truyền context vào; chỗ static không có
     context thì `PluginHost.Instance.GetService<...>()` kèm comment lý do), gọi `PostDraftAsync`,
     map kết quả về kiểu trả về cũ.
  5. Test: mỗi đường 3 case (draft cân → ghi + `Bookflag` đúng; draft lệch → bị chặn + DB không đổi;
     số CT sinh ra không trùng khi gọi 2 lần liên tiếp).
- **Nghiệm thu:** build 0 error; test xanh; 2 file plugin không còn gọi `SaveEntity`/`DeleteEntity` lên bảng
  chứng từ/sổ (mọi ghi sổ đi qua `IDraftPostingService`); 3 màn hình Thu/Chi/Chuyển + luồng kho chạy tay như cũ
  khi dữ liệu đúng.

## FIX-ACC-05A — Validator: chống trùng số CT + kiểm tra TK (lá + tồn tại)
- **Mức:** [ƯU TIÊN] · **Ước lượng:** 2 ngày.
- **Hiện trạng (đã kiểm chứng):** `VoucherValidator.ValidateEntity` (`IVoucherValidator.cs:33-121`) chỉ kiểm:
  ngày CT + khóa-bản-quyền, cân Nợ/Có, hạn mức bản quyền. **Thiếu:** trùng `VoucherNo`, `AccountId` tồn tại,
  `AccountId` là TK lá. Mẫu phát hiện TK lá đã có 2 nơi giống nhau (`CashVoucherDataService.cs:33-34`,
  `VoucherEntryWindow.xaml.cs:707-708` — gom trùng bằng `ParentId`).
- **Được sửa:** `NewaccNet.Core/Posting/IVoucherValidator.cs` (thêm kiểm tra + mã lỗi mới),
  file mới `NewaccNet.Core/Posting/ChartOfAccountHelper.cs` (helper `IsLeafAccountId` + cache danh mục),
  `NewaccNet.Core/Posting/OpeningBalancePostingService.cs` (chỉ gắn thêm kiểm tra TK lá — file do FIX-ACC-01 tạo),
  `VoucherEntryWindow.xaml.cs` (chỉ chỗ hiển thị lỗi — thêm 2 mã mới vào nhánh `unbalanced` dòng 1064 nếu cần),
  script SQL `Scripts/unique-voucherno.sql` (mới — xem bước 3), test `VoucherValidatorTests.cs` + DB test.
- **KHÔNG:** sửa entity/schema qua LLBLGen; sửa logic sinh số (`VoucherNumberService` giữ nguyên ở task này).
- **Các bước:**
  1. Helper `ChartOfAccountHelper`: nạp 1 lần/bản (cache theo connection string), `IsLeafAccountId(id)` =
     tồn tại trong `ChartOfAccount` VÀ không là `ParentId` của TK nào.
  2. Validator thêm 2 mã Error: `DUPLICATE_VOUCHER_NO` (đã tồn tại `VoucherNo` khác `Id` — case-insensitive,
     trim; kiểm tra cả trong batch đang lưu để bắt trùng nội bộ lô) và `INVALID_ACCOUNT`
     (`AccountId` trống/không tồn tại/không phải TK lá — ghi rõ dòng + mã TK). Mỗi kiểm tra là 1 method riêng để test độc lập.
  2b. Gắn `INVALID_ACCOUNT` cho cả số dư đầu kỳ (`OpeningBalancePostingService.cs` gọi helper mới).
  3. Ràng buộc DB (unique index, KHÔNG đổi model nên không cần regen LLBLGen): viết `Scripts/unique-voucherno.sql`
     có 3 phương ngữ (Access/SQL Server/PG), mỗi phương ngữ 2 bước — (a) truy vấn liệt kê số CT trùng hiện có
     (chạy trước, kế toán xử lý tay nếu có), (b) `CREATE UNIQUE INDEX` khi đã sạch. Áp thử trên **bản sao** DB mẫu,
     KHÔNG áp vào `template.accdb`/`sampledb` trong task này (chốt áp dụng ở FIX-TEST-02 sau khi test vòng đời xanh).
  4. Test: unit cho từng mã lỗi mới (trùng/không trùng, TK cha/TK lá/TK không tồn tại, trùng trong batch);
     DB test: áp script lên bản sao có trùng → bước (a) liệt kê đúng; bản sao sạch → index tạo được + insert trùng bị DB chặn.
- **Nghiệm thu:** build 0 error; test xanh; nhập 2 CT trùng số (tay + Excel) → bị chặn với message rõ;
  hạch toán vào TK cha (VD 131 thay vì 1311) → bị chặn.

## FIX-ACC-03 — Khóa kỳ kế toán (`lockDate`)
- **Mức:** [ƯU TIÊN] · **Ước lượng:** 2 ngày. **Phụ thuộc:** sau FIX-ACC-05A (trùng file validator).
- **Hiện trạng (đã kiểm chứng):** không có code khóa kỳ ở đâu. `DbConfigService.CanUpdateVoucher`
  (`DbConfigService.cs:1411-1429`) hiện chỉ kiểm **hạn bản quyền**, chưa kiểm kỳ. Entity `Dbconfig` không có trường
  thừa (`DbconfigEntity.cs`: chỉ `AccountingYear…VoucherPostingConfig`, không thêm cột được vì CẤM regen LLBLGen).
- **Quyết định đã chốt (không hỏi lại):** lưu `lockDate` trong cột JSON `Dbconfig.VoucherPostingConfig`
  (LongVarWChar, VD `{"lockDate":"2026-10-31", ...}`) — theo đúng mẫu `CashPostingConfig` đã có;
  không đổi schema, theo từng DB. Nơi đặt UI: `DbConfigWindow` (đã tồn tại).
- **Được sửa:** `NewaccNet.Core/Data/DbConfigService.cs` (thêm `GetPeriodLockDate/SetPeriodLockDate` theo mẫu
  `GetCashPostingConfig`), `NewaccNet.Core/Posting/IVoucherValidator.cs` (thêm mã `PERIOD_LOCKED`, tách khỏi mã
  bản quyền `PERIOD_LOCKED_OR_EXPIRED` hiện có — giữ mã cũ cho bản quyền để không gãy caller),
  `NewaccNet.Core/Posting/IVoucherPostingService.cs` (chỉ gắn kiểm tra `lockDate` vào 2 TODO của FIX-ACC-02:
  `UnpostVoucherAsync` + guard xóa trong `PostBatch`),
  `NewaccNet.Wpf/AppSystem/DbConfigWindow.xaml` + `.xaml.cs` (ô nhập/xem `lockDate` + nút Lưu, chỉ admin),
  các màn hình voucher (chỉ thêm kiểm tra chặn sửa/xóa khi kỳ khóa: `VoucherEntryWindow`, `VoucherListView`,
  3 window Thu/Chi/Chuyển, màn hình phiếu kho gọi `SaveVoucher` — xác định đúng file ở bước 1,
  liệt kê trong báo cáo trước khi sửa), test.
- **KHÔNG:** thêm cột/table (dùng JSON đã chốt); sửa logic bản quyền trong `CanUpdateVoucher` (giữ nguyên, thêm kiểm tra kỳ
  song song); phân quyền phức tạp (tái dùng kiểm tra admin hiện có của `DbConfigWindow`, không chế cơ chế mới).
- **Các bước:**
  1. DbConfigService: đọc/ghi `lockDate` trong JSON `VoucherPostingConfig` (parse tolerant: thiếu/khuyết → coi như chưa khóa).
     Đồng thời liệt kê các màn hình gọi `SaveVoucher` kho/ERP để làm bước 3.
  2. Validator: `VoucherDate <= lockDate` → Error `PERIOD_LOCKED` ("Kỳ kế toán đến \<ngày\> đã khóa…").
     Cập nhật chỗ bắt mã cũ (`VoucherEntryWindow.xaml.cs:1064`) để nhận cả 2 mã.
  2b. Gắn kiểm tra `lockDate` vào 2 TODO của FIX-ACC-02 (`UnpostVoucherAsync` + guard xóa trong `PostBatch`).
  3. UI: ô `lockDate` + Lưu ở `DbConfigWindow`; các màn hình chứng từ: bản ghi kỳ khóa → nút Lưu/Xóa/Đảo báo chặn
     (kiểm tra ở tầng service/validator, UI chỉ hiển thị — R22).
  4. Test: unit (ngày trong/ngoài kỳ khóa) + DB test (đặt lock → sửa/xóa/đảo CT kỳ cũ bị chặn; CT kỳ mới vẫn được).
- **Nghiệm thu:** build 0 error; test xanh; test tay: khóa đến 31/10 → sửa CT tháng 10 bị chặn, CT tháng 11 bình thường;
  mở khóa (xóa ngày) → lại sửa được.

## FIX-ACC-04 — Chặn New/Navigate khi lệch + cân số dư đầu kỳ (R2)
- **Mức:** [ƯU TIÊN] · **Ước lượng:** 1–2 ngày. **Phụ thuộc:** sau FIX-ACC-02 (trùng `VoucherEntryWindow`).
- **Hiện trạng (đã kiểm chứng):** Save đã chặn lệch qua validator (`BtnSave_Click`, `VoucherEntryWindow.xaml.cs:1036+`).
  Còn hở: `BtnNew_Click` (dòng 755, chỉ kiểm tra hạn mức bản quyền) và `NavigateTo` (dòng 685-693: chỉ kiểm tra biên,
  không kiểm tra lệch) — đúng như `VOUCHER_PROCESS.md` §7 yêu cầu mà backlog ghi "chưa block".
- **Được sửa:** `VoucherEntryWindow.xaml.cs` (chỉ `BtnNew_Click` + `NavigateTo` + 1 helper dùng chung),
  `OpeningBalanceWindow.xaml.cs` (chỉ thêm kiểm tra cân khi lưu), test.
- **KHÔNG:** sửa thuật toán cân (dùng đúng `Sum(Amount*Dbcr)`, làm tròn 0 như validator hiện tại);
  sửa các nút điều hướng khác; động vào batch delete (việc của ACC-02).
- **Các bước:**
  1. Helper chung `GetCurrentVoucherImbalance()` (commit editor + tính `Sum(Amount*Dbcr)` trên RAM, không chạm DB).
  2. `BtnNew_Click` + `NavigateTo`: nếu lệch ≠ 0 → chặn + message "Chứng từ đang lệch Nợ/Có (…đ). Hãy cân đối hoặc
     xóa dòng thừa trước khi chuyển." + ở lại CT hiện tại. Bỏ qua khi CT mới trắng tinh (chưa nhập gì).
  3. Số dư đầu kỳ: khi `SaveData`, tổng Nợ phải = tổng Có toàn bảng, lệch → báo + không lưu
     (dùng chung logic với `OpeningBalancePostingService` của FIX-ACC-01 nếu đã có — không viết lại).
  4. Test: unit cho helper (cân/lệch/trắng); test tay New/First/Prev/Next/Last khi đang lệch.
- **Nghiệm thu:** build 0 error; test xanh; test tay 3 thao tác New/Navigate/Save đều chặn khi lệch, thông khi cân.

## FIX-ACC-05B — Bỏ mọi tài khoản/kho mặc định gán cứng
- **Mức:** [ƯU TIÊN] · **Ước lượng:** 1–2 ngày. **Phụ thuộc:** sau FIX-ACC-01 + FIX-ARCH-01 (trùng file).
- **Hiện trạng (đã kiểm chứng):** các điểm fallback cứng khi thiếu cấu hình (giữ nguyên giá trị prefill trên form —
  chỉ xóa fallback **lúc ghi sổ**):
  1. `IPostingGateway.cs:163` (`"3311"`), `:186` (`"1561"`), `:236` (`"13311"`), `:187` (`"KHO1"`).
  2. `WarehousePostingGateway.cs:872` (`"3311"`), `:880` (`"1561"`).
  3. `ErpInventoryIngestionService.cs:119,183-184,227-228,271-272` ("156"/"331"/"642"/"152"/"632").
  4. `CashVoucherDataService.cs:199` (`"1111"/"1121"` khi đọc lại CT cũ thiếu dòng tiền — rủi ro thấp nhưng vẫn sửa).
  5. `PostingModels.cs:274-279` — giá trị mặc định DTO cho form (prefill UX): **GIỮ NGUYÊN**, chỉ xóa fallback ở tầng ghi.
- **Được sửa:** 4 file (1–4) — chỉ các dòng fallback liệt kê trên còn tồn tại sau FIX-ARCH-01
  (điểm nào ARCH-01 đã xóa khi chuyển builder thì ghi nhận vào báo cáo, không làm lại); test.
- **KHÔNG:** sửa DTO prefill (5); sửa `VoucherPostingConfig` JSON (việc khác); thêm màn hình cấu hình.
- **Các bước:** mỗi điểm fallback còn lại → thiếu TK/kho thì để trống + validator báo `INVALID_ACCOUNT` (có từ FIX-ACC-05A)
  thay vì bịa mã; message nêu rõ thiếu gì + cấu hình ở đâu. Riêng (4): thiếu dòng tiền → để trống `CashAccountId`.
- **Nghiệm thu:** build 0 error; test xanh; grep `"3311"|"1561"|"13311"|"KHO1"` trong 4 file → hết ở tầng ghi
  (chỉ còn prefill/test); test tay: bỏ trống TK đối ứng → bị chặn với message rõ thay vì tự điền.

## FIX-TEST-02 — Test vòng đời ghi sổ trên DB sao chép
- **Mức:** [ƯU TIÊN] · **Ước lượng:** 2 ngày. **Phụ thuộc:** sau FIX-ACC-01 → FIX-ACC-05B (test khóa thành quả).
- **Hiện trạng:** `VoucherValidatorTests.cs` có 4 unit thuần (cân/lệch/draft/builder). Chưa có test đầu-cuối nào
  cho ghi sổ, trùng số, khóa kỳ, đảo CT trên DB thật.
- **Được sửa:** `NewaccNet.ArchitectureTests/VoucherValidatorTests.cs` (bổ sung case cho mọi mã lỗi mới:
  `DUPLICATE_VOUCHER_NO`, `INVALID_ACCOUNT`, `PERIOD_LOCKED`, `UNBALANCED_ENTRIES`, `EMPTY_JOURNAL_ENTRIES`,
  `MISSING_VOUCHER_DATE`), file mới `NewaccNet.ArchitectureTests/VoucherPostingRoundtripTests.cs`
  (theo mẫu `PluginLifecycleTests.cs`: copy accdb ra temp, `ConfigManager` trỏ temp, `finally` dọn + `.laccdb`,
  `[assembly: CollectionBehavior(DisableTestParallelization = true)]` đã có — tái dùng).
- **KHÔNG:** sửa code sản phẩm (task này chỉ test; phát hiện bug → ghi báo cáo, không tiện tay sửa).
- **Các bước — `VoucherPostingRoundtripTests.cs` tối thiểu 6 test:**
  1. Thu tiền qua gateway → phát sinh TK tiền + TK đối ứng tăng đúng số tiền (đọc trực tiếp từ DB bản sao;
     nếu có calculator dùng chung gọi được thuần thì dùng, không thì truy vấn tổng hợp LLBLGen).
  2. Nhập kho qua gateway → tồn kho + công nợ tăng đúng (cùng cách đọc như test 1).
  3. Trùng số CT → bị chặn, DB không đổi (đếm dòng trước/sau).
  4. Khóa kỳ → sửa/xóa/đảo CT kỳ cũ bị chặn; CT kỳ mới vẫn ghi được.
  5. Đảo 1 CT đã ghi → số dư các TK liên quan về đúng trước khi ghi CT gốc.
  6. Áp `Scripts/unique-voucherno.sql` (từ FIX-ACC-05A) lên bản sao: bản sao có trùng → liệt kê đúng;
     bản sao sạch → index tạo được. (Chốt có áp index vào `template.accdb` hay không — ghi khuyến nghị vào báo cáo,
     KHÔNG tự áp.)
- **Nghiệm thu:** `dotnet test` xanh toàn bộ (số test tăng đúng số test mới, không test nào đỏ/bỏ qua);
  `sampledb/mydata.accdb` hash không đổi sau test (ghi hash trước/sau vào báo cáo).

## FIX-ARCH-04 — Test kiến trúc còn thiếu (spec v5 §10.1)
- **Mức:** [THƯỜNG] · **Ước lượng:** 1–2 ngày. **Phụ thuộc:** sau FIX-ARCH-01 (quét trạng thái cuối).
- **Hiện trạng:** mới có test 10.1(1) AI.Platform, 10.1(2) Contracts, cấm tham chiếu plugin. Còn thiếu theo spec:
  10.1(4) (Wpf chỉ `Composition` dùng kiểu cụ thể AI.Platform + danh sách ngoại lệ màn hình cũ chỉ được giảm),
  10.1(5) (không `SaveEntity` sổ ngoài `Core.Posting`), 10.1(6) (`IAiTool` chỉ ở Tools/plugin),
  10.1(7) (đóng băng `NewaccNet.AI` cũ), cấm WinForms, cấm SQL/AI-call trong `.xaml.cs` (R6).
- **Được sửa:** `NewaccNet.ArchitectureTests/ArchitectureRulesTests.cs` (mở rộng) và/hoặc file test mới cùng thư mục +
  file dữ liệu `TestData/Architecture/legacy-ai-types.txt` (mới, nếu làm 10.1(7)).
- **KHÔNG:** sửa code sản phẩm (trừ khi test phát hiện vi phạm mới do P1 gây ra — khi đó dừng, báo reviewer, không tự sửa).
- **Các bước:**
  1. 10.1(6) + cấm WinForms (NetArchTest, 30 phút).
  2. 10.1(4): quét Wpf (trừ namespace `Composition` + danh sách ngoại lệ màn hình cũ liệt kê rõ trong test).
  3. 10.1(5): quét mã nguồn `*.cs` (trừ test, trừ `NewaccNet.Core/Posting/**`) tìm `SaveEntity` đi kèm
     `JournalVoucherEntity|JournalEntryEntity|InventoryVoucherEntity|DebtDetailEntity` — fail khi thấy.
     (Cách này **thay thế luôn test quét raw SQL của NR-05a** — gộp chung 1 test quét nguồn, đỡ trùng việc.)
  4. 10.1(7): chụp danh sách public type `NewaccNet.AI` vào txt, fail khi tăng.
  5. R6: quét `*.xaml.cs` (trừ ngoại lệ liệt kê) tìm `OleDb|SqlCommand|HttpClient|OpenRouter|IAiService` — fail khi tăng
     so với baseline liệt kê trong test (không bắt xóa cũ, chỉ cấm mới — đúng FIX-ARCH-02 sau này).
- **Nghiệm thu:** build 0 error; test xanh; mỗi test mới có comment dẫn rule (§10.1(x)/R6/R7).

## TASK-RVX — Tồn đọng review 15/11 (vệ sinh)
- **Mức:** [THƯỜNG] · **Ước lượng:** 1–2 ngày. Song song được với mọi task từ số 5 (không trùng file).
- **Nội dung:** toàn bộ NR-01…NR-09 trong `docs/REVIEW_A1_RV1-RV4_20261115.md` §7, **trừ NR-05a** (đã gộp vào
  FIX-ARCH-04 bước 3) — gồm: đính chính báo cáo B1/RV3/DM01 + `current_session.md` (NR-01, NR-03),
  sửa ghi chú §8.6 spec (NR-04), test quét nguồn còn lại + assert cột + test reader (NR-05b, NR-06),
  warning CS0618/CS8602 (NR-07), vệ sinh `catch {}`/NHÓM 6/`Register`/docstring/sample export (NR-08),
  hồi tố khai báo ngoài-"Được sửa" + báo cáo RV5 (NR-09). NR-02 (khởi tạo `Sys_*` đa DB) **tách sang RV6 sau P1**
  (đụng Core runtime, không gộp vào task vệ sinh).
- **Được sửa:** đúng danh sách trong review §8 TASK-RVX (docs + 3 file test + Suggester + ExportHelper + XAML +
  MasterDataImportSchemas + SamplePlugin + PiiMaskingStep).
- **Nghiệm thu:** như review §8: hết warning mới, +3 test, báo cáo khớp code từng câu.

---

## 2. Quyết định thiết kế đã chốt (AI-coding không hỏi lại, chỉ làm theo)

| # | Quyết định | Lý do / bằng chứng |
|---|---|---|
| 1 | Khóa kỳ lưu trong JSON `Dbconfig.VoucherPostingConfig` (`{"lockDate": ...}`), không thêm cột/table | Entity `Dbconfig` hết trường thừa; CẤM regen LLBLGen (R9); theo mẫu `CashPostingConfig` sẵn có |
| 2 | Đảo CT ghi liên kết 2 chiều trong `ExtData` JSON, không thêm cột | `JournalVoucher` không có cột Void/Status; `ExtData` sinh ra cho việc này |
| 3 | `Bookflag = true` là "đã ghi" — cấm xóa vật lý; chỉ đảo/unpost; xóa vật lý chỉ khi chưa ghi + kỳ mở | Quy ước hiện hành trong code (`VoucherEntryWindow:730`, CashBank `Bookflag=false` mặc định) |
| 4 | Plugin set `Approved` + audit `AutoApprovedByPlugin` khi ghi qua draft service | Giữ nguyên hành vi ghi thẳng hiện tại (có thêm validator); không áp duyệt tay cho luồng tất định |
| 5 | Kho/ERP dùng `DraftType.GeneralJournal`, không thêm enum | Enum đã có; factory chỉ thiếu builder — thêm builder, không đụng contract |
| 6 | Prefill TK trên form (DTO) được giữ; cấm fallback cứng **lúc ghi** | Prefill là UX; bịa lúc ghi là sai số liệu — tách 2 việc ở FIX-ACC-05B |
| 7 | Unique index `VoucherNo` làm script + test trước, áp vào template/DB thật sau (chốt ở FIX-TEST-02) | DB cũ có thể đã trùng — áp bừa sẽ nổ; kế toán xử lý trùng trước |
| 8 | Mỗi kiểm tra validator là 1 method riêng + 1 mã lỗi riêng (`DUPLICATE_VOUCHER_NO`, `INVALID_ACCOUNT`, `PERIOD_LOCKED`) | Test độc lập từng mã; UI bắt mã để nhảy đến chỗ lỗi như mẫu `BtnSave_Click` |

## 3. Tiêu chí "đủ dùng" (xong P1 = đạt)

- [ ] Mọi ghi sổ (tay, lô, Thu/Chi, kho, ERP, số dư đầu kỳ) đều qua validator + gateway, trong transaction.
- [ ] Không còn đường xóa vật lý chứng từ đã ghi từ bất kỳ màn hình/service nào; muốn sửa sai chỉ có đảo/unpost.
- [ ] Có khóa kỳ: ngày khóa trở về trước không sửa/xóa/đảo được; mở khóa lại được.
- [ ] Không trùng số chứng từ (validator chặn + unique index đã chốt áp dụng); TK hạch toán phải tồn tại và là TK lá.
- [ ] New/Navigate/Save đều chặn khi lệch Nợ/Có; số dư đầu kỳ cân mới lưu được.
- [ ] Không TK/kho mặc định bịa lúc ghi; thiếu → báo rõ thiếu gì.
- [ ] `template.accdb` không bao giờ bị ghi nhầm; test vòng đời xanh; `sampledb` nguyên vẹn sau test.
- [ ] Mỗi task 1 báo cáo + 1 commit; reviewer (Muse) đã review xong từng task.

## 4. Câu hỏi còn mở (chỉ 1 — đã cố đóng hết ở §2)

1. **Áp unique index `VoucherNo` vào `template.accdb` + DB đang dùng khi nào?** — Mặc định: FIX-TEST-02 chạy thử
   trên bản sao và đề xuất; chủ dự án chốt "áp ngay / áp từ năm sau / chỉ DB mới" rồi mới có task áp dụng.
   Mọi task P1 khác không chờ câu này.

## 5. Checklist nộp từng task (AI-coding tự tick trong báo cáo)

- [ ] Chỉ sửa file trong "Được sửa"; `git diff --stat` của đúng commit task đính kèm (lấy bằng lệnh, không viết tay).
- [ ] Build toàn solution: 0 error. `NewaccNet.ArchitectureTests`: pass toàn bộ (ghi rõ số lượng).
- [ ] Mỗi fix PHẢI có test đi kèm (không test = chưa xong); test DB chạy trên bản sao temp, hash `sampledb` không đổi.
- [ ] Không vi phạm R1–R28; không sửa `dataaccess/`, `template.accdb`, `sampledb`, chữ ký interface đã có.
- [ ] Tính năng mới sau công tắc (mặc định tắt) nếu thay đổi hành vi cũ — riêng các guard chặn sai phạm kế toán
  thì BẬT luôn (đây là sửa sai, không phải tính năng mới).
- [ ] Báo cáo `docs/BAO_CAO_NGHIEM_THU_<MÃ>.md` + 1 commit riêng + báo reviewer (Muse) review. Dừng, chờ giao task kế.

