using System;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.Contracts.Plugins;
using NewaccNet.Core.Data;

namespace NewaccNet.Core.Plugins
{
    /// <summary>
    /// Triển khai IPluginDbSession đa CSDL (Multi-DB) cho Access, SQL Server và PostgreSQL.
    /// Đảm bảo tính đóng gói: Plugin chỉ được thao tác trên bảng riêng bắt đầu bằng Plg_{PluginKey}_.
    /// CẤM truy cập bảng Core hoặc bảng Sys_ qua session này.
    /// </summary>
    public class PluginDbSession : IPluginDbSession
    {
        private readonly string _pluginKey;
        private readonly DatabaseDialect _dialect;
        private readonly Func<DbConnection> _connectionFactory;
        private readonly DbTransaction? _transaction;

        public DatabaseDialect Dialect => _dialect;

        public PluginDbSession(string pluginKey, DatabaseDialect dialect, Func<DbConnection>? connectionFactory = null, DbTransaction? transaction = null)
        {
            if (string.IsNullOrWhiteSpace(pluginKey))
                throw new ArgumentException("PluginKey không được để trống.", nameof(pluginKey));

            _pluginKey = pluginKey.Trim();
            _dialect = dialect;
            _connectionFactory = connectionFactory ?? AppDataAccessAdapter.CreateRawConnection;
            _transaction = transaction;
        }

        #region Security Guard (Bảo vệ an toàn dữ liệu)

        /// <summary>
        /// Kiểm tra tên bảng có hợp lệ với plugin này không.
        /// Bắt buộc phải có tiền tố Plg_{PluginKey}_ (không phân biệt hoa thường).
        /// </summary>
        private void ValidateTableName(string tableName)
        {
            if (string.IsNullOrWhiteSpace(tableName))
                throw new ArgumentException("Tên bảng không được để trống.", nameof(tableName));

            string clean = tableName.Trim().Trim('[', ']', '"');
            string expectedPrefix = $"Plg_{_pluginKey}_";

            if (!clean.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
            {
                throw new UnauthorizedAccessException(
                    $"Plugin '{_pluginKey}' không có quyền truy cập bảng '{clean}'. " +
                    $"Bảng của plugin bắt buộc phải có tiền tố '{expectedPrefix}'.");
            }

            // Chặn ký tự lạ để chống SQL Injection tên bảng
            if (!Regex.IsMatch(clean, @"^[A-Za-z0-9_]+$"))
            {
                throw new ArgumentException($"Tên bảng '{clean}' chứa ký tự không hợp lệ.", nameof(tableName));
            }
        }

        /// <summary>
        /// Kiểm tra chuỗi SQL tùy biến không chứa lệnh đụng vào bảng Core hoặc bảng Sys_.
        /// Loại bỏ comment và khoảng trắng thừa để tránh bypass.
        /// </summary>
        private void ValidateRawSql(string sql)
        {
            if (string.IsNullOrWhiteSpace(sql))
                throw new ArgumentException("Câu lệnh SQL không được để trống.", nameof(sql));

            // Loại bỏ block comment /* ... */ và line comment -- ...
            string cleanSql = Regex.Replace(sql, @"/\*.*?\*/", " ", RegexOptions.Singleline);
            cleanSql = Regex.Replace(cleanSql, @"--.*?(\r\n|\r|\n|$)", " ");

            string expectedPrefix = $"Plg_{_pluginKey}_";
            // Tìm tất cả từ khóa sau FROM, JOIN, INTO, UPDATE, TABLE
            var matches = Regex.Matches(cleanSql, @"\b(FROM|JOIN|INTO|UPDATE|TABLE)\s+([\[""]?[A-Za-z0-9_]+[\]""]?)", RegexOptions.IgnoreCase);
            foreach (Match m in matches)
            {
                string targetTable = m.Groups[2].Value.Trim().Trim('[', ']', '"');
                if (targetTable.StartsWith("Sys_", StringComparison.OrdinalIgnoreCase))
                {
                    throw new UnauthorizedAccessException($"Plugin '{_pluginKey}' CẤM thao tác trực tiếp lên bảng hệ thống '{targetTable}'.");
                }
                if (!targetTable.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    throw new UnauthorizedAccessException($"Plugin '{_pluginKey}' chỉ được thao tác trên bảng bắt đầu bằng '{expectedPrefix}'. Phát hiện bảng lạ: '{targetTable}'.");
                }
            }
        }

        private void ValidateWhereClause(string? whereClause)
        {
            if (string.IsNullOrWhiteSpace(whereClause)) return;
            ValidateRawSql(whereClause);
        }

        private void ValidateOrderBy(string? orderBy)
        {
            if (string.IsNullOrWhiteSpace(orderBy)) return;
            ValidateRawSql(orderBy);
            // Kiểm tra orderBy chỉ chứa tên cột hợp lệ, dấu phẩy, khoảng trắng, ASC, DESC
            if (!Regex.IsMatch(orderBy.Trim(), @"^([\[""]?[A-Za-z0-9_]+[\]""]?(\s+(ASC|DESC))?(\s*,\s*)?)+$", RegexOptions.IgnoreCase))
            {
                throw new ArgumentException($"Mệnh đề ORDER BY '{orderBy}' chứa ký tự không hợp lệ.", nameof(orderBy));
            }
        }

        private string QuoteIdentifier(string identifier)
        {
            if (string.IsNullOrWhiteSpace(identifier))
                throw new ArgumentException("Tên định danh không được để trống.", nameof(identifier));

            string clean = identifier.Trim().Trim('[', ']', '"');
            if (!Regex.IsMatch(clean, @"^[A-Za-z0-9_]+$"))
            {
                throw new ArgumentException($"Tên định danh '{clean}' chứa ký tự không hợp lệ. Chỉ chấp nhận chữ cái, số và dấu gạch dưới.", nameof(identifier));
            }

            return _dialect switch
            {
                DatabaseDialect.PostgreSql => $"\"{clean}\"",
                _ => $"[{clean}]"
            };
        }

        #endregion

        #region Generic CRUD Methods

        public async Task<int> InsertAsync(string tableName, IReadOnlyDictionary<string, object?> data, CancellationToken ct = default)
        {
            ValidateTableName(tableName);
            if (data == null || data.Count == 0)
                throw new ArgumentException("Dữ liệu thêm mới không được rỗng.", nameof(data));

            var colNames = new List<string>();
            var paramNames = new List<string>();
            var parameters = new Dictionary<string, object?>();

            int i = 0;
            foreach (var kvp in data)
            {
                string paramName = $"@p{i++}";
                colNames.Add(QuoteIdentifier(kvp.Key));
                paramNames.Add(paramName);
                parameters.Add(paramName, kvp.Value ?? DBNull.Value);
            }

            string sql = $"INSERT INTO {QuoteIdentifier(tableName)} ({string.Join(", ", colNames)}) VALUES ({string.Join(", ", paramNames)})";
            return await ExecuteInternalAsync(sql, parameters, ct);
        }

        public async Task<int> UpdateAsync(string tableName, IReadOnlyDictionary<string, object?> data, string whereClause, IReadOnlyDictionary<string, object?>? whereParams = null, CancellationToken ct = default)
        {
            ValidateTableName(tableName);
            ValidateWhereClause(whereClause);

            if (data == null || data.Count == 0)
                throw new ArgumentException("Dữ liệu cập nhật không được rỗng.", nameof(data));
            if (string.IsNullOrWhiteSpace(whereClause))
                throw new ArgumentException("Điều kiện WHERE không được để trống khi Update để bảo vệ dữ liệu.", nameof(whereClause));

            var setClauses = new List<string>();
            var parameters = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);

            int i = 0;
            foreach (var kvp in data)
            {
                string paramName = $"@u{i++}";
                setClauses.Add($"{QuoteIdentifier(kvp.Key)} = {paramName}");
                parameters.Add(paramName, kvp.Value ?? DBNull.Value);
            }

            if (whereParams != null)
            {
                foreach (var wp in whereParams)
                {
                    string key = wp.Key.StartsWith("@") ? wp.Key : "@" + wp.Key;
                    if (parameters.ContainsKey(key))
                    {
                        throw new ArgumentException($"Tên tham số điều kiện WHERE '{key}' bị trùng với tham số SET (@u...) của Update.", nameof(whereParams));
                    }
                    parameters.Add(key, wp.Value ?? DBNull.Value);
                }
            }

            string sql = $"UPDATE {QuoteIdentifier(tableName)} SET {string.Join(", ", setClauses)} WHERE {whereClause}";
            return await ExecuteInternalAsync(sql, parameters, ct);
        }

        public async Task<int> DeleteAsync(string tableName, string whereClause, IReadOnlyDictionary<string, object?>? whereParams = null, CancellationToken ct = default)
        {
            ValidateTableName(tableName);
            ValidateWhereClause(whereClause);

            if (string.IsNullOrWhiteSpace(whereClause))
                throw new ArgumentException("Điều kiện WHERE không được để trống khi Delete để bảo vệ dữ liệu.", nameof(whereClause));

            string sql = $"DELETE FROM {QuoteIdentifier(tableName)} WHERE {whereClause}";
            return await ExecuteInternalAsync(sql, whereParams, ct);
        }

        public async Task<long> CountAsync(string tableName, string? whereClause = null, IReadOnlyDictionary<string, object?>? whereParams = null, CancellationToken ct = default)
        {
            ValidateTableName(tableName);
            ValidateWhereClause(whereClause);

            string sql = $"SELECT COUNT(*) FROM {QuoteIdentifier(tableName)}";
            if (!string.IsNullOrWhiteSpace(whereClause))
            {
                sql += $" WHERE {whereClause}";
            }

            object? result = await QueryScalarInternalAsync(sql, whereParams, ct);
            return result != null && result != DBNull.Value ? Convert.ToInt64(result) : 0L;
        }

        public async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> QueryRowsAsync(
            string tableName,
            IReadOnlyList<string>? columns = null,
            string? whereClause = null,
            IReadOnlyDictionary<string, object?>? whereParams = null,
            string? orderBy = null,
            int? limit = null,
            CancellationToken ct = default)
        {
            ValidateTableName(tableName);
            ValidateWhereClause(whereClause);
            ValidateOrderBy(orderBy);

            string cols = columns != null && columns.Count > 0
                ? string.Join(", ", columns.Select(QuoteIdentifier))
                : "*";

            var sb = new StringBuilder();

            // Xử lý LIMIT theo Dialect
            if (limit.HasValue && limit.Value > 0)
            {
                if (_dialect == DatabaseDialect.Access || _dialect == DatabaseDialect.SqlServer)
                {
                    sb.Append($"SELECT TOP {limit.Value} {cols} FROM {QuoteIdentifier(tableName)}");
                }
                else
                {
                    sb.Append($"SELECT {cols} FROM {QuoteIdentifier(tableName)}");
                }
            }
            else
            {
                sb.Append($"SELECT {cols} FROM {QuoteIdentifier(tableName)}");
            }

            if (!string.IsNullOrWhiteSpace(whereClause))
            {
                sb.Append($" WHERE {whereClause}");
            }

            if (!string.IsNullOrWhiteSpace(orderBy))
            {
                sb.Append($" ORDER BY {orderBy}");
            }

            if (limit.HasValue && limit.Value > 0 && _dialect == DatabaseDialect.PostgreSql)
            {
                sb.Append($" LIMIT {limit.Value}");
            }

            return await QueryInternalAsync(sb.ToString(), whereParams, ct);
        }

        public async Task<IReadOnlyList<T>> QueryAsync<T>(
            string tableName,
            string? whereClause = null,
            IReadOnlyDictionary<string, object?>? whereParams = null,
            string? orderBy = null,
            int? limit = null,
            CancellationToken ct = default) where T : new()
        {
            var rows = await QueryRowsAsync(tableName, null, whereClause, whereParams, orderBy, limit, ct);
            var resultList = new List<T>(rows.Count);
            if (rows.Count == 0) return resultList;

            var props = typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                                 .Where(p => p.CanWrite)
                                 .ToDictionary(p => p.Name, p => p, StringComparer.OrdinalIgnoreCase);

            foreach (var row in rows)
            {
                var obj = new T();
                foreach (var kvp in row)
                {
                    if (props.TryGetValue(kvp.Key, out var prop) && kvp.Value != null && kvp.Value != DBNull.Value)
                    {
                        try
                        {
                            object val = kvp.Value;
                            Type targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;

                            if (targetType != val.GetType())
                            {
                                if (targetType.IsEnum)
                                {
                                    val = Enum.Parse(targetType, val.ToString()!);
                                }
                                else if (targetType == typeof(Guid) && val is string strGuid)
                                {
                                    val = Guid.Parse(strGuid);
                                }
                                else
                                {
                                    val = Convert.ChangeType(val, targetType);
                                }
                            }

                            prop.SetValue(obj, val);
                        }
                        catch (Exception ex)
                        {
                            System.Diagnostics.Debug.WriteLine($"[PluginDbSession] Lỗi ánh xạ thuộc tính '{prop.Name}' sang kiểu {prop.PropertyType.Name}: {ex.Message}");
                        }
                    }
                }
                resultList.Add(obj);
            }

            return resultList;
        }

        [Obsolete("Plugin mới CẤM dùng raw SQL theo Rule R26. Hãy sử dụng các phương thức CRUD generic.", false)]
        public Task<int> ExecuteAsync(string sql, IReadOnlyDictionary<string, object?>? parameters = null, CancellationToken ct = default)
        {
            ValidateRawSql(sql);
            return ExecuteInternalAsync(sql, parameters, ct);
        }

        [Obsolete("Plugin mới CẤM dùng raw SQL theo Rule R26. Hãy sử dụng các phương thức CRUD generic.", false)]
        public Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> QueryAsync(string sql, IReadOnlyDictionary<string, object?>? parameters = null, CancellationToken ct = default)
        {
            ValidateRawSql(sql);
            return QueryInternalAsync(sql, parameters, ct);
        }

        #endregion

        #region Low-level Execution Engine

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

        private static async Task<bool> EnsureConnectionOpenAsync(DbConnection conn, CancellationToken ct)
        {
            if (conn.State != ConnectionState.Open)
            {
                await conn.OpenAsync(ct);
                return true; // Người gọi cần đóng
            }
            return false; // Đã mở sẵn ngoài phạm vi này
        }

        private async Task<int> ExecuteInternalAsync(string sql, IReadOnlyDictionary<string, object?>? parameters, CancellationToken ct)
        {
            var conn = GetConnection(out bool ownsConnection);
            bool shouldClose = ownsConnection && await EnsureConnectionOpenAsync(conn, ct);
            try
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                if (_transaction != null) cmd.Transaction = _transaction;
                AddParameters(cmd, parameters);

                return await cmd.ExecuteNonQueryAsync(ct);
            }
            finally
            {
                if (shouldClose) await conn.CloseAsync();
                if (ownsConnection) await conn.DisposeAsync();
            }
        }

        private async Task<object?> QueryScalarInternalAsync(string sql, IReadOnlyDictionary<string, object?>? parameters, CancellationToken ct)
        {
            var conn = GetConnection(out bool ownsConnection);
            bool shouldClose = ownsConnection && await EnsureConnectionOpenAsync(conn, ct);
            try
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                if (_transaction != null) cmd.Transaction = _transaction;
                AddParameters(cmd, parameters);

                return await cmd.ExecuteScalarAsync(ct);
            }
            finally
            {
                if (shouldClose) await conn.CloseAsync();
                if (ownsConnection) await conn.DisposeAsync();
            }
        }

        private async Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> QueryInternalAsync(string sql, IReadOnlyDictionary<string, object?>? parameters, CancellationToken ct)
        {
            var conn = GetConnection(out bool ownsConnection);
            bool shouldClose = ownsConnection && await EnsureConnectionOpenAsync(conn, ct);
            try
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = sql;
                if (_transaction != null) cmd.Transaction = _transaction;
                AddParameters(cmd, parameters);

                using var reader = await cmd.ExecuteReaderAsync(ct);
                var list = new List<IReadOnlyDictionary<string, object?>>();

                while (await reader.ReadAsync(ct))
                {
                    var row = new Dictionary<string, object?>(reader.FieldCount, StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < reader.FieldCount; i++)
                    {
                        string colName = reader.GetName(i);
                        object val = reader.GetValue(i);
                        row[colName] = val == DBNull.Value ? null : val;
                    }
                    list.Add(row);
                }

                return list;
            }
            finally
            {
                if (shouldClose) await conn.CloseAsync();
                if (ownsConnection) await conn.DisposeAsync();
            }
        }

        private void AddParameters(DbCommand cmd, IReadOnlyDictionary<string, object?>? parameters)
        {
            if (parameters == null || parameters.Count == 0) return;

            foreach (var kvp in parameters)
            {
                var p = cmd.CreateParameter();
                p.ParameterName = kvp.Key.StartsWith("@") ? kvp.Key : "@" + kvp.Key;
                p.Value = kvp.Value ?? DBNull.Value;
                // Với Access / OleDb: kiểu DateTime mặc định ánh xạ sang DBTimeStamp gây lỗi "Data type mismatch in criteria expression".
                // Bắt buộc chuyển sang DbType.Date để OleDb ánh xạ sang OleDbType.Date (chứa cả ngày và giờ).
                if (_dialect == DatabaseDialect.Access && kvp.Value is DateTime)
                {
                    p.DbType = DbType.Date;
                }
                cmd.Parameters.Add(p);
            }
        }

        #endregion
    }
}
