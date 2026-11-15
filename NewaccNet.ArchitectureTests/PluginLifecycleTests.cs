using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;
using NewaccNet.Contracts.Plugins;
using NewaccNet.Core.Data;
using NewaccNet.Core.Plugins;
using Xunit;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace NewaccNet.ArchitectureTests
{
    public class PluginLifecycleTests
    {
        private static void ResetSysPluginRepositoryState()
        {
            var field = typeof(SysPluginRepository).GetField("_tablesInitialized", BindingFlags.Static | BindingFlags.NonPublic);
            field?.SetValue(null, false);
        }

        [Fact]
        public async Task Install_Uninstall_Roundtrip_On_Access_Should_Restore_Schema()
        {
            var oldDbType = ConfigManager.Current.DbType;
            var oldPath = ConfigManager.Current.AccessFilePath;
            var oldConnStr = ConfigManager.Current.ConnectionString;

            string sampleDb = ConfigManager.GetSampleDbPath();
            Assert.True(File.Exists(sampleDb), $"Không tìm thấy sampledb tại: {sampleDb}");

            string tempDbPath = Path.Combine(Path.GetTempPath(), $"newacc_lifecycle_{Guid.NewGuid():N}.accdb");
            File.Copy(sampleDb, tempDbPath, overwrite: true);

            try
            {
                ConfigManager.Current.DbType = DatabaseType.Access;
                ConfigManager.Current.AccessFilePath = tempDbPath;
                ConfigManager.BuildConnectionString();
                ResetSysPluginRepositoryState();

                // 1. Chụp snapshot danh sách bảng và cột ban đầu
                var initialTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var initialColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                using (var conn = (System.Data.OleDb.OleDbConnection)AppDataAccessAdapter.CreateRawConnection())
                {
                    await conn.OpenAsync();
                    var tblTable = conn.GetOleDbSchemaTable(System.Data.OleDb.OleDbSchemaGuid.Tables, new object?[] { null, null, null, "TABLE" });
                    if (tblTable != null)
                    {
                        foreach (DataRow row in tblTable.Rows)
                        {
                            string? tName = row["TABLE_NAME"]?.ToString();
                            if (!string.IsNullOrEmpty(tName))
                            {
                                initialTables.Add(tName);
                            }
                        }
                    }

                    var colTable = conn.GetOleDbSchemaTable(System.Data.OleDb.OleDbSchemaGuid.Columns, null);
                    if (colTable != null)
                    {
                        foreach (DataRow row in colTable.Rows)
                        {
                            string? tName = row["TABLE_NAME"]?.ToString();
                            string? cName = row["COLUMN_NAME"]?.ToString();
                            if (!string.IsNullOrEmpty(tName) && !string.IsNullOrEmpty(cName))
                            {
                                initialColumns.Add($"{tName}.{cName}");
                            }
                        }
                    }
                }

                // 2. Cài đặt Plugin Sample
                var sample = new NewaccNet.Plugin.Sample.SamplePlugin();
                var repo = new SysPluginRepository();
                var mgr = new PluginManagerService(repo);

                await mgr.InstallOrUpgradeAsync(sample.Id, sample.Name, sample.Version, sample, sample);

                // 3. Xác minh đã tạo đủ bảng plugin và bảng hệ thống
                using (var conn = (System.Data.OleDb.OleDbConnection)AppDataAccessAdapter.CreateRawConnection())
                {
                    await conn.OpenAsync();
                    var tblTable = conn.GetOleDbSchemaTable(System.Data.OleDb.OleDbSchemaGuid.Tables, new object?[] { null, null, null, "TABLE" });
                    var installedTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (tblTable != null)
                    {
                        foreach (DataRow row in tblTable.Rows)
                        {
                            string? tName = row["TABLE_NAME"]?.ToString();
                            if (!string.IsNullOrEmpty(tName)) installedTables.Add(tName);
                        }
                    }

                    Assert.Contains("Plg_Smp_Log", installedTables);
                    Assert.Contains("Plg_Smp_Setting", installedTables);
                    Assert.Contains("Sys_Plugin", installedTables);
                    Assert.Contains("Sys_PluginTable", installedTables);
                }

                // 4. Kiểm tra seed data và thực hiện Smoke CRUD qua IPluginDbSession
                var session = mgr.OpenSession("Smp");
                var seedCount = await session.CountAsync("Plg_Smp_Setting");
                Assert.True(seedCount >= 1, "Dữ liệu seed Plg_Smp_Setting phải có ít nhất 1 dòng.");

                // INSERT
                await session.InsertAsync("Plg_Smp_Setting", new Dictionary<string, object?>
                {
                    ["SettingKey"] = "RoundtripSmokeKey",
                    ["SettingValue"] = "SmokeValue_Init",
                    ["UpdatedAt"] = DateTime.Now
                });

                // QUERY
                var queryRows = await session.QueryRowsAsync(
                    "Plg_Smp_Setting",
                    new[] { "SettingKey", "SettingValue" },
                    "SettingKey = @p0",
                    new Dictionary<string, object?> { ["@p0"] = "RoundtripSmokeKey" });
                Assert.Single(queryRows);
                Assert.Equal("SmokeValue_Init", queryRows[0]["SettingValue"]?.ToString());

                // UPDATE
                await session.UpdateAsync(
                    "Plg_Smp_Setting",
                    new Dictionary<string, object?> { ["SettingValue"] = "SmokeValue_Updated" },
                    "SettingKey = @p0",
                    new Dictionary<string, object?> { ["@p0"] = "RoundtripSmokeKey" });

                var updatedRows = await session.QueryRowsAsync(
                    "Plg_Smp_Setting",
                    new[] { "SettingValue" },
                    "SettingKey = @p0",
                    new Dictionary<string, object?> { ["@p0"] = "RoundtripSmokeKey" });
                Assert.Equal("SmokeValue_Updated", updatedRows[0]["SettingValue"]?.ToString());

                // COUNT
                var countAfterInsert = await session.CountAsync("Plg_Smp_Setting");
                Assert.True(countAfterInsert >= 2);

                // DELETE
                var deleted = await session.DeleteAsync(
                    "Plg_Smp_Setting",
                    "SettingKey = @p0",
                    new Dictionary<string, object?> { ["@p0"] = "RoundtripSmokeKey" });
                Assert.Equal(1, deleted);

                // 5. Gỡ bỏ sạch sẽ (UninstallCleanAsync kèm lifecycle và export folder)
                string exportFolder = Path.Combine(Path.GetTempPath(), $"newacc_export_{Guid.NewGuid():N}");
                var uninstallResult = await mgr.UninstallCleanAsync("Smp", sample, exportFolder);
                Assert.True(uninstallResult.Success, uninstallResult.Message);
                Assert.True(Directory.Exists(exportFolder), "Thư mục backup JSON phải được tạo khi gỡ plugin.");
                var exportedFiles = Directory.GetFiles(exportFolder, "*.json");
                Assert.NotEmpty(exportedFiles);
                Assert.True(uninstallResult.Success, uninstallResult.Message);

                // 6. Kiểm tra CSDL sau khi gỡ bỏ: các bảng Plg_Smp_* phải biến mất, bảng gốc được phục hồi nguyên vẹn
                using (var conn = (System.Data.OleDb.OleDbConnection)AppDataAccessAdapter.CreateRawConnection())
                {
                    await conn.OpenAsync();
                    var tblTable = conn.GetOleDbSchemaTable(System.Data.OleDb.OleDbSchemaGuid.Tables, new object?[] { null, null, null, "TABLE" });
                    var finalTables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    if (tblTable != null)
                    {
                        foreach (DataRow row in tblTable.Rows)
                        {
                            string? tName = row["TABLE_NAME"]?.ToString();
                            if (!string.IsNullOrEmpty(tName)) finalTables.Add(tName);
                        }
                    }

                    Assert.DoesNotContain("Plg_Smp_Log", finalTables);
                    Assert.DoesNotContain("Plg_Smp_Setting", finalTables);

                    // Toàn bộ các bảng người dùng / Core ban đầu phải còn nguyên
                    // Bảng Sys_* là hạ tầng của Core được phép giữ lại
                    foreach (var tbl in initialTables)
                    {
                        Assert.Contains(tbl, finalTables);
                    }
                    foreach (var tbl in finalTables)
                    {
                        if (tbl.StartsWith("Sys_", StringComparison.OrdinalIgnoreCase)) continue;
                        Assert.Contains(tbl, initialTables);
                    }
                }
            }
            finally
            {
                ConfigManager.Current.DbType = oldDbType;
                ConfigManager.Current.AccessFilePath = oldPath;
                ConfigManager.Current.ConnectionString = oldConnStr;
                GC.Collect();
                GC.WaitForPendingFinalizers();
                try
                {
                    if (File.Exists(tempDbPath)) File.Delete(tempDbPath);
                    var laccdb = Path.ChangeExtension(tempDbPath, ".laccdb");
                    if (File.Exists(laccdb)) File.Delete(laccdb);
                }
                catch { }
            }
        }

        [Fact]
        public async Task Uninstall_Should_Refuse_Table_Outside_Prefix()
        {
            var oldDbType = ConfigManager.Current.DbType;
            var oldPath = ConfigManager.Current.AccessFilePath;
            var oldConnStr = ConfigManager.Current.ConnectionString;

            string sampleDb = ConfigManager.GetSampleDbPath();
            string tempDbPath = Path.Combine(Path.GetTempPath(), $"newacc_guard_{Guid.NewGuid():N}.accdb");
            File.Copy(sampleDb, tempDbPath, overwrite: true);

            try
            {
                ConfigManager.Current.DbType = DatabaseType.Access;
                ConfigManager.Current.AccessFilePath = tempDbPath;
                ConfigManager.BuildConnectionString();
                ResetSysPluginRepositoryState();

                var repo = new SysPluginRepository();

                // Cố tình ghi vào Sys_PluginTable 1 bảng Core (JournalVoucher) thuộc plugin Smp
                using (var conn = (System.Data.OleDb.OleDbConnection)AppDataAccessAdapter.CreateRawConnection())
                {
                    await conn.OpenAsync();
                    using var cmd1 = conn.CreateCommand();
                    cmd1.CommandText = "INSERT INTO [Sys_Plugin] ([PluginId], [PluginKey], [Name], [InstalledVersion], [SchemaVersion], [Status], [InstalledAt], [UpdatedAt]) VALUES ('evil-smp', 'Smp', 'Evil Sample', '1.0', 1, 'Installed', NOW(), NOW())";
                    await cmd1.ExecuteNonQueryAsync();

                    using var cmd2 = conn.CreateCommand();
                    cmd2.CommandText = "INSERT INTO [Sys_PluginTable] ([PluginId], [TableName], [CreatedAt]) VALUES ('evil-smp', 'JournalVoucher', NOW())";
                    await cmd2.ExecuteNonQueryAsync();
                }

                var mgr = new PluginManagerService(repo);

                // Guard của UninstallCleanAsync phải chặn đứng và ném UnauthorizedAccessException
                await Assert.ThrowsAsync<UnauthorizedAccessException>(() => mgr.UninstallCleanAsync("Smp"));
            }
            finally
            {
                ConfigManager.Current.DbType = oldDbType;
                ConfigManager.Current.AccessFilePath = oldPath;
                ConfigManager.Current.ConnectionString = oldConnStr;
                GC.Collect();
                GC.WaitForPendingFinalizers();
                try
                {
                    if (File.Exists(tempDbPath)) File.Delete(tempDbPath);
                    var laccdb = Path.ChangeExtension(tempDbPath, ".laccdb");
                    if (File.Exists(laccdb)) File.Delete(laccdb);
                }
                catch { }
            }
        }

        [Fact]
        public async Task SetPluginStatusAsync_ShouldUpdate_Installed_And_Disabled()
        {
            var oldDbType = ConfigManager.Current.DbType;
            var oldPath = ConfigManager.Current.AccessFilePath;
            var oldConnStr = ConfigManager.Current.ConnectionString;

            string sampleDb = ConfigManager.GetSampleDbPath();
            string tempDbPath = Path.Combine(Path.GetTempPath(), $"newacc_status_{Guid.NewGuid():N}.accdb");
            File.Copy(sampleDb, tempDbPath, overwrite: true);

            try
            {
                ConfigManager.Current.DbType = DatabaseType.Access;
                ConfigManager.Current.AccessFilePath = tempDbPath;
                ConfigManager.BuildConnectionString();
                ResetSysPluginRepositoryState();

                var sample = new NewaccNet.Plugin.Sample.SamplePlugin();
                var repo = new SysPluginRepository();
                var mgr = new PluginManagerService(repo);

                await mgr.InstallOrUpgradeAsync(sample.Id, sample.Name, sample.Version, sample, sample);

                // Tạm tắt
                await mgr.SetPluginStatusAsync("Smp", "Disabled");
                var recDisabled = await repo.GetByKeyAsync("Smp");
                Assert.NotNull(recDisabled);
                Assert.Equal("Disabled", recDisabled.Status);

                // Bật lại
                await mgr.SetPluginStatusAsync("Smp", "Installed");
                var recInstalled = await repo.GetByKeyAsync("Smp");
                Assert.NotNull(recInstalled);
                Assert.Equal("Installed", recInstalled.Status);

                // Trạng thái không hợp lệ -> ném ArgumentException
                await Assert.ThrowsAsync<ArgumentException>(() => mgr.SetPluginStatusAsync("Smp", "Deleted"));
            }
            finally
            {
                ConfigManager.Current.DbType = oldDbType;
                ConfigManager.Current.AccessFilePath = oldPath;
                ConfigManager.Current.ConnectionString = oldConnStr;
                GC.Collect();
                GC.WaitForPendingFinalizers();
                try
                {
                    if (File.Exists(tempDbPath)) File.Delete(tempDbPath);
                    var laccdb = Path.ChangeExtension(tempDbPath, ".laccdb");
                    if (File.Exists(laccdb)) File.Delete(laccdb);
                }
                catch { }
            }
        }

        [Fact]
        public async Task Install_Should_Reject_Table_Without_Prefix()
        {
            var evilSchema = new EvilTableSchema();
            var mgr = new PluginManagerService();

            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                mgr.InstallOrUpgradeAsync("evil-p", "Evil Plugin", "1.0.0", evilSchema));
        }

        private sealed class EvilTableSchema : IPluginSchema
        {
            public string PluginKey => "Evil";
            public int SchemaVersion => 1;
            public IReadOnlyList<PluginTableDef> Tables => new[]
            {
                new PluginTableDef("Evil_T", "Bảng không có tiền tố Plg_Evil_")
            };
            public IReadOnlyList<PluginMigration> Migrations => Array.Empty<PluginMigration>();
        }
    }
}
