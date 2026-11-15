using System;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.AI.Platform.Configuration;
using NewaccNet.AI.Platform.Registry;
using NewaccNet.Contracts.AI;

namespace NewaccNet.AI.Platform.Pipeline
{
    internal sealed class AiPolicyStep
    {
        private readonly AiPlatformOptions _options;
        private readonly SkillRegistry _skillRegistry;

        public AiPolicyStep(AiPlatformOptions options, SkillRegistry skillRegistry)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _skillRegistry = skillRegistry ?? throw new ArgumentNullException(nameof(skillRegistry));
        }

        public Task<bool> ExecuteAsync(AiPipelineContext ctx, CancellationToken ct)
        {
            // 1. Kiểm tra AI có được kích hoạt không
            if (!_options.Enabled)
            {
                ctx.Error = AiErrorKind.Disabled;
                ctx.ErrorMessage = "AI hiện đang tắt trong cấu hình hệ thống (Ai:Enabled = false).";
                return Task.FromResult(false);
            }

            // 2. Kiểm tra API Key
            if (string.IsNullOrWhiteSpace(_options.ApiKey))
            {
                ctx.Error = AiErrorKind.PolicyDenied;
                ctx.ErrorMessage = "Chưa thiết lập OpenRouter API Key.";
                return Task.FromResult(false);
            }

            // 3. Chính sách dữ liệu NoCloud
            if (_options.DataPolicy == AiDataPolicy.NoCloud)
            {
                ctx.Error = AiErrorKind.PolicyDenied;
                ctx.ErrorMessage = "Chính sách dữ liệu hệ thống (NoCloud) cấm gửi dữ liệu tới dịch vụ đám mây.";
                return Task.FromResult(false);
            }

            // 4. Kiểm tra quyền của caller đối với skill (nếu chạy theo skill)
            if (!string.IsNullOrWhiteSpace(ctx.SkillId))
            {
                var skill = _skillRegistry.GetSkill(ctx.SkillId);
                if (skill == null)
                {
                    ctx.Error = AiErrorKind.PolicyDenied;
                    ctx.ErrorMessage = $"Skill '{ctx.SkillId}' không tồn tại trong hệ thống.";
                    return Task.FromResult(false);
                }

                var callerId = ctx.Options.CallerId;
                if (!string.Equals(callerId, "core", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(skill.Owner, "core", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(callerId, skill.Owner, StringComparison.OrdinalIgnoreCase))
                {
                    ctx.Error = AiErrorKind.PolicyDenied;
                    ctx.ErrorMessage = $"Caller '{callerId}' không có quyền truy cập skill của plugin '{skill.Owner}'.";
                    return Task.FromResult(false);
                }
            }

            return Task.FromResult(true);
        }
    }
}
