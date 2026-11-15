using System.Collections.Generic;

namespace NewaccNet.AI.Platform.Gateway
{
    internal sealed class GatewayToolCall
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Arguments { get; set; } = string.Empty;
    }

    internal sealed class GatewayMessage
    {
        public string Role { get; set; } = "user"; // "system", "user", "assistant", "tool"
        public object? Content { get; set; }
        public string? Name { get; set; }
        public string? ToolCallId { get; set; }
        public List<GatewayToolCall>? ToolCalls { get; set; }

        public static GatewayMessage System(string text) => new() { Role = "system", Content = text };
        public static GatewayMessage User(string text) => new() { Role = "user", Content = text };
        public static GatewayMessage Assistant(string text, List<GatewayToolCall>? toolCalls = null) =>
            new() { Role = "assistant", Content = text, ToolCalls = toolCalls };
        public static GatewayMessage Tool(string toolCallId, string functionName, string content) =>
            new() { Role = "tool", ToolCallId = toolCallId, Name = functionName, Content = content };
    }

    internal sealed class GatewayToolDefinition
    {
        public required string Name { get; init; }
        public required string Description { get; init; }
        public required string ParametersJsonSchema { get; init; }
    }

    internal sealed class GatewayRequest
    {
        public required string Model { get; init; }
        public double Temperature { get; init; } = 0.1;
        public bool JsonMode { get; init; } = false;
        public List<GatewayMessage> Messages { get; init; } = new();
        public IReadOnlyList<GatewayToolDefinition>? Tools { get; init; }
    }

    internal sealed class GatewayResponse
    {
        public string Content { get; init; } = string.Empty;
        public IReadOnlyList<GatewayToolCall>? ToolCalls { get; init; }
        public int PromptTokens { get; init; }
        public int CompletionTokens { get; init; }
        public string ModelUsed { get; init; } = string.Empty;
        public string FinishReason { get; init; } = string.Empty;
    }
}
