# CHUẨN PHÁT TRIỂN NEWACCNET — Rule, Backlog & Lộ trình cho nhiều AI phối hợp
> **Ngày:** 11/11/2026 · **Căn cứ:** toàn bộ md hiện có + báo cáo review toàn diện 11/11/2026.
> **Mục đích:** một tài liệu duy nhất để nhiều AI-coding (Antigravity, Cursor, Claude Code, Codex…)
> làm việc song song mà không giẫm chân nhau, không phá cái đang chạy.

## 0. Cách dùng & thứ tự ưu tiên tài liệu
1. Đầu mỗi phiên, AI **PHẢI** đọc tài liệu này + `.ai_context/03_tasks/current_session.md` trước khi làm gì khác.
2. Khi mâu thuẫn về **AI/Plugin** → `docs/AI_PLATFORM_AND_PLUGIN_SPEC_v5.md` thắng (theo `AGENTS.md`).
3. Các mảng còn lại → tài liệu này là chuẩn điều phối chung; md chi tiết (danh sách ở Mục 7) là tham khảo nghiệp vụ.
4. Cuối mỗi phiên, AI tự tóm tắt tiến độ và **ghi đè** `.ai_context/03_tasks/current_session.md` (tiết kiệm token phiên sau).

## 1. Định hướng sản phẩm (chốt với chủ dự án 11/11/2026)
- Phần mềm **hướng tới miễn phí**. Ưu tiên tuyệt đối: **đúng số liệu kế toán → chạy ổn định → dễ dùng**.
- **Bản quyền/license KHÔNG phải ưu tiên** ở giai đoạn này; chỉ tính tới thu phí (để tái đầu tư) khi đã có lượng người dùng lớn. Mọi task license trong backlog ở mức **LOW**, không làm trước các task kế toán/bảo mật dữ liệu người dùng.
- Hai nhóm người dùng (theo spec v5): kế toán giỏi dùng **Core thuần** (AI tắt mặc định) và người làm nghiệp vụ dùng **Core + Plugin**.

## 2. Stack & phiên bản chuẩn (CẤM tự ý đổi)
| Thành phần | Chuẩn | Ghi chú |
|---|---|---|
| .NET | 10 (`net10.0-windows` cho app) | Solution chính đã đạt; tool ngoài slnx (HddtDownloader net8.0) được miễn |
| DevExpress | **25.2.3** | Toàn bộ control WPF, Grid, XtraReport; icon SVG CẤM đoán path |
| ORM | **LLBLGen Pro 5.12.0** | Entity/Adapter duy nhất chạm DB; CẤM stored procedure xử lý nghiệp vụ |
| DB hỗ trợ | Access / SQL Server / PostgreSQL | Schema cố định `Newacc` trên SQL Server/PG; xem `docs/DATABASE_MIGRATION_AND_REPLICATION_GUIDE.md` |
| Theme | `Office2019Colorful` toàn cục | Set 1 lần ở `App.xaml.cs`; CẤM hardcode theme cục bộ |
| Window base | `dx:ThemedWindow` | CẤM `<Window>` mặc định của WPF |

## 3. Rules bắt buộc (đánh số R1–R28 để trích dẫn trong task)
Từ khóa: **PHẢI** = bắt buộc; **CẤM** = không bao giờ; **NÊN** = mặc định, lệch phải ghi lý do.
### 3.1. Kế toán (Accounting-first)
- **R1.** Mọi chứng từ vào sổ **PHẢI** qua `IPostingGateway`/`IDraftPostingService` và `VoucherValidator` (cân Nợ=Có, TK lá, trùng số…).
  CẤM `SaveEntity` trực tiếp lên `JournalVoucher/Entry` và bảng sổ ngoài gateway (kể cả plugin — N2 của v5).
- **R2.** Chứng từ chỉ hợp lệ khi `Sum(Amount*Dbcr) == 0`. **Hard-block Save/New/Navigate** khi lệch
  (theo `VOUCHER_PROCESS.md` §7; hiện New/Navigate chưa block — xem FIX-ACC-04).
- **R3.** CẤM xóa vật lý chứng từ đã ghi sổ. Sửa sai **PHẢI** bằng bút toán đảo (Reverse/Void), tôn trọng `Bookflag` và khóa kỳ.
- **R4.** Con số cuối cùng (tổng tiền, thuế, số dư) **PHẢI** do code tất định tính/lấy từ calculator. Model AI CẤM là nguồn số liệu (N3).
- **R5.** Mọi tính toán mới tuân thủ "giữ nguyên vỏ hàm": validate + kiểm tra khóa sổ + audit log dùng chung, chỉ tráo lõi;
  mặc định chạy ORM, nhánh Stored Procedure chỉ dành cho bản Enterprise sau này và có safe fallback
  (theo `docs/KIEN_TRUC_TINH_TOAN_VA_SCHEMA_MO_RONG.md`).
### 3.2. Kiến trúc code
- **R6.** MVVM nghiêm ngặt: CẤM business logic, prompt, lời gọi AI/SQL mới trong code-behind `.xaml.cs`.
- **R7.** CẤM `System.Windows.Forms` (namespace, control, sự kiện) dưới mọi hình thức.
- **R8.** DB-agnostic: toàn bộ truy vấn qua LLBLGen; CẤM stored procedure/view/trigger xử lý nghiệp vụ;
  CẤM SQL thô/OleDb trong UI (vi phạm hiện tại — xem FIX-ARCH-02).
- **R9.** CẤM sửa `dataaccess/` (code LLBLGen sinh). Code mở rộng entity đặt ở `DataAccessCustom/` (đã có `Directory.Build.targets` nhồi vào khi build).
- **R10.** "Thêm cạnh, không sửa giữa" (v5 §0A): cái đang chạy để yên; tính năng mới nằm sau **công tắc cấu hình, mặc định tắt**;
  interface mới là tùy chọn; bảng hệ thống mới tự tạo bằng DDL theo mẫu `DbDraftStore`, không thêm vào `template.accdb`/LLBLGen.
### 3.3. Plugin & AI (tóm tắt — chi tiết ở spec v5, các N1–N16 giữ nguyên hiệu lực)
- **R11.** Plugin CẤM `ALTER TABLE` bảng Core; bảng riêng tiền tố `Plg_<Key>_` + khai báo `IPluginSchema`; bảng Core CẤM FK tới bảng plugin.
- **R12.** Gỡ plugin: Core điều phối, chỉ DROP bảng trong `Sys_PluginTable` của đúng plugin; chứng từ đã ghi sổ giữ nguyên;
  gỡ xong BCTC/sổ cái **không đổi một đồng** (có test 10.2 chứng minh).
- **R13.** AI CẤM ghi sổ, chỉ đề xuất vào `VoucherDraft.Suggestions`; người dùng duyệt rồi mới ghi qua gateway.
  Mọi lời gọi AI mới PHẢI qua `IAiService`; tool chỉ có quyền `Read`/`DraftWrite`, CẤM `Post`.
- **R14.** Plugin gọi AI chỉ qua `IPluginContext.GetService<IAiService>()`; CẤM API key riêng, CẤM màn hình cấu hình AI riêng, CẤM `HttpClient` tới endpoint AI ngoài `NewaccNet.AI.Platform`.
### 3.4. Báo cáo, UI, dữ liệu tham chiếu
- **R15.** Sổ sách/BCTC = `XtraReport` band layout + Calculator + Filter window (theo `.ai_context/02_rules/report_rules.md`).
  CẤM grid (kể cả grid ẩn) và CẤM `PrintGridControl` cho loại này. `PrintGridControl` **chỉ** cho in danh mục.
- **R16.** GridControl danh mục: `ShowSearchPanelMode="Always"`, `ShowAutoFilterRow="False"`, giữ header filter;
  form inline-edit có đủ 4 nút **Lưu → Xóa → In → Làm mới**, `NewItemRowPosition="Bottom"`, FK dùng dropdown.
- **R17.** Nguồn cho LookUp/ComboBox/filter PHẢI độc lập (POCO/DTO, query đúng 1 bảng danh mục), CẤM JOIN dữ liệu giao dịch.
- **R18.** Mọi load/tính toán nặng PHẢI `async/await` + `WaitIndicator`, dispose adapter ngay khi xong; không treo UI.
### 3.5. Bảo mật (mức phù hợp phần mềm miễn phí)
- **R19.** Secret (API key, password, connection string) CẤM plaintext trên đĩa — dùng DPAPI/kho bí mật; CẤM fail-open trả plaintext.
- **R20.** Mọi SQL tự viết PHẢI tham số hóa; CẤM nối chuỗi identifier (tên DB/bảng) từ input mà không escape/allowlist.
- **R21.** Mật khẩu PHẢI salted-hash có iteration (CẤM SHA256 trần/MD5 cho mật khẩu mới); login PHẢI có rate-limit/delay.
- **R22.** Kiểm tra quyền PHẢI ở tầng service, CẤM chỉ ẩn/disable control phía client.
- **R23.** CẤM commit dữ liệu thật (PII, hóa đơn thật, DB có user thật) vào repo; fixture test PHẢI là dữ liệu giả/ẩn danh rõ ràng.
- **R24.** File chạy/phụ thuộc phát hành (installer, prereq, plugin) PHẢI kiểm được nguồn gốc (hash/chữ ký/allowlist) trước khi chạy với quyền cao.
- **R25 (LOW — để sau).** Cơ chế license thu phí chỉ làm khi có lượng người dùng lớn; hiện tại CẤM đầu tư thêm vào license ngoài việc không làm hỏng cái đang có.
### 3.6. Quản lý DB cho plugin (system rule — chốt 11/11/2026)
- **R26.** Bảng plugin (`Plg_*`) CẤM đi qua LLBLGen designer/`dataaccess/` (không generate lại khi plugin sinh bảng/cột).
  Mọi truy cập PHẢI qua `IPluginDbSession` generic do Core sở hữu — CRUD theo (bảng, cột, filter, giá trị).
  CẤM raw SQL và CẤM mọi code đặc thù DB (quote identifier, marker tham số, lấy identity, kiểu DDL) trong plugin.
- **R27.** Core đóng gói toàn bộ khác biệt dialect (Access/SQL Server/PostgreSQL) bên trong session:
  kiểm tên bảng/cột khớp đúng khai báo `IPluginSchema` (guard tiền tố `Plg_<Key>_` + allowlist cột), tham số hóa mọi giá trị,
  cấp transaction, DDL 3 phương ngữ theo mẫu `DbDraftStore`. Plugin chỉ khai báo schema + gọi CRUD.
- **R28.** Trường mới xử lý ở 2 tầng: (a) nâng schema theo phiên bản → `IPluginSchema.Migrations` (DDL versioned 3 dialect);
  (b) trường tùy biến lúc chạy → slot + `ExtData` JSON, không DDL (theo mẫu `CustomFieldDefinition` của Core).
  Plugin chỉ được "tốt nghiệp" sang project LLBLGen riêng khi query vượt khả năng session generic và được chủ dự án duyệt.

## 4. Quy ước phối hợp nhiều AI (bắt buộc)
1. **Một task — một owner — một danh sách file.** Mỗi task có ID duy nhất (`FIX-…` ở Mục 5, `A1…E4` ở spec v5).
   Hai task chạy song song CẤM sửa trùng file. Chủ dự án (hoặc AI điều phối) giao task, không AI nào tự nhận task mới khi chưa nộp task cũ.
2. **Chỉ sửa file trong danh sách "Được sửa".** Thấy vấn đề ngoài phạm vi → ghi vào báo cáo, CẤM "tiện tay" sửa (kế thừa v5 §0A + §11).
3. **Nộp task = báo cáo nghiệm thu** `docs/BAO_CAO_NGHIEM_THU_<ID>.md` theo mẫu `docs/BAO_CAO_NGHIEM_THU_TASK_T1.md`:
   phạm vi, file đổi (`git diff --stat`), kết quả build/test, checklist Mục 6, câu hỏi còn mở. **Dừng sau mỗi task.**
4. **Cuối phiên ghi đè** `.ai_context/03_tasks/current_session.md`: đã làm gì, đang dở ở đâu, phiên sau đọc tiếp file nào.
   CẤM quét lại toàn bộ repo khi current_session đã có bối cảnh.
5. **Mâu thuẫn code:** task nào chạm `NewaccNet.Core/Posting`, `VoucherValidator`, schema DB hoặc `NewaccNet.slnx`
   PHẢI báo trước để sắp xếp nối tiếp, không chạy song song với task chạm cùng vùng.
6. **Ngôn ngữ:** code comment + báo cáo bằng tiếng Việt; tên symbol giữ tiếng Anh theo codebase hiện tại.

## 5. Backlog khắc phục (từ review 11/11/2026, đã hiệu chỉnh theo hướng miễn phí)
Mức: **CRITICAL** (sai số liệu/mất an toàn) > **MAJOR** (làm sớm) > **MEDIUM** > **LOW** (để sau).
Mỗi task ghi file trọng tâm để chia việc không trùng nhau; AI tự liệt kê đủ "Được sửa" trong báo cáo.
### 5.1. Đúng đắn kế toán — làm trước tiên
| ID | Mức | Việc | File trọng tâm |
|---|---|---|---|
| FIX-ACC-01 | CRITICAL | Mọi đường ghi sổ qua validator+gateway: `CashVoucherDataService.SaveVoucher`, `WarehousePostingGateway.SaveVoucher`, `OpeningBalanceWindow.SaveData` PHẢI qua `VoucherValidator` + `IPostingGateway` (R1) | `NewaccNet.Plugin.CashBank/Services/CashVoucherDataService.cs`, `NewaccNet.Core/Posting/WarehousePostingGateway.cs`, `OpeningBalanceWindow.xaml.cs` |
| FIX-ACC-02 | CRITICAL | Bỏ xóa vật lý chứng từ đã ghi sổ; thêm Reverse/Void/Unpost tôn trọng `Bookflag` (R3) | `VoucherListView.xaml.cs`, `VoucherEntryWindow.xaml.cs`, `IVoucherPostingService.cs`, `*DeleteVoucherInternal` |
| FIX-ACC-03 | MAJOR | Thêm khóa kỳ kế toán (`LockDate`/`PeriodLock`): validator + UI chặn sửa/xóa chứng từ kỳ đã khóa (R3) | `DbConfigService.cs` (`CanUpdateVoucher`), `IVoucherValidator.cs`, các màn hình voucher |
| FIX-ACC-04 | MAJOR | Hard-block New/Navigate khi chứng từ lệch (R2); kiểm tra cân số dư đầu kỳ khi lưu | `VoucherEntryWindow.xaml.cs`, `OpeningBalanceWindow.xaml.cs` |
| FIX-ACC-05 | MAJOR | Chống trùng `VoucherNo` (validator + unique constraint DB nếu chưa có); kiểm tra `AccountId` tồn tại và là TK lá; bỏ TK mặc định cứng 3311/1561/13311 khi thiếu (R1) | `IVoucherNumberService.cs`, `IVoucherValidator.cs`, `IPostingGateway.cs` |
| FIX-ACC-06 | MEDIUM | Chốt dung sai tiền tệ thống nhất (thay ngưỡng ngầm 0,5đ); làm tròn ngoại tệ + sinh bút toán chênh lệch tỷ giá; bổ sung đánh giá lại ngoại tệ cuối kỳ | `IVoucherValidator.cs`, `CurrencyLiabilityWindow.xaml.cs`, `DiaryCalculator.cs` |
| FIX-ACC-07 | MEDIUM | Đối chiếu totals hóa đơn với `Journal/VatEntry` đã ghi; chặn ghi đè hóa đơn đã hạch toán (`VoucherId` đã SELECT nhưng chưa dùng); gọi `ExistsBySourceRefAsync` chống draft trùng | `ThreeTierVoucherTransformer.cs`, `TaxInvoiceDbService.cs`, `DbDraftStore.cs` |
### 5.2. Kiến trúc & tuân thủ
| ID | Mức | Việc | File trọng tâm |
|---|---|---|---|
| FIX-ARCH-01 | CRITICAL | Plugin ghi sổ qua `IDraftPostingService` thay vì `SaveEntity` trực tiếp (N2/R1) — phối hợp với FIX-ACC-01, không chạy song song | `ErpInventoryIngestionService.cs:92`, `CashVoucherDataService.cs:384` |
| FIX-ARCH-02 | MAJOR | Chuyển SQL/OleDb khỏi code-behind sang Core service qua LLBLGen (R6/R8): `CategoryExcelImportWindow`, `PartnerExtractWindow`, `InventoryItemExtractWindow`, `CategoryUpsertService` | `NewaccNet.Wpf/AppSystem/Directory/`, `.../TaxInvoice/`, `.../AI/OfficeImport/` |
| FIX-ARCH-03 | MAJOR | `TaxInvoiceDbService` bỏ provider ACE.OLEDB viết cứng, chạy đa DB (R8); tách `new OpenRouterGateway` khỏi `AiAssistantWindow` (R6 — hoặc để Luồng C của v5) | `NewaccNet.TaxInvoice/`, `AiAssistantWindow.xaml.cs` |
| FIX-ARCH-04 | MEDIUM | Bổ sung test kiến trúc v5 §10.1 còn thiếu (cấm WinForms/MVVM/plugin-clean-core/save-ngoài-gateway/đóng băng `NewaccNet.AI`) | `NewaccNet.ArchitectureTests/` |
### 5.3. Bảo mật (giữ mức vừa đủ cho phần mềm miễn phí)
| ID | Mức | Việc | File trọng tâm |
|---|---|---|---|
| FIX-SEC-01 | MAJOR | Secret qua DPAPI, bỏ fail-open plaintext: `ConfigManager`/`AppConfig` (API key, password, connection string), `DataEncryptionHelper`, token hóa đơn (R19) | `NewaccNet.Core/Data/ConfigManager.cs`, `AppConfig.cs`, `NewaccNet.TaxInvoice/DataEncryptionHelper.cs`, `TaxInvoiceDbService.cs:121-144` |
| FIX-SEC-02 | MAJOR | Vá SQLi DbMigrator: escape/allowlist `dbName` ở `CREATE DATABASE`, `TableName` từ CSV (R20) | `DbProvisioningService.cs:81`, `DataReplicationService.cs:121,157,181` |
| FIX-SEC-03 | MAJOR | Mật khẩu salted-hash + rate-limit login; bỏ preview password plaintext; kiểm tra quyền ở service (R21/R22) | `SecurityHelper.cs`, `UserEditorWindow.xaml.cs`, `LoginWindow.xaml.cs`, `AuthHelper.cs`, `DbConfigWindow.xaml.cs`, `TransferBalanceWindow.xaml.cs` |
| FIX-SEC-04 | MEDIUM | Rà soát + xóa dữ liệu thật khỏi repo (`TestData/HddtMock`, sampledb/template có user); fixture chỉ dùng dữ liệu giả (R23) | `TestData/`, `sampledb/`, `Template/` |
| FIX-SEC-05 | MEDIUM | Kiểm nguồn gốc khi phát hành: checksum prereq, allowlist/hash plugin, siết quyền thư mục cài đặt; ký số installer trước khi phân phối rộng (R24) | `Installer/NewaccNet.iss`, `PluginLoader.cs`, `Setup Tool/` |
| FIX-SEC-06 | LOW | License: **để sau** theo R25. Hiện tại chỉ bảo đảm không làm hỏng; khi có lượng người dùng lớn mới thay MD5+salt-công-khai bằng chữ ký bất đối xứng | `DbConfigService.cs`, `Tools/`, `scratch/TestLicense.cs` (xóa cùng FIX-TECH-02) |
### 5.4. Test & CI (xương sống cho nhiều AI phối hợp)
| ID | Mức | Việc | File trọng tâm |
|---|---|---|---|
| FIX-TEST-01 | MAJOR | Dựng gate build+test tối thiểu (script + CI): build slnx 0 error, chạy `ArchitectureTests`; quyết định đưa `TestReader`/`Hddt.Tests` vào slnx hay loại | `build.cmd` (sửa path sai), workflow CI mới, `NewaccNet.slnx` |
| FIX-TEST-02 | MAJOR | Test full mã lỗi `VoucherValidator` + trùng `VoucherNo` + khóa kỳ (đi kèm FIX-ACC-01→05, mỗi fix PHẢI có test) | `NewaccNet.ArchitectureTests/` |
| FIX-TEST-03 | MEDIUM | Test `CostAllocation`/`AssetDepreciation`/`InventoryValuation`/gateway ghi sổ; nâng bao phủ kế toán khỏi ~10–15% | `NewaccNet.Core/CostAllocation/`, `.../Services/`, test mới |
### 5.5. Nợ kỹ thuật
| ID | Mức | Việc | File trọng tâm |
|---|---|---|---|
| FIX-TECH-01 | MEDIUM | Gom code trùng: cụm ListView occ=7, cụm Warehouse occ=5 (giảm ~32% ở 2 plugin); xóa cặp backup `.ai_context/.../MultiSelectComboBox.xaml_1.cs` | `*ListView.xaml.cs`, `NewaccNet.Plugin.ErpWarehouse/Views/`, `.ai_context/helper/` |
| FIX-TECH-02 | MEDIUM | Dọn rác repo: `scratch/`, `Test/` (~30MB), 10 file nháp root, 13 `.bat` cá nhân, `*.bak`, hardcode `D:\` → cấu hình | root, `scratch/`, `Test/`, các file hardcode |
| FIX-TECH-03 | MEDIUM | Bật `Nullable` cho 5 csproj dataaccess + `TestReader`; nâng `Cryptography.Xml`/`Pkcs` hết warning NU1902/NU1903; đồng nhất OleDb/Test.Sdk lệch version | `dataaccess/*/`, `TestReader/`, các `.csproj` |
| FIX-TECH-04 | LOW | Thay 3 `GetAwaiter().GetResult()` bằng async thuần; thay `catch {}` nuốt lỗi bằng log + xử lý rõ ràng | `JsonFileDraftStore.cs`, `ConfigManager.cs`, `DbConfigService.cs:517` |

## 6. Lộ trình (phase nối tiếp, task trong phase song song được nếu không trùng file)
| Phase | Mục tiêu | Task | Tiêu chí xong (exit) |
|---|---|---|---|
| **P0. Dọn nhà & gate** | Repo sạch, build/test chạy 1 lệnh | FIX-TECH-02, FIX-TECH-03, FIX-TEST-01, FIX-SEC-04 | Build slnx 0 error; `ArchitectureTests` pass; CI gate chạy; rác đã xóa |
| **P1. Chốt kế toán** | Không còn đường ghi sổ lách validator | FIX-ACC-01→05, FIX-ARCH-01, FIX-TEST-02, FIX-ARCH-04 | Mọi ghi sổ qua gateway; có khóa kỳ + bút toán đảo; test validator phủ toàn mã lỗi |
| **P2. Tách UI/SQL** | UI sạch SQL, đa DB thật | FIX-ARCH-02, FIX-ARCH-03, FIX-SEC-02, FIX-ACC-06, FIX-ACC-07 | Không còn SQL thô trong UI; TaxInvoice chạy SQL Server/PG; hết SQLi DbMigrator |
| **P3. AI & Plugin** | Theo spec v5 (T1 đã xong) | Luồng A (A1→A5), B (B1→B3), C1, D (D1→D2), E (E1→E4) | Lát cắt A4 chạy sau công tắc; gỡ plugin mẫu sạch không đổi số liệu |
| **P4. Bảo mật vừa đủ** | An toàn dữ liệu người dùng | FIX-SEC-01, FIX-SEC-03, FIX-SEC-05, FIX-TEST-03 | Hết plaintext secret; login có rate-limit; installer ký trước phát hành rộng |
| **P5. Polish** | Nợ kỹ thuật + trải nghiệm | FIX-TECH-01, FIX-TECH-04, C2… (chuyển màn hình AI cũ khi cần) | Trùng lặp 2 plugin < 10%; hết `catch {}` nuốt lỗi |
| **Sau này** | Thu phí khi đông người dùng | FIX-SEC-06 + quyết định của chủ dự án | — |

## 7. Checklist nộp task (mọi FIX-… và A–E đều áp dụng)
- [ ] Chỉ sửa file trong "Được sửa"; `git diff --stat` đính kèm báo cáo.
- [ ] Build toàn solution: 0 error. `NewaccNet.ArchitectureTests`: pass toàn bộ.
- [ ] Tính năng mới sau công tắc, mặc định tắt; tắt → app như cũ.
- [ ] Mỗi fix kế toán/bảo mật PHẢI có test đi kèm (không test = chưa xong).
- [ ] Không vi phạm R1–R28; không sửa `dataaccess/`, `template.accdb`, chữ ký interface đã có.
- [ ] Báo cáo `docs/BAO_CAO_NGHIEM_THU_<ID>.md` + cập nhật `current_session.md`. Dừng, chờ giao task kế.

## 8. Bản đồ tài liệu (đọc gì, khi nào)
| Tài liệu | Dùng khi |
|---|---|
| `AGENTS.md` | Mọi phiên — stack chuẩn + trỏ sang v5 |
| Tài liệu này | Mọi phiên — rule chung, chia task, lộ trình |
| `docs/AI_PLATFORM_AND_PLUGIN_SPEC_v5.md` | Mọi việc AI/Plugin — đặc tả thi công, ưu tiên cao nhất mảng này |
| `VOUCHER_PROCESS.md`, `docs/MATERIAL_TRANSACTION_ARCHITECTURE.md` | Làm chứng từ, vật tư, định khoản |
| `docs/KIEN_TRUC_TINH_TOAN_VA_SCHEMA_MO_RONG.md`, `docs/HUONG_DAN_SUA_TEMPLATE_ACCDB.md` | Tính toán, custom field, sửa schema template |
| `docs/AI_AGENT_ROADMAP.md`, `docs/DATABASE_MIGRATION_AND_REPLICATION_GUIDE.md` | Lộ trình AI M1–M5, chuyển đổi/nhân bản DB |
| `HANDOVER_DOC.md`, `PROGRESS_LOG.md` | Bối cảnh UI/danh mục/báo cáo đã làm |
| `.ai_context/02_rules/*.md`, `.ai_context/01_architecture/*` | Rule C#/report/UI-UX chi tiết, mẫu lưu danh mục |
| `docs/BAO_CAO_NGHIEM_THU_*.md` | Mẫu báo cáo nộp task + lịch sử nghiệm thu |
