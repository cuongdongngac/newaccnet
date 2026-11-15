using System;
using System.Collections.Generic;
using System.Linq;
using DataAccess.EntityClasses;

namespace NewaccNet.Core.Posting
{
    public class OpeningBalanceValidationResult
    {
        public bool IsValid { get; set; } = true;
        public bool IsBalanced { get; set; } = true;
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public decimal Difference => TotalDebit - TotalCredit;
        public List<string> Errors { get; set; } = new();
        public List<string> Warnings { get; set; } = new();

        public string GetSummaryMessage()
        {
            if (!IsValid)
            {
                return "Dữ liệu số dư đầu kỳ không hợp lệ:\n" + string.Join("\n", Errors.Select(e => "• " + e));
            }

            if (!IsBalanced)
            {
                return $"⚠️ Đã lưu số dư đầu kỳ thành công, nhưng Bảng cân đối hiện chưa khớp:\n" +
                       $"- Tổng Nợ: {TotalDebit:N0} đ\n" +
                       $"- Tổng Có: {TotalCredit:N0} đ\n" +
                       $"- Chênh lệch (Nợ - Có): {Difference:N0} đ\n\n" +
                       "Bạn nhớ kiểm tra và cân đối lại trước khi chốt kỳ kế toán.";
            }

            return $"✅ Đã lưu số dư đầu kỳ thành công (Bảng cân đối đã khớp Nợ - Có: {TotalDebit:N0} đ)!";
        }
    }

    public static class OpeningBalancePostingService
    {
        public static OpeningBalanceValidationResult ValidateOpeningBalances(IReadOnlyList<JournalEntryEntity>? entries)
        {
            var result = new OpeningBalanceValidationResult();

            if (entries == null || entries.Count == 0)
            {
                result.IsValid = false;
                result.Errors.Add("Không có dòng số dư nào được chọn để lưu.");
                return result;
            }

            decimal totalDebit = 0m;
            decimal totalCredit = 0m;
            int rowIndex = 0;

            foreach (var entry in entries)
            {
                rowIndex++;

                if (string.IsNullOrWhiteSpace(entry.AccountId))
                {
                    result.IsValid = false;
                    result.Errors.Add($"Dòng {rowIndex}: Tài khoản kế toán không được để trống.");
                    continue;
                }

                decimal amount = entry.Amount ?? 0m;
                short dbcr = entry.Dbcr ?? 0;

                if (dbcr == 1)
                {
                    totalDebit += amount;
                }
                else if (dbcr == -1)
                {
                    totalCredit += amount;
                }
                else
                {
                    result.IsValid = false;
                    result.Errors.Add($"Dòng {rowIndex} (TK {entry.AccountId}): Chưa chọn tính chất Nợ / Có.");
                }
            }

            result.TotalDebit = Math.Round(totalDebit, 2);
            result.TotalCredit = Math.Round(totalCredit, 2);

            if (Math.Round(totalDebit - totalCredit, 0) != 0m)
            {
                result.IsBalanced = false;
                result.Warnings.Add($"Bảng cân đối đầu kỳ chưa khớp Nợ - Có (Tổng Nợ: {result.TotalDebit:N0} đ, Tổng Có: {result.TotalCredit:N0} đ, Chênh lệch: {result.Difference:N0} đ).");
            }

            return result;
        }
    }
}
