using System;
using System.Threading;
using System.Threading.Tasks;
using NewaccNet.AI.Platform.Configuration;
using NewaccNet.AI.Platform.Registry;

namespace NewaccNet.AI.Platform.Pipeline
{
    internal sealed class RouteModelStep
    {
        private readonly AiPlatformOptions _options;
        private readonly SkillRegistry _skillRegistry;

        public RouteModelStep(AiPlatformOptions options, SkillRegistry skillRegistry)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _skillRegistry = skillRegistry ?? throw new ArgumentNullException(nameof(skillRegistry));
        }

        public Task<bool> ExecuteAsync(AiPipelineContext ctx, CancellationToken ct)
        {
            string profileName = "default";

            if (!string.IsNullOrWhiteSpace(ctx.Options.Profile) &&
                !string.Equals(ctx.Options.Profile, "default", StringComparison.OrdinalIgnoreCase))
            {
                profileName = ctx.Options.Profile;
            }
            else if (!string.IsNullOrWhiteSpace(ctx.SkillId))
            {
                var skill = _skillRegistry.GetSkill(ctx.SkillId);
                if (skill != null && !string.IsNullOrWhiteSpace(skill.Profile))
                {
                    profileName = skill.Profile;
                }
            }
            else if (ctx.Attachments != null && ctx.Attachments.Count > 0)
            {
                profileName = "vision";
            }

            var profile = _options.GetProfile(profileName);

            ctx.ResolvedProfile = profileName;
            ctx.ResolvedModel = profile.Model;
            ctx.ResolvedTemperature = profile.Temperature;
            ctx.ResolvedTimeout = ctx.Options.Timeout ?? TimeSpan.FromSeconds(profile.TimeoutSec);

            return Task.FromResult(true);
        }
    }
}
