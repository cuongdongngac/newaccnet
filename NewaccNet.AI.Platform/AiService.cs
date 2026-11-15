using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.AI.Platform.Configuration;
using NewaccNet.AI.Platform.Gateway;
using NewaccNet.AI.Platform.Logging;
using NewaccNet.AI.Platform.Pipeline;
using NewaccNet.AI.Platform.Registry;
using NewaccNet.Contracts.AI;

namespace NewaccNet.AI.Platform
{
    public sealed class AiService : IAiService, IDisposable
    {
        private readonly AiPlatformOptions _options;
        private readonly SkillRegistry _skillRegistry;
        private readonly ToolRegistry _toolRegistry;
        private readonly IAiGateway _gateway;
        private readonly IAiCallLogSink _logSink;
        private readonly bool _ownsGateway;

        public bool IsEnabled => _options.Enabled;

        public SkillRegistry Skills => _skillRegistry;
        public ToolRegistry Tools => _toolRegistry;

        public AiService(
            AiPlatformOptions options,
            SkillRegistry? skillRegistry = null,
            ToolRegistry? toolRegistry = null,
            IAiCallLogSink? logSink = null)
            : this(options, skillRegistry, toolRegistry, gateway: null, logSink)
        {
        }

        internal AiService(
            AiPlatformOptions options,
            SkillRegistry? skillRegistry = null,
            ToolRegistry? toolRegistry = null,
            IAiGateway? gateway = null,
            IAiCallLogSink? logSink = null)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _skillRegistry = skillRegistry ?? new SkillRegistry();
            _toolRegistry = toolRegistry ?? new ToolRegistry();

            if (gateway != null)
            {
                _gateway = gateway;
                _ownsGateway = false;
            }
            else
            {
                _gateway = new OpenRouterAiGateway(_options);
                _ownsGateway = true;
            }

            _logSink = logSink ?? new FileAiCallLogSink();
        }

        public void Dispose()
        {
            if (_ownsGateway && _gateway is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }

        public async Task<AiResult<TOut>> RunSkillAsync<TIn, TOut>(
            string skillId,
            TIn input,
            AiCallOptions? options = null,
            CancellationToken ct = default)
        {
            options ??= new AiCallOptions();

            var skill = _skillRegistry.GetSkill(skillId);
            if (skill == null)
            {
                return new AiResult<TOut>
                {
                    Success = false,
                    Error = AiErrorKind.PolicyDenied,
                    ErrorMessage = $"Không tìm thấy skill '{skillId}' trong hệ thống."
                };
            }

            // Chuyển đổi input thành AiPrompt
            AiPrompt prompt;
            if (input is AiPrompt p)
            {
                prompt = p;
            }
            else
            {
                var inputJson = input is string strInput ? strInput : JsonSerializer.Serialize(input);
                prompt = new AiPrompt(
                    SystemInstruction: skill.Instructions,
                    UserInstruction: "Thực hiện xử lý nghiệp vụ theo quy định của skill và dữ liệu đầu vào.",
                    Data: new List<AiDataBlock>
                    {
                        new("skill_input", inputJson, AiDataSensitivity.Business)
                    }
                );
            }

            var ctx = new AiPipelineContext(prompt, options)
            {
                SkillId = skillId
            };

            return await ExecutePipelineAsync<TOut>(ctx, ct).ConfigureAwait(false);
        }

        public async Task<AiResult<TOut>> CompleteStructuredAsync<TOut>(
            AiPrompt prompt,
            AiCallOptions? options = null,
            CancellationToken ct = default)
        {
            var ctx = new AiPipelineContext(prompt, options);
            return await ExecutePipelineAsync<TOut>(ctx, ct).ConfigureAwait(false);
        }

        public async Task<AiResult<TOut>> ExtractFromDocumentAsync<TOut>(
            AiPrompt prompt,
            IReadOnlyList<AiAttachment> attachments,
            AiCallOptions? options = null,
            CancellationToken ct = default)
        {
            var ctx = new AiPipelineContext(prompt, options)
            {
                Attachments = attachments
            };
            return await ExecutePipelineAsync<TOut>(ctx, ct).ConfigureAwait(false);
        }

        private async Task<AiResult<TOut>> ExecutePipelineAsync<TOut>(AiPipelineContext ctx, CancellationToken ct)
        {
            var policyStep = new AiPolicyStep(_options, _skillRegistry);
            var maskingStep = new PiiMaskingStep(_options);
            var assembleStep = new AssemblePromptStep(_skillRegistry);
            var routeStep = new RouteModelStep(_options, _skillRegistry);
            var toolLoopStep = new ToolLoopStep(_gateway, _toolRegistry, _skillRegistry);
            var validateStep = new ValidateOutputStep(_gateway);
            var unmaskStep = new UnmaskStep();
            var logStep = new AuditLogStep(_logSink);

            TOut? outputValue = default;

            try
            {
                // ① Policy
                if (!await policyStep.ExecuteAsync(ctx, ct).ConfigureAwait(false))
                {
                    return BuildResult(ctx, outputValue);
                }

                // ② Masking
                if (!await maskingStep.ExecuteAsync(ctx, ct).ConfigureAwait(false))
                {
                    return BuildResult(ctx, outputValue);
                }

                // ③ Assemble
                if (!await assembleStep.ExecuteAsync(ctx, ct).ConfigureAwait(false))
                {
                    return BuildResult(ctx, outputValue);
                }

                // ④ Route
                if (!await routeStep.ExecuteAsync(ctx, ct).ConfigureAwait(false))
                {
                    return BuildResult(ctx, outputValue);
                }

                // ⑤ Call + Tool Loop
                if (!await toolLoopStep.ExecuteAsync(ctx, ct).ConfigureAwait(false))
                {
                    return BuildResult(ctx, outputValue);
                }

                // ⑥ Validate
                var (valid, value) = await validateStep.ExecuteAsync<TOut>(ctx, ct).ConfigureAwait(false);
                if (!valid)
                {
                    return BuildResult<TOut>(ctx, default);
                }
                outputValue = value;

                // ⑦ Unmask
                await unmaskStep.ExecuteAsync(ctx, ref outputValue, ct).ConfigureAwait(false);
            }
            finally
            {
                // ⑧ Log (luôn chạy kể cả khi lỗi)
                await logStep.ExecuteAsync(ctx, ct).ConfigureAwait(false);
            }

            return BuildResult(ctx, outputValue);
        }

        private static AiResult<TOut> BuildResult<TOut>(AiPipelineContext ctx, TOut? value)
        {
            return new AiResult<TOut>
            {
                Success = ctx.Error == AiErrorKind.None,
                Value = value,
                Error = ctx.Error,
                ErrorMessage = ctx.ErrorMessage,
                CallId = ctx.CallId,
                ModelUsed = ctx.ResolvedModel,
                PromptTokens = ctx.PromptTokens,
                CompletionTokens = ctx.CompletionTokens
            };
        }
    }
}
