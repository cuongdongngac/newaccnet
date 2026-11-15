using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.AI.Platform.Gateway;
using NewaccNet.Contracts.AI;

namespace NewaccNet.AI.Platform.Pipeline
{
    internal sealed class ValidateOutputStep
    {
        private readonly IAiGateway _gateway;

        public ValidateOutputStep(IAiGateway gateway)
        {
            _gateway = gateway ?? throw new ArgumentNullException(nameof(gateway));
        }

        public async Task<(bool Success, TOut? Value)> ExecuteAsync<TOut>(AiPipelineContext ctx, CancellationToken ct)
        {
            // Nếu đã có lỗi từ các bước trước thì không validate
            if (ctx.Error != AiErrorKind.None)
            {
                return (false, default);
            }

            // Trường hợp TOut là string
            if (typeof(TOut) == typeof(string))
            {
                return (true, (TOut)(object)ctx.RawOutput);
            }

            var cleanJson = OpenRouterAiGateway.StripMarkdownFences(ctx.RawOutput);

            // Thử parse lần 1
            if (TryParseJson<TOut>(cleanJson, out var value))
            {
                return (true, value);
            }

            // Thử lại 1 lần (Retry)
            ctx.MessageHistory.Add(GatewayMessage.User(
                "Phản hồi trước đó của bạn không thể giải mã thành cấu trúc JSON hợp lệ. " +
                "Vui lòng chỉ trả về chuỗi JSON thuần túy (không kèm lời giải thích, không bọc markdown fence)."));

            var retryRequest = new GatewayRequest
            {
                Model = ctx.ResolvedModel,
                Temperature = 0.0,
                JsonMode = true,
                Messages = ctx.MessageHistory
            };

            GatewayResponse retryResponse;
            try
            {
                retryResponse = await _gateway.SendAsync(retryRequest, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                ctx.Error = AiErrorKind.ProviderError;
                ctx.ErrorMessage = $"Lỗi khi thử lại (retry): {ex.Message}";
                return (false, default);
            }

            ctx.PromptTokens += retryResponse.PromptTokens;
            ctx.CompletionTokens += retryResponse.CompletionTokens;
            ctx.RawOutput = retryResponse.Content;

            var retryCleanJson = OpenRouterAiGateway.StripMarkdownFences(retryResponse.Content);
            if (TryParseJson<TOut>(retryCleanJson, out var retryValue))
            {
                return (true, retryValue);
            }

            ctx.Error = AiErrorKind.InvalidOutput;
            ctx.ErrorMessage = "Mô hình AI không trả về dữ liệu JSON hợp lệ sau 1 lần thử lại (retry).";
            return (false, default);
        }

        private static bool TryParseJson<TOut>(string json, out TOut? result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(json)) return false;

            try
            {
                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    AllowTrailingCommas = true
                };
                result = JsonSerializer.Deserialize<TOut>(json, options);
                return result != null;
            }
            catch
            {
                return false;
            }
        }
    }
}
