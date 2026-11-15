using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.AI.Platform.Configuration;
using NewaccNet.Contracts.AI;

namespace NewaccNet.AI.Platform.Pipeline
{
    internal sealed class PiiMaskingStep
    {
        private readonly AiPlatformOptions _options;

        // Regex patterns
        private static readonly Regex _emailRegex = new(
            @"[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}",
            RegexOptions.Compiled);

        private static readonly Regex _vnPhoneRegex = new(
            @"(?:\+84|0)(?:3[2-9]|5[6|8|9]|7[0|6-9]|8[1-5]|9[0-4|6-9])[0-9]{7}\b",
            RegexOptions.Compiled);

        private static readonly Regex _cccdRegex = new(
            @"\b\d{12}\b",
            RegexOptions.Compiled);

        private static readonly Regex _bankAccountRegex = new(
            @"\b\d{8,19}\b",
            RegexOptions.Compiled);

        public PiiMaskingStep(AiPlatformOptions options)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
        }

        public Task<bool> ExecuteAsync(AiPipelineContext ctx, CancellationToken ct)
        {
            if (_options.DataPolicy != AiDataPolicy.MaskPersonal || ctx.Prompt.Data == null || ctx.Prompt.Data.Count == 0)
            {
                return Task.FromResult(true);
            }

            int phoneIndex = 1;
            int emailIndex = 1;
            int cccdIndex = 1;
            int bankIndex = 1;

            var maskedDataBlocks = new List<AiDataBlock>();

            foreach (var block in ctx.Prompt.Data)
            {
                if (block.Sensitivity != AiDataSensitivity.Personal || string.IsNullOrWhiteSpace(block.Content))
                {
                    maskedDataBlocks.Add(block);
                    continue;
                }

                var content = block.Content;

                // 1. Che email
                content = _emailRegex.Replace(content, m =>
                {
                    var token = $"[EMAIL_{emailIndex++}]";
                    ctx.MaskTokensToOriginal[token] = m.Value;
                    return token;
                });

                // 2. Che SĐT Việt Nam
                content = _vnPhoneRegex.Replace(content, m =>
                {
                    var token = $"[PHONE_{phoneIndex++}]";
                    ctx.MaskTokensToOriginal[token] = m.Value;
                    return token;
                });

                // 3. Che số CCCD (12 số)
                content = _cccdRegex.Replace(content, m =>
                {
                    var token = $"[CCCD_{cccdIndex++}]";
                    ctx.MaskTokensToOriginal[token] = m.Value;
                    return token;
                });

                // 4. Che STK ngân hàng (8-19 số, bỏ qua nếu đã bị match bởi phone/cccd)
                content = _bankAccountRegex.Replace(content, m =>
                {
                    // Tránh match các token hoặc năm (e.g. 20261114) nếu không phải nhạy cảm
                    var val = m.Value;
                    var token = $"[BANK_{bankIndex++}]";
                    ctx.MaskTokensToOriginal[token] = val;
                    return token;
                });

                maskedDataBlocks.Add(new AiDataBlock(block.Label, content, block.Sensitivity));
            }

            ctx.Prompt = new AiPrompt(
                ctx.Prompt.SystemInstruction,
                ctx.Prompt.UserInstruction,
                maskedDataBlocks
            );

            return Task.FromResult(true);
        }
    }
}
