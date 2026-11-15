using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NewaccNet.Contracts.Plugins
{
    public enum DatabaseDialect
    {
        Access,
        SqlServer,
        PostgreSql
    }

    public interface IDraftPostingService
    {
        Task<DraftPostingResult> PostDraftAsync(VoucherDraft draft, CancellationToken ct = default);
    }

    public sealed record DraftPostingResult(bool Success, int? VoucherId, IReadOnlyList<string> Errors);

    public interface IDraftService
    {
        Task<VoucherDraft?> GetAsync(string draftId, CancellationToken ct = default);
        Task SaveAsync(VoucherDraft draft, CancellationToken ct = default);
    }

    public interface IPluginDbSession
    {
        DatabaseDialect Dialect { get; }

        /// <summary>
        /// Thêm bản ghi mới vào bảng của plugin. Trả về số dòng ảnh hưởng.
        /// </summary>
        Task<int> InsertAsync(string tableName, IReadOnlyDictionary<string, object?> data, CancellationToken ct = default);

        /// <summary>
        /// Cập nhật các bản ghi trong bảng của plugin thỏa mãn điều kiện where.
        /// </summary>
        Task<int> UpdateAsync(string tableName, IReadOnlyDictionary<string, object?> data, string whereClause, IReadOnlyDictionary<string, object?>? whereParams = null, CancellationToken ct = default);

        /// <summary>
        /// Xóa các bản ghi trong bảng của plugin thỏa mãn điều kiện where.
        /// </summary>
        Task<int> DeleteAsync(string tableName, string whereClause, IReadOnlyDictionary<string, object?>? whereParams = null, CancellationToken ct = default);

        /// <summary>
        /// Đếm số bản ghi trong bảng của plugin.
        /// </summary>
        Task<long> CountAsync(string tableName, string? whereClause = null, IReadOnlyDictionary<string, object?>? whereParams = null, CancellationToken ct = default);

        /// <summary>
        /// Truy vấn dữ liệu từ bảng của plugin, trả về danh sách Dictionary từng dòng (key = tên cột, value = giá trị).
        /// </summary>
        Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> QueryRowsAsync(
            string tableName, 
            IReadOnlyList<string>? columns = null, 
            string? whereClause = null, 
            IReadOnlyDictionary<string, object?>? whereParams = null, 
            string? orderBy = null, 
            int? limit = null, 
            CancellationToken ct = default);

        /// <summary>
        /// Truy vấn dữ liệu từ bảng của plugin và tự động ánh xạ vào class DTO / POCO.
        /// </summary>
        Task<IReadOnlyList<T>> QueryAsync<T>(
            string tableName, 
            string? whereClause = null, 
            IReadOnlyDictionary<string, object?>? whereParams = null, 
            string? orderBy = null, 
            int? limit = null, 
            CancellationToken ct = default) where T : new();

        /// <summary>
        /// Thực thi câu lệnh SQL trực tiếp.
        /// CẢNH BÁO: Plugin mới CẤM dùng raw SQL theo Rule R26. Hãy sử dụng các phương thức CRUD generic (InsertAsync, UpdateAsync, DeleteAsync, CountAsync, QueryRowsAsync, QueryAsync&lt;T&gt;).
        /// </summary>
        [Obsolete("Plugin mới CẤM dùng raw SQL theo Rule R26. Chỉ giữ phương thức này để tương thích ngược.", false)]
        Task<int> ExecuteAsync(string sql, IReadOnlyDictionary<string, object?>? parameters = null, CancellationToken ct = default);

        /// <summary>
        /// Truy vấn câu lệnh SQL trực tiếp.
        /// CẢNH BÁO: Plugin mới CẤM dùng raw SQL theo Rule R26. Hãy sử dụng các phương thức CRUD generic (QueryRowsAsync, QueryAsync&lt;T&gt;).
        /// </summary>
        [Obsolete("Plugin mới CẤM dùng raw SQL theo Rule R26. Chỉ giữ phương thức này để tương thích ngược.", false)]
        Task<IReadOnlyList<IReadOnlyDictionary<string, object?>>> QueryAsync(string sql, IReadOnlyDictionary<string, object?>? parameters = null, CancellationToken ct = default);
    }
}
