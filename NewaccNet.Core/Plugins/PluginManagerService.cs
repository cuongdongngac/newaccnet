using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.Contracts.Plugins;
using NewaccNet.Core.Data;

namespace NewaccNet.Core.Plugins
{
    public class PluginInstallContext : IPluginInstallContext
    {
        public DatabaseDialect Dialect { get; }
        public IPluginDbSession Db { get; }
        public string PluginKey { get; }

        public PluginInstallContext(string pluginKey, DatabaseDialect dialect, IPluginDbSession db)
        {
            PluginKey = pluginKey;
            Dialect = dialect;
            Db = db;
        }
    }

    /// <summary>
    /// Điều phối vòng đời Plugin tại Core: Cài đặt, Nâng cấp, Tạm tắt, và Gỡ sạch.
    /// Bảo vệ tuyệt đối bảng Core; chỉ DROP bảng trong Sys_PluginTable thuộc quyền sở hữu của Plugin.
    /// </summary>
    public class PluginManagerService
    {
        private readonly SysPluginRepository _repo;

        public PluginManagerService(SysPluginRepository? repo = null)
        {
            _repo = repo ?? new SysPluginRepository();
        }

        public DatabaseDialect CurrentDialect
        {
            get
            {
                var cfg = ConfigManager.Current.DbType;
                return cfg switch
                {
                    DatabaseType.SqlServer => DatabaseDialect.SqlServer,
                    DatabaseType.PostgreSql => DatabaseDialect.PostgreSql,
                    _ => DatabaseDialect.Access
                };
            }
        }

        /// <summary>
        /// Mở session làm việc CSDL cho một plugin cụ thể.
        /// </summary>
        public IPluginDbSession OpenSession(string pluginKey)
        {
            return new PluginDbSession(pluginKey, CurrentDialect);
        }

        /// <summary>
        /// Cài đặt plugin mới hoặc đồng bộ bảng vào CSDL.
        /// </summary>
        public async Task InstallOrUpgradeAsync(
            string pluginId,
            string pluginName,
            string pluginVersion,
            IPluginSchema schema,
            IPluginLifecycle? lifecycle = null,
            CancellationToken ct = default)
        {
            if (schema == null) throw new ArgumentNullException(nameof(schema));
            string key = schema.PluginKey;

            if (!Regex.IsMatch(key, @"^[A-Za-z0-9]{2,12}$"))
            {
                throw new ArgumentException($"PluginKey '{key}' không hợp lệ (chỉ chấp nhận 2-12 ký tự chữ và số).");
            }

            // Kiểm tra toàn bộ tên bảng phải có tiền tố Plg_<Key>_
            string expectedPrefix = $"Plg_{key}_";
            foreach (var t in schema.Tables)
            {
                if (!t.TableName.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Bảng '{t.TableName}' vi phạm quy tắc đặt tên. Bắt buộc phải bắt đầu bằng '{expectedPrefix}'.");
                }
            }

            var dialect = CurrentDialect;
            var session = OpenSession(key);
            var ctx = new PluginInstallContext(key, dialect, session);

            var existing = await _repo.GetByKeyAsync(key, ct);
            int currentSchemaVer = existing?.SchemaVersion ?? 0;

            if (existing == null)
            {
                // Chạy migration từ 1 đến schema.SchemaVersion
                if (schema.Migrations != null)
                {
                    foreach (var m in schema.Migrations.OrderBy(m => m.ToVersion))
                    {
                        if (m.ToVersion > currentSchemaVer)
                        {
                            string sql = GetSqlForDialect(m, dialect);
                            if (!string.IsNullOrWhiteSpace(sql))
                            {
                                await ExecuteDdlAsync(sql, dialect, ct);
                            }
                        }
                    }
                }

                // Gọi lifecycle cài đặt dữ liệu nếu có
                if (lifecycle != null)
                {
                    await lifecycle.InstallAsync(ctx, ct);
                }

                // Lưu metadata
                var rec = new SysPluginRecord(
                    PluginId: pluginId,
                    PluginKey: key,
                    Name: pluginName,
                    InstalledVersion: pluginVersion,
                    SchemaVersion: schema.SchemaVersion,
                    Status: "Installed",
                    InstalledAt: DateTime.Now,
                    InstalledBy: Environment.UserName,
                    UpdatedAt: DateTime.Now
                );
                await _repo.SavePluginAsync(rec, ct);

                // Đăng ký bảng
                foreach (var t in schema.Tables)
                {
                    await _repo.RegisterTableAsync(pluginId, t.TableName, ct);
                }
            }
            else if (schema.SchemaVersion > currentSchemaVer)
            {
                // Nâng cấp schema
                if (schema.Migrations != null)
                {
                    foreach (var m in schema.Migrations.Where(m => m.ToVersion > currentSchemaVer).OrderBy(m => m.ToVersion))
                    {
                        string sql = GetSqlForDialect(m, dialect);
                        if (!string.IsNullOrWhiteSpace(sql))
                        {
                            await ExecuteDdlAsync(sql, dialect, ct);
                        }
                    }
                }

                if (lifecycle != null)
                {
                    await lifecycle.UpgradeAsync(ctx, currentSchemaVer, ct);
                }

                var updatedRec = existing with
                {
                    Name = pluginName,
                    InstalledVersion = pluginVersion,
                    SchemaVersion = schema.SchemaVersion,
                    UpdatedAt = DateTime.Now
                };
                await _repo.SavePluginAsync(updatedRec, ct);

                foreach (var t in schema.Tables)
                {
                    await _repo.RegisterTableAsync(pluginId, t.TableName, ct);
                }
            }
        }

        /// <summary>
        /// Gỡ bỏ sạch sẽ toàn bộ bảng dữ liệu và cấu hình của plugin khỏi CSDL.
        /// Tuân thủ quy trình 4 bước theo Spec §8.7:
        /// 1. CheckUninstallAsync: Xác nhận có thể gỡ không.
        /// 2. ExportDataAsync: Luôn xuất dữ liệu JSON sao lưu trước khi DROP bảng.
        /// 3. DROP TABLES: Chỉ xóa bảng trong Sys_PluginTable, lưu giữ metadata nếu DROP thất bại.
        /// 4. PurgeAsync & dọn dẹp metadata: Chỉ xóa metadata sau khi mọi bảng đã DROP thành công.
        /// </summary>
        public async Task<PluginUninstallResult> UninstallCleanAsync(
            string pluginKey, 
            IPluginLifecycle? lifecycle = null, 
            string? exportBaseFolder = null, 
            CancellationToken ct = default)
        {
            var existing = await _repo.GetByKeyAsync(pluginKey, ct);
            if (existing == null)
            {
                return new PluginUninstallResult(false, $"Không tìm thấy plugin có key '{pluginKey}' trong sổ đăng ký.");
            }

            var dialect = CurrentDialect;
            var session = OpenSession(pluginKey);
            var ctx = new PluginInstallContext(pluginKey, dialect, session);

            // Bước 1: CheckUninstallAsync
            if (lifecycle != null)
            {
                var check = await lifecycle.CheckUninstallAsync(ctx, ct);
                if (!check.CanUninstall)
                {
                    return new PluginUninstallResult(
                        false, 
                        $"Từ chối gỡ plugin '{pluginKey}': {string.Join("; ", check.Warnings)}", 
                        null, 
                        check.Warnings);
                }
            }

            // Bước 2: ExportDataAsync vào thư mục sao lưu Backups/Plugins/<Key>_<Timestamp>/
            if (lifecycle != null)
            {
                string folder = exportBaseFolder ?? System.IO.Path.Combine(
                    AppDomain.CurrentDomain.BaseDirectory, 
                    "Backups", 
                    "Plugins", 
                    $"{pluginKey}_{DateTime.Now:yyyyMMdd_HHmmss}");
                System.IO.Directory.CreateDirectory(folder);
                await lifecycle.ExportDataAsync(ctx, folder, ct);
            }

            var tables = await _repo.GetTablesByPluginIdAsync(existing.PluginId, ct);
            string expectedPrefix = $"Plg_{pluginKey}_";
            var droppedTables = new List<string>();
            var failedTables = new List<string>();

            using var conn = AppDataAccessAdapter.CreateRawConnection();
            await conn.OpenAsync(ct);

            // Bước 3: DROP TABLE
            foreach (var tableName in tables)
            {
                string clean = tableName.Trim().Trim('[', ']', '"');
                // Guard chặt chẽ: CẤM DROP bảng Core hoặc Sys_
                if (clean.StartsWith("Sys_", StringComparison.OrdinalIgnoreCase) ||
                    !clean.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UnauthorizedAccessException($"Bảo vệ Core: Từ chối lệnh DROP bảng nghi vấn '{clean}'.");
                }

                string quoteTable = CurrentDialect == DatabaseDialect.PostgreSql ? $"\"{clean}\"" : $"[{clean}]";
                string dropSql = $"DROP TABLE {quoteTable}";

                try
                {
                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = dropSql;
                    await cmd.ExecuteNonQueryAsync(ct);
                    droppedTables.Add(clean);

                    // Xóa metadata của bảng đã DROP thành công
                    await _repo.DeleteTableRecordAsync(existing.PluginId, clean, ct);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"Lỗi khi drop bảng {clean}: {ex.Message}");
                    failedTables.Add(clean);
                }
            }

            // Bước 4: PurgeAsync & Xóa metadata nếu mọi bảng đều DROP thành công
            if (failedTables.Count == 0)
            {
                if (lifecycle != null)
                {
                    await lifecycle.PurgeAsync(ctx, ct);
                }
                await _repo.DeletePluginMetadataAsync(existing.PluginId, ct);
                return new PluginUninstallResult(true, $"Đã gỡ sạch plugin '{pluginKey}'. Đã xóa {droppedTables.Count} bảng.", droppedTables);
            }
            else
            {
                return new PluginUninstallResult(
                    false, 
                    $"Gỡ bỏ plugin '{pluginKey}' một phần: Đã xóa {droppedTables.Count} bảng, còn {failedTables.Count} bảng thất bại ({string.Join(", ", failedTables)}). Metadata bảng lỗi được bảo lưu để thử lại.", 
                    droppedTables, 
                    failedTables);
            }
        }

        /// <summary>
        /// Thay đổi trạng thái plugin: "Installed" hoặc "Disabled" (Tạm tắt).
        /// </summary>
        public async Task SetPluginStatusAsync(string pluginKey, string status, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(pluginKey))
                throw new ArgumentException("PluginKey không được để trống.", nameof(pluginKey));

            if (!string.Equals(status, "Installed", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(status, "Disabled", StringComparison.OrdinalIgnoreCase))
            {
                throw new ArgumentException("Trạng thái plugin chỉ chấp nhận 'Installed' hoặc 'Disabled'.", nameof(status));
            }

            var existing = await _repo.GetByKeyAsync(pluginKey, ct);
            if (existing == null)
            {
                throw new InvalidOperationException($"Không tìm thấy plugin '{pluginKey}' trong sổ đăng ký.");
            }

            await _repo.UpdatePluginStatusAsync(pluginKey, status, ct);
        }

        private static string GetSqlForDialect(PluginMigration m, DatabaseDialect dialect)
        {
            return dialect switch
            {
                DatabaseDialect.SqlServer => m.SqlServerSql,
                DatabaseDialect.PostgreSql => m.PostgreSqlSql,
                _ => m.AccessSql
            };
        }

        private static IEnumerable<string> SplitSqlBatch(string sql, DatabaseDialect dialect)
        {
            // SQL Server và PostgreSQL chấp nhận nhiều lệnh DDL trong 1 batch command.
            // Riêng Access / OleDb (ACE) không chấp nhận gộp nhiều lệnh CREATE TABLE trong 1 command,
            // bắt buộc phải tách theo ';' và thực thi tuần tự trên cùng một kết nối.
            // Giới hạn đã ghi nhận: ';' trong chuỗi ký tự literal có thể bị tách nhầm (DDL hiếm khi có).
            if (dialect != DatabaseDialect.Access)
            {
                yield return sql;
                yield break;
            }

            var statements = sql.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (var s in statements)
            {
                var trimmed = s.Trim();
                if (trimmed.Length > 0)
                {
                    yield return trimmed;
                }
            }
        }

        private static async Task ExecuteDdlAsync(string sql, DatabaseDialect dialect, CancellationToken ct)
        {
            using var conn = AppDataAccessAdapter.CreateRawConnection();
            await conn.OpenAsync(ct);
            foreach (var stmt in SplitSqlBatch(sql, dialect))
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = stmt;
                await cmd.ExecuteNonQueryAsync(ct);
            }
        }
    }

    public sealed record PluginUninstallResult(
        bool Success, 
        string Message, 
        IReadOnlyList<string>? DroppedTables = null,
        IReadOnlyList<string>? Warnings = null);
}
