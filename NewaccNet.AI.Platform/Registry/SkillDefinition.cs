using System.Collections.Generic;

namespace NewaccNet.AI.Platform.Registry
{
    public sealed class SkillDefinition
    {
        public required string Id { get; init; }
        public string Version { get; init; } = "1.0.0";
        public string Owner { get; init; } = "core";
        public string? DraftType { get; init; }
        public string Profile { get; init; } = "default";
        public List<string> Tools { get; init; } = new();
        public int MaxToolRounds { get; init; } = 8;
        public string? OutputSchema { get; init; }
        public required string Instructions { get; init; }
    }
}
