using System;
using System.Collections.Generic;
using System.Linq;
using DevExpress.Spreadsheet;
using NewaccNet.Contracts.MasterData;

namespace NewaccNet.Wpf.AppSystem.AI.OfficeImport
{
    public sealed class CategoryReadResult
    {
        public bool Success => Errors.Count == 0 && Rows.Count > 0;
        public IEntityImportSchema Schema { get; }
        public List<Dictionary<string, string>> Rows { get; } = new();
        public List<string> Warnings { get; } = new();
        public List<string> Errors { get; } = new();
        public Dictionary<int, string> ColumnMappings { get; } = new();

        public CategoryReadResult(IEntityImportSchema schema)
        {
            Schema = schema ?? throw new ArgumentNullException(nameof(schema));
        }
    }

    public static class CategorySheetReader
    {
        /// <summary>
        /// Đọc và thẩm định dữ liệu từ Worksheet theo IEntityImportSchema
        /// </summary>
        public static CategoryReadResult Read(Worksheet sheet, IEntityImportSchema schema)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (schema == null) throw new ArgumentNullException(nameof(schema));

            var result = new CategoryReadResult(schema);

            int maxRow = sheet.Rows.LastUsedIndex;
            int maxCol = Math.Min(sheet.Columns.LastUsedIndex, 50);

            if (maxRow < 0 || maxCol < 0)
            {
                result.Errors.Add("Bảng tính hiện tại không có dữ liệu.");
                return result;
            }

            // 1. Xác định dòng kỹ thuật (Technical Header Row)
            int technicalRow = -1;
            int dataStartRow = -1;

            // Kiểm tra dòng 0
            for (int c = 0; c <= maxCol; c++)
            {
                var txt = sheet.Cells[0, c]?.DisplayText?.Trim() ?? "";
                if (txt.StartsWith("[") && txt.EndsWith("]"))
                {
                    technicalRow = 0;
                    break;
                }
            }

            // Nếu dòng 0 chưa có, kiểm tra dòng 1
            if (technicalRow == -1 && maxRow >= 1)
            {
                for (int c = 0; c <= maxCol; c++)
                {
                    var txt = sheet.Cells[1, c]?.DisplayText?.Trim() ?? "";
                    if (txt.StartsWith("[") && txt.EndsWith("]"))
                    {
                        technicalRow = 1;
                        break;
                    }
                }
            }

            // 2. Lập bản đồ cột (Column Mapping)
            var colToField = new Dictionary<int, ImportFieldDefinition>();

            if (technicalRow != -1)
            {
                for (int c = 0; c <= maxCol; c++)
                {
                    var rawTag = sheet.Cells[technicalRow, c]?.DisplayText?.Trim() ?? "";
                    if (string.IsNullOrWhiteSpace(rawTag) || rawTag == CategoryHeaderSuggester.SkipTag) continue;

                    var matched = schema.MatchField(rawTag);
                    if (matched != null)
                    {
                        colToField[c] = matched;
                        result.ColumnMappings[c] = matched.FieldKey;
                    }
                }

                // Quy chuẩn: Dòng 0 (Excel Row 1) là Kỹ thuật, Dòng 1 (Excel Row 2) là Nhãn tiếng Việt
                // Dữ liệu bắt đầu quy chiếu chính xác từ Dòng thứ 3 (Row index 2)
                dataStartRow = (technicalRow == 0) ? 2 : technicalRow + 1;
            }
            else
            {
                // Fallback: nếu chưa có dòng kỹ thuật, thử match trực tiếp dòng 0 như tiêu đề thông thường
                for (int c = 0; c <= maxCol; c++)
                {
                    var header = sheet.Cells[0, c]?.DisplayText?.Trim() ?? "";
                    var matched = schema.MatchField(header);
                    if (matched != null)
                    {
                        colToField[c] = matched;
                        result.ColumnMappings[c] = matched.FieldKey;
                    }
                }
                dataStartRow = 1;
            }

            // 3. Kiểm tra các trường bắt buộc & Khóa chính
            var pkField = schema.Fields.FirstOrDefault(f => f.IsPrimaryKey);
            if (pkField != null && !colToField.Values.Any(f => f.FieldKey == pkField.FieldKey))
            {
                result.Errors.Add($"Chưa ánh xạ cột khóa chính bắt buộc: {pkField.DisplayLabel} ({pkField.TechnicalTag}). Vui lòng gán cột này ở Dòng 0 trước khi nạp.");
                return result;
            }

            foreach (var req in schema.Fields.Where(f => f.IsRequired))
            {
                if (!colToField.Values.Any(f => f.FieldKey == req.FieldKey))
                {
                    result.Warnings.Add($"Cột bắt buộc '{req.DisplayLabel}' chưa được ánh xạ.");
                }
            }

            if (colToField.Count == 0)
            {
                result.Errors.Add("Không nhận diện được bất kỳ cột trường dữ liệu nào. Vui lòng bấm 'Gợi ý dòng kỹ thuật' để thiết lập.");
                return result;
            }

            // 4. Đọc từng dòng dữ liệu
            var seenPkValues = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int r = dataStartRow; r <= maxRow; r++)
            {
                var rowData = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                bool hasAnyValue = false;

                foreach (var kvp in colToField)
                {
                    int col = kvp.Key;
                    var field = kvp.Value;
                    string val = sheet.Cells[r, col]?.DisplayText?.Trim() ?? "";

                    if (!string.IsNullOrEmpty(val))
                    {
                        hasAnyValue = true;
                    }

                    // Kiểm tra và xử lý nếu vượt quá MaxLength
                    if (field.MaxLength.HasValue && val.Length > field.MaxLength.Value)
                    {
                        if (field.IsPrimaryKey)
                        {
                            result.Errors.Add($"Dòng Excel #{r + 1}: Mã {field.DisplayLabel} '{val}' vượt quá độ dài tối đa ({field.MaxLength.Value} ký tự).");
                            hasAnyValue = false;
                            break;
                        }
                        result.Warnings.Add($"Dòng Excel #{r + 1}, cột '{field.DisplayLabel}': Giá trị bị cắt ngắn còn {field.MaxLength.Value} ký tự.");
                        val = val.Substring(0, field.MaxLength.Value);
                    }

                    rowData[field.FieldKey] = val;
                }

                if (!hasAnyValue) continue;

                // Bỏ qua dòng tổng kết
                var firstVal = rowData.Values.FirstOrDefault() ?? "";
                if (firstVal.StartsWith("Tổng", StringComparison.OrdinalIgnoreCase) ||
                    firstVal.StartsWith("Cộng", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Kiểm tra khóa chính của dòng
                if (pkField != null)
                {
                    rowData.TryGetValue(pkField.FieldKey, out var pkVal);
                    if (string.IsNullOrWhiteSpace(pkVal))
                    {
                        result.Warnings.Add($"Dòng Excel #{r + 1}: Bỏ qua vì thiếu {pkField.DisplayLabel}.");
                        continue;
                    }

                    // Bỏ qua nếu dòng dữ liệu thực chất là dòng tiêu đề cũ sót lại (VD: giá trị là "[Id]", "Mã đối tác", "Mã đối tượng",...)
                    var normPk = pkVal.Trim().Trim('[', ']', ' ').ToLowerInvariant().Replace("(*)", "");
                    if (schema.Fields.Any(f =>
                        string.Equals(normPk, f.FieldKey, StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(normPk, f.DisplayLabel.Trim().ToLowerInvariant().Replace("(*)", ""), StringComparison.OrdinalIgnoreCase) ||
                        f.Aliases.Any(a => string.Equals(normPk, a.Trim().ToLowerInvariant(), StringComparison.OrdinalIgnoreCase))))
                    {
                        continue;
                    }

                    if (seenPkValues.Contains(pkVal))
                    {
                        result.Warnings.Add($"Dòng Excel #{r + 1}: Bỏ qua vì trùng lặp mã {pkField.DisplayLabel} '{pkVal}' trong tệp.");
                        continue;
                    }

                    seenPkValues.Add(pkVal);
                }

                result.Rows.Add(rowData);
            }

            if (result.Rows.Count == 0)
            {
                result.Errors.Add("Không tìm thấy dòng dữ liệu hợp lệ nào trên bảng tính để nạp.");
            }

            return result;
        }
    }
}
