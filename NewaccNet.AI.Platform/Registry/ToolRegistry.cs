using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using NewaccNet.Contracts.AI;

namespace NewaccNet.AI.Platform.Registry
{
    public sealed class ToolRegistry
    {
        private readonly ConcurrentDictionary<string, IAiTool> _tools = new(StringComparer.OrdinalIgnoreCase);

        public void Register(IAiTool tool)
        {
            if (tool == null) throw new ArgumentNullException(nameof(tool));
            _tools[tool.Definition.Name] = tool;
        }

        public void RegisterRange(IEnumerable<IAiTool> tools)
        {
            if (tools == null) return;
            foreach (var t in tools)
            {
                Register(t);
            }
        }

        public void UnregisterByOwner(string ownerId)
        {
            if (string.IsNullOrWhiteSpace(ownerId)) return;
            var toRemove = _tools.Values
                .Where(t => string.Equals(t.Definition.OwnerId, ownerId, StringComparison.OrdinalIgnoreCase))
                .Select(t => t.Definition.Name)
                .ToList();

            foreach (var name in toRemove)
            {
                _tools.TryRemove(name, out _);
            }
        }

        public IAiTool? GetTool(string name)
        {
            _tools.TryGetValue(name, out var tool);
            return tool;
        }

        public bool IsAuthorized(string callerId, IAiTool tool)
        {
            if (tool == null) return false;

            // Core caller có quyền gọi mọi tool
            if (string.Equals(callerId, "core", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Tool thuộc sở hữu Core được phép dùng cho mọi caller
            if (string.Equals(tool.Definition.OwnerId, "core", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Plugin caller chỉ được gọi tool của chính mình
            return string.Equals(callerId, tool.Definition.OwnerId, StringComparison.OrdinalIgnoreCase);
        }

        public IReadOnlyList<IAiTool> GetAvailableTools(string callerId, IEnumerable<string>? requestedToolNames = null)
        {
            var query = _tools.Values.Where(t => IsAuthorized(callerId, t));

            if (requestedToolNames != null)
            {
                var requestedSet = new HashSet<string>(requestedToolNames, StringComparer.OrdinalIgnoreCase);
                query = query.Where(t => requestedSet.Contains(t.Definition.Name));
            }

            return query.ToList();
        }
    }
}
