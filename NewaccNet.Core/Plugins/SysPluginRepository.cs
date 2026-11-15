using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.Contracts.Plugins;
using NewaccNet.Core.Data;

namespace NewaccNet.Core.Plugins
{
    public sealed record SysPluginRecord(
        string PluginId,
        string PluginKey,
        string Name,
        string InstalledVersion,
        int SchemaVersion,
        string Status,
        DateTime InstalledAt,
        string InstalledBy,
        DateTime UpdatedAt
    );

    public sealed record SysPluginTableRecord(
        string PluginId,
        string TableName,
        DateTime CreatedAt
    );

    /// <summary>
    /// Quản lý 2 bảng hệ thống Sys_Plugin và Sys_PluginTable trong CSDL.
    /// Tự động sinh DDL đa CSDL (Access, SQL Server, PostgreSQL) theo mẫu DbDraftStore.
    /// </summary>
    public class SysPluginRepository
    {
        private static bool _tablesInitialized = false;
        private static readonly object _initLock = new();

        public SysPluginRepository()
        {
            EnsureTablesCreated();
        }

        private static void EnsureTablesCreated()
        {
            if (_tablesInitialized) return;
            lock (_initLock)
            {
                if (_tablesInitialized) return;
                try
                {
                    var dbType = ConfigManager.Current.DbType;
                    if (dbType == DatabaseType.Access &&
                        (string.IsNullOrWhiteSpace(ConfigManager.Current.AccessFilePath) || !System.IO.File.Exists(ConfigManager.Current.AccessFilePath)))
                    {
                        _tablesInitialized = true;
                        return;
                    }

                    using var conn = AppDataAccessAdapter.CreateRawConnection();
                    conn.Open();

                    string ddlPlugin;
                    string ddlPluginTable;

                    if (dbType == DatabaseType.SqlServer)
                    {
                        ddlPlugin = @"
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Sys_Plugin]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[Sys_Plugin](
        [PluginId] [nvarchar](64) NOT NULL PRIMARY KEY,
        [PluginKey] [nvarchar](50) NOT NULL UNIQUE,
        [Name] [nvarchar](255) NOT NULL,
        [InstalledVersion] [nvarchar](50) NOT NULL,
        [SchemaVersion] [int] NOT NULL,
        [Status] [nvarchar](50) NOT NULL,
        [InstalledAt] [datetime] NOT NULL,
        [InstalledBy] [nvarchar](100) NULL,
        [UpdatedAt] [datetime] NOT NULL
    )
END";
                        ddlPluginTable = @"
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[Sys_PluginTable]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[Sys_PluginTable](
        [PluginId] [nvarchar](64) NOT NULL,
        [TableName] [nvarchar](128) NOT NULL,
        [CreatedAt] [datetime] NOT NULL,
        CONSTRAINT PK_Sys_PluginTable PRIMARY KEY ([PluginId], [TableName])
    )
END";
                    }
                    else if (dbType == DatabaseType.PostgreSql)
                    {
                        ddlPlugin = @"
CREATE TABLE IF NOT EXISTS ""Sys_Plugin"" (
    ""PluginId"" VARCHAR(64) PRIMARY KEY,
    ""PluginKey"" VARCHAR(50) NOT NULL UNIQUE,
    ""Name"" VARCHAR(255) NOT NULL,
    ""InstalledVersion"" VARCHAR(50) NOT NULL,
    ""SchemaVersion"" INT NOT NULL,
    ""Status"" VARCHAR(50) NOT NULL,
    ""InstalledAt"" TIMESTAMP NOT NULL,
    ""InstalledBy"" VARCHAR(100),
    ""UpdatedAt"" TIMESTAMP NOT NULL
);";
                        ddlPluginTable = @"
CREATE TABLE IF NOT EXISTS ""Sys_PluginTable"" (
    ""PluginId"" VARCHAR(64) NOT NULL,
    ""TableName"" VARCHAR(128) NOT NULL,
    ""CreatedAt"" TIMESTAMP NOT NULL,
    PRIMARY KEY (""PluginId"", ""TableName"")
);";
                    }
                    else
                    {
                        // MS Access
                        ddlPlugin = @"
CREATE TABLE Sys_Plugin (
    PluginId VARCHAR(64) PRIMARY KEY,
    PluginKey VARCHAR(50) NOT NULL,
    Name VARCHAR(255),
    InstalledVersion VARCHAR(50),
    SchemaVersion INT,
    Status VARCHAR(50),
    InstalledAt DATETIME,
    InstalledBy VARCHAR(100),
    UpdatedAt DATETIME
);";
                        ddlPluginTable = @"
CREATE TABLE Sys_PluginTable (
    PluginId VARCHAR(64),
    TableName VARCHAR(128),
    CreatedAt DATETIME,
    CONSTRAINT PK_Sys_PluginTable PRIMARY KEY (PluginId, TableName)
);";
                    }

                    ExecuteDdlIgnoreExists(conn, ddlPlugin);
                    ExecuteDdlIgnoreExists(conn, ddlPluginTable);

                    _tablesInitialized = true;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[SysPluginRepository] Lỗi khởi tạo bảng hệ thống: {ex.Message}");
                    _tablesInitialized = true;
                }
            }
        }

        private static void ExecuteDdlIgnoreExists(DbConnection conn, string ddl)
        {
            try
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = ddl;
                cmd.ExecuteNonQuery();
            }
            catch (Exception ex)
            {
                // Bảng đã tồn tại hoặc không đủ quyền DDL -> log để chẩn đoán
                System.Diagnostics.Debug.WriteLine($"[SysPluginRepository] DDL notice: {ex.Message}");
            }
        }

        private static string SysPluginTable =>
            ConfigManager.Current.DbType == DatabaseType.PostgreSql ? "\"Sys_Plugin\"" : "[Sys_Plugin]";

        private static string SysPluginTableTable =>
            ConfigManager.Current.DbType == DatabaseType.PostgreSql ? "\"Sys_PluginTable\"" : "[Sys_PluginTable]";

        public async Task<SysPluginRecord?> GetByKeyAsync(string pluginKey, CancellationToken ct = default)
        {
            EnsureTablesCreated();
            using var conn = AppDataAccessAdapter.CreateRawConnection();
            await conn.OpenAsync(ct);

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT PluginId, PluginKey, Name, InstalledVersion, SchemaVersion, Status, InstalledAt, InstalledBy, UpdatedAt FROM {SysPluginTable} WHERE PluginKey = @PluginKey";
            AddParam(cmd, "@PluginKey", pluginKey);

            using var reader = await cmd.ExecuteReaderAsync(ct);
            if (await reader.ReadAsync(ct))
            {
                return new SysPluginRecord(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    reader.IsDBNull(3) ? "1.0.0" : reader.GetString(3),
                    reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                    reader.IsDBNull(5) ? "Installed" : reader.GetString(5),
                    reader.IsDBNull(6) ? DateTime.Now : reader.GetDateTime(6),
                    reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
                    reader.IsDBNull(8) ? DateTime.Now : reader.GetDateTime(8)
                );
            }
            return null;
        }

        public async Task<IReadOnlyList<SysPluginRecord>> GetAllAsync(CancellationToken ct = default)
        {
            EnsureTablesCreated();
            var list = new List<SysPluginRecord>();
            using var conn = AppDataAccessAdapter.CreateRawConnection();
            await conn.OpenAsync(ct);

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT PluginId, PluginKey, Name, InstalledVersion, SchemaVersion, Status, InstalledAt, InstalledBy, UpdatedAt FROM {SysPluginTable}";

            using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                list.Add(new SysPluginRecord(
                    reader.GetString(0),
                    reader.GetString(1),
                    reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    reader.IsDBNull(3) ? "1.0.0" : reader.GetString(3),
                    reader.IsDBNull(4) ? 0 : reader.GetInt32(4),
                    reader.IsDBNull(5) ? "Installed" : reader.GetString(5),
                    reader.IsDBNull(6) ? DateTime.Now : reader.GetDateTime(6),
                    reader.IsDBNull(7) ? string.Empty : reader.GetString(7),
                    reader.IsDBNull(8) ? DateTime.Now : reader.GetDateTime(8)
                ));
            }
            return list;
        }

        public async Task SavePluginAsync(SysPluginRecord rec, CancellationToken ct = default)
        {
            EnsureTablesCreated();
            using var conn = AppDataAccessAdapter.CreateRawConnection();
            await conn.OpenAsync(ct);

            var existing = await GetByKeyAsync(rec.PluginKey, ct);
            using var cmd = conn.CreateCommand();
            if (existing != null)
            {
                cmd.CommandText = $@"
UPDATE {SysPluginTable} 
SET Name = @Name, InstalledVersion = @InstalledVersion, SchemaVersion = @SchemaVersion, 
    Status = @Status, UpdatedAt = @UpdatedAt
WHERE PluginKey = @PluginKey";
                AddParam(cmd, "@Name", rec.Name);
                AddParam(cmd, "@InstalledVersion", rec.InstalledVersion);
                AddParam(cmd, "@SchemaVersion", rec.SchemaVersion);
                AddParam(cmd, "@Status", rec.Status);
                AddParam(cmd, "@UpdatedAt", rec.UpdatedAt);
                AddParam(cmd, "@PluginKey", rec.PluginKey);
            }
            else
            {
                cmd.CommandText = $@"
INSERT INTO {SysPluginTable} (PluginId, PluginKey, Name, InstalledVersion, SchemaVersion, Status, InstalledAt, InstalledBy, UpdatedAt)
VALUES (@PluginId, @PluginKey, @Name, @InstalledVersion, @SchemaVersion, @Status, @InstalledAt, @InstalledBy, @UpdatedAt)";
                AddParam(cmd, "@PluginId", rec.PluginId);
                AddParam(cmd, "@PluginKey", rec.PluginKey);
                AddParam(cmd, "@Name", rec.Name);
                AddParam(cmd, "@InstalledVersion", rec.InstalledVersion);
                AddParam(cmd, "@SchemaVersion", rec.SchemaVersion);
                AddParam(cmd, "@Status", rec.Status);
                AddParam(cmd, "@InstalledAt", rec.InstalledAt);
                AddParam(cmd, "@InstalledBy", rec.InstalledBy);
                AddParam(cmd, "@UpdatedAt", rec.UpdatedAt);
            }

            await cmd.ExecuteNonQueryAsync(ct);
        }

        public async Task UpdatePluginStatusAsync(string pluginKey, string status, CancellationToken ct = default)
        {
            EnsureTablesCreated();
            using var conn = AppDataAccessAdapter.CreateRawConnection();
            await conn.OpenAsync(ct);

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"UPDATE {SysPluginTable} SET Status = @Status, UpdatedAt = @UpdatedAt WHERE PluginKey = @PluginKey";
            AddParam(cmd, "@Status", status);
            AddParam(cmd, "@UpdatedAt", DateTime.Now);
            AddParam(cmd, "@PluginKey", pluginKey);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        public async Task<IReadOnlyList<string>> GetTablesByPluginIdAsync(string pluginId, CancellationToken ct = default)
        {
            EnsureTablesCreated();
            var list = new List<string>();
            using var conn = AppDataAccessAdapter.CreateRawConnection();
            await conn.OpenAsync(ct);

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"SELECT TableName FROM {SysPluginTableTable} WHERE PluginId = @PluginId";
            AddParam(cmd, "@PluginId", pluginId);

            using var reader = await cmd.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                list.Add(reader.GetString(0));
            }
            return list;
        }

        public async Task RegisterTableAsync(string pluginId, string tableName, CancellationToken ct = default)
        {
            EnsureTablesCreated();
            using var conn = AppDataAccessAdapter.CreateRawConnection();
            await conn.OpenAsync(ct);

            // Kiểm tra đã có chưa
            using (var checkCmd = conn.CreateCommand())
            {
                checkCmd.CommandText = $"SELECT COUNT(*) FROM {SysPluginTableTable} WHERE PluginId = @PluginId AND TableName = @TableName";
                AddParam(checkCmd, "@PluginId", pluginId);
                AddParam(checkCmd, "@TableName", tableName);
                var count = Convert.ToInt32(await checkCmd.ExecuteScalarAsync(ct));
                if (count > 0) return;
            }

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"INSERT INTO {SysPluginTableTable} (PluginId, TableName, CreatedAt) VALUES (@PluginId, @TableName, @CreatedAt)";
            AddParam(cmd, "@PluginId", pluginId);
            AddParam(cmd, "@TableName", tableName);
            AddParam(cmd, "@CreatedAt", DateTime.Now);

            await cmd.ExecuteNonQueryAsync(ct);
        }

        public async Task DeleteTableRecordAsync(string pluginId, string tableName, CancellationToken ct = default)
        {
            EnsureTablesCreated();
            using var conn = AppDataAccessAdapter.CreateRawConnection();
            await conn.OpenAsync(ct);

            using var cmd = conn.CreateCommand();
            cmd.CommandText = $"DELETE FROM {SysPluginTableTable} WHERE PluginId = @PluginId AND TableName = @TableName";
            AddParam(cmd, "@PluginId", pluginId);
            AddParam(cmd, "@TableName", tableName);
            await cmd.ExecuteNonQueryAsync(ct);
        }

        public async Task DeletePluginMetadataAsync(string pluginId, CancellationToken ct = default)
        {
            EnsureTablesCreated();
            using var conn = AppDataAccessAdapter.CreateRawConnection();
            await conn.OpenAsync(ct);

            using (var cmdTable = conn.CreateCommand())
            {
                cmdTable.CommandText = $"DELETE FROM {SysPluginTableTable} WHERE PluginId = @PluginId";
                AddParam(cmdTable, "@PluginId", pluginId);
                await cmdTable.ExecuteNonQueryAsync(ct);
            }

            using (var cmdPlugin = conn.CreateCommand())
            {
                cmdPlugin.CommandText = $"DELETE FROM {SysPluginTable} WHERE PluginId = @PluginId";
                AddParam(cmdPlugin, "@PluginId", pluginId);
                await cmdPlugin.ExecuteNonQueryAsync(ct);
            }
        }

        private static void AddParam(DbCommand cmd, string name, object? value)
        {
            var p = cmd.CreateParameter();
            p.ParameterName = name;
            p.Value = value ?? DBNull.Value;
            if (value is DateTime && cmd.GetType().Name.Contains("OleDb"))
            {
                p.DbType = DbType.Date;
            }
            cmd.Parameters.Add(p);
        }
    }
}
