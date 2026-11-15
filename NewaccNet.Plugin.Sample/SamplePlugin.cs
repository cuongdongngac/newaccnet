using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.Contracts;
using NewaccNet.Contracts.Plugins;

namespace NewaccNet.Plugin.Sample
{
    public class SampleLogDto
    {
        public int Id { get; set; }
        public string Message { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class SamplePlugin : IPlugin, IPluginSchema, IPluginLifecycle
    {
        public string Id => "NewaccNet.Plugin.Sample";
        public string Name => "Plugin Mẫu Multi-DB (Sample)";
        public string Version => "1.0.0";
        public string Description => "Minh họa kiến trúc Plugin Multi-DB với bảng Plg_Smp_* độc lập, không dùng LLBLGen.";
        public string Author => "NewaccNet Core Team";

        // IPluginSchema
        public string PluginKey => "Smp";
        public int SchemaVersion => 1;

        public IReadOnlyList<PluginTableDef> Tables => new[]
        {
            new PluginTableDef("Plg_Smp_Log", "Nhật ký vận hành của Plugin mẫu"),
            new PluginTableDef("Plg_Smp_Setting", "Bảng tham số cấu hình riêng của Plugin mẫu")
        };

        public IReadOnlyList<PluginMigration> Migrations => new[]
        {
            new PluginMigration(
                ToVersion: 1,
                AccessSql: @"
CREATE TABLE Plg_Smp_Log (
    Id AUTOINCREMENT PRIMARY KEY,
    Message VARCHAR(255),
    CreatedAt DATETIME
);
CREATE TABLE Plg_Smp_Setting (
    SettingKey VARCHAR(50) PRIMARY KEY,
    SettingValue VARCHAR(255),
    UpdatedAt DATETIME
);",
                SqlServerSql: @"
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Plg_Smp_Log]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[Plg_Smp_Log](
        [Id] INT IDENTITY(1,1) PRIMARY KEY,
        [Message] NVARCHAR(255) NOT NULL,
        [CreatedAt] DATETIME NOT NULL
    );
END;
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Plg_Smp_Setting]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[Plg_Smp_Setting](
        [SettingKey] NVARCHAR(50) PRIMARY KEY,
        [SettingValue] NVARCHAR(255) NULL,
        [UpdatedAt] DATETIME NOT NULL
    );
END;",
                PostgreSqlSql: @"
CREATE TABLE IF NOT EXISTS ""Plg_Smp_Log"" (
    ""Id"" SERIAL PRIMARY KEY,
    ""Message"" VARCHAR(255) NOT NULL,
    ""CreatedAt"" TIMESTAMP NOT NULL
);
CREATE TABLE IF NOT EXISTS ""Plg_Smp_Setting"" (
    ""SettingKey"" VARCHAR(50) PRIMARY KEY,
    ""SettingValue"" VARCHAR(255),
    ""UpdatedAt"" TIMESTAMP NOT NULL
);"
            )
        };

        public void Initialize(IPluginContext context)
        {
            // Khởi tạo bình thường
        }

        public void Shutdown()
        {
            // Dọn dẹp tài nguyên
        }

        // IPluginLifecycle
        public async Task InstallAsync(IPluginInstallContext ctx, CancellationToken ct)
        {
            // Nạp dữ liệu cấu hình mặc định bằng IPluginDbSession Generic CRUD
            await ctx.Db.InsertAsync("Plg_Smp_Setting", new Dictionary<string, object?>
            {
                ["SettingKey"] = "AutoSync",
                ["SettingValue"] = "True",
                ["UpdatedAt"] = DateTime.Now
            }, ct);

            await ctx.Db.InsertAsync("Plg_Smp_Log", new Dictionary<string, object?>
            {
                ["Message"] = "Plugin Sample installed successfully via IPluginDbSession.",
                ["CreatedAt"] = DateTime.Now
            }, ct);
        }

        public Task UpgradeAsync(IPluginInstallContext ctx, int fromVersion, CancellationToken ct)
        {
            return Task.CompletedTask;
        }

        public async Task<PluginUninstallCheck> CheckUninstallAsync(IPluginInstallContext ctx, CancellationToken ct)
        {
            long logCount = await ctx.Db.CountAsync("Plg_Smp_Log", ct: ct);
            long settingCount = await ctx.Db.CountAsync("Plg_Smp_Setting", ct: ct);

            var rowCounts = new Dictionary<string, long>
            {
                ["Plg_Smp_Log"] = logCount,
                ["Plg_Smp_Setting"] = settingCount
            };

            var warnings = new List<string>();
            if (logCount > 0)
            {
                warnings.Add($"Plugin đang có {logCount} dòng nhật ký trong bảng Plg_Smp_Log sẽ bị xóa vĩnh viễn.");
            }

            return new PluginUninstallCheck(
                CanUninstall: true,
                Warnings: warnings,
                RowCounts: rowCounts
            );
        }

        public async Task ExportDataAsync(IPluginInstallContext ctx, string folder, CancellationToken ct)
        {
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            var logs = await ctx.Db.QueryRowsAsync("Plg_Smp_Log", ct: ct);
            string json = JsonSerializer.Serialize(logs, new JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(Path.Combine(folder, "Plg_Smp_Log_backup.json"), json, ct);
        }

        public Task PurgeAsync(IPluginInstallContext ctx, CancellationToken ct)
        {
            return Task.CompletedTask;
        }
    }
}
