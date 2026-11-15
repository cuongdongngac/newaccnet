using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.Contracts.AI;

namespace NewaccNet.AI.Platform.Pipeline
{
    internal sealed class AuditLogStep
    {
        private readonly IAiCallLogSink _sink;

        public AuditLogStep(IAiCallLogSink sink)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        }

        public async Task ExecuteAsync(AiPipelineContext ctx, CancellationToken ct)
        {
            try
            {
                string? toolTraceJson = null;
                if (ctx.ToolTraceEntries.Count > 0)
                {
                    toolTraceJson = JsonSerializer.Serialize(ctx.ToolTraceEntries);
                }

                var entry = new AiCallLogEntry
                {
                    CallId = ctx.CallId,
                    CreatedAt = ctx.StartTime,
                    UserName = Environment.UserName,
                    CallerId = ctx.Options.CallerId,
                    SkillId = ctx.SkillId,
                    Profile = ctx.ResolvedProfile,
                    ModelUsed = ctx.ResolvedModel,
                    CorrelationId = ctx.Options.CorrelationId,
                    PromptTokens = ctx.PromptTokens,
                    CompletionTokens = ctx.CompletionTokens,
                    ToolRounds = ctx.ToolRounds,
                    DurationMs = ctx.Stopwatch.ElapsedMilliseconds,
                    ResultKind = ctx.Error,
                    ToolTrace = toolTraceJson
                };

                await _sink.WriteLogAsync(entry, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[AuditLogStep] Không thể ghi nhật ký AI: {ex.Message}");
            }
        }
    }
}
