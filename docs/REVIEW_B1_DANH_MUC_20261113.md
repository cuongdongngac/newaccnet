# REVIEW CODE THEO TƯ VẤN 11/11/2026 — Task B1 & Chuẩn hóa Danh mục Excel
> **Ngày review:** 13/11/2026 · **Người review:** Muse Code (đối chiếu với tư vấn phiên 11/11/2026)
> **Phạm vi:** toàn bộ working tree chưa commit tại `D:\NewaccNet` (so với HEAD `c453b5a`)
> **Đối tượng đọc:** AI-coding nhận việc tiếp theo. Đọc file này + `docs/NEWACC_DEV_STANDARD.md` là đủ bối cảnh, không cần đọc lại log phiên cũ.

## 0. Bối cảnh: "tư vấn hôm trước" gồm những gì

Phiên 11/11/2026 đã đưa ra 4 nhóm tư vấn, và đợt code này (do AI khác thực hiện) được cho là làm theo:

1. **Báo cáo review toàn diện** (10 agent, 5 mảng): 8 CRITICAL + 13 MAJOR + Top 5 khuyến nghị.
   Khuyến nghị #1 chốt gateway ghi sổ, #2 vá bảo mật, #3 tách SQL/OleDb khỏi UI về Core qua LLBLGen,
   #4 dựng test + CI, #5 dọn nợ kỹ thuật (gom trùng lặp, xóa `catch {}`, xóa rác repo).
2. **Tài liệu chuẩn** `docs/NEWACC_DEV_STANDARD.md`: rule R1–R25, backlog FIX-…, lộ trình P0–P5,
   checklist nộp task, định hướng miễn phí (license hạ xuống LOW).
3. **Quyết định plugin-DB** (thành rule R26–R28, ghi ở 4 chỗ: `AGENTS.md` §3, chuẩn §3.6,
   spec v5 §8.6 + Mục 14 quyết định 7, `current_session.md`):
   bảng plugin CẤM qua LLBLGen; Core sở hữu session generic (CRUD theo bảng/cột/filter/giá trị);
   CẤM raw SQL và code đặc thù DB trong plugin; Core lo quote identifier, marker tham số,
   lấy identity, transaction, DDL 3 phương ngữ; `IPluginSchema` mở rộng định nghĩa cột + `Migrations`.
4. **Quy trình phối hợp nhiều AI** (chuẩn Mục 4 + spec v5 §11–§12): một task một owner,
   chỉ sửa file trong "Được sửa" (danh sách đóng), nộp task bằng báo cáo nghiệm thu, dừng sau mỗi task,
   không gộp nhiều task vào một lần nộp (§11.13).

## 1. Kết luận tổng quan

- **Khung B1 đi đúng hướng** (CRUD generic, guard, Sys tables, vòng đời, plugin mẫu sạch).
  Hai tuyên bố "build 0 error" và "26/26 test pass" đã được review này **chạy lại và xác nhận đúng**.
- **Nhưng B1 chưa đạt nghiệm thu của chính nó** (thiếu test 10.2 trên Access), và **cài plugin mẫu
  gãy 100% trên Access** (CSDL mặc định) — lỗi đã kiểm chứng bằng chạy thật, xem B1-01.
- **Mảng Danh mục/Excel đi ngược khuyến nghị #3**: giữ và nhân rộng pattern OleDb + SQL thô +
  provider viết cứng trong lớp Wpf (đúng file mà review 11/11 đã gắn cờ), xem DM-01.
- Quy trình: việc Danh mục không có mã task, không có báo cáo nghiệm thu, gộp chung lần nộp với B1.

## 2. Bảng tổng hợp phát hiện (mã để AI tiếp theo trích dẫn)

| Mã | Mức | Nội dung | Trạng thái |
|---|---|---|---|
| B1-01 | CRITICAL | Cài plugin mẫu gãy trên Access (migration 2 lệnh gộp 1) | Chưa sửa |
| B1-02 | MAJOR | Thiếu test 10.2 trên Access (nghiệm thu B1) | Chưa làm |
| B1-03 | MAJOR | Giữ method raw SQL, trái ghi chú §8.6 (nhưng hợp §11.7) | Cần quyết |
| B1-04 | MAJOR | `whereClause`/`orderBy`/tên cột không guard, `QuoteIdentifier` không kiểm charset | Chưa sửa |
| B1-05 | MAJOR | Cài/gỡ thiếu backup, transaction, rollback, `ExportDataAsync`, "Tạm tắt" | Chưa sửa |
| B1-06 | MEDIUM | `IPluginSchema` chưa mở rộng định nghĩa cột, plugin còn DDL 3 phương ngữ | Chưa sửa |
| B1-07 | MEDIUM | `using` dispose nhầm connection của transaction ngoài | Chưa sửa |
| B1-08 | MEDIUM | Insert không trả identity (thiếu `@@IDENTITY`/`SCOPE_IDENTITY`/`RETURNING`) | Chưa sửa |
| B1-09 | MEDIUM | `SysPluginRepository` lệch chữ hoa/thường với PG (quoted DDL, query không quote) | Chưa sửa |
| B1-10 | LOW | `catch {}` trống mới + nuốt lỗi mapping | Chưa sửa |
| B1-11 | LOW | Test tham chiếu DLL `bin\Debug` thay vì `ProjectReference` | Chưa sửa |
| B1-12 | LOW | Test kiến trúc chưa cấm phụ thuộc LLBLGen/`DataAccess` ở plugin | Chưa làm |
| B1-13 | LOW | `whereParams` đè tên tham số `@u…` của SET; `CountAsync` trùng code | Chưa sửa |
| B1-14 | LOW | `ValidateRawSql` lọt comment `/**/` và literal, không ép DDL-chỉ-lúc-cài | Chưa sửa |
| DM-01 | MAJOR | `CategoryUpsertService` giữ + nhân rộng OleDb/SQL thô/provider cứng trong Wpf | Chưa sửa |
| DM-02 | MAJOR | Nút "Chuẩn hóa" mới bấm 2 lần nhập rác `[FieldKey]` vào CSDL | Chưa sửa |
| DM-03 | MEDIUM | `Syncronizeflag=false` ép trên cả UPDATE + lệch 2 đường OleDb/LLBLGen | Chưa sửa |
| DM-04 | MEDIUM | Hai đường OleDb/LLBLGen lệch ngữ nghĩa (`Isemployee`, skip âm thầm) | Chưa sửa |
| DM-05 | MEDIUM | Cắt `MaxLength` âm thầm, alias khớp `Contains` gây map nhầm cột | Chưa sửa |
| DM-06 | MEDIUM | Trùng lặp: 5 hàm upsert ~90 dòng + 3 cụm handler ListView + 5 cặp menu | Chưa sửa |
| PROC-01 | MAJOR | Việc Danh mục không mã task, không báo cáo nghiệm thu, gộp lần nộp với B1 | Chưa sửa |
| PROC-02 | MEDIUM | `current_session.md` nhận "Hoàn thành B1" quá sớm + đặc tả sai hành vi nút | Chưa sửa |
| PRE-01 | HIGH* | `GetEffectiveDbPath` fallback ghi vào `template.accdb` (*có sẵn, không phải đợt này) | Chưa sửa |

## 3. Phần A — Task B1 chi tiết (đối chiếu quyết định plugin-DB + spec v5)

### Đã làm đúng (giữ nguyên, không sửa lại)

- A-OK1. R26–R28 có mặt ở 4 chỗ: `AGENTS.md` (dòng Plugin-Database + dòng điều phối nhiều AI),
  `docs/NEWACC_DEV_STANDARD.md` §3.6 dòng 69–78, spec v5 §8.6 dòng 608 + Mục 14 quyết định 7 dòng 838.
  (Chỗ thứ 4 là `current_session.md` đã bị phiên sau ghi đè theo đúng quy tắc overwrite — chấp nhận được.)
- A-OK2. `IPluginDbSession` có đủ CRUD generic (`InsertAsync`, `UpdateAsync`, `DeleteAsync`,
  `CountAsync`, `QueryRowsAsync`, `QueryAsync<T>`) trong `NewaccNet.Contracts/Plugins/IPluginServices.cs`.
  Chỉ **thêm** method, không đổi chữ ký cũ — tuân thủ spec §11.7.
- A-OK3. Guard chặn bảng Core/`Sys_*`/bảng plugin khác (`PluginDbSession.ValidateTableName`,
  `ValidateRawSql`), quote identifier theo dialect, `TOP`/`LIMIT` theo dialect.
  4 test guard trong `NewaccNet.ArchitectureTests/PluginDbSessionTests.cs` đều pass.
- A-OK4. `Sys_Plugin`/`Sys_PluginTable` tự tạo bằng DDL 3 phương ngữ, đúng mẫu `DbDraftStore`
  (`SysPluginRepository.cs` dòng 66–138). Gỡ plugin chỉ DROP bảng đã đăng ký + kiểm lại tiền tố.
- A-OK5. Plugin mẫu (`SamplePlugin.cs`) chỉ gọi CRUD generic, không SQL, không LLBLGen;
  csproj chỉ tham chiếu `NewaccNet.Contracts`, `net10.0-windows`, `Nullable` bật.
- A-OK6. Không sửa `dataaccess/`, không đụng `template.accdb`. Code B1 chưa được nối vào đâu
  (chỉ tự tham chiếu nội bộ) nên vô hại cho tới B2 — coi như đạt §11.12 theo hiệu lực.

### B1-01 [CRITICAL] Cài plugin mẫu gãy trên Access — migration gộp 2 lệnh

**Vị trí:**
`NewaccNet.Plugin.Sample/SamplePlugin.cs` dòng 41–51 (`AccessSql` chứa 2 `CREATE TABLE`
trong 1 chuỗi) + `NewaccNet.Core/Plugins/PluginManagerService.cs` dòng 236–243
(`ExecuteDdlAsync` chạy cả chuỗi bằng đúng 1 `ExecuteNonQuery`).

**Bằng chứng chạy thật** (trên bản sao `sampledb/mydata.accdb`, file gốc nguyên vẹn):
`OPEN-RW=OK`, chạy đúng chuỗi migration mẫu → `OleDbException: Syntax error in CREATE TABLE
statement`, **không bảng nào được tạo** (`HAS-Log=False`, `HAS-Setting=False`).
Tách riêng từng `CREATE TABLE` thì `FIRST-ONLY=OK`. Kết luận: ACE/OleDb không chấp nhận
batch nhiều lệnh trong 1 command — SQL Server và PG thì chấp nhận, nên lỗi chỉ lộ trên Access
(CSDL mặc định của app).

**Hệ quả:** `InstallOrUpgradeAsync(Sample)` trên Access luôn ném exception ở bước DDL;
`InstallAsync` (dữ liệu mặc định) không bao giờ chạy, metadata không ghi. Tuyên bố
"Multi-DB bảo toàn 100% trên Access, SQL Server và PostgreSQL" trong báo cáo B1 là **sai**.

**Cách sửa (AI tiếp theo làm):**
trong `ExecuteDdlAsync`, tách migration thành từng lệnh rồi chạy lần lượt trên cùng 1 connection:

```csharp
private static IEnumerable<string> SplitSqlBatch(string sql)
{
    // Tách theo ';' ở cuối dòng/cuối chuỗi; đủ cho migration DDL (không chứa trigger/procedure).
    return sql.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
              .Select(s => s.Trim())
              .Where(s => s.Length > 0);
}

private static async Task ExecuteDdlAsync(string sql, CancellationToken ct)
{
    using var conn = AppDataAccessAdapter.CreateRawConnection();
    await conn.OpenAsync(ct);
    foreach (var stmt in SplitSqlBatch(sql))
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = stmt;
        await cmd.ExecuteNonQueryAsync(ct);
    }
}
```

Lưu ý: `;` có thể nằm trong literal — migration DDL của plugin hiếm khi có literal chứa `;`,
chấp nhận và ghi chú giới hạn này vào comment + báo cáo. Không sửa `SamplePlugin.cs`
(cứ để 2 lệnh gộp — đó chính là case kiểm thử).

**Nghiệm thu:** B1-02 pass trên Access (cài Sample thành công, đủ 2 bảng + 2 dòng seed).

### B1-02 [MAJOR] Thiếu test 10.2 — nghiệm thu bắt buộc của B1

Spec v5 dòng 755: "**Nghiệm thu:** test 10.2 trên Access (và SQL Server nếu có môi trường):
cài → gỡ sạch → danh sách bảng/cột trùng khớp ban đầu; guard từ chối DROP bảng ngoài danh sách."
Hiện tại 4 test đều không chạm DB. Không có test này thì B1-01 mới lọt.

**Cách làm:** thêm file `NewaccNet.ArchitectureTests/PluginLifecycleTests.cs`:

1. `[Fact] Install_Uninstall_Roundtrip_On_Access_Should_Restore_Schema()`:
   copy `sampledb/mydata.accdb` (đường dẫn tương đối từ `AppContext.BaseDirectory`) ra
   `Path.GetTempPath()` + GUID, đặt `ConfigManager.Current.DbType = Access`,
   `AccessFilePath = <bản sao>`, `BuildConnectionString()` (không gọi `SaveConfig`).
   Chụp danh sách bảng + cột (qua `GetOleDbSchemaTable`) → `InstallOrUpgradeAsync` Sample →
   assert có `Plg_Smp_Log`, `Plg_Smp_Setting`, `Sys_Plugin`, `Sys_PluginTable` và seed
   (`CountAsync("Plg_Smp_Setting") >= 1`) → smoke CRUD (insert/query/update/delete/count
   trên `Plg_Smp_Setting`) → `UninstallCleanAsync("Smp")` → assert danh sách bảng/cột
   trùng khớp snapshot ban đầu (cho phép `Sys_*` còn lại — ghi rõ quyết định này).
   `finally` xóa bản sao + `.laccdb`. CẤM trỏ vào file gốc trong repo.
2. `[Fact] Uninstall_Should_Refuse_Table_Outside_Prefix()`: seed 1 dòng `Sys_PluginTable`
   với `TableName = 'JournalVoucher'` (trực tiếp OleDb) rồi assert `UninstallCleanAsync`
   ném `UnauthorizedAccessException`.
3. `[Fact] Install_Should_Reject_Table_Without_Prefix()`: schema giả có bảng `Evil_T`
   → assert `InstallOrUpgradeAsync` ném `InvalidOperationException`.

**Nghiệm thu:** 3 test trên pass trên máy có ACE x64; `dotnet test` toàn bộ xanh.

### B1-03 [MAJOR] Method raw SQL còn lại — mâu thuẫn giữa 2 câu trong tư vấn

Thực tế: `ExecuteAsync(sql)`/`QueryAsync(sql)` vẫn nằm trên `IPluginDbSession`
(`IPluginServices.cs` dòng 59–67, chỉ thêm comment). Ghi chú §8.6 spec v5 của phiên 11/11
nói B1 "thay bằng CRUD generic", nhưng spec §11.7 lại cấm đổi chữ ký interface cũ
("chỉ thêm mới"). B1 chọn theo §11.7 — có lý, nhưng R26 "CẤM raw SQL trong plugin" giờ
không có gì thực thi.

**Cách xử lý (cần chủ dự án chốt 1 trong 2, mặc định chọn a):**
a) Giữ method, gắn `[Obsolete("Plugin mới CẤM dùng raw SQL (R26). Chỉ giữ để tương thích ngược.", false)]`,
   thêm test quét mã nguồn: mọi `*.cs` dưới `NewaccNet.Plugin.*/` (trừ test) không được chứa
   `.ExecuteAsync("` / `.QueryAsync("` với literal SQL. Sửa lại ghi chú §8.6 cho khớp:
   "đường mặc định là CRUD generic; method raw SQL gắn Obsolete, plugin mới CẤM dùng".
b) Xóa hẳn 2 method (phá §11.7, cần chủ dự án duyệt ngoại lệ).

### B1-04 [MAJOR] `whereClause`/`orderBy`/tên cột không qua guard

Thực tế trong `PluginDbSession.cs`: `whereClause` và `orderBy` là chuỗi SQL thô do plugin
viết, nối thẳng vào lệnh (dòng 158, 168, 178, 235, 240) mà **không** qua `ValidateRawSql`.
Plugin có thể đọc bảng Core bằng subquery (`Id IN (SELECT ... FROM JournalVoucher)`).
`QuoteIdentifier` (dòng 94–102) chỉ trim ngoặc, không kiểm charset như `ValidateTableName`,
nên tên cột chứa `]` có thể thoát identifier.

**Cách sửa:**
1. Thêm kiểm `^[A-Za-z0-9_]+$` vào `QuoteIdentifier`, ném `ArgumentException` khi vi phạm
   (cột DB của plugin đều ASCII — đã kiểm `Plg_Smp_*`).
2. Gọi `ValidateRawSql(whereClause)` và `ValidateRawSql(orderBy)` (khi khác rỗng) trong cả 5
   method CRUD. Ghi chú giới hạn: giá trị có chữ `FROM`/`JOIN`… trong literal sẽ bị chặn nhầm —
   đã tham số hóa nên hiếm gặp.
3. Dài hạn (task riêng, cần duyệt contract): bổ sung filter cấu trúc
   `QueryRowsAsync(table, columns, IReadOnlyList<PluginFilter> filters, ...)` với
   `record PluginFilter(string Column, string Op, object? Value)` (`Op` trong
   `=,<>,>,<,>=,<=,LIKE,IN`), Core tự sinh WHERE + tham số. Đây mới đúng chữ "Query(table,
   columns, filters)" trong tư vấn gốc.

**Nghiệm thu:** test mới assert `whereClause` chứa `FROM JournalVoucher` bị chặn;
tên cột `a] , [b` bị chặn; CRUD hợp lệ vẫn chạy (trong B1-02).

### B1-05 [MAJOR] Cài/gỡ thiếu backup, transaction, rollback, export, "Tạm tắt"

Đối chiếu spec §8.7 (dòng 612–626) với `PluginManagerService.cs`:
cài đặt (dòng 98–141) không backup CSDL (bước 2), không transaction (bước 3), không rollback
(bước 4); gỡ sạch (dòng 181–224) không gọi `CheckUninstallAsync` (bước 1), không gọi
`ExportDataAsync` vào `Backups/Plugins/<Key>_<yyyyMMdd_HHmmss>/` (bước 2 + quyết định 4
Mục 14: "gỡ sạch luôn xuất JSON"), không gọi `PurgeAsync` và không xóa draft `SourceKind =
PluginId` (bước 4); không có chức năng "Tạm tắt" (`Status = Disabled`, giữ dữ liệu) dù B1
ghi "cài, nâng cấp, tạm tắt, gỡ sạch theo 8.7". Lỗi DROP bảng giữa chừng chỉ `Debug.WriteLine`
rồi vẫn xóa metadata (dòng 216–222) → bảng mồ côi, không thử lại được.

**Cách sửa (chia 2 bước, bước 1 bắt buộc):**
- Bước 1: `UninstallCleanAsync` nhận thêm `exportFolder`; gọi `CheckUninstallAsync` trước
  (ném nếu `CanUninstall == false`, gom `Warnings` vào kết quả); gọi `ExportDataAsync`;
  gọi `PurgeAsync`; DROP thất bại thì thu vào danh sách lỗi và **giữ** metadata các bảng lỗi,
  chỉ xóa metadata bảng đã DROP xong. Thêm `SetPluginStatusAsync(pluginKey, status)`
  (chỉ nhận `Installed`/`Disabled`, kiểm chữ cái/số) cho "Tạm tắt".
- Bước 2: transaction cài đặt — mở 1 connection, DDL + lifecycle + metadata cùng 1
  transaction trên SQL Server/PG; Access chạy tuần tự + backup file trước
  (`File.Copy` accdb vào `Backups/Plugins/...`), lỗi thì khôi phục file backup.
  Đổi chữ ký `PluginDbSession` để nhận connection dùng chung thay vì `using` riêng
  (liên quan B1-07).

**Nghiệm thu:** gỡ Sample sinh thư mục JSON backup; gỡ lỗi giữa chừng vẫn gỡ tiếp được lần 2;
test 10.2 mở rộng assert file backup tồn tại.

### B1-06 [MEDIUM] `IPluginSchema` chưa mở rộng — plugin còn DDL đặc thù DB

Tư vấn yêu cầu: "`IPluginSchema` mở rộng thêm định nghĩa cột… DDL tạo/nâng bảng viết 1 lần
cho 3 dialect" bởi Core. Thực tế `IPluginSchema`/`PluginMigration` giữ nguyên từ T1
(`NewaccNet.Contracts/Plugins/IPluginSchema.cs` dòng 21:
`record PluginMigration(int ToVersion, string AccessSql, string SqlServerSql, string PostgreSqlSql)`),
nên plugin mẫu vẫn chứa DDL 3 phương ngữ (`AUTOINCREMENT`/`IDENTITY`/`SERIAL` trong
`SamplePlugin.cs` dòng 41–80) — trái chữ R26 ("CẤM… kiểu DDL trong plugin").

**Cách sửa (task thiết kế, cần chủ dự án duyệt vì đụng contract T1):**
thêm `record PluginColumnDef(string Name, PluginColumnType Type, int Length = 0,
bool Nullable = true, bool IsPrimaryKey = false, bool IsIdentity = false)` với
`enum PluginColumnType { Int, Long, Decimal, Text, LongText, DateTime, Bool, Guid }`;
`PluginTableDef` thêm `IReadOnlyList<PluginColumnDef> Columns`; Core viết `DdlGenerator`
sinh DDL 3 phương ngữ; `Migrations` chỉ còn cho ALTER/data-migration. Dùng default interface
member hoặc interface mới `IPluginSchemaV2` để không phá §11.7. Chuyển Sample sang column-def,
xóa DDL viết tay.

### B1-07 [MEDIUM] `using` dispose nhầm connection của transaction ngoài

`PluginDbSession.GetConnection()` (dòng 325–332) trả về `_transaction.Connection` khi có
transaction, nhưng `ExecuteInternalAsync`/`QueryInternalAsync`/`CountAsync` (dòng 181, 346, 365)
lại bọc kết quả trong `using var conn` → dispose connection mà caller còn dùng; lệnh thứ 2
trên cùng transaction sẽ nổ. Hiện chưa ai truyền transaction nên chưa phát tác (bom hẹn giờ
cho B1-05 bước 2).

**Cách sửa:** chỉ dispose khi tự tạo:

```csharp
private DbConnection GetConnection(out bool ownsConnection)
{
    if (_transaction != null && _transaction.Connection != null)
    {
        ownsConnection = false;
        return _transaction.Connection;
    }
    ownsConnection = true;
    return _connectionFactory();
}
// ... dùng xong: if (ownsConnection) { await conn.CloseAsync(); await conn.DisposeAsync(); }
```

### B1-08 [MEDIUM] Insert không trả identity

Tư vấn yêu cầu Core "tự lấy identity (`@@IDENTITY` / `SCOPE_IDENTITY()` / `RETURNING`)".
`InsertAsync` hiện chỉ trả số dòng. Plugin cần id mới (vd bảng Log) thì bó tay.

**Cách sửa:** thêm `Task<object> InsertReturningIdAsync(table, data, ct)` — Access: chạy
`INSERT` rồi `SELECT @@IDENTITY` trên **cùng 1 connection** (bắt buộc, vì vậy phải làm
chung với B1-07); SQL Server: `SCOPE_IDENTITY()`; PG: `INSERT ... RETURNING <pk>`
(cần biết tên PK — lấy cột đầu `IsPrimaryKey` trong column-def B1-06, hoặc tham số `keyColumn`
với mặc định `"Id"`). Test trên Access trong B1-02.

### B1-09 [MEDIUM] `SysPluginRepository` lệch chữ hoa/thường trên PostgreSQL

DDL PG tạo bảng `"Sys_Plugin"` (quoted, giữ chữ hoa — dòng 97–114) nhưng mọi query viết
`FROM Sys_Plugin` không quote (dòng 173, 202, …) → PG gập thành `sys_plugin` → lỗi
"relation does not exist" trên PG thật. Lưu ý: `PluginDbSession` không mắc lỗi này vì
`QuoteIdentifier` luôn quote. `DbDraftStore` (mẫu, dòng 73) mắc cùng pattern — đó là
nợ cũ, tách task riêng, không đổ cho B1.

**Cách sửa:** trong `SysPluginRepository`, dựng tên bảng qua helper quote theo dialect
(`"Sys_Plugin"` cho PG, `[Sys_Plugin]` cho còn lại) cho cả DDL lẫn query. Không đổi
schema `dbo` của SQL Server (đúng mẫu `DbDraftStore`; mâu thuẫn với tài liệu "schema cố
định `Newacc`" là việc của task migration-guide, ngoài phạm vi).

### B1-10 [LOW] `catch {}` trống mới

- `PluginDbSession.cs` dòng 297–300: nuốt lỗi gán kiểu khi map `QueryAsync<T>`.
- `SysPluginRepository.cs` dòng 145–148 (nuốt lỗi khởi tạo + gán cờ đã xong → lần sau
  gọi sẽ lỗi "không có bảng" thay vì lỗi gốc; nếu lần đầu chưa có file accdb thì cả
  process không bao giờ tạo lại) và dòng 160–164 (copy y wart của mẫu).
**Cách sửa:** tối thiểu `Debug.WriteLine` kèm exception; riêng khởi tạo Sys: chỉ nuốt lỗi
"đã tồn tại", lỗi khác cho nổ để người gọi biết. Không refactor `DbDraftStore` trong task này.

### B1-11 [LOW] Test tham chiếu DLL trong `bin\Debug`

`NewaccNet.ArchitectureTests.csproj` dòng 31–35 dùng `<Reference>` + `HintPath` trỏ vào
`..\NewaccNet.Plugin.Sample\bin\Debug\...dll` thay vì `ProjectReference`: phụ thuộc thứ tự
build + cấu hình Debug, chạy test Release sẽ nạp nhầm DLL Debug cũ. Không có phụ thuộc
vòng (Sample → Contracts, không ngược lại) nên cứ đổi thẳng sang `ProjectReference`.

### B1-12 [LOW] Test kiến trúc chưa khóa R26

Test `Plugin_Sample_ShouldNotReference_Wpf_Or_AI`
(`PluginDbSessionTests.cs` dòng 83–97) chỉ cấm `NewaccNet.Wpf`, `NewaccNet.AI*`.
**Thêm** `"SD.LLBLGen.Pro.ORMSupportClasses"`, `"DataAccess"` (R26: bảng plugin cấm qua
LLBLGen) và `"NewaccNet.Wpf"` đã có. Nên thêm 1 test nữa: namespace
`NewaccNet.Core.Plugins` không phụ thuộc `NewaccNet.Wpf` (giữ phân tầng).

### B1-13 [LOW] Đè tên tham số + trùng code

- `UpdateAsync` (dòng 144–156): `whereParams` chứa key `@u0` sẽ **ghi đè** tham số SET
  cùng tên → `SET A=@u0` nhận nhầm giá trị WHERE. Sửa: ném `ArgumentException` khi trùng key.
- `CountAsync` (dòng 172–197) copy nguyên khung execute thay vì dùng chung — tách helper
  `QueryScalarAsync` dùng chung.

### B1-14 [LOW] `ValidateRawSql` còn lọt

Regex dòng 79 chỉ bắt `FROM|JOIN|INTO|UPDATE|TABLE` + khoảng trắng: lọt comment
(`FROM/**/JournalVoucher`), báo nhầm khi literal chứa các từ khóa, và không thực thi
"DDL chỉ trong `InstallAsync`/`UpgradeAsync`" (spec §8.6). Sau B1-03(a), raw SQL chỉ còn
là đường tương thích — vẫn nên: strip `/*…*/` và `--…` + chuẩn hóa khoảng trắng trước khi
quét, và ghi giới hạn vào comment. Không cần hoàn hảo (plugin độc hại chạy được C# thì
guard SQL nào cũng vô nghĩa — guard này chống **lỗi vô ý**, không chống tấn công).

### Đã xác minh là KHÔNG SAI (đừng "sửa" theo quán tính)

- N-01. Tư vấn yêu cầu "đổi marker `?` cho OleDb" nhưng code dùng `@p` cho cả 3 DB —
  **không cần sửa**: đã kiểm chứng `@p0/@p1` INSERT + SELECT chạy tốt trên ACE
  (`NAMED-PARAM=OK`, `SELECT-PARAM-OK`), khớp tiền lệ `DbDraftStore` (dòng 177–181, 203–206).
  Chỉ cần ghi chú: thứ tự `Add` tham số phải khớp thứ tự xuất hiện trong SQL trên OleDb.
- N-02. DDL SQL Server dùng schema `[dbo]` thay vì `Newacc` — đúng mẫu `DbDraftStore`
  (dòng 55–57), B1 được lệnh "theo mẫu" nên không tính là lệch. Mâu thuẫn với tài liệu
  migration-guide để task khác xử lý.
- N-03. `AUTOINCREMENT` trong DDL Access của mẫu là **hợp lệ** (`Id AUTOINCREMENT` chạy OK);
  lỗi B1-01 thuần túy do gộp 2 lệnh, không phải do từ khóa.
- N-04. B1 sửa `IPluginServices.cs` (ngoài danh sách "Được sửa" của B1 ở spec dòng 753)
  nhưng là do quyết định 7 + ghi chú §8.6 **ra lệnh** B1 làm vậy. Không revert; chỉ cần
  cập nhật danh sách "Được sửa" của B1 trong spec (xem PROC-01).

## 4. Phần B — Chuẩn hóa Danh mục & Excel (nằm ngoài B1, xem PROC-01)

### Đã làm đúng (giữ nguyên)

- B-OK1. Lược đồ Partner còn đúng 8 cột (`Id`, `CustomerName`, `Taxno`, `Address`,
  `Phonenumber`, `Faxnumber`, `Isemployee`, `Note`), khớp `PartnerEntity` trong
  `dataaccess/DatabaseGeneric/EntityClasses/PartnerEntity.cs` (bảng này vốn không có các
  cột công nợ bị gỡ). `DebtTypeImportSchema` (`Id`, `TypeName`) và `CostObjectImportSchema`
  (`Id`, `ObjectName`) gọn đúng.
- B-OK2. Handler nút Nhập/Xuất trên 5 ListView chỉ mở dialog + mở cửa sổ + gọi helper,
  không chứa business logic/SQL — chấp nhận được với R6. Quy tắc R16 (4 nút
  Lưu/Xóa/In/Làm mới) còn nguyên.
- B-OK3. Icon `spreadsheet/open.svg` và `export/exporttoxlsx.svg` có thật trong
  `svg_list.txt` của repo (không đoán path). Đổi icon nút "Nhập" cũ sang đúng ngữ nghĩa.
- B-OK4. `CategorySheetReader` kiểm tra khóa chính, trùng mã trong file, bỏ dòng tổng
  ("Tổng…"/"Cộng…"), bắt buộc map PK trước khi nạp — khung phòng thủ tốt.
- B-OK5. Xuất Excel ra đúng chuẩn 2 dòng quy chiếu, đọc grid theo dữ liệu đã lọc/sắp xếp,
  round-trip bool TRUE/FALSE khớp chiều nhập.

### DM-01 [MAJOR] Giữ + nhân rộng OleDb/SQL thô/provider cứng trong lớp Wpf

`NewaccNet.Wpf/AppSystem/AI/OfficeImport/CategoryUpsertService.cs` — đúng file review 11/11
đã gắn cờ MAJOR — vẫn giữ đường OleDb ở cả 5 hàm (`UpsertPartners` dòng 78,
`UpsertInventoryItems` dòng 206, `UpsertCostElements` dòng 314, `UpsertCostObjects` dòng 429,
`UpsertDebtTypes` dòng 520), mỗi chỗ lặp lại `using System.Data.OleDb`, SQL thô và
`Provider=Microsoft.ACE.OLEDB.16.0` viết cứng. Hai hàm mới của đợt này copy y pattern.
Trái R8 ("CẤM SQL thô/OleDb trong UI") và khuyến nghị #3.

**Cách xử lý:** đây chính là task FIX-ARCH-02 (phase P2) — không đòi xóa ngay trong đợt vá
này, nhưng AI tiếp theo CẤM viết thêm đường OleDb mới. Khi làm FIX-ARCH-02: chuyển toàn bộ
upsert sang service trong Core qua LLBLGen; riêng luồng ghi thẳng file accdb (HĐĐT extract
truyền `_databasePath`, `GetEffectiveDbPath`) cần chủ dự án chốt là tính năng giữ lại
(→ chuyển vào Core, dựng connection string bằng builder, bỏ provider cứng) hay xóa
(→ chỉ giữ đường LLBLGen vào DB đang chạy).

### Ghi chú nhỏ khác (làm luôn khi chạm file, không cần task riêng)

- `MasterDataImportSchemas.cs`: `MasterDataSchemaRegistry.Register` dùng `Dictionary`
  tĩnh không khóa — thêm `lock` hoặc đổi `ConcurrentDictionary`. Việc schema import của UI
  đặt trong `NewaccNet.Contracts` (assembly tối thiểu) là mùi kiến trúc nhẹ: spec §10.1(2)
  vẫn pass (không thêm tham chiếu), nhưng về lâu dài nên chuyển về phía Wpf — hỏi ý chủ dự án.
- `CategoryExportHelper.cs`: `decimal` ép sang `double` (dòng 115) mất chính xác (hiện chưa
  schema nào có cột số — ghi chú TODO); đếm bản ghi gồm cả dòng group (lệch message); thêm
  1 `catch {}` trống (dòng 77) — thay bằng `Debug.WriteLine`.
- `CategoryHeaderSuggester.cs`: thêm 1 `catch {}` trống (dòng 263–266) — thay bằng
  `Debug.WriteLine`; `InsertStandardRows` không giới hạn cột như `AutoSuggestHeaders`
  (cột format xa → lặp hàng nghìn lần) — chặn `Math.Min(..., 50)`.
- `OfficeStudioWindow.xaml`: 2 nhóm cùng chú thích "NHÓM 4" (nhóm Hóa đơn phải là NHÓM 6).
- `SamplePlugin.cs`: `SampleLogDto` (dòng 12–17) không ai dùng — hoặc dùng demo
  `QueryAsync<SampleLogDto>`, hoặc xóa.
- `CategorySheetReader.cs`: cột `IsRequired` (không phải PK) thiếu map chỉ báo `Warnings`
  mà vẫn nạp (tên trường gây hiểu nhầm) — hoặc đổi tên thành `ShouldWarnIfMissing`, hoặc
  ép lỗi. Hỏi chủ dự án muốn chặn hay chỉ cảnh báo.

## 5. Phần C — Quy trình phối hợp AI

### PROC-01 [MAJOR] Việc Danh mục không mã task, không báo cáo, gộp lần nộp

Working tree chứa 2 việc khác nhau: (1) Task B1 (đúng spec v5 dòng 750–755, có báo cáo
`docs/BAO_CAO_NGHIEM_THU_TASK_B1.md`); (2) việc Danh mục/Excel gồm `NewaccNet.Contracts/
MasterData/`, `NewaccNet.Wpf/AppSystem/AI/OfficeImport/`, 5 ListView, OfficeStudio,
2 ExtractWindow — **không thuộc "Được sửa" của B1**, không mã task, không báo cáo nghiệm thu,
nộp gộp với B1 trái spec §11.13 ("không gộp nhiều task vào một lần nộp") và chuẩn Mục 4.

**Cách sửa:** đặt mã `TASK-DM01` ("Chuẩn hóa Danh mục + Nhập/Xuất Excel"), viết hồi tố
`docs/BAO_CAO_NGHIEM_THU_TASK_DM01.md` theo mẫu T1 (phạm vi, danh sách "Được sửa",
`git diff --stat`, build/test, checklist Mục 7, câu hỏi mở DM-01/DM-03). Bổ sung báo cáo B1:
danh sách file đổi + `git diff --stat` (hiện thiếu). Cập nhật spec v5 dòng 753, danh sách
"Được sửa" của B1 thêm `NewaccNet.Contracts/Plugins/IPluginServices.cs` (chỉ thêm method,
theo quyết định 7) và `NewaccNet.ArchitectureTests/*` (test + csproj).

### PROC-02 [MEDIUM] Bàn giao phiên nhận quá sớm + đặc tả sai

`.ai_context/03_tasks/current_session.md` (bản chưa commit) ghi "Hoàn thành Task B1" trong khi
B1-01/B1-02 chưa xong, và đặc tả `InsertStandardRows` "luôn chèn 2 dòng" như hành vi đúng
(trong khi DM-02 chứng minh đó là bug). Phiên AI tiếp theo xong việc phải **ghi đè** file này:
nêu B1 còn B1-01/B1-02, DM còn DM-02, và đặc tả chuẩn hóa là lũy đẳng.

## 6. Phần D — Đã kiểm chứng bằng chạy thật (ngày 13/11/2026)

Review này không chỉ đọc code. Lệnh và kết quả để AI sau chạy lại:

1. `dotnet restore NewaccNet.slnx` → thành công (môi trường review phải đặt
   `NUGET_PACKAGES` trỏ cache thật vì sandbox đổi user; máy thường chạy trực tiếp).
2. `dotnet build NewaccNet.slnx -c Debug` → **0 error**, 646 warning cũ (đã grep: file mới
   không dính warning nào).
3. `dotnet test NewaccNet.ArchitectureTests -c Debug` → **26/26 pass** (`Failed: 0`).
   (Môi trường review phải chạy ngoài sandbox vì vstest cần socket localhost.)
4. Probe OleDb trên **bản sao** `sampledb/mydata.accdb` (file gốc còn nguyên 2.093.056 byte):

| Thử nghiệm | Kết quả | Kết luận |
|---|---|---|
| Mở accdb đọc/ghi | `OPEN-RW=OK` | Môi trường đủ ACE x64 |
| Chuỗi migration mẫu (2 CREATE gộp 1 lệnh) | `Syntax error in CREATE TABLE`, 0 bảng tạo | **B1-01: gãy thật** |
| Từng CREATE riêng lẻ | `FIRST-ONLY=OK` | Lỗi do gộp lệnh, không do từ khóa |
| `Id AUTOINCREMENT` / `Id COUNTER` | cả hai OK | N-03 |
| Tham số `@p0/@p1` INSERT + SELECT | `NAMED-PARAM=OK`, đọc lại đúng | N-01: không cần đổi `?` |
| Cột tên trần `Note` | `Syntax error in field definition` | `NOTE` là từ khóa ACE — chỉ là nhiễu trong probe, DDL mẫu không dùng |

Probe nằm ngoài repo (thư mục tạm phiên review), không commit. Muốn chạy lại toàn luồng
cài/gỡ thì triển khai B1-02 — đó chính là dạng test 10.2 bị thiếu.

## 7. Câu hỏi cần chủ dự án chốt (AI không tự quyết)

1. Raw SQL trên `IPluginDbSession`: gắn `Obsolete` + test quét (B1-03a) hay xóa hẳn (B1-03b)?
2. `IPluginSchema`: giữ migration SQL-string 3 phương ngữ (sửa R26 cho khớp thực tế) hay nâng
   lên column-def + Core sinh DDL (B1-06, đụng contract T1)?
3. Luồng ghi thẳng file accdb (`_databasePath`, `GetEffectiveDbPath`): giữ làm tính năng
   (chuyển vào Core) hay xóa, chỉ giữ đường LLBLGen (DM-01)?
4. `Syncronizeflag` của `DebtType` nghĩa là gì, import Excel có được reset không (DM-03)?
5. Cột `IsRequired` thiếu map thì chặn hay chỉ cảnh báo (mục Ghi chú nhỏ)?
6. Schema import để trong `Contracts` hay chuyển về Wpf (mục Ghi chú nhỏ)?
7. `Sys_*` sau gỡ plugin mẫu: giữ lại hay xóa (quyết định cho assert của B1-02)?

## 8. Backlog cho AI tiếp theo (làm theo thứ tự, mỗi task nộp riêng 1 báo cáo)

Quy tắc chung mọi task: chỉ sửa file trong "Được sửa"; build 0 error; test xanh;
không sửa `dataaccess/`, `template.accdb`; xong 1 task thì dừng + viết báo cáo + ghi đè
`current_session.md` (chuẩn Mục 4 + checklist Mục 7).

### TASK-RV1 — Vá B1 cho đạt nghiệm thu (B1-01 + B1-02 + B1-11) [ưu tiên 1]

- **Được sửa:** `NewaccNet.Core/Plugins/PluginManagerService.cs` (tách batch DDL),
  `NewaccNet.ArchitectureTests/PluginLifecycleTests.cs` (mới), `NewaccNet.ArchitectureTests/
  NewaccNet.ArchitectureTests.csproj` (HintPath → ProjectReference).
- **Bước:** (1) tách batch trong `ExecuteDdlAsync` (mẫu code ở B1-01); (2) viết 3 test B1-02
  (CẤM trỏ DB gốc, copy ra temp + xóa trong `finally`); (3) đổi HintPath sang ProjectReference.
- **Nghiệm thu:** `dotnet test` pass toàn bộ gồm 3 test mới; gỡ xong schema trùng snapshot;
  báo cáo `docs/BAO_CAO_NGHIEM_THU_TASK_RV1.md`.

### TASK-RV2 — Siết guard session plugin (B1-04 + B1-07 + B1-13 + B1-14) [ưu tiên 2]

- **Được sửa:** `NewaccNet.Core/Plugins/PluginDbSession.cs`,
  `NewaccNet.ArchitectureTests/PluginDbSessionTests.cs` (thêm case).
- **Bước:** charset cho `QuoteIdentifier`; guard `whereClause`/`orderBy`; sửa dispose
  connection (mẫu ở B1-07); ném khi trùng tên tham số; strip comment trong `ValidateRawSql`.
- **Nghiệm thu:** 4+ test guard mới pass; test B1-02 vẫn xanh (không gãy CRUD hợp lệ).

### TASK-RV3 — Hoàn thiện gỡ/cài plugin (B1-05 bước 1 + B1-09 + B1-10) [ưu tiên 3]

- **Được sửa:** `NewaccNet.Core/Plugins/PluginManagerService.cs`,
  `NewaccNet.Core/Plugins/SysPluginRepository.cs`, test vòng đời (mở rộng).
- **Bước:** gỡ gọi Check → Export JSON → DROP → Purge; giữ metadata bảng lỗi; thêm
  `SetPluginStatusAsync`; quote tên `Sys_*` cho PG; thay `catch {}` bằng log + chỉ nuốt
  lỗi "đã tồn tại".
- **Nghiệm thu:** gỡ Sample sinh thư mục `Backups/Plugins/Smp_*/` có JSON; gỡ lỗi 1 bảng
  vẫn gỡ tiếp được; B1-05 bước 2 (transaction) để task sau.

### TASK-RV4 — Vá nút Chuẩn hóa + cờ công nợ (DM-02 + DM-03 + DM-05) [ưu tiên 2, song song RV2]

- **Được sửa:** `NewaccNet.Wpf/AppSystem/AI/OfficeStudioWindow.xaml.cs` (3 điểm vào),
  `NewaccNet.Wpf/AppSystem/AI/OfficeImport/CategorySheetReader.cs`,
  `NewaccNet.Wpf/AppSystem/AI/OfficeImport/CategoryUpsertService.cs` (chỉ nhánh
  `Syncronizeflag`), `NewaccNet.Contracts/MasterData/MasterDataImportSchemas.cs`
  (chỉ `MatchField`), test mới cho reader/matcher.
- **Bước:** mọi nút "Chuẩn hóa" → `AutoSuggestHeaders` + guard `InsertStandardRows`;
  reader trim ngoặc khi lọc dòng tiêu đề sót; `Syncronizeflag` chỉ khi INSERT;
  cắt chuỗi ghi warning (PK quá dài thành error); alias bỏ `Contains`.
- **Nghiệm thu:** test tay bấm 3 lần không rác `[Id]`; unit test matcher + reader pass.

### TASK-RV5 — Hồi tố quy trình (PROC-01 + PROC-02 + B1-03a + B1-12) [ưu tiên 4]

- **Được sửa:** `docs/BAO_CAO_NGHIEM_THU_TASK_DM01.md` (mới), `docs/
  BAO_CAO_NGHIEM_THU_TASK_B1.md` (bổ sung file đổi + diff stat),
  `docs/AI_PLATFORM_AND_PLUGIN_SPEC_v5.md` (danh sách "Được sửa" B1 + ghi chú §8.6),
  `.ai_context/03_tasks/current_session.md` (ghi đè),
  `NewaccNet.Contracts/Plugins/IPluginServices.cs` (gắn `Obsolete` 2 method raw SQL),
  test quét mã nguồn plugin + mở rộng test cấm LLBLGen (B1-12).
- **Nghiệm thu:** đủ báo cáo 2 task; spec và code khớp nhau về raw SQL; test quét pass.

### TASK-RV6 — Thiết kế tồn đọng (B1-06 + B1-08 + DM-01/DM-04/DM-06 + PRE-01) [sau khi chủ dự án trả lời Mục 7]

- Tách thành task con theo từng câu trả lời; B1-06 và DM-01 là 2 task lớn riêng
  (đụng contract T1 / chuyển tầng Core). PRE-01 (bỏ fallback `template.accdb`) nên làm sớm
  trong nhóm này vì rủi ro nhiễm seed.

## 9. Phụ lục — ảnh chụp working tree lúc review (13/11/2026, HEAD `c453b5a`)

`git diff --stat` (bỏ các DLL/PDB nhị phân của 3 plugin cũ — chúng cũng đổi nhưng ngoài phạm vi):

```text
 .ai_context/03_tasks/current_session.md            |  84 +--
 AGENTS.md                                          |   3 +
 .../NewaccNet.ArchitectureTests.csproj             |   6 +
 NewaccNet.Contracts/Plugins/IPluginServices.cs     |  51 ++
 NewaccNet.Wpf/AppSystem/AI/OfficeStudioWindow.xaml | 134 +++-
 .../AppSystem/AI/OfficeStudioWindow.xaml.cs        | 688 +++++++++++++--------
 .../AppSystem/Directory/CostElementListView.xaml   |   6 +
 .../Directory/CostElementListView.xaml.cs          |  23 +
 .../AppSystem/Directory/CostObjectListView.xaml    |   3 +
 .../AppSystem/Directory/CostObjectListView.xaml.cs |  23 +
 .../AppSystem/Directory/DebtTypeListView.xaml      |   3 +
 .../AppSystem/Directory/DebtTypeListView.xaml.cs   |  23 +
 .../AppSystem/Directory/InventoryItemListView.xaml |   5 +-
 .../Directory/InventoryItemListView.xaml.cs        |   8 +-
 .../AppSystem/Directory/PartnerListView.xaml       |   5 +-
 .../AppSystem/Directory/PartnerListView.xaml.cs    |   8 +-
 .../TaxInvoice/InventoryItemExtractWindow.xaml.cs  |   1 +
 .../TaxInvoice/PartnerExtractWindow.xaml.cs        |   1 +
 NewaccNet.slnx                                     |   1 +
 docs/AI_PLATFORM_AND_PLUGIN_SPEC_v5.md             |   2 +
```

File mới (untracked): `NewaccNet.ArchitectureTests/PluginDbSessionTests.cs`,
`NewaccNet.Contracts/MasterData/MasterDataImportSchemas.cs`,
`NewaccNet.Core/Plugins/{PluginDbSession,PluginManagerService,SysPluginRepository}.cs`,
`NewaccNet.Plugin.Sample/{SamplePlugin.cs, csproj}`,
`NewaccNet.Wpf/AppSystem/AI/OfficeImport/{CategoryExportHelper,CategoryHeaderSuggester,
CategorySheetReader,CategoryUpsertService}.cs`,
`docs/BAO_CAO_NGHIEM_THU_TASK_B1.md`, `docs/NEWACC_DEV_STANDARD.md`
(+ file review này). Không đổi `dataaccess/`, `sampledb/`, `Template/`, tool build.


### DM-02 [MAJOR] Nút "Chuẩn hóa" bấm 2 lần nhập rác `[FieldKey]` vào CSDL

Ba điểm vào gọi `InsertStandardRows` (luôn chèn 2 dòng, không kiểm tra đã có hay chưa):
nút banner `BtnAutoSuggestCurrentCategory_Click`
(`OfficeStudioWindow.xaml.cs` dòng 881), menu DebtType dòng 1136, menu CostObject dòng 1205.
Bốn điểm vào còn lại gọi `AutoSuggestHeaders` (thông minh, bấm lại vô hại): dòng 869, 997,
1015, 1067. Mở file (tự chuẩn hóa 1 lần) rồi bấm nút banner thêm 1 lần = 4 dòng tiêu đề;
`CategorySheetReader` lấy `technicalRow = 0`, `dataStartRow = 2` nên 2 dòng tiêu đề cũ
thành dữ liệu; bộ lọc "dòng tiêu đề sót" (`CategorySheetReader.cs` dòng 182–190) so sánh
`"[id]"` với `"id"` nên **không lọc** dòng kỹ thuật cũ → nhập 1 bản ghi rác `Id = "[Id]"`.
Bàn giao phiên còn ghi hành vi "luôn chèn 2 dòng" như đặc tả đúng.

**Cách sửa (làm cả 3):**
1. Mọi điểm vào "Chuẩn hóa" đều gọi `AutoSuggestHeaders`; `InsertStandardRows` chuyển
   `private`, hoặc thêm guard đầu hàm: nếu dòng 0 đã là kỹ thuật thì return số cột hiện có.
2. Phòng thủ sâu trong reader: khi chuẩn hóa PK để lọc dòng tiêu đề sót, thêm
   `.Trim('[', ']', ' ')` để `"[Id]"` cũng bị loại.
3. Sửa `current_session.md`: đặc tả đúng là "chuẩn hóa lũy đẳng — bấm nhiều lần vẫn 1 cặp
   dòng quy chiếu".

**Nghiệm thu:** test tay — mở file, bấm "Chuẩn hóa" 3 lần, đẩy vào CSDL test: không có bản
ghi `[Id]`/`[TypeName]`; khuyến khích thêm unit test reader với sheet 4 dòng tiêu đề
(dùng `DevExpress.Spreadsheet.Workbook` không giao diện, không cần `SpreadsheetControl`).

### DM-03 [MEDIUM] `Syncronizeflag=false` ép trên cả UPDATE + lệch 2 đường

`UpsertDebtTypes` đường LLBLGen gán `debtType.Syncronizeflag = false` vô điều kiện
(dòng 585) kể cả khi chỉ cập nhật tên → mỗi lần nhập Excel là reset cờ của mọi dòng đã chạm.
Đường OleDb chỉ gán khi INSERT (dòng 525). Nếu cờ này nghĩa là "đã đồng bộ" thì đây là bug
ngữ nghĩa dữ liệu.

**Cách sửa:** chỉ gán `Syncronizeflag = false` trong nhánh `!exists` ở cả 2 đường; hỏi chủ
dự án ý nghĩa cờ để ghi chú (nếu cờ do tiến trình khác quản thì import không được đụng).

### DM-04 [MEDIUM] Hai đường OleDb/LLBLGen lệch ngữ nghĩa

- `Isemployee` để trống: đường OleDb ép `false` và **ghi đè** cả khi update
  (`UpsertPartners` dòng 100–104 + 136); đường LLBLGen giữ nguyên giá trị cũ (dòng 176).
  Cùng 1 file, nạp vào DB đang chạy (LLBLGen) và nạp vào file accdb (OleDb) cho kết quả khác nhau.
- Dòng thiếu PK bị `continue` âm thầm ở cả 10 vị trí (không vào `Errors`), người dùng không
  biết mất dòng nào.

**Cách sửa:** chốt 1 quy tắc và áp cho cả 2 đường — "ô trống khi UPDATE = giữ nguyên,
khi INSERT = giá trị mặc định" — viết thành hàm dùng chung. Mở rộng `CategoryReadResult.Rows`
kèm số dòng Excel (`List<(Dictionary<string,string> Values, int ExcelRow)>` — file mới,
đổi thoải mái) để `Errors` ghi rõ "Dòng Excel #N: …".

### DM-05 [MEDIUM] Cắt chuỗi âm thầm + alias khớp `Contains`

- `CategorySheetReader.cs` dòng 153–157: giá trị quá `MaxLength` bị cắt không cảnh báo.
  Cắt ở cột khóa chính có thể gộp 2 mã khác nhau thành 1 → dòng sau bị loại "trùng lặp"
  mà không rõ nguyên nhân.
- `MasterDataImportSchemas.cs` dòng 100: `norm.Contains(aNorm)` — header "hotel" khớp alias
  "tel" → map nhầm cột, dữ liệu chui nhầm trường.

**Cách sửa:** cắt chuỗi thì ghi `Warnings` ("Dòng #N, cột X: cắt còn 20 ký tự"); riêng PK
quá dài thì cho vào `Errors` và bỏ dòng. Alias: bỏ `Contains`, chỉ khớp bằng hoặc khớp
ranh giới từ (`StartsWith(aNorm + " ")` / `EndsWith(" " + aNorm)`), sắp xếp alias dài trước;
thêm unit test `MatchField` ("hotel" không ra `Phonenumber`, "mã kho" không ra `Id`…).

### DM-06 [MEDIUM] Trùng lặp mới: 5 hàm upsert + handler + menu

- 5 hàm upsert, mỗi ~90 dòng, ~80% giống nhau (mở connection, check exists, insert/update,
  LLBLGen fetch/save). Đi ngược FIX-TECH-01 (P5) — chưa bắt gom code cũ, nhưng code mới
  không nên đẻ thêm.
- 3 cụm handler Nhập/Xuất ListView copy 23 dòng chỉ khác tên schema; 5 cặp menu
  suggest/template/push trong OfficeStudio chỉ khác schema + chuỗi hiển thị; hàm parse bool
  của `Taxflag` lặp 2 lần (dòng 330–338 và 386–394) trong khi `Isemployee` lại parse kiểu khác.

**Cách sửa (làm khi rảnh hoặc gộp vào FIX-TECH-01):** 1 executor upsert chung nhận định
nghĩa cột + delegate map; 1 helper `ParseBoolFlexible` chung (nhận true/1/yes/x/có/đúng…);
1 helper `CategoryImportExportCommands` cho ListView; 1 factory sinh menu Office Studio theo
schema. Không refactor code cũ ngoài các hàm mới này.

### PRE-01 [HIGH, có sẵn — không đổ cho đợt này] Ghi nhầm vào `template.accdb`

`GetEffectiveDbPath` (`OfficeStudioWindow.xaml.cs` dòng 961–969, code cũ — diff chỉ đổi
`var`→`string`) fallback về `template.accdb` trong thư mục app khi chưa cấu hình DB.
Mọi thao tác "đẩy vào CSDL" lúc này sẽ **nhiễm dữ liệu nhập vào file seed mẫu** dùng cho
mọi DB mới — vi phạm tinh thần R10/§11.8. Đợt này không gây ra, nhưng đợt này cũng không
chạm vào. Đề xuất task FIX-DATA mới (P1/P2): bỏ fallback, khi chưa có DB thì báo lỗi
"chưa cấu hình CSDL" và mở màn hình cấu hình.
