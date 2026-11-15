using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using DevExpress.Spreadsheet;
using NewaccNet.Contracts.MasterData;

namespace NewaccNet.Wpf.AppSystem.AI.OfficeImport
{
    public static class CategoryHeaderSuggester
    {
        public const string SkipTag = "[Bỏ qua]";

        /// <summary>
        /// Tạo một sheet mẫu chuẩn gồm 2 dòng: Dòng 0 kỹ thuật [FieldKey], Dòng 1 nhãn tiếng Việt.
        /// Dữ liệu người dùng sẽ nhập từ Dòng thứ 3 (Row Index 2).
        /// </summary>
        public static void GenerateTemplate(Worksheet sheet, IEntityImportSchema schema)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (schema == null) throw new ArgumentNullException(nameof(schema));

            var fields = schema.Fields;
            if (fields.Count == 0) return;

            var used = sheet.GetUsedRange();
            if (used != null) sheet.Clear(used);

            for (int col = 0; col < fields.Count; col++)
            {
                var f = fields[col];

                // Dòng 0 (Excel Row 1): Technical tag
                var cell0 = sheet.Cells[0, col];
                cell0.Value = f.TechnicalTag;
                FormatTechnicalTagCell(cell0, true);

                // Dòng 1 (Excel Row 2): Display label
                var cell1 = sheet.Cells[1, col];
                cell1.Value = f.DisplayLabel;
                FormatDisplayHeaderCell(cell1);
            }

            // Gán Data Validation (Dropdown) cho dòng 0
            AttachDropdownValidation(sheet, schema, 0, fields.Count - 1);

            // Tự động căn chỉnh độ rộng cột
            var usedRange = sheet.Range.FromLTRB(0, 0, fields.Count - 1, 1);
            usedRange.AutoFitColumns();
        }

        /// <summary>
        /// Luôn luôn chèn 2 dòng quy chiếu lên trên cùng (Dòng 0 kỹ thuật [FieldKey], Dòng 1 nhãn tiếng Việt).
        /// Đẩy toàn bộ dữ liệu hiện có (kể cả copy từ Word sang) xuống bắt đầu từ Dòng thứ 3 (Row index 2).
        /// </summary>
        public static int InsertStandardRows(Worksheet sheet, IEntityImportSchema schema)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (schema == null) throw new ArgumentNullException(nameof(schema));

            var fields = schema.Fields;
            if (fields.Count == 0) return 0;

            int maxCol = sheet.Columns.LastUsedIndex;
            int maxRow = sheet.Rows.LastUsedIndex;

            // Nếu sheet rỗng hoàn toàn -> Sinh mẫu 2 dòng
            if (maxCol < 0 || maxRow < 0)
            {
                GenerateTemplate(sheet, schema);
                return fields.Count;
            }

            // Guard lũy đẳng: Nếu dòng 0 đã có ít nhất một thẻ kỹ thuật [FieldKey] thì chuyển hướng sang AutoSuggestHeaders
            int checkCols = Math.Min(maxCol, 50);
            for (int c = 0; c <= checkCols; c++)
            {
                var txt = sheet.Cells[0, c]?.DisplayText?.Trim() ?? "";
                if (txt.StartsWith("[") && txt.EndsWith("]"))
                {
                    return AutoSuggestHeaders(sheet, schema);
                }
            }

            // Chèn 2 dòng mới lên trên cùng (đẩy toàn bộ dòng cũ xuống dưới bắt đầu từ dòng index 2 / dòng 3 Excel)
            sheet.Rows.Insert(0);
            sheet.Rows.Insert(0);

            int targetCols = Math.Min(Math.Max(fields.Count, sheet.Columns.LastUsedIndex + 1), 50);
            for (int col = 0; col < targetCols; col++)
            {
                var cell0 = sheet.Cells[0, col];
                var cell1 = sheet.Cells[1, col];

                if (col < fields.Count)
                {
                    var f = fields[col];
                    cell0.Value = f.TechnicalTag;
                    FormatTechnicalTagCell(cell0, true);

                    cell1.Value = f.DisplayLabel;
                    FormatDisplayHeaderCell(cell1);
                }
                else
                {
                    cell0.Value = SkipTag;
                    FormatTechnicalTagCell(cell0, false);
                    cell1.Value = $"Cột {col + 1}";
                    FormatDisplayHeaderCell(cell1);
                }
            }

            AttachDropdownValidation(sheet, schema, 0, targetCols - 1);
            sheet.Range.FromLTRB(0, 0, targetCols - 1, 1).AutoFitColumns();
            return fields.Count;
        }

        /// <summary>
        /// Chuẩn hóa sheet hiện tại theo 2 dòng quy chiếu:
        /// - Dòng 0 (Excel Row 1): Dòng kỹ thuật [FieldKey] có Dropdown Validation chọn trường
        /// - Dòng 1 (Excel Row 2): Dòng nhãn tiếng Việt hiển thị
        /// - Dòng 2 trở đi (Excel Row 3+): Dữ liệu thực tế được đọc để đẩy vào CSDL
        /// Nếu chưa có 2 dòng quy chiếu hoặc sheet trắng, tự động chèn 2 dòng chuẩn.
        /// </summary>
        /// <returns>Số cột đã nhận diện được</returns>
        public static int AutoSuggestHeaders(Worksheet sheet, IEntityImportSchema schema)
        {
            if (sheet == null) throw new ArgumentNullException(nameof(sheet));
            if (schema == null) throw new ArgumentNullException(nameof(schema));

            int maxCol = sheet.Columns.LastUsedIndex;
            int maxRow = sheet.Rows.LastUsedIndex;

            // 1. Nếu sheet hoàn toàn rỗng: Tự sinh mẫu chuẩn 2 dòng
            if (maxCol < 0 || maxRow < 0)
            {
                GenerateTemplate(sheet, schema);
                return schema.Fields.Count;
            }

            maxCol = Math.Min(maxCol, 50);

            // 2. Kiểm tra xem dòng 0 đã là dòng kỹ thuật [Tag] chưa
            bool row0IsTechnical = false;
            for (int c = 0; c <= maxCol; c++)
            {
                var txt = sheet.Cells[0, c]?.DisplayText?.Trim() ?? "";
                if (txt.StartsWith("[") && txt.EndsWith("]"))
                {
                    row0IsTechnical = true;
                    break;
                }
            }

            if (row0IsTechnical)
            {
                // Dòng 0 đã là kỹ thuật. Đồng bộ Dòng 1 nhãn tiếng Việt chuẩn
                int count = 0;
                for (int c = 0; c <= maxCol; c++)
                {
                    var currentTag = sheet.Cells[0, c]?.DisplayText?.Trim() ?? "";
                    if (currentTag.StartsWith("[") && currentTag.EndsWith("]") && currentTag != SkipTag)
                    {
                        var f = schema.MatchField(currentTag);
                        if (f != null)
                        {
                            var cell1 = sheet.Cells[1, c];
                            if (string.IsNullOrWhiteSpace(cell1?.DisplayText))
                            {
                                cell1.Value = f.DisplayLabel;
                                FormatDisplayHeaderCell(cell1);
                            }
                            count++;
                        }
                    }
                }
                AttachDropdownValidation(sheet, schema, 0, maxCol);
                return count;
            }

            // 3. Nếu chưa có dòng kỹ thuật, kiểm tra xem dòng 0 có phải là dòng tiêu đề nhãn (Display Labels) không
            var matchedFields = new Dictionary<int, ImportFieldDefinition>();
            for (int c = 0; c <= maxCol; c++)
            {
                var txt = sheet.Cells[0, c]?.DisplayText?.Trim() ?? "";
                if (!string.IsNullOrEmpty(txt))
                {
                    var f = schema.MatchField(txt);
                    if (f != null && !matchedFields.Values.Any(m => m.FieldKey == f.FieldKey))
                    {
                        matchedFields[c] = f;
                    }
                }
            }

            if (matchedFields.Count > 0)
            {
                // Dòng 0 chính là dòng tiêu đề của người dùng!
                // Chỉ cần chèn 1 dòng kỹ thuật lên trên cùng:
                // - Dòng 0 mới: [TechnicalTag] tương ứng khớp đúng từng cột bên dưới
                // - Dòng 1 mới: Nhãn tiếng Việt (chuẩn hóa từ dòng tiêu đề cũ)
                // - Dữ liệu thực tế: Bắt đầu từ Dòng thứ 3 (Row index 2)
                sheet.Rows.Insert(0);
                int targetCols = Math.Max(maxCol + 1, sheet.Columns.LastUsedIndex + 1);

                for (int c = 0; c < targetCols; c++)
                {
                    var cell0 = sheet.Cells[0, c];
                    var cell1 = sheet.Cells[1, c];

                    if (matchedFields.TryGetValue(c, out var f))
                    {
                        cell0.Value = f.TechnicalTag;
                        FormatTechnicalTagCell(cell0, true);

                        cell1.Value = f.DisplayLabel;
                        FormatDisplayHeaderCell(cell1);
                    }
                    else
                    {
                        cell0.Value = SkipTag;
                        FormatTechnicalTagCell(cell0, false);
                        FormatDisplayHeaderCell(cell1);
                    }
                }

                AttachDropdownValidation(sheet, schema, 0, targetCols - 1);
                sheet.Range.FromLTRB(0, 0, targetCols - 1, 1).AutoFitColumns();
                return matchedFields.Count;
            }

            // 4. Nếu hoàn toàn không nhận diện được tiêu đề: Chèn 2 dòng chuẩn lên trên cùng
            return InsertStandardRows(sheet, schema);
        }

        private static void FormatTechnicalTagCell(Cell cell, bool isMatched)
        {
            if (isMatched)
            {
                cell.FillColor = Color.FromArgb(254, 243, 199); // amber-100
                cell.Font.Color = Color.FromArgb(146, 64, 14);   // amber-800
                cell.Font.Bold = true;
                cell.Font.Size = 9;
            }
            else
            {
                cell.FillColor = Color.FromArgb(241, 245, 249); // slate-100
                cell.Font.Color = Color.FromArgb(148, 163, 184); // slate-400
                cell.Font.Size = 9;
            }
        }

        private static void FormatDisplayHeaderCell(Cell cell)
        {
            cell.FillColor = Color.FromArgb(219, 234, 254); // blue-100
            cell.Font.Color = Color.FromArgb(30, 58, 138);   // blue-900
            cell.Font.Bold = true;
            cell.Font.Size = 10;
        }

        private static void AttachDropdownValidation(Worksheet sheet, IEntityImportSchema schema, int startCol, int endCol)
        {
            try
            {
                var options = new List<string> { SkipTag };
                options.AddRange(schema.Fields.Select(f => f.TechnicalTag));

                // DevExpress Spreadsheet DataValidation list formula: "\"Item1,Item2,Item3\""
                string listFormula = "\"" + string.Join(",", options) + "\"";

                var targetRange = sheet.Range.FromLTRB(startCol, 0, endCol, 0);
                sheet.DataValidations.Add(targetRange, DataValidationType.List, listFormula);
            }
            catch
            {
                // Bỏ qua nếu phiên bản control không hỗ trợ cú pháp listFormula cục bộ
            }
        }
    }
}
