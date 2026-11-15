using System;
using System.Collections.Generic;
using System.Data.OleDb;
using System.IO;
using System.Threading.Tasks;
using NewaccNet.Core.Data;
using NewaccNet.Core.Staging;
using NewaccNet.Wpf.AppSystem.TaxInvoice;
using DataAccess.EntityClasses;
using DataAccess.HelperClasses;
using SD.LLBLGen.Pro.ORMSupportClasses;

namespace NewaccNet.Wpf.AppSystem.AI.OfficeImport
{
    public sealed class CategoryUpsertSummary
    {
        public int InsertedCount { get; set; }
        public int UpdatedCount { get; set; }
        public List<string> Errors { get; } = new();

        public string FormatSummaryMessage(string entityDisplayName)
        {
            return $"Đã nạp thành công vào CSDL {entityDisplayName}:\n" +
                   $"- Thêm mới: {InsertedCount} bản ghi\n" +
                   $"- Cập nhật: {UpdatedCount} bản ghi" +
                   (Errors.Count > 0 ? $"\n- Lỗi/Bỏ qua: {Errors.Count} bản ghi" : "");
        }
    }

    public static class CategoryUpsertService
    {
        public static async Task<CategoryUpsertSummary> UpsertAsync(CategoryReadResult readResult, string? databasePath = null)
        {
            if (readResult == null) throw new ArgumentNullException(nameof(readResult));
            if (!readResult.Success) throw new InvalidOperationException("Dữ liệu đọc từ bảng tính không hợp lệ hoặc rỗng.");

            return await Task.Run(() =>
            {
                var summary = new CategoryUpsertSummary();
                var entityName = readResult.Schema.EntityName;

                if (string.Equals(entityName, "Partner", StringComparison.OrdinalIgnoreCase))
                {
                    UpsertPartners(readResult.Rows, summary, databasePath);
                }
                else if (string.Equals(entityName, "InventoryItem", StringComparison.OrdinalIgnoreCase))
                {
                    UpsertInventoryItems(readResult.Rows, summary, databasePath);
                }
                else if (string.Equals(entityName, "CostElement", StringComparison.OrdinalIgnoreCase))
                {
                    UpsertCostElements(readResult.Rows, summary, databasePath);
                }
                else if (string.Equals(entityName, "CostObject", StringComparison.OrdinalIgnoreCase))
                {
                    UpsertCostObjects(readResult.Rows, summary, databasePath);
                }
                else if (string.Equals(entityName, "DebtType", StringComparison.OrdinalIgnoreCase))
                {
                    UpsertDebtTypes(readResult.Rows, summary, databasePath);
                }
                else
                {
                    summary.Errors.Add($"Chưa hỗ trợ cơ chế lưu cho danh mục '{entityName}'.");
                }

                return summary;
            });
        }

        private static void UpsertPartners(List<Dictionary<string, string>> rows, CategoryUpsertSummary summary, string? databasePath)
        {
            // 1. Thử dùng Access OleDb nếu có đường dẫn tệp accdb
            if (!string.IsNullOrEmpty(databasePath) && File.Exists(databasePath))
            {
                try
                {
                    var connStr = $"Provider=Microsoft.ACE.OLEDB.16.0;Data Source={databasePath};Persist Security Info=False;";
                    using var conn = new OleDbConnection(connStr);
                    conn.Open();

                    const string checkSql = "SELECT [Id] FROM [Partner] WHERE [Id] = ?";
                    const string insertSql = "INSERT INTO [Partner] ([Id], [CustomerName], [Taxno], [Address], [Phonenumber], [Faxnumber], [Isemployee], [Note]) VALUES (?, ?, ?, ?, ?, ?, ?, ?)";
                    const string updateSql = "UPDATE [Partner] SET [CustomerName] = ?, [Taxno] = ?, [Address] = ?, [Phonenumber] = ?, [Faxnumber] = ?, [Isemployee] = ?, [Note] = ? WHERE [Id] = ?";

                    foreach (var row in rows)
                    {
                        row.TryGetValue("Id", out var id);
                        if (string.IsNullOrWhiteSpace(id)) continue;

                        row.TryGetValue("CustomerName", out var name);
                        if (string.IsNullOrWhiteSpace(name)) name = id;
                        row.TryGetValue("Taxno", out var tax);
                        row.TryGetValue("Address", out var addr);
                        row.TryGetValue("Phonenumber", out var phone);
                        row.TryGetValue("Faxnumber", out var fax);
                        row.TryGetValue("Isemployee", out var rawEmployee);
                        row.TryGetValue("Note", out var note);

                        bool isEmployee = false;
                        if (!string.IsNullOrEmpty(rawEmployee))
                        {
                            bool.TryParse(rawEmployee.Trim(), out isEmployee);
                        }

                        bool exists = false;
                        using (var cmd = new OleDbCommand(checkSql, conn))
                        {
                            cmd.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            exists = cmd.ExecuteScalar() != null;
                        }

                        if (!exists)
                        {
                            using var ins = new OleDbCommand(insertSql, conn);
                            ins.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            ins.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
                            ins.Parameters.Add("?", OleDbType.VarWChar, 50).Value = string.IsNullOrEmpty(tax) ? (object)DBNull.Value : tax;
                            ins.Parameters.Add("?", OleDbType.VarWChar, 255).Value = string.IsNullOrEmpty(addr) ? (object)DBNull.Value : addr;
                            ins.Parameters.Add("?", OleDbType.VarWChar, 30).Value = string.IsNullOrEmpty(phone) ? (object)DBNull.Value : phone;
                            ins.Parameters.Add("?", OleDbType.VarWChar, 30).Value = string.IsNullOrEmpty(fax) ? (object)DBNull.Value : fax;
                            ins.Parameters.Add("?", OleDbType.Boolean).Value = isEmployee;
                            ins.Parameters.Add("?", OleDbType.VarWChar, 255).Value = string.IsNullOrEmpty(note) ? (object)DBNull.Value : note;
                            ins.ExecuteNonQuery();
                            summary.InsertedCount++;
                        }
                        else
                        {
                            using var upd = new OleDbCommand(updateSql, conn);
                            upd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
                            upd.Parameters.Add("?", OleDbType.VarWChar, 50).Value = string.IsNullOrEmpty(tax) ? (object)DBNull.Value : tax;
                            upd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = string.IsNullOrEmpty(addr) ? (object)DBNull.Value : addr;
                            upd.Parameters.Add("?", OleDbType.VarWChar, 30).Value = string.IsNullOrEmpty(phone) ? (object)DBNull.Value : phone;
                            upd.Parameters.Add("?", OleDbType.VarWChar, 30).Value = string.IsNullOrEmpty(fax) ? (object)DBNull.Value : fax;
                            upd.Parameters.Add("?", OleDbType.Boolean).Value = isEmployee;
                            upd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = string.IsNullOrEmpty(note) ? (object)DBNull.Value : note;
                            upd.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            upd.ExecuteNonQuery();
                            summary.UpdatedCount++;
                        }
                    }
                    return;
                }
                catch (Exception ex)
                {
                    summary.Errors.Add($"OleDb Error: {ex.Message}. Thử lưu qua LLBLGen Adapter...");
                }
            }

            // 2. Fallback: Dùng LLBLGen DataAccessAdapter
            try
            {
                using var adapter = AppDataAccessAdapter.Create();
                foreach (var row in rows)
                {
                    row.TryGetValue("Id", out var id);
                    if (string.IsNullOrWhiteSpace(id)) continue;

                    row.TryGetValue("CustomerName", out var name);
                    if (string.IsNullOrWhiteSpace(name)) name = id;
                    row.TryGetValue("Taxno", out var tax);
                    row.TryGetValue("Address", out var addr);
                    row.TryGetValue("Phonenumber", out var phone);
                    row.TryGetValue("Faxnumber", out var fax);
                    row.TryGetValue("Isemployee", out var rawEmployee);
                    row.TryGetValue("Note", out var note);

                    var partner = new PartnerEntity(id);
                    bool exists = adapter.FetchEntity(partner);

                    partner.CustomerName = name;
                    if (!string.IsNullOrEmpty(tax)) partner.Taxno = tax;
                    if (!string.IsNullOrEmpty(addr)) partner.Address = addr;
                    if (!string.IsNullOrEmpty(phone)) partner.Phonenumber = phone;
                    if (!string.IsNullOrEmpty(fax)) partner.Faxnumber = fax;
                    if (!string.IsNullOrEmpty(rawEmployee) && bool.TryParse(rawEmployee.Trim(), out var isEmp)) partner.Isemployee = isEmp;
                    if (!string.IsNullOrEmpty(note)) partner.Note = note;

                    if (!exists)
                    {
                        partner.Id = id;
                        partner.IsNew = true;
                        adapter.SaveEntity(partner, true);
                        summary.InsertedCount++;
                    }
                    else
                    {
                        adapter.SaveEntity(partner, true);
                        summary.UpdatedCount++;
                    }
                }
            }
            catch (Exception ex)
            {
                summary.Errors.Add($"Lỗi lưu Đối tác qua LLBLGen: {ex.Message}");
            }
        }

        private static void UpsertInventoryItems(List<Dictionary<string, string>> rows, CategoryUpsertSummary summary, string? databasePath)
        {
            // 1. Thử dùng Access OleDb nếu có đường dẫn tệp accdb
            if (!string.IsNullOrEmpty(databasePath) && File.Exists(databasePath))
            {
                try
                {
                    var connStr = $"Provider=Microsoft.ACE.OLEDB.16.0;Data Source={databasePath};Persist Security Info=False;";
                    using var conn = new OleDbConnection(connStr);
                    conn.Open();

                    const string checkSql = "SELECT [MaterialId] FROM [InventoryItem] WHERE [MaterialId] = ?";
                    const string insertSql = "INSERT INTO [InventoryItem] ([MaterialId], [MaterialName], [Unit], [Categoryid]) VALUES (?, ?, ?, ?)";
                    const string updateSql = "UPDATE [InventoryItem] SET [MaterialName] = ?, [Unit] = ?, [Categoryid] = ? WHERE [MaterialId] = ?";

                    foreach (var row in rows)
                    {
                        row.TryGetValue("MaterialId", out var id);
                        if (string.IsNullOrWhiteSpace(id)) continue;

                        row.TryGetValue("MaterialName", out var name);
                        if (string.IsNullOrWhiteSpace(name)) name = id;
                        row.TryGetValue("Unit", out var unit);
                        row.TryGetValue("Categoryid", out var cat);

                        bool exists = false;
                        using (var cmd = new OleDbCommand(checkSql, conn))
                        {
                            cmd.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            exists = cmd.ExecuteScalar() != null;
                        }

                        if (!exists)
                        {
                            using var ins = new OleDbCommand(insertSql, conn);
                            ins.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            ins.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
                            ins.Parameters.Add("?", OleDbType.VarWChar, 10).Value = string.IsNullOrEmpty(unit) ? (object)DBNull.Value : unit;
                            ins.Parameters.Add("?", OleDbType.VarWChar, 10).Value = string.IsNullOrEmpty(cat) ? (object)DBNull.Value : cat;
                            ins.ExecuteNonQuery();
                            summary.InsertedCount++;
                        }
                        else
                        {
                            using var upd = new OleDbCommand(updateSql, conn);
                            upd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
                            upd.Parameters.Add("?", OleDbType.VarWChar, 10).Value = string.IsNullOrEmpty(unit) ? (object)DBNull.Value : unit;
                            upd.Parameters.Add("?", OleDbType.VarWChar, 10).Value = string.IsNullOrEmpty(cat) ? (object)DBNull.Value : cat;
                            upd.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            upd.ExecuteNonQuery();
                            summary.UpdatedCount++;
                        }

                        // Ghi nhớ vào Sổ tay ánh xạ
                        ItemMappingStore.Instance.SaveMapping("", name, unit ?? "", id, name);
                    }
                    return;
                }
                catch (Exception ex)
                {
                    summary.Errors.Add($"OleDb Error: {ex.Message}. Thử lưu qua LLBLGen Adapter...");
                }
            }

            // 2. Fallback: Dùng LLBLGen DataAccessAdapter
            try
            {
                using var adapter = AppDataAccessAdapter.Create();
                foreach (var row in rows)
                {
                    row.TryGetValue("MaterialId", out var id);
                    if (string.IsNullOrWhiteSpace(id)) continue;

                    row.TryGetValue("MaterialName", out var name);
                    if (string.IsNullOrWhiteSpace(name)) name = id;
                    row.TryGetValue("Unit", out var unit);
                    row.TryGetValue("Categoryid", out var cat);

                    var item = new InventoryItemEntity(id);
                    bool exists = adapter.FetchEntity(item);

                    item.MaterialName = name;
                    if (!string.IsNullOrEmpty(unit)) item.Unit = unit;
                    if (!string.IsNullOrEmpty(cat)) item.Categoryid = cat;

                    if (!exists)
                    {
                        item.MaterialId = id;
                        item.IsNew = true;
                        adapter.SaveEntity(item, true);
                        summary.InsertedCount++;
                    }
                    else
                    {
                        adapter.SaveEntity(item, true);
                        summary.UpdatedCount++;
                    }

                    // Ghi nhớ vào Sổ tay ánh xạ
                    ItemMappingStore.Instance.SaveMapping("", name, unit ?? "", id, name);
                }
            }
            catch (Exception ex)
            {
                summary.Errors.Add($"Lỗi lưu Vật tư qua LLBLGen: {ex.Message}");
            }
        }

        private static void UpsertCostElements(List<Dictionary<string, string>> rows, CategoryUpsertSummary summary, string? databasePath)
        {
            // 1. Thử dùng Access OleDb
            if (!string.IsNullOrEmpty(databasePath) && File.Exists(databasePath))
            {
                try
                {
                    var connStr = $"Provider=Microsoft.ACE.OLEDB.16.0;Data Source={databasePath};Persist Security Info=False;";
                    using var conn = new OleDbConnection(connStr);
                    conn.Open();

                    const string checkSql = "SELECT [Id] FROM [CostElement] WHERE [Id] = ?";
                    const string insertSql = "INSERT INTO [CostElement] ([Id], [ElementName], [Taxflag]) VALUES (?, ?, ?)";
                    const string updateSql = "UPDATE [CostElement] SET [ElementName] = ?, [Taxflag] = ? WHERE [Id] = ?";

                    foreach (var row in rows)
                    {
                        row.TryGetValue("Id", out var id);
                        if (string.IsNullOrWhiteSpace(id)) continue;

                        row.TryGetValue("ElementName", out var name);
                        if (string.IsNullOrWhiteSpace(name)) name = id;

                        row.TryGetValue("Taxflag", out var rawTax);
                        bool taxFlag = false;
                        if (!string.IsNullOrEmpty(rawTax))
                        {
                            taxFlag = rawTax.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                                      rawTax.Equals("1") ||
                                      rawTax.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
                                      rawTax.Equals("x", StringComparison.OrdinalIgnoreCase);
                        }

                        bool exists = false;
                        using (var cmd = new OleDbCommand(checkSql, conn))
                        {
                            cmd.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            exists = cmd.ExecuteScalar() != null;
                        }

                        if (!exists)
                        {
                            using var ins = new OleDbCommand(insertSql, conn);
                            ins.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            ins.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
                            ins.Parameters.Add("?", OleDbType.Boolean).Value = taxFlag;
                            ins.ExecuteNonQuery();
                            summary.InsertedCount++;
                        }
                        else
                        {
                            using var upd = new OleDbCommand(updateSql, conn);
                            upd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
                            upd.Parameters.Add("?", OleDbType.Boolean).Value = taxFlag;
                            upd.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            upd.ExecuteNonQuery();
                            summary.UpdatedCount++;
                        }
                    }
                    return;
                }
                catch (Exception ex)
                {
                    summary.Errors.Add($"OleDb Error: {ex.Message}. Thử lưu qua LLBLGen Adapter...");
                }
            }

            // 2. Fallback: Dùng LLBLGen DataAccessAdapter
            try
            {
                using var adapter = AppDataAccessAdapter.Create();
                foreach (var row in rows)
                {
                    row.TryGetValue("Id", out var id);
                    if (string.IsNullOrWhiteSpace(id)) continue;

                    row.TryGetValue("ElementName", out var name);
                    if (string.IsNullOrWhiteSpace(name)) name = id;

                    row.TryGetValue("Taxflag", out var rawTax);
                    bool taxFlag = false;
                    if (!string.IsNullOrEmpty(rawTax))
                    {
                        taxFlag = rawTax.Equals("true", StringComparison.OrdinalIgnoreCase) ||
                                  rawTax.Equals("1") ||
                                  rawTax.Equals("yes", StringComparison.OrdinalIgnoreCase) ||
                                  rawTax.Equals("x", StringComparison.OrdinalIgnoreCase);
                    }

                    var element = new CostElementEntity(id);
                    bool exists = adapter.FetchEntity(element);

                    element.ElementName = name;
                    element.Taxflag = taxFlag;

                    if (!exists)
                    {
                        element.Id = id;
                        element.IsNew = true;
                        adapter.SaveEntity(element, true);
                        summary.InsertedCount++;
                    }
                    else
                    {
                        adapter.SaveEntity(element, true);
                        summary.UpdatedCount++;
                    }
                }
            }
            catch (Exception ex)
            {
                summary.Errors.Add($"Lỗi lưu Khoản mục Chi phí qua LLBLGen: {ex.Message}");
            }
        }

        private static void UpsertCostObjects(List<Dictionary<string, string>> rows, CategoryUpsertSummary summary, string? databasePath)
        {
            // 1. Thử dùng Access OleDb
            if (!string.IsNullOrEmpty(databasePath) && File.Exists(databasePath))
            {
                try
                {
                    var connStr = $"Provider=Microsoft.ACE.OLEDB.16.0;Data Source={databasePath};Persist Security Info=False;";
                    using var conn = new OleDbConnection(connStr);
                    conn.Open();

                    const string checkSql = "SELECT [Id] FROM [CostObject] WHERE [Id] = ?";
                    const string insertSql = "INSERT INTO [CostObject] ([Id], [ObjectName]) VALUES (?, ?)";
                    const string updateSql = "UPDATE [CostObject] SET [ObjectName] = ? WHERE [Id] = ?";

                    foreach (var row in rows)
                    {
                        row.TryGetValue("Id", out var id);
                        if (string.IsNullOrWhiteSpace(id)) continue;

                        row.TryGetValue("ObjectName", out var name);
                        if (string.IsNullOrWhiteSpace(name)) name = id;

                        bool exists = false;
                        using (var cmd = new OleDbCommand(checkSql, conn))
                        {
                            cmd.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            exists = cmd.ExecuteScalar() != null;
                        }

                        if (!exists)
                        {
                            using var ins = new OleDbCommand(insertSql, conn);
                            ins.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            ins.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
                            ins.ExecuteNonQuery();
                            summary.InsertedCount++;
                        }
                        else
                        {
                            using var upd = new OleDbCommand(updateSql, conn);
                            upd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
                            upd.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            upd.ExecuteNonQuery();
                            summary.UpdatedCount++;
                        }
                    }
                    return;
                }
                catch (Exception ex)
                {
                    summary.Errors.Add($"OleDb Error: {ex.Message}. Thử lưu qua LLBLGen Adapter...");
                }
            }

            // 2. Fallback: Dùng LLBLGen DataAccessAdapter
            try
            {
                using var adapter = AppDataAccessAdapter.Create();
                foreach (var row in rows)
                {
                    row.TryGetValue("Id", out var id);
                    if (string.IsNullOrWhiteSpace(id)) continue;

                    row.TryGetValue("ObjectName", out var name);
                    if (string.IsNullOrWhiteSpace(name)) name = id;

                    var obj = new CostObjectEntity(id);
                    bool exists = adapter.FetchEntity(obj);

                    obj.ObjectName = name;

                    if (!exists)
                    {
                        obj.Id = id;
                        obj.IsNew = true;
                        adapter.SaveEntity(obj, true);
                        summary.InsertedCount++;
                    }
                    else
                    {
                        adapter.SaveEntity(obj, true);
                        summary.UpdatedCount++;
                    }
                }
            }
            catch (Exception ex)
            {
                summary.Errors.Add($"Lỗi lưu Đối tượng Chi phí qua LLBLGen: {ex.Message}");
            }
        }

        private static void UpsertDebtTypes(List<Dictionary<string, string>> rows, CategoryUpsertSummary summary, string? databasePath)
        {
            if (!string.IsNullOrEmpty(databasePath) && File.Exists(databasePath))
            {
                try
                {
                    var connStr = $"Provider=Microsoft.ACE.OLEDB.16.0;Data Source={databasePath};Persist Security Info=False;";
                    using var conn = new OleDbConnection(connStr);
                    conn.Open();

                    const string checkSql = "SELECT [Id] FROM [DebtType] WHERE [Id] = ?";
                    const string insertSql = "INSERT INTO [DebtType] ([Id], [TypeName], [Syncronizeflag]) VALUES (?, ?, ?)";
                    const string updateSql = "UPDATE [DebtType] SET [TypeName] = ? WHERE [Id] = ?";

                    foreach (var row in rows)
                    {
                        row.TryGetValue("Id", out var id);
                        if (string.IsNullOrWhiteSpace(id)) continue;

                        row.TryGetValue("TypeName", out var name);
                        if (string.IsNullOrWhiteSpace(name)) name = id;

                        bool exists = false;
                        using (var cmd = new OleDbCommand(checkSql, conn))
                        {
                            cmd.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            exists = cmd.ExecuteScalar() != null;
                        }

                        if (!exists)
                        {
                            using var ins = new OleDbCommand(insertSql, conn);
                            ins.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            ins.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
                            ins.Parameters.Add("?", OleDbType.Boolean).Value = false;
                            ins.ExecuteNonQuery();
                            summary.InsertedCount++;
                        }
                        else
                        {
                            using var upd = new OleDbCommand(updateSql, conn);
                            upd.Parameters.Add("?", OleDbType.VarWChar, 255).Value = name;
                            upd.Parameters.Add("?", OleDbType.VarWChar, 20).Value = id;
                            upd.ExecuteNonQuery();
                            summary.UpdatedCount++;
                        }
                    }
                    return;
                }
                catch (Exception ex)
                {
                    summary.Errors.Add($"OleDb Error: {ex.Message}. Thử lưu qua LLBLGen Adapter...");
                }
            }

            // Fallback qua LLBLGen DataAccessAdapter
            try
            {
                using var adapter = AppDataAccessAdapter.Create();
                foreach (var row in rows)
                {
                    row.TryGetValue("Id", out var id);
                    if (string.IsNullOrWhiteSpace(id)) continue;

                    row.TryGetValue("TypeName", out var name);
                    if (string.IsNullOrWhiteSpace(name)) name = id;

                    var debtType = new DebtTypeEntity(id);
                    bool exists = adapter.FetchEntity(debtType);

                    debtType.TypeName = name;

                    if (!exists)
                    {
                        debtType.Id = id;
                        debtType.Syncronizeflag = false;
                        debtType.IsNew = true;
                        adapter.SaveEntity(debtType, true);
                        summary.InsertedCount++;
                    }
                    else
                    {
                        adapter.SaveEntity(debtType, true);
                        summary.UpdatedCount++;
                    }
                }
            }
            catch (Exception ex)
            {
                summary.Errors.Add($"Lỗi lưu Loại công nợ qua LLBLGen: {ex.Message}");
            }
        }
    }
}
