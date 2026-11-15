using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data.OleDb;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using DataAccess.EntityClasses;
using DevExpress.Spreadsheet;
using DevExpress.XtraRichEdit;
using NewaccNet.AI.Configuration;
using NewaccNet.AI.Contracts;
using NewaccNet.AI.Gateway;
using NewaccNet.AI.Services;
using NewaccNet.Contracts;
using NewaccNet.Contracts.MasterData;
using NewaccNet.Wpf.AppSystem.AI.OfficeImport;
using NewaccNet.Core.Posting;
using NewaccNet.Core.Staging;
using NewaccNet.Office;
using NewaccNet.TaxInvoice;
using NewaccNet.Wpf.AppSystem;
using NewaccNet.Wpf.AppSystem.TaxInvoice;
using NewaccNet.Wpf.AppSystem.Voucher;
using NewaccNet.Wpf.Views.Base;

namespace NewaccNet.Wpf.AppSystem.AI
{
    public enum OfficeDocumentType
    {
        Spreadsheet,
        Word
    }

    public class OfficeChatMessageItem
    {
        public bool IsUser { get; set; }
        public string SenderName => IsUser ? "Bạn" : "AI Copilot";
        public string Message { get; set; } = string.Empty;
        public string TimeText { get; set; } = DateTime.Now.ToString("HH:mm");
        public string? BadgeText { get; set; }

        public Visibility BadgeVisibility => string.IsNullOrWhiteSpace(BadgeText) ? Visibility.Collapsed : Visibility.Visible;

        public Brush BackgroundBrush => IsUser 
            ? new SolidColorBrush(Color.FromRgb(224, 242, 254)) // Light Blue
            : new SolidColorBrush(Color.FromRgb(248, 250, 252)); // Light Slate

        public Brush BadgeColor => BadgeText?.Contains("Excel") == true 
            ? new SolidColorBrush(Color.FromRgb(22, 163, 74)) // Green
            : new SolidColorBrush(Color.FromRgb(37, 99, 235)); // Blue

        public HorizontalAlignment Alignment => IsUser ? HorizontalAlignment.Right : HorizontalAlignment.Left;
    }

    public partial class OfficeStudioWindow : BaseWindow
    {
        private string? _attachedFilePath = null;
        private string? _attachedFileDataUri = null;
        private string? _databasePath = null;
        private TaxInvoiceDbService? _dbService = null;

        public ObservableCollection<OfficeChatMessageItem> ChatMessages { get; } = new();

        public OfficeStudioWindow()
        {
            InitializeComponent();
            officeTabControl.SelectedIndex = 0;
            lstChatMessages.ItemsSource = ChatMessages;

            // Welcome message
            ChatMessages.Add(new OfficeChatMessageItem
            {
                IsUser = false,
                Message = "Xin chào! Em là trợ lý AI tích hợp trong Office Studio. Anh/chị có thể yêu cầu em lập bảng tính Excel (có cột, số liệu, tính tổng) hoặc soạn thảo văn bản Word (thuyết minh BCTC, biên bản đối chiếu, tờ trình). Tùy câu hỏi, em sẽ tự động tạo bảng Excel hoặc tài liệu Word ở khung bên phải."
            });

            lblOfficeStatus.Text = "Sẵn sàng làm việc với Excel và Word tích hợp AI.";
        }

        public OfficeStudioWindow(MemoryStream stream, OfficeDocumentType docType, string title = "", string? databasePath = null) : this()
        {
            _databasePath = databasePath;
            if (!string.IsNullOrEmpty(_databasePath) && File.Exists(_databasePath))
            {
                _dbService = new TaxInvoiceDbService(_databasePath);
            }

            if (!string.IsNullOrWhiteSpace(title))
            {
                this.Title = $"Office Studio & AI - {title}";
            }

            if (docType == OfficeDocumentType.Spreadsheet)
            {
                officeTabControl.SelectedIndex = 0;
                LoadSpreadsheetStream(stream);
            }
            else
            {
                officeTabControl.SelectedIndex = 1;
                LoadWordStream(stream);
            }
        }

        public void LoadSpreadsheetStream(MemoryStream stream)
        {
            try
            {
                stream.Seek(0, SeekOrigin.Begin);
                spreadsheetControl.LoadDocument(stream, DevExpress.Spreadsheet.DocumentFormat.Xlsx);
                lblOfficeStatus.Text = "✅ Đã nạp bảng tính Excel OpenXML từ bộ nhớ RAM (Zero-Disk I/O).";
            }
            catch (Exception ex)
            {
                lblOfficeStatus.Text = "❌ Lỗi nạp bảng tính: " + ex.Message;
                MessageBox.Show("Lỗi nạp bảng tính: " + ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public void LoadWordStream(MemoryStream stream)
        {
            try
            {
                stream.Seek(0, SeekOrigin.Begin);
                richEditControl.LoadDocument(stream, DevExpress.XtraRichEdit.DocumentFormat.OpenXml);
                lblOfficeStatus.Text = "✅ Đã nạp văn bản Word OpenXML từ bộ nhớ RAM (Zero-Disk I/O).";
            }
            catch (Exception ex)
            {
                lblOfficeStatus.Text = "❌ Lỗi nạp văn bản: " + ex.Message;
                MessageBox.Show("Lỗi nạp văn bản: " + ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public static OfficeStudioWindow OpenExcel(MemoryStream stream, string title = "Bảng tính Excel")
        {
            var win = new OfficeStudioWindow(stream, OfficeDocumentType.Spreadsheet, title);
            win.Show();
            return win;
        }

        public static OfficeStudioWindow OpenWord(MemoryStream stream, string title = "Văn bản Word")
        {
            var win = new OfficeStudioWindow(stream, OfficeDocumentType.Word, title);
            win.Show();
            return win;
        }

        // ==============================================================
        // DRAFT WORKSPACE (STAGING & OFFICE STUDIO WORKFLOW)
        // ==============================================================
        private VoucherDraft? _currentDraft = null;

        public VoucherDraft? CurrentDraft => _currentDraft;

        public void LoadDraft(VoucherDraft draft)
        {
            if (draft == null) return;
            _currentDraft = draft;

            var renderer = new DraftWorkbookRenderer();
            var stream = renderer.RenderToStream(draft);

            officeTabControl.SelectedIndex = 0;
            LoadSpreadsheetStream(stream);

            pnlDraftActions.Visibility = Visibility.Visible;
            this.Title = $"Office Studio - Nháp HĐ {draft.Invoice.Series}-{draft.Invoice.Number} ({draft.Counterparty.Raw.Name})";
            lblOfficeStatus.Text = $"📄 Đang mở chứng từ nháp HĐ #{draft.Invoice.Number} - Trạng thái: {draft.Status} - Lưu tại: {DraftStoreFactory.ConfiguredMode}";

            ChatMessages.Add(new OfficeChatMessageItem
            {
                IsUser = false,
                Message = $"Đã nạp chứng từ nháp hóa đơn #{draft.Invoice.Number} từ Lớp đệm (Staging).\n" +
                          $"• Đối tác: {draft.Counterparty.Raw.Name} (MST: {draft.Counterparty.Raw.TaxCode})\n" +
                          $"• Tổng thanh toán: {draft.Invoice.TotalAmount:N0} đ ({draft.Lines.Count} dòng hàng)\n" +
                          $"• Cơ chế lưu: {DraftStoreFactory.ConfiguredMode}\n\n" +
                          $"Bạn có thể sửa trực tiếp trên bảng tính Excel (Mã VT, Kho, TK Nợ/Có, Tiền...). Sau khi chỉnh sửa xong, bấm 'Lưu nháp' hoặc 'Ghi sổ qua Gateway'."
            });
        }

        public static OfficeStudioWindow OpenDraft(VoucherDraft draft, Window? owner = null)
        {
            var win = new OfficeStudioWindow();
            if (owner != null) win.Owner = owner;
            win.LoadDraft(draft);
            win.Show();
            return win;
        }

        public VoucherDraft? SyncDraftFromSpreadsheet()
        {
            if (_currentDraft == null) return null;

            try
            {
                using var ms = new MemoryStream();
                spreadsheetControl.SaveDocument(ms, DevExpress.Spreadsheet.DocumentFormat.Xlsx);
                ms.Seek(0, SeekOrigin.Begin);

                var reader = new DraftWorkbookReader();
                var updated = reader.ReadFromStream(ms);
                if (updated != null)
                {
                    _currentDraft = updated;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi đồng bộ dữ liệu từ bảng tính: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }

            return _currentDraft;
        }

        private void BtnValidateDraft_Click(object sender, RoutedEventArgs e)
        {
            var draft = SyncDraftFromSpreadsheet();
            if (draft == null)
            {
                MessageBox.Show("Hiện không có bản nháp nào đang mở.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var validator = new VoucherValidator();
            var issues = validator.ValidateDraft(draft);

            if (issues.Count == 0)
            {
                MessageBox.Show("✅ Bản nháp hoàn toàn hợp lệ, cân đối Nợ = Có và sẵn sàng ghi sổ!", "Kiểm tra hợp lệ", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                int errors = issues.Count(x => x.Severity == IssueSeverity.Error);
                int warnings = issues.Count(x => x.Severity == IssueSeverity.Warning);

                string msg = string.Join("\n", issues.Select(x => $"• [{(x.Severity == IssueSeverity.Error ? "LỖI" : "LƯU Ý")}] {x.Message}"));
                MessageBox.Show($"Phát hiện {issues.Count} vấn đề ({errors} lỗi, {warnings} cảnh báo):\n\n{msg}",
                    "Kết quả kiểm tra hợp lệ", MessageBoxButton.OK, errors > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
            }
        }

        private async void BtnSaveDraftToStaging_Click(object sender, RoutedEventArgs e)
        {
            var draft = SyncDraftFromSpreadsheet();
            if (draft == null)
            {
                MessageBox.Show("Hiện không có bản nháp nào đang mở.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var store = DraftStoreFactory.Create();
                await store.SaveAsync(draft);

                lblOfficeStatus.Text = $"💾 Đã lưu nháp HĐ #{draft.Invoice.Number} vào kho Staging ({DraftStoreFactory.ConfiguredMode}) lúc {DateTime.Now:HH:mm:ss}.";
                MessageBox.Show($"Đã lưu bản nháp HĐ #{draft.Invoice.Number} vào kho Staging ({DraftStoreFactory.ConfiguredMode}) thành công!",
                    "Lưu nháp thành công", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi khi lưu nháp vào Staging: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async void BtnPostDraftToGateway_Click(object sender, RoutedEventArgs e)
        {
            var draft = SyncDraftFromSpreadsheet();
            if (draft == null)
            {
                MessageBox.Show("Hiện không có bản nháp nào đang mở.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            if (draft.Status == DraftStatus.Posted)
            {
                var ask = MessageBox.Show(
                    $"Chứng từ nháp này đã được ghi sổ trước đó (Số CT: {draft.Header.VoucherNo}).\nBạn có muốn tiếp tục ghi sổ lại chứng từ mới?",
                    "Xác nhận ghi sổ lại", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (ask != MessageBoxResult.Yes) return;
            }

            var confirm = MessageBox.Show(
                $"Bạn có chắc chắn muốn chốt ghi sổ HĐ #{draft.Invoice.Number} ({draft.Counterparty.Raw.Name}) vào CSDL thật qua Cổng Core Posting Gateway?\n\n" +
                $"Hành động này sẽ thực hiện Transaction an toàn, cập nhật chi tiết công nợ/kho và sinh số chứng từ chính thức.",
                "Xác nhận ghi sổ chứng từ", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (confirm != MessageBoxResult.Yes) return;

            btnPostDraftToGateway.IsEnabled = false;
            try
            {
                var gateway = new PostingGateway();
                var result = await gateway.PostDraftAsync(draft);

                if (result.Success)
                {
                    draft.Status = DraftStatus.Posted;
                    draft.Header.VoucherNo = result.VoucherNo;

                    var store = DraftStoreFactory.Create();
                    await store.SaveAsync(draft);

                    lblOfficeStatus.Text = $"🚀 Đã ghi sổ thành công vào CSDL! Số chứng từ: {result.VoucherNo}";

                    ChatMessages.Add(new OfficeChatMessageItem
                    {
                        IsUser = false,
                        Message = $"🎉 Chứng từ HĐ #{draft.Invoice.Number} đã được ghi sổ thành công vào CSDL!\n" +
                                  $"• Số chứng từ: {result.VoucherNo}\n" +
                                  $"• Tổng thanh toán: {draft.Invoice.TotalAmount:N0} đ\n" +
                                  $"• Kho Staging đã cập nhật trạng thái 'Đã ghi sổ' (Posted)."
                    });

                    MessageBox.Show(
                        $"Đã ghi sổ thành công vào CSDL thật qua Cổng Core Posting Gateway!\n\n" +
                        $"• Số chứng từ sinh ra: {result.VoucherNo}\n" +
                        $"• Trạng thái nháp: Đã ghi sổ (Posted)",
                        "Ghi sổ thành công", MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    string err = result.ErrorMessage;
                    if (result.Issues != null && result.Issues.Count > 0)
                    {
                        err += "\n" + string.Join("\n", result.Issues.Select(x => $"• {x.Message}"));
                    }

                    MessageBox.Show($"Cổng ghi sổ Core từ chối ghi sổ:\n\n{err}", "Ghi sổ không thành công", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi ngoại lệ khi ghi sổ qua Gateway: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnPostDraftToGateway.IsEnabled = true;
            }
        }

        private void BtnToggleChat_Click(object sender, RoutedEventArgs e)
        {
            if (colChatPane.Width.Value > 0)
            {
                colChatPane.Width = new GridLength(0);
            }
            else
            {
                colChatPane.Width = new GridLength(380);
            }
        }

        private void BtnClearChat_Click(object sender, RoutedEventArgs e)
        {
            ChatMessages.Clear();
            ChatMessages.Add(new OfficeChatMessageItem
            {
                IsUser = false,
                Message = "Đoạn chat đã được làm mới. Anh/chị cần em hỗ trợ bảng tính hay văn bản nào tiếp theo ạ?"
            });
        }

        private void TxtChatInput_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) == ModifierKeys.Control)
            {
                BtnSendChat_Click(sender, e);
                e.Handled = true;
            }
        }

        private async void BtnSendChat_Click(object sender, RoutedEventArgs e)
        {
            string prompt = txtChatInput.Text?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(prompt))
            {
                if (_attachedFilePath != null)
                {
                    prompt = "Hãy phân tích và bóc tách toàn bộ dữ liệu trong tệp đính kèm này thành bảng tính Excel đầy đủ cột số liệu.";
                }
                else
                {
                    return;
                }
            }

            txtChatInput.Text = string.Empty;
            await SendPromptToAiAsync(prompt);
        }

        private void BtnAttachFile_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Chọn tệp Hóa đơn, Chứng từ scan hoặc Bảng tính (Ảnh, PDF, Excel)",
                Filter = "Ảnh và Tài liệu (*.jpg;*.jpeg;*.png;*.pdf;*.xlsx)|*.jpg;*.jpeg;*.png;*.pdf;*.xlsx|Tất cả tệp (*.*)|*.*"
            };

            if (dlg.ShowDialog() == true)
            {
                SetAttachedFile(dlg.FileName);
            }
        }

        private void TxtChatInput_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] files = (string[])e.Data.GetData(DataFormats.FileDrop);
                if (files != null && files.Length > 0)
                {
                    SetAttachedFile(files[0]);
                }
            }
        }

        private void SetAttachedFile(string filePath)
        {
            if (!File.Exists(filePath)) return;

            _attachedFilePath = filePath;
            var fileInfo = new FileInfo(filePath);
            txtAttachedFileName.Text = fileInfo.Name;
            txtAttachedFileSize.Text = $"{fileInfo.Length / 1024.0:F1} KB";
            pnlAttachedFile.Visibility = Visibility.Visible;

            try
            {
                byte[] bytes = File.ReadAllBytes(filePath);
                string ext = fileInfo.Extension.ToLowerInvariant();
                string mimeType = ext switch
                {
                    ".jpg" or ".jpeg" => "image/jpeg",
                    ".png" => "image/png",
                    ".webp" => "image/webp",
                    ".gif" => "image/gif",
                    ".bmp" => "image/bmp",
                    ".pdf" => "application/pdf",
                    _ => "application/octet-stream"
                };
                _attachedFileDataUri = $"data:{mimeType};base64,{Convert.ToBase64String(bytes)}";
                lblOfficeStatus.Text = $"📎 Đã đính kèm tệp: {fileInfo.Name}. Hãy nhập yêu cầu cho AI (ví dụ: bóc tách thành bảng Excel hoặc văn bản Word).";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Không thể đọc tệp đính kèm: " + ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                ClearAttachedFile();
            }
        }

        private void BtnRemoveAttached_Click(object sender, RoutedEventArgs e)
        {
            ClearAttachedFile();
        }

        private void ClearAttachedFile()
        {
            _attachedFilePath = null;
            _attachedFileDataUri = null;
            pnlAttachedFile.Visibility = Visibility.Collapsed;
            lblOfficeStatus.Text = "Sẵn sàng.";
        }

        private async Task SendPromptToAiAsync(string prompt)
        {
            var config = ConfigManager.Current;
            if (string.IsNullOrWhiteSpace(config.OpenRouterApiKey))
            {
                MessageBox.Show("Vui lòng cấu hình OpenRouter API Key tại Cài đặt AI trước.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string? currentFileUri = _attachedFileDataUri;
            string? currentFileName = _attachedFilePath != null ? Path.GetFileName(_attachedFilePath) : null;

            // Thêm tin nhắn của User vào khung chat
            string displayMessage = !string.IsNullOrWhiteSpace(currentFileName)
                ? $"📎 [Tệp đính kèm: {currentFileName}]\n{prompt}"
                : prompt;

            ChatMessages.Add(new OfficeChatMessageItem
            {
                IsUser = true,
                Message = displayMessage
            });
            ScrollChatToBottom();

            // Clear file attachment in UI after preparing to send
            ClearAttachedFile();

            try
            {
                btnSendChat.IsEnabled = false;
                lblTyping.Visibility = Visibility.Visible;
                lblOfficeStatus.Text = "⏳ AI Copilot đang phân tích yêu cầu và tự động chọn định dạng Excel/Word...";

                var options = new OpenRouterOptions
                {
                    ApiKey = config.OpenRouterApiKey,
                    BaseUrl = config.OpenRouterBaseUrl,
                    Model = config.OpenRouterChatModel,
                    VisionModel = config.OpenRouterVisionModel
                };

                using var gateway = new OpenRouterGateway(options);
                var agent = new AccountingAgentService(gateway);
                var openXmlService = new OpenXmlReportService();

                // Lấy ngữ cảnh văn phòng hiện tại (nếu đang mở tài liệu)
                string activeContext = GetActiveOfficeContext();

                var response = await agent.ProcessOfficeChatAsync(prompt, activeContext, currentFileUri);

                if (response != null)
                {
                    string badge = null;

                    if (response.OutputType == OfficeOutputType.Spreadsheet && response.Spreadsheet != null)
                    {
                        // Sinh file Excel OpenXML và nạp vào SpreadsheetControl
                        badge = "📊 Đã tạo Bảng tính Excel";
                        officeTabControl.SelectedIndex = 0;

                        using var stream = openXmlService.GenerateDynamicSpreadsheetStream(response.Spreadsheet);
                        LoadSpreadsheetStream(stream);
                    }
                    else if (response.OutputType == OfficeOutputType.WordDocument && response.WordDocument != null)
                    {
                        // Sinh file Word OpenXML và nạp vào RichEditControl
                        badge = "📄 Đã tạo Văn bản Word";
                        officeTabControl.SelectedIndex = 1;

                        using var stream = openXmlService.GenerateDynamicWordStream(response.WordDocument);
                        LoadWordStream(stream);
                    }

                    // Thêm phản hồi của AI vào Chat
                    ChatMessages.Add(new OfficeChatMessageItem
                    {
                        IsUser = false,
                        Message = string.IsNullOrWhiteSpace(response.ChatMessage) ? "Đã xử lý xong yêu cầu của anh/chị." : response.ChatMessage,
                        BadgeText = badge
                    });
                }
                else
                {
                    ChatMessages.Add(new OfficeChatMessageItem
                    {
                        IsUser = false,
                        Message = "Xin lỗi, AI chưa thể xử lý yêu cầu lúc này. Vui lòng thử lại câu hỏi khác."
                    });
                }

                lblOfficeStatus.Text = "✅ Hoàn tất xử lý yêu cầu.";
            }
            catch (Exception ex)
            {
                lblOfficeStatus.Text = "❌ Lỗi: " + ex.Message;
                ChatMessages.Add(new OfficeChatMessageItem
                {
                    IsUser = false,
                    Message = "Lỗi xử lý AI: " + ex.Message
                });
            }
            finally
            {
                btnSendChat.IsEnabled = true;
                lblTyping.Visibility = Visibility.Collapsed;
                ScrollChatToBottom();
            }
        }

        private string GetActiveOfficeContext()
        {
            try
            {
                if (officeTabControl.SelectedIndex == 0 && spreadsheetControl.ActiveWorksheet != null)
                {
                    var sheet = spreadsheetControl.ActiveWorksheet;
                    string context = "BẢNG TÍNH EXCEL HIỆN TẠI:\n";
                    for (int r = 0; r < Math.Min(15, sheet.Rows.LastUsedIndex + 1); r++)
                    {
                        var rowVals = Enumerable.Range(0, Math.Min(8, sheet.Columns.LastUsedIndex + 1))
                            .Select(c => sheet.Cells[r, c]?.DisplayText ?? "");
                        context += string.Join(" | ", rowVals) + "\n";
                    }
                    return context;
                }
                else if (officeTabControl.SelectedIndex == 1 && !string.IsNullOrWhiteSpace(richEditControl.Text))
                {
                    return "VĂN BẢN WORD HIỆN TẠI:\n" + richEditControl.Text.Substring(0, Math.Min(1000, richEditControl.Text.Length));
                }
            }
            catch { }
            return string.Empty;
        }

        private void ScrollChatToBottom()
        {
            if (ChatMessages.Count > 0)
            {
                lstChatMessages.ScrollIntoView(ChatMessages.Last());
            }
        }

        // ==========================================
        // QUICK PROMPT CHIPS
        // ==========================================

        private void BtnChipPrescription_Click(object sender, RoutedEventArgs e)
        {
            string prompt = _attachedFilePath != null
                ? "Hãy bóc tách toàn bộ thông tin đơn thuốc này thành bảng số liệu Excel gồm: STT, Tên biệt dược, Hoạt chất & Hàm lượng, ĐVT, Số lượng, Liều dùng / Cách dùng (Sáng, Trưa, Chiều, Tối), Lời dặn của bác sĩ."
                : "Lập bảng mẫu kê đơn thuốc điều trị ngoại trú gồm các cột: STT, Tên biệt dược, Hoạt chất, Hàm lượng, ĐVT, Số lượng, Liều dùng (Sáng - Trưa - Tối), Hướng dẫn sử dụng.";
            _ = SendPromptToAiAsync(prompt);
        }

        private void BtnChipWarehouse_Click(object sender, RoutedEventArgs e)
        {
            string prompt = _attachedFilePath != null
                ? "Hãy bóc tách chứng từ kho/giao nhận đính kèm thành bảng tính Excel gồm các cột: STT, Mã vật tư gợi ý, Tên quy cách vật tư hàng hóa, ĐVT, Số lượng theo chứng từ, Số lượng thực tế, Đơn giá, Thành tiền, Ghi chú."
                : "Lập bảng kê phiếu nhập/xuất kho vật tư hàng hóa gồm: STT, Mã vật tư, Tên hàng, ĐVT, Số lượng chứng từ, Số lượng thực nhập, Đơn giá, Thành tiền, TK Nợ 152, TK Có 331, Mã Kho.";
            _ = SendPromptToAiAsync(prompt);
        }

        private void BtnChipOcrExcel_Click(object sender, RoutedEventArgs e)
        {
            string prompt = _attachedFilePath != null
                ? "Hãy bóc tách hóa đơn/chứng từ đính kèm thành bảng tính Excel chi tiết gồm các cột: STT, Mã hàng gợi ý, Tên hàng hóa dịch vụ, ĐVT, Số lượng, Đơn giá, Thành tiền, Thuế suất %, Tiền thuế, TK Nợ gợi ý (152/156), TK Có gợi ý (331/111), Kho gợi ý."
                : "Lập bảng kê nhập mua hàng hóa vật tư trong kỳ gồm các cột: STT, Mã vật tư, Tên hàng, ĐVT, Số lượng, Đơn giá, Thành tiền, Thuế VAT 10%, TK Nợ 152, TK Có 331, Kho KHO_01.";
            _ = SendPromptToAiAsync(prompt);
        }

        private void BtnChipOcrWord_Click(object sender, RoutedEventArgs e)
        {
            string prompt = _attachedFilePath != null
                ? "Hãy trích xuất nội dung từ tệp đính kèm và định dạng thành biên bản giao nhận hàng hóa kiêm nghiệm thu hoàn chỉnh bằng văn bản Word (gồm căn cứ hợp đồng, các bên giao nhận, bảng liệt kê hoặc các đoạn văn mô tả tình trạng bàn giao)."
                : "Soạn thảo biên bản giao nhận hàng hóa kiêm nghiệm thu vật tư thiết bị hoàn chỉnh (Word Document) giữa bên bán và bên mua, đầy đủ các điều khoản nghiệm thu, bảo hành và đại diện các bên ký kết.";
            _ = SendPromptToAiAsync(prompt);
        }

        private void BtnChipExpense_Click(object sender, RoutedEventArgs e)
        {
            _ = SendPromptToAiAsync("Lập bảng kê chi phí quý 1 năm 2026 chi tiết theo từng yếu tố (NVL, nhân công, chi phí chung, khấu hao, dịch vụ mua ngoài) có cột Kế hoạch, Thực hiện, Chênh lệch và Tỷ lệ hoàn thành %");
        }

        private void BtnChipDebt_Click(object sender, RoutedEventArgs e)
        {
            _ = SendPromptToAiAsync("Lập bảng theo dõi tuổi nợ nhà cung cấp quá hạn gồm các cột: STT, Mã NCC, Tên Nhà cung cấp, MST, Tổng dư nợ, Quá hạn dưới 30 ngày, 30-60 ngày, Trên 90 ngày và Đánh giá rủi ro");
        }

        private void BtnChipReconcile_Click(object sender, RoutedEventArgs e)
        {
            _ = SendPromptToAiAsync("Soạn thảo biên bản đối chiếu và xác nhận công nợ cuối năm tài chính 2026 giữa Công ty Kế toán NewaccNet và Công ty Cổ phần Thương mại Minh Trí MST 0312456789 số tiền còn nợ 35.000.000đ");
        }

        private void BtnChipNotes_Click(object sender, RoutedEventArgs e)
        {
            _ = SendPromptToAiAsync("Viết bản Thuyết minh Báo cáo Tài chính cho phần Hàng tồn kho năm 2026, giải trình biến động tăng giảm nguyên vật liệu, thành phẩm và căn cứ trích lập dự phòng giảm giá hàng tồn kho");
        }

        // ==========================================
        // STANDARD OFFICE BUTTONS
        // ==========================================

        private void BtnNewExcel_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex == 0)
            {
                spreadsheetControl.CreateNewDocument();
                lblOfficeStatus.Text = "Đã khởi tạo bảng tính Excel mới.";
            }
            else
            {
                richEditControl.CreateNewDocument();
                lblOfficeStatus.Text = "Đã khởi tạo văn bản Word mới.";
            }
        }

        private void BtnOpenOfficeFile_Click(object sender, RoutedEventArgs e)
        {
            var dlg = new OpenFileDialog
            {
                Title = "Mở tệp Văn phòng",
                Filter = "Tất cả tệp văn phòng (*.xlsx;*.xls;*.csv;*.docx;*.rtf;*.txt)|*.xlsx;*.xls;*.csv;*.docx;*.rtf;*.txt|Excel (*.xlsx;*.xls;*.csv)|*.xlsx;*.xls;*.csv|Word (*.docx;*.rtf;*.txt)|*.docx;*.rtf;*.txt"
            };

            if (dlg.ShowDialog() == true)
            {
                string ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
                try
                {
                    if (ext is ".xlsx" or ".xls" or ".csv")
                    {
                        officeTabControl.SelectedIndex = 0;
                        spreadsheetControl.LoadDocument(dlg.FileName);
                        lblOfficeStatus.Text = $"✅ Đã mở bảng tính: {Path.GetFileName(dlg.FileName)}";
                    }
                    else
                    {
                        officeTabControl.SelectedIndex = 1;
                        richEditControl.LoadDocument(dlg.FileName);
                        lblOfficeStatus.Text = $"✅ Đã mở văn bản: {Path.GetFileName(dlg.FileName)}";
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Lỗi mở tệp: " + ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnSaveOfficeFile_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex == 0)
            {
                var dlg = new SaveFileDialog
                {
                    Title = "Lưu Bảng tính Excel",
                    Filter = "Excel Workbook (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv|PDF (*.pdf)|*.pdf",
                    FileName = $"BangTinh_{DateTime.Now:yyyyMMdd_HHmm}.xlsx"
                };

                if (dlg.ShowDialog() == true)
                {
                    spreadsheetControl.SaveDocument(dlg.FileName);
                    lblOfficeStatus.Text = $"✅ Đã lưu bảng tính: {dlg.FileName}";
                    MessageBox.Show("Lưu bảng tính thành công!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            else
            {
                var dlg = new SaveFileDialog
                {
                    Title = "Lưu Văn bản Word",
                    Filter = "Word Document (*.docx)|*.docx|PDF (*.pdf)|*.pdf|Rich Text (*.rtf)|*.rtf",
                    FileName = $"VanBan_{DateTime.Now:yyyyMMdd_HHmm}.docx"
                };

                if (dlg.ShowDialog() == true)
                {
                    richEditControl.SaveDocument(dlg.FileName, DevExpress.XtraRichEdit.DocumentFormat.OpenXml);
                    lblOfficeStatus.Text = $"✅ Đã lưu văn bản: {dlg.FileName}";
                    MessageBox.Show("Lưu văn bản thành công!", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
        }

        // ==========================================
        // BRIDGE TO NEWACCNET ACCOUNTING & DATA ENTRY
        // ==========================================

        private void BtnPushToVoucher_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel để lấy số liệu đẩy vào chứng từ.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var sheet = spreadsheetControl.ActiveWorksheet;
                if (sheet == null) return;

                var invoiceDto = ExtractInvoiceDtoFromSheet(sheet);
                if (invoiceDto.Details == null || invoiceDto.Details.Count == 0)
                {
                    MessageBox.Show("Không tìm thấy dòng dữ liệu mặt hàng/chi phí nào trong bảng tính Excel.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var voucher = new JournalVoucherEntity
                {
                    VoucherNo = "XLS" + DateTime.Now.ToString("yyMMddHHmm"),
                    VoucherDate = DateTime.Today,
                    Contents = !string.IsNullOrWhiteSpace(sheet.Cells[0, 0]?.DisplayText) ? sheet.Cells[0, 0].DisplayText.Trim() : "Nhập mua vật tư hàng hóa từ Office Studio",
                    Bookflag = true
                };

                // 1. Master Payable Entry: Có 331 (hoặc 111) cho toàn bộ tổng tiền
                var payMaster = new JournalEntryEntity
                {
                    Dbcr = -1, // Có
                    AccountId = "331",
                    Amount = (decimal)invoiceDto.TotalAmount
                };
                voucher.JournalEntries.Add(payMaster);

                // 2. Sub entries: Nợ 152/156 cho từng mặt hàng
                foreach (var item in invoiceDto.Details)
                {
                    var goodsEntry = new JournalEntryEntity
                    {
                        Dbcr = 1, // Nợ
                        AccountId = "156",
                        Amount = (decimal)item.Amount,
                        ParentEntry = payMaster
                    };
                    payMaster.SubEntries.Add(goodsEntry);
                    voucher.JournalEntries.Add(goodsEntry);
                }

                // 3. Tiền thuế VAT (Nợ 1331) nếu có thuế
                if (invoiceDto.TotalTaxAmount > 0)
                {
                    var taxEntry = new JournalEntryEntity
                    {
                        Dbcr = 1, // Nợ
                        AccountId = "1331",
                        Amount = (decimal)invoiceDto.TotalTaxAmount,
                        ParentEntry = payMaster
                    };
                    payMaster.SubEntries.Add(taxEntry);
                    voucher.JournalEntries.Add(taxEntry);
                }

                var win = VoucherEntryWindow.CreateForAi(voucher);
                win.Owner = this;
                win.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi tạo chứng từ từ Excel: " + ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private IEntityImportSchema? _currentCategorySchema = null;

        /// <summary>
        /// Cấu hình Office Studio hoạt động ở chế độ Nhập Danh mục chuẩn hóa (Human-in-the-loop)
        /// </summary>
        public void ConfigureForCategory(IEntityImportSchema schema, string? filePath = null)
        {
            if (schema == null) return;
            _currentCategorySchema = schema;

            // 1. Chuyển sang Tab Excel
            officeTabControl.SelectedIndex = 0;

            // 2. Thu gọn khung Chatbot AI để tối đa không gian cho bảng tính
            colChatPane.Width = new GridLength(0);

            // 3. Hiển thị Banner ngữ cảnh Danh mục
            pnlCategoryBanner.Visibility = Visibility.Visible;
            lblCategoryBannerTitle.Text = schema.DisplayName.ToUpper();
            btnSaveCurrentCategoryToDb.Content = $"💾 Lưu vào CSDL {schema.DisplayName}";

            // 4. Cập nhật Tiêu đề cửa sổ
            var fileTitle = !string.IsNullOrEmpty(filePath) ? $" [{Path.GetFileName(filePath)}]" : "";
            this.Title = $"Office Studio - Nhập Danh mục: {schema.DisplayName}{fileTitle}";

            // 5. Nếu có đường dẫn file -> Nạp file và tự động chạy Gợi ý cột ngay!
            if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath))
            {
                LoadSpreadsheetFile(filePath);
            }

            // Tự động phân tích và chuẩn hóa 2 dòng quy chiếu ngay lập tức!
            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet != null && sheet.Rows.LastUsedIndex >= 0)
            {
                int matched = CategoryHeaderSuggester.AutoSuggestHeaders(sheet, schema);
                lblCategoryBannerHint.Text = $"Đã chuẩn hóa 2 dòng quy chiếu ({matched} cột). Dữ liệu nạp từ Dòng thứ 3.";
                lblOfficeStatus.Text = $"💡 Đã nạp dữ liệu và chuẩn hóa 2 dòng quy chiếu ({matched} cột) cho {schema.DisplayName}. Dữ liệu từ Dòng 3.";
            }
        }

        private void BtnAutoSuggestCurrentCategory_Click(object sender, RoutedEventArgs e)
        {
            if (_currentCategorySchema == null) return;
            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            int matched = CategoryHeaderSuggester.AutoSuggestHeaders(sheet, _currentCategorySchema);
            lblCategoryBannerHint.Text = $"Đã chuẩn hóa 2 dòng quy chiếu ({matched} cột). Dữ liệu nạp từ Dòng thứ 3.";
            lblOfficeStatus.Text = $"💡 Đã chuẩn hóa 2 dòng quy chiếu ({matched} cột) cho {_currentCategorySchema.DisplayName}. Dữ liệu từ Dòng 3.";
            MessageBox.Show($"Đã chuẩn hóa 2 dòng quy chiếu cho Danh mục {_currentCategorySchema.DisplayName}:\n- Dòng 1: [Mã trường kỹ thuật]\n- Dòng 2: Nhãn tiếng Việt hiển thị\n- Dữ liệu thực tế nạp vào CSDL bắt đầu từ Dòng thứ 3\n\nBạn có thể click vào các ô Dòng 1 để chọn lại trường nếu cần điều chỉnh.", "Chuẩn hóa hoàn tất", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnCreateTemplateCurrentCategory_Click(object sender, RoutedEventArgs e)
        {
            if (_currentCategorySchema == null) return;
            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            if (MessageBox.Show($"Bạn có chắc chắn muốn tạo sheet mẫu chuẩn 2 dòng cho Danh mục {_currentCategorySchema.DisplayName}?\nThao tác này sẽ xóa trắng dữ liệu sheet hiện tại.", "Xác nhận tạo mẫu", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            CategoryHeaderSuggester.GenerateTemplate(sheet, _currentCategorySchema);
            lblCategoryBannerHint.Text = "Đã tạo mẫu chuẩn 2 dòng. Hãy nhập hoặc dán dữ liệu từ Dòng thứ 3 trở đi.";
            lblOfficeStatus.Text = $"📋 Đã tạo sheet mẫu chuẩn cho Danh mục {_currentCategorySchema.DisplayName}. Dữ liệu nhập từ Dòng 3.";
        }

        private async void BtnSaveCurrentCategoryToDb_Click(object sender, RoutedEventArgs e)
        {
            if (_currentCategorySchema == null) return;
            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var readResult = CategorySheetReader.Read(sheet, _currentCategorySchema);

            if (readResult.Errors.Count > 0)
            {
                MessageBox.Show(string.Join("\n", readResult.Errors), $"Lỗi đọc dữ liệu {_currentCategorySchema.DisplayName}", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (readResult.Warnings.Count > 0)
            {
                var warnMsg = string.Join("\n", readResult.Warnings.Take(5));
                if (readResult.Warnings.Count > 5) warnMsg += $"\n... và {readResult.Warnings.Count - 5} cảnh báo khác.";

                var confirmWarn = MessageBox.Show(
                    $"Phát hiện một số cảnh báo:\n{warnMsg}\n\nBạn có muốn tiếp tục nạp {readResult.Rows.Count} bản ghi hợp lệ vào CSDL không?",
                    "Xác nhận nạp dữ liệu", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirmWarn != MessageBoxResult.Yes) return;
            }
            else
            {
                var confirm = MessageBox.Show(
                    $"Tìm thấy {readResult.Rows.Count} bản ghi hợp lệ trên bảng tính.\nBạn có chắc chắn muốn nạp/cập nhật vào CSDL Danh mục {_currentCategorySchema.DisplayName}?",
                    "Xác nhận nạp Danh mục", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return;
            }

            if (!TryGetEffectiveDbPath(out var dbPath)) return;
            lblCategoryBannerHint.Text = "⏳ Đang nạp dữ liệu vào CSDL...";
            lblOfficeStatus.Text = $"⏳ Đang nạp dữ liệu {_currentCategorySchema.DisplayName} vào CSDL...";

            var summary = await CategoryUpsertService.UpsertAsync(readResult, dbPath);

            lblCategoryBannerHint.Text = summary.FormatSummaryMessage(_currentCategorySchema.DisplayName).Replace("\n", " | ");
            lblOfficeStatus.Text = $"✅ {summary.FormatSummaryMessage(_currentCategorySchema.DisplayName)}";
            MessageBox.Show(summary.FormatSummaryMessage(_currentCategorySchema.DisplayName), "Hoàn tất nạp CSDL", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public void LoadSpreadsheetFile(string filePath)
        {
            try
            {
                if (File.Exists(filePath))
                {
                    officeTabControl.SelectedIndex = 0;
                    spreadsheetControl.LoadDocument(filePath);
                    lblOfficeStatus.Text = $"✅ Đã mở bảng tính: {Path.GetFileName(filePath)}";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Lỗi mở tệp Excel: {ex.Message}", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private string GetEffectiveDbPath()
        {
            if (!string.IsNullOrEmpty(_databasePath) && File.Exists(_databasePath)) return _databasePath;
            var cur = ConfigManager.Current.AccessFilePath;
            if (!string.IsNullOrEmpty(cur) && File.Exists(cur)) return cur;
            return string.Empty;
        }

        private bool TryGetEffectiveDbPath(out string dbPath)
        {
            dbPath = GetEffectiveDbPath();
            if (string.IsNullOrEmpty(dbPath))
            {
                var ask = MessageBox.Show(
                    "Chưa cấu hình CSDL làm việc. Hãy chọn hoặc cấu hình CSDL trước khi đẩy dữ liệu.\n\nBạn có muốn mở cửa sổ Cấu hình CSDL ngay bây giờ không?",
                    "Chưa cấu hình CSDL",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (ask == MessageBoxResult.Yes)
                {
                    var cfg = new DbConfigWindow { Owner = this };
                    cfg.ShowDialog();
                    dbPath = GetEffectiveDbPath();
                }

                if (string.IsNullOrEmpty(dbPath))
                {
                    return false;
                }
            }
            return true;
        }

        // ==============================================================
        // MASTER DATA INGESTION & NORMALIZATION PIPELINE
        // ==============================================================

        private void BtnCategoryTools_Click(object sender, RoutedEventArgs e)
        {
            if (btnCategoryTools.ContextMenu != null)
            {
                btnCategoryTools.ContextMenu.PlacementTarget = btnCategoryTools;
                btnCategoryTools.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                btnCategoryTools.ContextMenu.IsOpen = true;
            }
        }

        private void MenuSuggestInventory_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel để sử dụng công cụ.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new InventoryItemImportSchema();
            int matched = CategoryHeaderSuggester.AutoSuggestHeaders(sheet, schema);

            lblOfficeStatus.Text = $"💡 Đã chuẩn hóa 2 dòng quy chiếu ({matched} cột) cho Danh mục Vật tư. Dữ liệu nạp từ Dòng thứ 3.";
            MessageBox.Show($"Đã chuẩn hóa 2 dòng quy chiếu cho Danh mục Vật tư - Hàng hóa:\n- Dòng 1: [Mã trường kỹ thuật]\n- Dòng 2: Nhãn tiếng Việt hiển thị\n- Dữ liệu thực tế nạp vào CSDL bắt đầu từ Dòng thứ 3 (hàng 3 trở đi)\n- Nhận diện được: {matched} cột\n\nBạn có thể click vào các ô ở Dòng 1 để chọn lại trường nếu cần điều chỉnh.", "Chuẩn hóa hoàn tất", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MenuSuggestPartner_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel để sử dụng công cụ.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new PartnerImportSchema();
            int matched = CategoryHeaderSuggester.AutoSuggestHeaders(sheet, schema);

            lblOfficeStatus.Text = $"💡 Đã chuẩn hóa 2 dòng quy chiếu ({matched} cột) cho Danh mục Đối tác. Dữ liệu nạp từ Dòng thứ 3.";
            MessageBox.Show($"Đã chuẩn hóa 2 dòng quy chiếu cho Danh mục Đối tác công nợ:\n- Dòng 1: [Mã trường kỹ thuật]\n- Dòng 2: Nhãn tiếng Việt hiển thị\n- Dữ liệu thực tế nạp vào CSDL bắt đầu từ Dòng thứ 3 (hàng 3 trở đi)\n- Nhận diện được: {matched} cột\n\nBạn có thể click vào các ô ở Dòng 1 để chọn lại trường nếu cần điều chỉnh.", "Chuẩn hóa hoàn tất", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MenuTemplateInventory_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new InventoryItemImportSchema();
            CategoryHeaderSuggester.GenerateTemplate(sheet, schema);

            lblOfficeStatus.Text = "📋 Đã tạo sheet mẫu chuẩn cho Danh mục Vật tư.";
        }

        private void MenuTemplatePartner_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new PartnerImportSchema();
            CategoryHeaderSuggester.GenerateTemplate(sheet, schema);

            lblOfficeStatus.Text = "📋 Đã tạo sheet mẫu chuẩn cho Danh mục Đối tác.";
        }

        private void MenuSuggestCostElement_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel để sử dụng công cụ.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new CostElementImportSchema();
            int matched = CategoryHeaderSuggester.AutoSuggestHeaders(sheet, schema);

            lblOfficeStatus.Text = $"💡 Đã chuẩn hóa 2 dòng quy chiếu ({matched} cột) cho Khoản mục Chi phí. Dữ liệu nạp từ Dòng thứ 3.";
            MessageBox.Show($"Đã chuẩn hóa 2 dòng quy chiếu cho Danh mục Khoản mục Chi phí:\n- Dòng 1: [Mã trường kỹ thuật]\n- Dòng 2: Nhãn tiếng Việt hiển thị\n- Dữ liệu thực tế nạp vào CSDL bắt đầu từ Dòng thứ 3 (hàng 3 trở đi)\n- Nhận diện được: {matched} cột\n\nBạn có thể click vào các ô ở Dòng 1 để chọn lại trường nếu cần điều chỉnh.", "Chuẩn hóa hoàn tất", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MenuTemplateCostElement_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new CostElementImportSchema();
            CategoryHeaderSuggester.GenerateTemplate(sheet, schema);

            lblOfficeStatus.Text = "📋 Đã tạo sheet mẫu chuẩn cho Danh mục Khoản mục Chi phí.";
        }

        private async void BtnPushToCostElement_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel để nạp dữ liệu chi phí.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new CostElementImportSchema();
            var readResult = CategorySheetReader.Read(sheet, schema);

            if (readResult.Errors.Count > 0)
            {
                MessageBox.Show(string.Join("\n", readResult.Errors), "Lỗi đọc dữ liệu Khoản mục Chi phí", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (readResult.Warnings.Count > 0)
            {
                var warnMsg = string.Join("\n", readResult.Warnings.Take(5)) + (readResult.Warnings.Count > 5 ? $"\n...và {readResult.Warnings.Count - 5} cảnh báo khác." : "");
                if (MessageBox.Show($"Phát hiện một số cảnh báo:\n{warnMsg}\n\nBạn có muốn tiếp tục lưu vào CSDL?", "Xác nhận tiếp tục", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    return;
            }

            if (!TryGetEffectiveDbPath(out string dbPath)) return;
            var summary = await CategoryUpsertService.UpsertAsync(readResult, dbPath);

            MessageBox.Show(summary.FormatSummaryMessage("Khoản mục Chi phí"), "Kết quả nạp CSDL", MessageBoxButton.OK, MessageBoxImage.Information);
            lblOfficeStatus.Text = $"✅ Đã nạp Khoản mục Chi phí: {summary.InsertedCount} thêm mới, {summary.UpdatedCount} cập nhật.";
        }

        private void MenuSuggestDebtType_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel để sử dụng công cụ.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new DebtTypeImportSchema();
            int matched = CategoryHeaderSuggester.AutoSuggestHeaders(sheet, schema);

            lblOfficeStatus.Text = $"💡 Đã chuẩn hóa 2 dòng quy chiếu ({matched} cột) cho Nội dung Công nợ. Dữ liệu nạp từ Dòng thứ 3.";
            MessageBox.Show($"Đã chuẩn hóa 2 dòng quy chiếu cho Danh mục Nội dung Công nợ (Loại công nợ):\n- Dòng 1: [Mã trường kỹ thuật]\n- Dòng 2: Nhãn tiếng Việt hiển thị\n- Dữ liệu thực tế nạp vào CSDL bắt đầu từ Dòng thứ 3 (hàng 3 trở đi)\n- Nhận diện được: {matched} cột\n\nBạn có thể click vào các ô ở Dòng 1 để chọn lại trường nếu cần điều chỉnh.", "Chuẩn hóa hoàn tất", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MenuTemplateDebtType_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new DebtTypeImportSchema();
            CategoryHeaderSuggester.GenerateTemplate(sheet, schema);

            lblOfficeStatus.Text = "📋 Đã tạo sheet mẫu chuẩn cho Danh mục Nội dung Công nợ.";
        }

        private async void BtnPushToDebtType_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel để nạp dữ liệu loại công nợ.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new DebtTypeImportSchema();
            var readResult = CategorySheetReader.Read(sheet, schema);

            if (readResult.Errors.Count > 0)
            {
                MessageBox.Show(string.Join("\n", readResult.Errors), "Lỗi đọc dữ liệu Nội dung Công nợ", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (readResult.Warnings.Count > 0)
            {
                var warnMsg = string.Join("\n", readResult.Warnings.Take(5)) + (readResult.Warnings.Count > 5 ? $"\n...và {readResult.Warnings.Count - 5} cảnh báo khác." : "");
                if (MessageBox.Show($"Phát hiện một số cảnh báo:\n{warnMsg}\n\nBạn có muốn tiếp tục lưu vào CSDL?", "Xác nhận tiếp tục", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    return;
            }

            if (!TryGetEffectiveDbPath(out string dbPath)) return;
            var summary = await CategoryUpsertService.UpsertAsync(readResult, dbPath);

            MessageBox.Show(summary.FormatSummaryMessage("Nội dung Công nợ"), "Kết quả nạp CSDL", MessageBoxButton.OK, MessageBoxImage.Information);
            lblOfficeStatus.Text = $"✅ Đã nạp Nội dung Công nợ: {summary.InsertedCount} thêm mới, {summary.UpdatedCount} cập nhật.";
        }

        private void MenuSuggestCostObject_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel để sử dụng công cụ.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new CostObjectImportSchema();
            int matched = CategoryHeaderSuggester.AutoSuggestHeaders(sheet, schema);

            lblOfficeStatus.Text = $"💡 Đã chuẩn hóa 2 dòng quy chiếu ({matched} cột) cho Đối tượng Chi phí. Dữ liệu nạp từ Dòng thứ 3.";
            MessageBox.Show($"Đã chuẩn hóa 2 dòng quy chiếu cho Danh mục Đối tượng Chi phí:\n- Dòng 1: [Mã trường kỹ thuật]\n- Dòng 2: Nhãn tiếng Việt hiển thị\n- Dữ liệu thực tế nạp vào CSDL bắt đầu từ Dòng thứ 3 (hàng 3 trở đi)\n- Nhận diện được: {matched} cột\n\nBạn có thể click vào các ô ở Dòng 1 để chọn lại trường nếu cần điều chỉnh.", "Chuẩn hóa hoàn tất", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void MenuTemplateCostObject_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new CostObjectImportSchema();
            CategoryHeaderSuggester.GenerateTemplate(sheet, schema);

            lblOfficeStatus.Text = "📋 Đã tạo sheet mẫu chuẩn cho Danh mục Đối tượng Chi phí.";
        }

        private async void BtnPushToCostObject_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel để nạp dữ liệu đối tượng chi phí.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new CostObjectImportSchema();
            var readResult = CategorySheetReader.Read(sheet, schema);

            if (readResult.Errors.Count > 0)
            {
                MessageBox.Show(string.Join("\n", readResult.Errors), "Lỗi đọc dữ liệu Đối tượng Chi phí", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (readResult.Warnings.Count > 0)
            {
                var warnMsg = string.Join("\n", readResult.Warnings.Take(5)) + (readResult.Warnings.Count > 5 ? $"\n...và {readResult.Warnings.Count - 5} cảnh báo khác." : "");
                if (MessageBox.Show($"Phát hiện một số cảnh báo:\n{warnMsg}\n\nBạn có muốn tiếp tục lưu vào CSDL?", "Xác nhận tiếp tục", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                    return;
            }

            if (!TryGetEffectiveDbPath(out string dbPath)) return;
            var summary = await CategoryUpsertService.UpsertAsync(readResult, dbPath);

            MessageBox.Show(summary.FormatSummaryMessage("Đối tượng Chi phí"), "Kết quả nạp CSDL", MessageBoxButton.OK, MessageBoxImage.Information);
            lblOfficeStatus.Text = $"✅ Đã nạp Đối tượng Chi phí: {summary.InsertedCount} thêm mới, {summary.UpdatedCount} cập nhật.";
        }

        private async void BtnPushToInventoryItem_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel để nạp dữ liệu vật tư.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new InventoryItemImportSchema();
            var readResult = CategorySheetReader.Read(sheet, schema);

            if (readResult.Errors.Count > 0)
            {
                MessageBox.Show(string.Join("\n", readResult.Errors), "Lỗi đọc dữ liệu Vật tư", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (readResult.Warnings.Count > 0)
            {
                var warnMsg = string.Join("\n", readResult.Warnings.Take(5));
                if (readResult.Warnings.Count > 5) warnMsg += $"\n... và {readResult.Warnings.Count - 5} cảnh báo khác.";

                var confirmWarn = MessageBox.Show(
                    $"Phát hiện một số cảnh báo:\n{warnMsg}\n\nBạn có muốn tiếp tục nạp {readResult.Rows.Count} vật tư hợp lệ vào CSDL không?",
                    "Xác nhận nạp dữ liệu", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirmWarn != MessageBoxResult.Yes) return;
            }
            else
            {
                var confirm = MessageBox.Show(
                    $"Tìm thấy {readResult.Rows.Count} vật tư hợp lệ trên bảng tính.\nBạn có chắc chắn muốn nạp/cập nhật vào CSDL?",
                    "Xác nhận nạp Danh mục Vật tư", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return;
            }

            if (!TryGetEffectiveDbPath(out var dbPath)) return;
            lblOfficeStatus.Text = "⏳ Đang nạp dữ liệu vật tư vào CSDL...";

            var summary = await CategoryUpsertService.UpsertAsync(readResult, dbPath);

            lblOfficeStatus.Text = $"✅ {summary.FormatSummaryMessage(schema.DisplayName)}";
            MessageBox.Show(summary.FormatSummaryMessage(schema.DisplayName), "Hoàn tất nạp CSDL", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void BtnPushToPartner_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel để nạp dữ liệu đối tác.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var sheet = spreadsheetControl.ActiveWorksheet;
            if (sheet == null) return;

            var schema = new PartnerImportSchema();
            var readResult = CategorySheetReader.Read(sheet, schema);

            if (readResult.Errors.Count > 0)
            {
                MessageBox.Show(string.Join("\n", readResult.Errors), "Lỗi đọc dữ liệu Đối tác", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (readResult.Warnings.Count > 0)
            {
                var warnMsg = string.Join("\n", readResult.Warnings.Take(5));
                if (readResult.Warnings.Count > 5) warnMsg += $"\n... và {readResult.Warnings.Count - 5} cảnh báo khác.";

                var confirmWarn = MessageBox.Show(
                    $"Phát hiện một số cảnh báo:\n{warnMsg}\n\nBạn có muốn tiếp tục nạp {readResult.Rows.Count} đối tác hợp lệ vào CSDL không?",
                    "Xác nhận nạp dữ liệu", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirmWarn != MessageBoxResult.Yes) return;
            }
            else
            {
                var confirm = MessageBox.Show(
                    $"Tìm thấy {readResult.Rows.Count} đối tác hợp lệ trên bảng tính.\nBạn có chắc chắn muốn nạp/cập nhật vào CSDL?",
                    "Xác nhận nạp Danh mục Đối tác", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirm != MessageBoxResult.Yes) return;
            }

            if (!TryGetEffectiveDbPath(out var dbPath)) return;
            lblOfficeStatus.Text = "⏳ Đang nạp dữ liệu đối tác vào CSDL...";

            var summary = await CategoryUpsertService.UpsertAsync(readResult, dbPath);

            lblOfficeStatus.Text = $"✅ {summary.FormatSummaryMessage(schema.DisplayName)}";
            MessageBox.Show(summary.FormatSummaryMessage(schema.DisplayName), "Hoàn tất nạp CSDL", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void BtnPushToDbInvoice_Click(object sender, RoutedEventArgs e)
        {
            if (officeTabControl.SelectedIndex != 0)
            {
                MessageBox.Show("Vui lòng chuyển sang tab Bảng tính Excel để lưu dữ liệu hóa đơn.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var sheet = spreadsheetControl.ActiveWorksheet;
                if (sheet == null) return;

                var invoiceDto = ExtractInvoiceDtoFromSheet(sheet);
                if (invoiceDto.Details == null || invoiceDto.Details.Count == 0)
                {
                    MessageBox.Show("Không tìm thấy dòng dữ liệu mặt hàng nào trong bảng tính Excel.", "Thông báo", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (_dbService == null)
                {
                    var curPath = ConfigManager.Current.AccessFilePath;
                    if (File.Exists(curPath))
                    {
                        _dbService = new TaxInvoiceDbService(curPath);
                    }
                }

                if (_dbService == null)
                {
                    MessageBox.Show("Chưa xác định được Cơ sở dữ liệu kế toán để lưu trữ.", "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                btnPushToDbInvoice.IsEnabled = false;
                await _dbService.UpsertInvoiceAsync(invoiceDto);
                MessageBox.Show($"Đã lưu thành công Hóa đơn số {invoiceDto.InvoiceNo} ({invoiceDto.Details.Count} dòng hàng) vào CSDL!", "Thành công", MessageBoxButton.OK, MessageBoxImage.Information);
                lblOfficeStatus.Text = $"✅ Đã lưu Hóa đơn số {invoiceDto.InvoiceNo} vào CSDL kế toán.";
            }
            catch (Exception ex)
            {
                MessageBox.Show("Lỗi khi lưu vào CSDL: " + ex.Message, "Lỗi", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                btnPushToDbInvoice.IsEnabled = true;
            }
        }

        private TaxInvoiceDto ExtractInvoiceDtoFromSheet(Worksheet sheet)
        {
            var invoice = new TaxInvoiceDto
            {
                InvoiceNo = DateTime.Now.Ticks % 10000000,
                InvoiceSeries = "XLS",
                InvoiceDate = DateTime.Today,
                SellerName = "Nhà cung cấp từ Bảng tính",
                Details = new List<TaxInvoiceDetailDto>()
            };

            int maxRow = Math.Min(sheet.Rows.LastUsedIndex, 200);
            int maxCol = Math.Min(sheet.Columns.LastUsedIndex, 25);
            if (maxRow < 0 || maxCol < 0) return invoice;

            // 1. Tìm dòng tiêu đề cột (Header Row)
            int headerRow = -1;
            int colName = -1, colUnit = -1, colQty = -1, colPrice = -1, colAmount = -1, colTaxRate = -1, colTaxAmt = -1;
            int colDebitAcc = -1, colCreditAcc = -1, colWarehouse = -1;

            for (int r = 0; r <= Math.Min(maxRow, 10); r++)
            {
                for (int c = 0; c <= maxCol; c++)
                {
                    string txt = sheet.Cells[r, c]?.DisplayText?.ToLowerInvariant() ?? "";
                    if (string.IsNullOrWhiteSpace(txt)) continue;

                    if (txt.Contains("tên") || txt.Contains("mặt hàng") || txt.Contains("hàng hóa") || txt.Contains("diễn giải"))
                    {
                        headerRow = r;
                        break;
                    }
                }
                if (headerRow != -1) break;
            }

            if (headerRow == -1) headerRow = 0;

            // Xác định vị trí từng cột
            for (int c = 0; c <= maxCol; c++)
            {
                string h = sheet.Cells[headerRow, c]?.DisplayText?.ToLowerInvariant() ?? "";
                if (string.IsNullOrWhiteSpace(h)) continue;

                if (colName == -1 && (h.Contains("tên") || h.Contains("mặt hàng") || h.Contains("hàng hóa") || h.Contains("nội dung") || h.Contains("diễn giải"))) colName = c;
                else if (colUnit == -1 && (h.Contains("đvt") || h.Contains("đơn vị") || h.Contains("dvt"))) colUnit = c;
                else if (colQty == -1 && (h.Contains("số lượng") || h.Contains("sl") || h == "quantity")) colQty = c;
                else if (colPrice == -1 && (h.Contains("đơn giá") || h.Contains("giá") || h == "unitprice" || h == "price")) colPrice = c;
                else if (colAmount == -1 && (h.Contains("thành tiền") || h.Contains("tiền hàng") || h == "amount")) colAmount = c;
                else if (colTaxRate == -1 && (h.Contains("thuế %") || h.Contains("thuế suất") || h.Contains("vat %"))) colTaxRate = c;
                else if (colTaxAmt == -1 && (h.Contains("tiền thuế") || h.Contains("thuế vat") || h.Contains("vat amt"))) colTaxAmt = c;
                else if (colDebitAcc == -1 && (h.Contains("tk nợ") || h.Contains("nợ") || h == "tk no")) colDebitAcc = c;
                else if (colCreditAcc == -1 && (h.Contains("tk có") || h.Contains("có") || h == "tk co")) colCreditAcc = c;
                else if (colWarehouse == -1 && (h.Contains("kho") || h == "warehouse")) colWarehouse = c;
            }

            if (colName == -1) colName = Math.Min(1, maxCol);
            if (colAmount == -1 && maxCol >= 4) colAmount = Math.Min(5, maxCol);

            // 2. Đọc các dòng dữ liệu
            int lineNo = 1;
            for (int r = headerRow + 1; r <= maxRow; r++)
            {
                string name = colName >= 0 ? sheet.Cells[r, colName]?.DisplayText?.Trim() ?? "" : "";
                if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Tổng", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Cộng", StringComparison.OrdinalIgnoreCase))
                    continue;

                string unit = colUnit >= 0 ? sheet.Cells[r, colUnit]?.DisplayText?.Trim() ?? "Cái" : "Cái";
                double qty = 1;
                if (colQty >= 0 && double.TryParse(sheet.Cells[r, colQty]?.DisplayText?.Replace(",", "").Replace(".", "").Trim(), out var q))
                    qty = q;

                decimal price = 0;
                if (colPrice >= 0 && decimal.TryParse(sheet.Cells[r, colPrice]?.DisplayText?.Replace(",", "").Replace(".", "").Trim(), out var p))
                    price = p;

                decimal amount = 0;
                if (colAmount >= 0 && decimal.TryParse(sheet.Cells[r, colAmount]?.DisplayText?.Replace(",", "").Replace(".", "").Trim(), out var a))
                    amount = a;
                else if (price > 0 && qty > 0)
                    amount = price * (decimal)qty;

                decimal taxAmt = 0;
                if (colTaxAmt >= 0 && decimal.TryParse(sheet.Cells[r, colTaxAmt]?.DisplayText?.Replace(",", "").Replace(".", "").Trim(), out var t))
                    taxAmt = t;

                invoice.Details.Add(new TaxInvoiceDetailDto
                {
                    LineNo = lineNo++,
                    ItemName = name,
                    UnitName = unit,
                    Quantity = qty,
                    UnitPrice = price,
                    Amount = amount,
                    TaxAmount = taxAmt
                });
            }

            invoice.TotalAmountWithoutTax = invoice.Details.Sum(i => i.Amount);
            invoice.TotalTaxAmount = invoice.Details.Sum(i => i.TaxAmount);
            invoice.TotalAmount = invoice.TotalAmountWithoutTax + invoice.TotalTaxAmount;

            return invoice;
        }
    }
}
