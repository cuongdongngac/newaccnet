using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.AI.Platform.Gateway;
using NewaccNet.AI.Platform.Registry;
using NewaccNet.Contracts.AI;

namespace NewaccNet.AI.Platform.Pipeline
{
    internal sealed class InMemorySuggestionSink : ISuggestionSink
    {
        private readonly List<AiSuggestion> _suggestions = new();

        public void Add(AiSuggestion suggestion)
        {
            if (suggestion != null) _suggestions.Add(suggestion);
        }

        public IReadOnlyList<AiSuggestion> GetAll() => _suggestions.ToList();
    }

    internal sealed class ToolLoopStep
    {
        private readonly IAiGateway _gateway;
        private readonly ToolRegistry _toolRegistry;
        private readonly SkillRegistry _skillRegistry;

        public ToolLoopStep(IAiGateway gateway, ToolRegistry toolRegistry, SkillRegistry skillRegistry)
        {
            _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
            _toolRegistry = toolRegistry ?? throw new ArgumentNullException(nameof(toolRegistry));
            _skillRegistry = skillRegistry ?? throw new ArgumentNullException(nameof(skillRegistry));
        }

        public async Task<bool> ExecuteAsync(AiPipelineContext ctx, CancellationToken ct)
        {
            // Xác định danh sách tool khả dụng
            IEnumerable<string>? declaredToolNames = null;
            int maxRounds = ctx.Options.MaxToolRounds ?? 8;

            if (!string.IsNullOrWhiteSpace(ctx.SkillId))
            {
                var skill = _skillRegistry.GetSkill(ctx.SkillId);
                if (skill != null)
                {
                    declaredToolNames = skill.Tools;
                    if (!ctx.Options.MaxToolRounds.HasValue)
                    {
                        maxRounds = skill.MaxToolRounds;
                    }
                }
            }

            var availableTools = _toolRegistry.GetAvailableTools(ctx.Options.CallerId, declaredToolNames);
            var toolDefs = availableTools.Select(t => new GatewayToolDefinition
            {
                Name = t.Definition.Name,
                Description = t.Definition.Description,
                ParametersJsonSchema = t.Definition.ParametersJsonSchema
            }).ToList();

            var suggestionSink = ctx.Suggestions ?? new InMemorySuggestionSink();
            ctx.Suggestions = suggestionSink;

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(ctx.ResolvedTimeout);

            while (ctx.ToolRounds < maxRounds)
            {
                var request = new GatewayRequest
                {
                    Model = ctx.ResolvedModel,
                    Temperature = ctx.ResolvedTemperature,
                    JsonMode = true,
                    Messages = ctx.MessageHistory.ToList(),
                    Tools = toolDefs.Count > 0 ? toolDefs : null
                };

                GatewayResponse response;
                try
                {
                    response = await _gateway.SendAsync(request, cts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    ctx.Error = AiErrorKind.Timeout;
                    ctx.ErrorMessage = $"Thời gian gọi AI vượt quá giới hạn ({ctx.ResolvedTimeout.TotalSeconds:F0}s).";
                    return false;
                }
                catch (Exception ex)
                {
                    ctx.Error = AiErrorKind.ProviderError;
                    ctx.ErrorMessage = $"Lỗi từ nhà cung cấp mô hình AI: {ex.Message}";
                    return false;
                }

                ctx.PromptTokens += response.PromptTokens;
                ctx.CompletionTokens += response.CompletionTokens;

                // Nếu không có tool call, coi như hoàn thành vòng lặp
                if (response.ToolCalls == null || response.ToolCalls.Count == 0)
                {
                    ctx.RawOutput = response.Content;
                    return true;
                }

                // Ghi nhận message của trợ lý với các yêu cầu gọi tool
                ctx.MessageHistory.Add(GatewayMessage.Assistant(response.Content, response.ToolCalls.ToList()));
                ctx.ToolRounds++;

                // Thực thi từng tool call
                foreach (var tc in response.ToolCalls)
                {
                    var tool = _toolRegistry.GetTool(tc.Name);
                    if (tool == null || !_toolRegistry.IsAuthorized(ctx.Options.CallerId, tool))
                    {
                        var errJson = JsonSerializer.Serialize(new { error = $"Tool '{tc.Name}' không tồn tại hoặc không được phép gọi." });
                        ctx.MessageHistory.Add(GatewayMessage.Tool(tc.Id, tc.Name, errJson));
                        ctx.ToolTraceEntries.Add(new { tool = tc.Name, success = false, error = "Unauthorized" });
                        continue;
                    }

                    JsonElement argsElement;
                    try
                    {
                        using var argsDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(tc.Arguments) ? "{}" : tc.Arguments);
                        argsElement = argsDoc.RootElement.Clone();
                    }
                    catch
                    {
                        argsElement = JsonDocument.Parse("{}").RootElement.Clone();
                    }

                    var toolContext = new ToolCallContext
                    {
                        UserName = Environment.UserName,
                        CallerId = ctx.Options.CallerId,
                        DraftId = ctx.Options.CorrelationId,
                        Suggestions = suggestionSink
                    };

                    ToolResult result;
                    try
                    {
                        result = await tool.ExecuteAsync(argsElement, toolContext, cts.Token).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        result = new ToolResult(false, JsonSerializer.Serialize(new { error = ex.Message }), ex.Message);
                    }

                    ctx.MessageHistory.Add(GatewayMessage.Tool(tc.Id, tc.Name, result.Json));
                    ctx.ToolTraceEntries.Add(new
                    {
                        tool = tc.Name,
                        success = result.Ok,
                        resultLength = result.Json.Length
                    });
                }
            }

            // Hết số vòng lặp tối đa
            if (string.IsNullOrWhiteSpace(ctx.RawOutput))
            {
                var lastMsg = ctx.MessageHistory.LastOrDefault(m => m.Role == "assistant");
                ctx.RawOutput = lastMsg?.Content?.ToString() ?? string.Empty;
            }

            return true;
        }
    }
}
