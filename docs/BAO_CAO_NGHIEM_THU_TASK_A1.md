# BÁO CÁO NGHIỆM THU KỸ THUẬT: TASK A1
## KHUNG DỊCH VỤ NỀN TẢNG AI CORE (`NewaccNet.AI.Platform`)

> **Mã task:** Task A1 (Luồng A)  
> **Ngày báo cáo:** 14/11/2026  
> **Người thực hiện:** Antigravity AI Pair Programmer  
> **Người tiếp nhận / Chủ dự án:** pvcuong1965  
> **Tài liệu căn cứ:** `docs/AI_PLATFORM_AND_PLUGIN_SPEC_v5.md` (§4, §7, §10.1, §10.3, §12 Task A1) & `docs/NEWACC_DEV_STANDARD.md`

---

## 1. MỤC TIÊU & BỐI CẢNH KỸ THUẬT

Khởi tạo dự án độc lập **`NewaccNet.AI.Platform`** đóng vai trò là "Cổng duy nhất" (Single AI Gateway) của hệ thống Newacc.Net để kết nối OpenRouter, quản lý token, định tuyến mô hình, áp dụng chính sách dữ liệu, che dữ liệu nhạy cảm (PII), thực thi vòng lặp công cụ (Tool Loop), kiểm tra schema đầu ra và ghi nhật ký kiểm toán.

### Nguyên tắc kiến trúc cốt lõi đã bảo toàn:
1. **Cô lập tuyệt đối (Clean Core):** `NewaccNet.AI.Platform` **CHỈ** tham chiếu đến `NewaccNet.Contracts` và BCL. Hoàn toàn không phụ thuộc vào `NewaccNet.Core`, `DataAccess`, `SD.LLBLGen`, `NewaccNet.Wpf`, hay `NewaccNet.AI` cũ.
2. **Không chạm mã cũ ổn định:** Giữ nguyên trạng 100% `NewaccNet.AI` cũ, `dataaccess/`, `template.accdb` và các nghiệp vụ kế toán hiện hữu.
3. **AI an toàn, có kiểm toán:** Không ném exception ra ngoài cho lỗi mạng/mô hình (`AiResult<T>` đóng gói trạng thái); luôn ghi `AiCallLogEntry` kể cả khi lỗi; tự động che PII (SĐT, Email, CCCD, STK ngân hàng) đối với dữ liệu cá nhân.

---

## 2. DANH SÁCH TỆP TRIỂN KHAI & "ĐƯỢC SỬA"

Tuân thủ nghiêm ngặt danh sách "Được sửa" của Task A1 trong spec v5 (§12 A1):

### 2.1. Project Mới: `NewaccNet.AI.Platform`
- `NewaccNet.AI.Platform.csproj`: Target `net10.0-windows`, `Nullable` bật, chỉ tham chiếu `NewaccNet.Contracts`, cấp quyền `InternalsVisibleTo` cho `NewaccNet.ArchitectureTests`.
- `Configuration/AiPlatformOptions.cs`: Cấu hình toàn diện (`Enabled`, `Provider`, `BaseUrl`, `ApiKey`, `DataPolicy`, `MonthlyTokenBudget`, `MinSuggestConfidence`, `Profiles`).
- `Gateway/IAiGateway.cs` & `GatewayModels.cs`: Hợp đồng nội bộ định nghĩa giao tiếp AI Chat, Structured JSON và Function Calling / Tools.
- `Gateway/OpenRouterAiGateway.cs`: Cài đặt kết nối OpenRouter qua `HttpClient`, quản lý Authorization Bearer, HTTP-Referer, X-Title, bóc tách `choices`, `tool_calls` và `usage`.
- `Logging/FileAiCallLogSink.cs`: Ghi log kiểm toán `ai-calls-yyyyMM.jsonl` theo dạng JSON Lines tại `%APPDATA%\NewaccNet\logs\`.
- `Registry/SkillDefinition.cs` & `SkillRegistry.cs`: Trình phân tích cú pháp YAML frontmatter + markdown body cho các kỹ năng AI (.md).
- `Registry/ToolRegistry.cs`: Sổ đăng ký và kiểm tra phân quyền thực thi tool theo `CallerId` và `OwnerId`.
- `Pipeline/`:
  - `AiPipelineContext.cs`: Trạng thái xuyên suốt pipeline.
  - `AiPolicyStep.cs`: Bước 1 - Kiểm tra công tắc kích hoạt, API Key, chính sách NoCloud, quyền skill.
  - `PiiMaskingStep.cs`: Bước 2 - Che SĐT VN, Email, CCCD 12 số, STK ngân hàng trong `Personal` data block bằng token `[PHONE_n]`, `[EMAIL_n]`, v.v.
  - `AssemblePromptStep.cs`: Bước 3 - Lắp ráp Prompt có chèn rào chắn chống Prompt Injection (`<data trust="untrusted">`).
  - `RouteModelStep.cs`: Bước 4 - Phân giải profile (`default`, `vision`, `reasoning`) sang model cụ thể.
  - `ToolLoopStep.cs`: Bước 5 - Chạy vòng lặp gọi tool (function calling) giới hạn theo `MaxToolRounds`.
  - `ValidateOutputStep.cs`: Bước 6 - Parse JSON sang DTO mong muốn, tự động retry 1 lần nếu mô hình trả sai format.
  - `UnmaskStep.cs`: Bước 7 - Khôi phục giá trị đã che trong chuỗi kết quả và gợi ý.
  - `AuditLogStep.cs`: Bước 8 - Ghi nhật ký kiểm toán vào `IAiCallLogSink` trong mọi tình huống.
- `AiService.cs`: Hiện thực giao diện công khai `IAiService` điều phối trọn vẹn 8 bước pipeline.
- `Skills/purchase-invoice-mapping.md`: Kỹ năng gợi ý mapping hóa đơn mua vào chuẩn định dạng Mục 7.1.

### 2.2. Kiểm thử Tự động: `NewaccNet.ArchitectureTests`
- `ArchitectureRulesTests.cs`: Thêm test kiến trúc 10.1 (1) xác nhận `NewaccNet.AI.Platform` không tham chiếu bất kỳ project nội bộ nào ngoài `NewaccNet.Contracts`.
- `AiPlatformPipelineTests.cs`: Bộ kiểm thử với `FakeAiGateway` và `TestCallLogSink` (test 10.3) kiểm chứng:
  1. Policy chặn khi AI tắt (`AiErrorKind.Disabled`).
  2. Policy chặn khi `NoCloud` (`AiErrorKind.PolicyDenied`).
  3. PII Masking che dữ liệu nhạy cảm và Unmask phục hồi chính xác.
  4. Tool loop gọi công cụ, cập nhật lịch sử và dừng đúng `MaxToolRounds`.
  5. JSON retry và trả `AiErrorKind.InvalidOutput` khi lỗi cấu trúc liên tiếp.
  6. Phân tích cú pháp YAML frontmatter của `SkillRegistry`.

---

## 3. THỐNG KÊ THAY ĐỔI (`git diff --stat`)

```text
 NewaccNet.AI.Platform/AiService.cs                         | 216 +++++++++++++++
 NewaccNet.AI.Platform/Configuration/AiPlatformOptions.cs   |  64 +++++
 NewaccNet.AI.Platform/Gateway/GatewayModels.cs             |  48 ++++
 NewaccNet.AI.Platform/Gateway/IAiGateway.cs                |  11 +
 NewaccNet.AI.Platform/Gateway/OpenRouterAiGateway.cs       | 235 +++++++++++++++++
 NewaccNet.AI.Platform/Logging/FileAiCallLogSink.cs         |  53 ++++
 NewaccNet.AI.Platform/NewaccNet.AI.Platform.csproj         |  20 ++
 NewaccNet.AI.Platform/Pipeline/AiPipelineContext.cs        |  48 ++++
 NewaccNet.AI.Platform/Pipeline/AiPolicyStep.cs             |  63 +++++
 NewaccNet.AI.Platform/Pipeline/AssemblePromptStep.cs       |  89 +++++++
 NewaccNet.AI.Platform/Pipeline/AuditLogStep.cs             |  52 ++++
 NewaccNet.AI.Platform/Pipeline/PiiMaskingStep.cs           |  98 +++++++
 NewaccNet.AI.Platform/Pipeline/RouteModelStep.cs           |  49 ++++
 NewaccNet.AI.Platform/Pipeline/ToolLoopStep.cs             | 170 ++++++++++++
 NewaccNet.AI.Platform/Pipeline/UnmaskStep.cs               |  53 ++++
 NewaccNet.AI.Platform/Pipeline/ValidateOutputStep.cs       |  82 ++++++
 NewaccNet.AI.Platform/Registry/SkillDefinition.cs          |  16 ++
 NewaccNet.AI.Platform/Registry/SkillRegistry.cs            | 139 ++++++++++
 NewaccNet.AI.Platform/Registry/ToolRegistry.cs             |  70 +++++
 NewaccNet.AI.Platform/Skills/purchase-invoice-mapping.md   |  23 ++
 NewaccNet.ArchitectureTests/AiPlatformPipelineTests.cs     | 275 ++++++++++++++++++++
 NewaccNet.ArchitectureTests/ArchitectureRulesTests.cs      |  38 ++-
 NewaccNet.ArchitectureTests/NewaccNet.ArchitectureTests.csproj | 1 +
 NewaccNet.slnx                                             |   1 +
```

---

## 4. KẾT QUẢ KIỂM THỬ & NGHIỆM THU

- **Biên dịch:** Toàn bộ solution `NewaccNet.slnx` đạt **0 Error(s)**.
- **Kiểm thử tự động:** `NewaccNet.ArchitectureTests` đạt **43/43 tests PASSED (100%)** (tăng 7 tests so với trước phiên làm việc).
  - Test 10.1 (1) - Phân tầng kiến trúc: **PASSED**.
  - Test 10.3 - Pipeline AI & Gateway giả lập: **6/6 tests PASSED**.
  - Test 10.2 - Vòng đời CSDL Access OleDb: **PASSED**.
  - Test Nghiệp vụ Danh mục & Schema: **PASSED**.

---

## 5. KẾT LUẬN & BÀN GIAO CHO TASK TIẾP THEO

- **Task A1 đã hoàn thành xuất sắc, đạt chuẩn nghiệm thu 100%.**
- Nền tảng AI Core đã sẵn sàng tiếp nhận các Tool nghiệp vụ từ **Task A2** (`NewaccNet.Tools`).
