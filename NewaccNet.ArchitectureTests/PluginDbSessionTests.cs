using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NetArchTest.Rules;
using NewaccNet.Contracts.Plugins;
using NewaccNet.Core.Plugins;
using NewaccNet.Plugin.Sample;
using Xunit;

namespace NewaccNet.ArchitectureTests
{
    public class PluginDbSessionTests
    {
        [Fact]
        public async Task PluginDbSession_Guard_ShouldReject_TableName_Without_Expected_Prefix()
        {
            var session = new PluginDbSession("Smp", DatabaseDialect.SqlServer);

            // Cố tình thao tác lên bảng Core: InventoryItem
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            {
                await session.InsertAsync("InventoryItem", new Dictionary<string, object?> { ["ItemId"] = "VT01" });
            });

            // Cố tình thao tác lên bảng Core: JournalVoucher
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            {
                await session.DeleteAsync("JournalVoucher", "VoucherId = 1");
            });

            // Cố tình thao tác lên bảng hệ thống: Sys_Plugin
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            {
                await session.CountAsync("Sys_Plugin");
            });

            // Cố tình thao tác lên bảng của plugin khác: Plg_Erp_Order
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            {
                await session.QueryRowsAsync("Plg_Erp_Order");
            });
        }

        [Fact]
        public async Task PluginDbSession_RawSqlGuard_ShouldReject_Core_Or_Sys_Tables()
        {
            var session = new PluginDbSession("Smp", DatabaseDialect.SqlServer);

            // Chặn raw SQL truy vấn bảng Core
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            {
                await session.QueryAsync("SELECT * FROM JournalVoucher WHERE VoucherId = 10");
            });

            // Chặn raw SQL can thiệp bảng hệ thống
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            {
                await session.ExecuteAsync("DELETE FROM Sys_Plugin WHERE PluginKey = 'Smp'");
            });

            // Chặn raw SQL JOIN bảng Core
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            {
                await session.QueryAsync("SELECT a.* FROM Plg_Smp_Log a JOIN Partner b ON a.Id = b.PartnerId");
            });
        }

        [Fact]
        public async Task PluginDbSession_WhereClause_ShouldReject_Core_Or_Sys_Tables()
        {
            var session = new PluginDbSession("Smp", DatabaseDialect.SqlServer);

            // Subquery bảng Core trong WHERE của QueryRowsAsync
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            {
                await session.QueryRowsAsync("Plg_Smp_Setting", whereClause: "Id IN (SELECT VoucherId FROM JournalVoucher)");
            });

            // Subquery bảng Sys trong WHERE của DeleteAsync
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            {
                await session.DeleteAsync("Plg_Smp_Setting", whereClause: "SettingKey IN (SELECT PluginKey FROM Sys_Plugin)");
            });

            // Thử lách guard bằng comment block /* ... */ trong WHERE của CountAsync
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            {
                await session.CountAsync("Plg_Smp_Setting", whereClause: "Id IN (SELECT Id FROM/**/JournalVoucher)");
            });

            // Thử lách guard bằng comment dòng -- ...
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            {
                await session.CountAsync("Plg_Smp_Setting", whereClause: "Id = 1 \r\n -- comment\r\n AND Id IN (SELECT Id FROM Sys_Plugin)");
            });
        }

        [Fact]
        public async Task PluginDbSession_OrderBy_ShouldReject_Malicious_Expressions()
        {
            var session = new PluginDbSession("Smp", DatabaseDialect.SqlServer);

            // Cố tình nhồi subquery bảng Core vào ORDER BY
            await Assert.ThrowsAsync<UnauthorizedAccessException>(async () =>
            {
                await session.QueryRowsAsync("Plg_Smp_Setting", orderBy: "(SELECT MAX(VoucherId) FROM JournalVoucher)");
            });

            // Cố tình nhồi ký tự lạ / lệnh SQL vào ORDER BY
            await Assert.ThrowsAsync<ArgumentException>(async () =>
            {
                await session.QueryRowsAsync("Plg_Smp_Setting", orderBy: "SettingKey; DROP TABLE Plg_Smp_Setting");
            });
        }

        [Fact]
        public async Task PluginDbSession_ColumnName_ShouldReject_Invalid_Characters()
        {
            var session = new PluginDbSession("Smp", DatabaseDialect.SqlServer);

            // Tên cột cố tình thoát dấu ngoặc vuông
            await Assert.ThrowsAsync<ArgumentException>(async () =>
            {
                await session.InsertAsync("Plg_Smp_Setting", new Dictionary<string, object?> { ["Key] , [Injected"] = "1" });
            });
        }

        [Fact]
        public async Task PluginDbSession_Update_ShouldReject_Conflicting_WhereParam_Names()
        {
            var session = new PluginDbSession("Smp", DatabaseDialect.SqlServer);

            // Tham số WHERE cố tình đặt trùng tên @u0 với tham số SET
            await Assert.ThrowsAsync<ArgumentException>(async () =>
            {
                await session.UpdateAsync(
                    "Plg_Smp_Setting",
                    new Dictionary<string, object?> { ["SettingValue"] = "Val" },
                    "SettingKey = @u0",
                    new Dictionary<string, object?> { ["@u0"] = "ConflictKey" });
            });
        }

        [Fact]
        public void SamplePlugin_Schema_ShouldComply_With_Naming_Rules()
        {
            var plugin = new SamplePlugin();

            Assert.Equal("Smp", plugin.PluginKey);
            Assert.NotEmpty(plugin.Tables);

            string expectedPrefix = $"Plg_{plugin.PluginKey}_";
            foreach (var table in plugin.Tables)
            {
                Assert.StartsWith(expectedPrefix, table.TableName, StringComparison.OrdinalIgnoreCase);
            }
        }

        [Fact]
        public void Plugin_Sample_ShouldNotReference_Wpf_Or_AI()
        {
            // Rule R26: Plugin CẤM phụ thuộc Wpf, AI, LLBLGen ORM hoặc DataAccess
            var result = Types.InAssembly(typeof(SamplePlugin).Assembly)
                .ShouldNot()
                .HaveDependencyOnAny(
                    "NewaccNet.Wpf",
                    "NewaccNet.AI",
                    "NewaccNet.AI.Platform",
                    "SD.LLBLGen.Pro.ORMSupportClasses",
                    "DataAccess"
                )
                .GetResult();

            Assert.True(result.IsSuccessful, "NewaccNet.Plugin.Sample violated architecture boundaries.");
        }
    }
}
