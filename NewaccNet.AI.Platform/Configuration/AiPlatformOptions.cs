using System;
using System.Collections.Generic;

namespace NewaccNet.AI.Platform.Configuration
{
    public enum AiDataPolicy
    {
        NoCloud,
        MaskPersonal,
        AllowAll
    }

    public sealed class AiProfileOptions
    {
        public string Model { get; set; } = string.Empty;
        public double Temperature { get; set; } = 0.1;
        public int TimeoutSec { get; set; } = 60;
    }

    public sealed class AiPlatformOptions
    {
        public const string DefaultBaseUrl = "https://openrouter.ai/api/v1";

        public bool Enabled { get; set; } = false;
        public string Provider { get; set; } = "OpenRouter";
        public string BaseUrl { get; set; } = DefaultBaseUrl;
        public string? ApiKey { get; set; }
        public string HttpReferer { get; set; } = "https://newacc.vn";
        public string AppTitle { get; set; } = "Newacc.Net AI Platform";
        public AiDataPolicy DataPolicy { get; set; } = AiDataPolicy.MaskPersonal;
        public long MonthlyTokenBudget { get; set; } = 2_000_000;
        public double MinSuggestConfidence { get; set; } = 0.6;
        public bool AutoApplyThreshold { get; set; } = false;
        public bool DebugLogPayload { get; set; } = false;
        public string CallLog { get; set; } = "File"; // "File" | "Db"

        public Dictionary<string, AiProfileOptions> Profiles { get; set; } = new(StringComparer.OrdinalIgnoreCase)
        {
            ["default"] = new() { Model = "google/gemini-2.5-flash", Temperature = 0.1, TimeoutSec = 60 },
            ["vision"] = new() { Model = "google/gemini-2.5-flash", Temperature = 0.0, TimeoutSec = 90 },
            ["reasoning"] = new() { Model = "deepseek/deepseek-r1", Temperature = 0.2, TimeoutSec = 120 }
        };

        public AiProfileOptions GetProfile(string? profileName)
        {
            var key = string.IsNullOrWhiteSpace(profileName) ? "default" : profileName;
            if (Profiles.TryGetValue(key, out var profile) && !string.IsNullOrWhiteSpace(profile.Model))
            {
                return profile;
            }

            if (Profiles.TryGetValue("default", out var defaultProfile) && !string.IsNullOrWhiteSpace(defaultProfile.Model))
            {
                return defaultProfile;
            }

            return new AiProfileOptions
            {
                Model = "google/gemini-2.5-flash",
                Temperature = 0.1,
                TimeoutSec = 60
            };
        }
    }
}
