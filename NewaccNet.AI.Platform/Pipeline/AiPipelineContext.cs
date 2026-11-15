using System;
using System.Collections.Generic;
using System.Diagnostics;
using NewaccNet.AI.Platform.Configuration;
using NewaccNet.AI.Platform.Gateway;
using NewaccNet.Contracts.AI;

namespace NewaccNet.AI.Platform.Pipeline
{
    internal sealed class AiPipelineContext
    {
        public string CallId { get; } = Guid.NewGuid().ToString("D");
        public Stopwatch Stopwatch { get; } = Stopwatch.StartNew();
        public DateTime StartTime { get; } = DateTime.UtcNow;

        // Input
        public AiPrompt Prompt { get; set; }
        public AiCallOptions Options { get; set; }
        public string? SkillId { get; set; }
        public IReadOnlyList<AiAttachment>? Attachments { get; set; }
        public ISuggestionSink? Suggestions { get; set; }

        // Masking state
        public Dictionary<string, string> MaskTokensToOriginal { get; } = new(StringComparer.Ordinal);

        // Routing & Execution
        public string ResolvedProfile { get; set; } = "default";
        public string ResolvedModel { get; set; } = string.Empty;
        public double ResolvedTemperature { get; set; } = 0.1;
        public TimeSpan ResolvedTimeout { get; set; } = TimeSpan.FromSeconds(60);

        // Tool trace & History
        public List<GatewayMessage> MessageHistory { get; } = new();
        public List<object> ToolTraceEntries { get; } = new();
        public int ToolRounds { get; set; }
        public int PromptTokens { get; set; }
        public int CompletionTokens { get; set; }

        // Final response
        public string RawOutput { get; set; } = string.Empty;
        public AiErrorKind Error { get; set; } = AiErrorKind.None;
        public string? ErrorMessage { get; set; }

        public AiPipelineContext(AiPrompt prompt, AiCallOptions? options = null)
        {
            Prompt = prompt ?? throw new ArgumentNullException(nameof(prompt));
            Options = options ?? new AiCallOptions();
        }
    }
}
