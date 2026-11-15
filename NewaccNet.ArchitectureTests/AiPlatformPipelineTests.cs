using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.AI.Platform;
using NewaccNet.AI.Platform.Configuration;
using NewaccNet.AI.Platform.Gateway;
using NewaccNet.AI.Platform.Registry;
using NewaccNet.Contracts.AI;
using Xunit;

namespace NewaccNet.ArchitectureTests
{
    internal sealed class FakeAiGateway : IAiGateway
    {
        private readonly Queue<Func<GatewayRequest, GatewayResponse>> _responses = new();
        public List<GatewayRequest> ReceivedRequests { get; } = new();

        public void EnqueueResponse(Func<GatewayRequest, GatewayResponse> handler)
        {
            _responses.Enqueue(handler);
        }

        public void EnqueueSimpleJson(string json, string model = "fake-model")
        {
            _responses.Enqueue(_ => new GatewayResponse
            {
                Content = json,
                PromptTokens = 10,
                CompletionTokens = 20,
                ModelUsed = model,
                FinishReason = "stop"
            });
        }

        public Task<GatewayResponse> SendAsync(GatewayRequest request, CancellationToken ct = default)
        {
            ReceivedRequests.Add(request);
            if (_responses.Count > 0)
            {
                var handler = _responses.Dequeue();
                return Task.FromResult(handler(request));
            }

            return Task.FromResult(new GatewayResponse
            {
                Content = "{}",
                PromptTokens = 5,
                CompletionTokens = 5,
                ModelUsed = request.Model,
                FinishReason = "stop"
            });
        }
    }

    public sealed class TestCallLogSink : IAiCallLogSink
    {
        public List<AiCallLogEntry> Entries { get; } = new();

        public Task WriteLogAsync(AiCallLogEntry entry, CancellationToken ct = default)
        {
            Entries.Add(entry);
            return Task.CompletedTask;
        }
    }

    public sealed class MockCalculatorTool : IAiTool
    {
        public bool WasCalled { get; private set; }
        public string LastArg { get; private set; } = string.Empty;

        public ToolDefinition Definition => new()
        {
            Name = "add_numbers",
            Description = "Cộng hai số",
            Access = ToolAccess.Read,
            ParametersJsonSchema = "{\"type\":\"object\",\"properties\":{\"a\":{\"type\":\"number\"},\"b\":{\"type\":\"number\"}}}",
            OwnerId = "core"
        };

        public Task<ToolResult> ExecuteAsync(JsonElement args, ToolCallContext ctx, CancellationToken ct)
        {
            WasCalled = true;
            LastArg = args.ToString();
            double a = args.TryGetProperty("a", out var pa) ? pa.GetDouble() : 0;
            double b = args.TryGetProperty("b", out var pb) ? pb.GetDouble() : 0;
            return Task.FromResult(new ToolResult(true, JsonSerializer.Serialize(new { sum = a + b })));
        }
    }

    public sealed class SampleSuggestionDto
    {
        public string AccountId { get; set; } = string.Empty;
        public string PartnerName { get; set; } = string.Empty;
    }

    public class AiPlatformPipelineTests
    {
        [Fact]
        public async Task AiService_WhenDisabled_ShouldReturn_DisabledError()
        {
            var options = new AiPlatformOptions
            {
                Enabled = false,
                ApiKey = "fake-key"
            };
            var gateway = new FakeAiGateway();
            var logSink = new TestCallLogSink();
            using var aiService = new AiService(options, gateway: gateway, logSink: logSink);

            var prompt = new AiPrompt("System", "User", null);
            var result = await aiService.CompleteStructuredAsync<string>(prompt);

            Assert.False(result.Success);
            Assert.Equal(AiErrorKind.Disabled, result.Error);
            Assert.Contains("tắt", result.ErrorMessage);
            Assert.Single(logSink.Entries);
            Assert.Equal(AiErrorKind.Disabled, logSink.Entries[0].ResultKind);
        }

        [Fact]
        public async Task AiService_WhenNoCloudPolicy_ShouldReturn_PolicyDenied()
        {
            var options = new AiPlatformOptions
            {
                Enabled = true,
                ApiKey = "fake-key",
                DataPolicy = AiDataPolicy.NoCloud
            };
            var gateway = new FakeAiGateway();
            var logSink = new TestCallLogSink();
            using var aiService = new AiService(options, gateway: gateway, logSink: logSink);

            var prompt = new AiPrompt("System", "User", null);
            var result = await aiService.CompleteStructuredAsync<string>(prompt);

            Assert.False(result.Success);
            Assert.Equal(AiErrorKind.PolicyDenied, result.Error);
            Assert.Contains("NoCloud", result.ErrorMessage);
            Assert.Single(logSink.Entries);
        }

        [Fact]
        public async Task AiService_PiiMasking_ShouldMask_SensitiveData_InPersonalBlock()
        {
            var options = new AiPlatformOptions
            {
                Enabled = true,
                ApiKey = "fake-key",
                DataPolicy = AiDataPolicy.MaskPersonal
            };
            var gateway = new FakeAiGateway();
            var logSink = new TestCallLogSink();

            // Gateway trả về raw string chứa đúng token che
            gateway.EnqueueResponse(req =>
            {
                // Kiểm tra nội dung gửi tới gateway đã được che
                var userMsg = req.Messages.Find(m => m.Role == "user")?.Content?.ToString() ?? "";
                Assert.DoesNotContain("0912345678", userMsg);
                Assert.DoesNotContain("accountant@newacc.vn", userMsg);
                Assert.DoesNotContain("001234567890", userMsg);
                Assert.Contains("[PHONE_1]", userMsg);
                Assert.Contains("[EMAIL_1]", userMsg);
                Assert.Contains("[CCCD_1]", userMsg);

                return new GatewayResponse
                {
                    Content = "Liên hệ với [PHONE_1] qua email [EMAIL_1]",
                    PromptTokens = 50,
                    CompletionTokens = 20,
                    ModelUsed = req.Model
                };
            });

            using var aiService = new AiService(options, gateway: gateway, logSink: logSink);

            var dataBlocks = new List<AiDataBlock>
            {
                new("personal_info", "SĐT: 0912345678, Email: accountant@newacc.vn, CCCD: 001234567890", AiDataSensitivity.Personal),
                new("company_info", "Công ty TNHH Mẫu - MST: 0101234567", AiDataSensitivity.Business)
            };

            var prompt = new AiPrompt("System instruction", "User instruction", dataBlocks);
            var result = await aiService.CompleteStructuredAsync<string>(prompt);

            Assert.True(result.Success);
            // Sau khi Unmask, kết quả trả về người dùng phải được phục hồi
            Assert.Equal("Liên hệ với 0912345678 qua email accountant@newacc.vn", result.Value);
        }

        [Fact]
        public async Task AiService_ToolLoop_ShouldExecuteTool_AndReturnFinalOutput()
        {
            var options = new AiPlatformOptions
            {
                Enabled = true,
                ApiKey = "fake-key"
            };
            var gateway = new FakeAiGateway();
            var logSink = new TestCallLogSink();
            var toolRegistry = new ToolRegistry();
            var calcTool = new MockCalculatorTool();
            toolRegistry.Register(calcTool);

            // Vòng 1: Gateway yêu cầu gọi tool "add_numbers"
            gateway.EnqueueResponse(req => new GatewayResponse
            {
                Content = "",
                ToolCalls = new List<GatewayToolCall>
                {
                    new() { Id = "call_1", Name = "add_numbers", Arguments = "{\"a\":15,\"b\":25}" }
                },
                PromptTokens = 30,
                CompletionTokens = 15,
                ModelUsed = "fake-model",
                FinishReason = "tool_calls"
            });

            // Vòng 2: Sau khi có kết quả tool, Gateway trả lời JSON cuối cùng
            gateway.EnqueueSimpleJson("{\"AccountId\":\"1561\",\"PartnerName\":\"NCC ABC\"}");

            using var aiService = new AiService(options, toolRegistry: toolRegistry, gateway: gateway, logSink: logSink);

            var prompt = new AiPrompt("System", "User", null);
            var result = await aiService.CompleteStructuredAsync<SampleSuggestionDto>(prompt);

            Assert.True(result.Success);
            Assert.NotNull(result.Value);
            Assert.Equal("1561", result.Value.AccountId);
            Assert.Equal("NCC ABC", result.Value.PartnerName);
            Assert.True(calcTool.WasCalled);
            Assert.Single(logSink.Entries);
            Assert.Equal(1, logSink.Entries[0].ToolRounds);
            Assert.NotNull(logSink.Entries[0].ToolTrace);
        }

        [Fact]
        public async Task AiService_ValidateOutput_ShouldRetry_AndReturn_InvalidOutput_OnConsecutiveFailure()
        {
            var options = new AiPlatformOptions
            {
                Enabled = true,
                ApiKey = "fake-key"
            };
            var gateway = new FakeAiGateway();
            var logSink = new TestCallLogSink();

            // Lần 1: Trả về text rác không phải JSON
            gateway.EnqueueResponse(_ => new GatewayResponse
            {
                Content = "Day la van ban binh thuong, khong phai JSON.",
                PromptTokens = 10,
                CompletionTokens = 10,
                ModelUsed = "fake"
            });

            // Lần 2 (Retry): Vẫn trả về rác
            gateway.EnqueueResponse(_ => new GatewayResponse
            {
                Content = "Van la van ban binh thuong.",
                PromptTokens = 10,
                CompletionTokens = 10,
                ModelUsed = "fake"
            });

            using var aiService = new AiService(options, gateway: gateway, logSink: logSink);

            var prompt = new AiPrompt("System", "User", null);
            var result = await aiService.CompleteStructuredAsync<SampleSuggestionDto>(prompt);

            Assert.False(result.Success);
            Assert.Equal(AiErrorKind.InvalidOutput, result.Error);
            Assert.Contains("JSON", result.ErrorMessage);
            Assert.Equal(2, gateway.ReceivedRequests.Count); // 1 lần ban đầu + 1 lần retry
            Assert.Single(logSink.Entries);
            Assert.Equal(AiErrorKind.InvalidOutput, logSink.Entries[0].ResultKind);
        }

        [Fact]
        public void SkillRegistry_ShouldParseYamlFrontmatter_AndMarkdownBody()
        {
            var markdown = @"---
id: test-mapping-skill
version: 2.1.0
owner: core
draftType: PurchaseInvoice
profile: reasoning
tools: [search_partners, suggest_field]
maxToolRounds: 5
outputSchema: AiSuggestionBatch
---
# Hướng dẫn chi tiết
Bước 1: Tra cứu nhà cung cấp.
Bước 2: Đề xuất tài khoản.
";

            var skill = SkillRegistry.ParseMarkdown(markdown);

            Assert.Equal("test-mapping-skill", skill.Id);
            Assert.Equal("2.1.0", skill.Version);
            Assert.Equal("core", skill.Owner);
            Assert.Equal("PurchaseInvoice", skill.DraftType);
            Assert.Equal("reasoning", skill.Profile);
            Assert.Equal(2, skill.Tools.Count);
            Assert.Contains("search_partners", skill.Tools);
            Assert.Contains("suggest_field", skill.Tools);
            Assert.Equal(5, skill.MaxToolRounds);
            Assert.Equal("AiSuggestionBatch", skill.OutputSchema);
            Assert.Contains("Bước 1: Tra cứu nhà cung cấp", skill.Instructions);
        }
    }
}
