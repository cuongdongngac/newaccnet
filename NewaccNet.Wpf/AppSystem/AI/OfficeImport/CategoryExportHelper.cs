using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows;
using DevExpress.Spreadsheet;
using DevExpress.Xpf.Grid;
using Microsoft.Win32;
using NewaccNet.Contracts.MasterData;

namespace NewaccNet.Wpf.AppSystem.AI.OfficeImport
{
    /// <summary>
    /// Tiện ích xuất dữ liệu danh mục từ GridControl ra file Excel chuẩn 2 dòng quy chiếu:
    /// - Dòng 1 (Index 0): Mã kỹ thuật [FieldKey] (amber background, dropdown validation)
    /// - Dòng 2 (Index 1): Nhãn tiếng Việt (blue background, bold)
    /// - Dòng 3+ (Index 2+): Dữ liệu chi tiết từ GridControl
    /// File này vừa dễ đọc khi gửi cho đối tác/chi nhánh, vừa có thể nhập lại vào NewaccNet tức thì.
    /// </summary>
    public static class CategoryExportHelper
    {
        public static bool ExportToStandardExcel(GridControl grid, IEntityImportSchema schema, string defaultBaseName, Window? owner = null)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (schema == null) throw new ArgumentNullException(nameof(schema));

            var dialog = new SaveFileDialog
            {
                Title = $"Xuất {schema.DisplayName} ra tệp Excel chuẩn",
                Filter = "Excel Workbook (*.xlsx)|*.xlsx",
                FileName = $"{defaultBaseName}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx"
            };

            if (dialog.ShowDialog(owner) != true) return false;

            try
            {
                var control = new DevExpress.Xpf.Spreadsheet.SpreadsheetControl();
                var sheet = control.Document.Worksheets[0];
                sheet.Name = SanitizeWorksheetName(schema.DisplayName, "DanhMuc");

                var fields = schema.Fields;

                // 1. Ghi 2 dòng quy chiếu chuẩn
                for (int c = 0; c < fields.Count; c++)
                {
                    var f = fields[c];

                    // Dòng 0: Mã kỹ thuật
                    var cell0 = sheet.Cells[0, c];
                    cell0.Value = f.TechnicalTag;
                    cell0.FillColor = Color.FromArgb(254, 243, 199); // amber-100
                    cell0.Font.Color = Color.FromArgb(146, 64, 14);   // amber-800
                    cell0.Font.Bold = true;
                    cell0.Font.Size = 9;

                    // Dòng 1: Nhãn tiếng Việt
                    var cell1 = sheet.Cells[1, c];
                    cell1.Value = f.DisplayLabel;
                    cell1.FillColor = Color.FromArgb(219, 234, 254); // blue-100
                    cell1.Font.Color = Color.FromArgb(30, 58, 138);   // blue-900
                    cell1.Font.Bold = true;
                    cell1.Font.Size = 10;
                }

                // Gán Dropdown Data Validation cho Dòng 0
                try
                {
                    var options = new List<string> { CategoryHeaderSuggester.SkipTag };
                    options.AddRange(fields.Select(f => f.TechnicalTag));
                    string listFormula = "\"" + string.Join(",", options) + "\"";
                    var targetRange = sheet.Range.FromLTRB(0, 0, fields.Count - 1, 0);
                    sheet.DataValidations.Add(targetRange, DataValidationType.List, listFormula);
                }
                catch { }

                // 2. Ghi dữ liệu từ GridControl (từ Dòng 3, tức Row index 2)
                int visibleRowCount = grid.VisibleRowCount;
                var view = grid.View as TableView;

                for (int r = 0; r < visibleRowCount; r++)
                {
                    int rowHandle = grid.GetRowHandleByVisibleIndex(r);
                    if (grid.IsGroupRowHandle(rowHandle)) continue;

                    int targetRowIndex = 2 + r;

                    for (int c = 0; c < fields.Count; c++)
                    {
                        var f = fields[c];
                        object? val = grid.GetCellValue(rowHandle, f.FieldKey);

                        // Nếu không lấy được qua FieldKey chính, thử lấy qua các alias hoặc tên cột trong grid
                        if (val == null)
                        {
                            var col = grid.Columns.FirstOrDefault(x => string.Equals(x.FieldName, f.FieldKey, StringComparison.OrdinalIgnoreCase) ||
                                                                       f.Aliases.Any(a => string.Equals(a, x.FieldName, StringComparison.OrdinalIgnoreCase)));
                            if (col != null)
                            {
                                val = grid.GetCellValue(rowHandle, col.FieldName);
                            }
                        }

                        var cell = sheet.Cells[targetRowIndex, c];
                        if (val != null)
                        {
                            if (val is bool b)
                            {
                                cell.Value = b;
                            }
                            else if (val is decimal dec)
                            {
                                cell.Value = (double)dec;
                                cell.NumberFormat = "#,##0";
                            }
                            else if (val is double dbl)
                            {
                                cell.Value = dbl;
                                cell.NumberFormat = "#,##0";
                            }
                            else if (val is int i)
                            {
                                cell.Value = i;
                            }
                            else if (val is DateTime dt)
                            {
                                cell.Value = dt;
                                cell.NumberFormat = "dd/MM/yyyy";
                            }
                            else
                            {
                                cell.Value = val.ToString() ?? "";
                            }
                        }
                        else
                        {
                            cell.Value = "";
                        }
                    }
                }

                // 3. Tự động căn chỉnh độ rộng cột và kẻ viền nhẹ
                var dataRange = sheet.Range.FromLTRB(0, 0, fields.Count - 1, Math.Max(2, 2 + visibleRowCount - 1));
                dataRange.AutoFitColumns();

                control.Document.SaveDocument(dialog.FileName, DevExpress.Spreadsheet.DocumentFormat.Xlsx);

                var choice = MessageBox.Show(
                    $"Xuất Excel thành công!\n\nĐường dẫn: {dialog.FileName}\nTổng số bản ghi: {visibleRowCount}\n\nBạn có muốn mở tệp vừa xuất không?",
                    "Xuất Excel hoàn tất",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Information);

                if (choice == MessageBoxResult.Yes)
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = dialog.FileName,
                        UseShellExecute = true
                    });
                }

                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi xuất tệp Excel: {ex.Message}", "Lỗi xuất Excel", MessageBoxButton.OK, MessageBoxImage.Error);
                return false;
            }
        }

        /// <summary>
        /// Chuẩn hóa tên sheet hợp lệ theo quy chuẩn Excel:
        /// - Không chứa ký tự cấm: \ / ? * : [ ]
        /// - Độ dài tối đa 31 ký tự
        /// - Không bắt đầu hoặc kết thúc bằng dấu nháy đơn
        /// </summary>
        public static string SanitizeWorksheetName(string? rawName, string fallback = "Sheet1")
        {
            if (string.IsNullOrWhiteSpace(rawName)) return fallback;

            char[] invalidChars = { '\\', '/', '?', '*', ':', '[', ']' };
            string clean = rawName;
            foreach (var c in invalidChars)
            {
                clean = clean.Replace(c, '-');
            }

            clean = clean.Trim().Trim('\'');
            if (clean.Length > 31)
            {
                clean = clean.Substring(0, 31).Trim().Trim('\'');
            }

            return string.IsNullOrWhiteSpace(clean) ? fallback : clean;
        }
    }
}
