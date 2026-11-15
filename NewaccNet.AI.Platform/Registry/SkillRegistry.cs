using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace NewaccNet.AI.Platform.Registry
{
    public sealed class SkillRegistry
    {
        private readonly ConcurrentDictionary<string, SkillDefinition> _skills = new(StringComparer.OrdinalIgnoreCase);

        public void Register(SkillDefinition skill)
        {
            if (skill == null) throw new ArgumentNullException(nameof(skill));
            _skills[skill.Id] = skill;
        }

        public void RegisterFromMarkdown(string markdown, string owner = "core")
        {
            var skill = ParseMarkdown(markdown, owner);
            Register(skill);
        }

        public void LoadFromDirectory(string directoryPath, string owner = "core")
        {
            if (!Directory.Exists(directoryPath)) return;

            var files = Directory.GetFiles(directoryPath, "*.md", SearchOption.AllDirectories);
            foreach (var file in files)
            {
                try
                {
                    var content = File.ReadAllText(file);
                    var skill = ParseMarkdown(content, owner);
                    Register(skill);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine($"[SkillRegistry] Lỗi nạp skill từ file {file}: {ex.Message}");
                }
            }
        }

        public SkillDefinition? GetSkill(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId)) return null;
            _skills.TryGetValue(skillId, out var skill);
            return skill;
        }

        public IReadOnlyList<SkillDefinition> GetAllSkills()
        {
            return _skills.Values.ToList();
        }

        public static SkillDefinition ParseMarkdown(string markdown, string defaultOwner = "core")
        {
            if (string.IsNullOrWhiteSpace(markdown))
            {
                throw new ArgumentException("Nội dung skill không được để trống.", nameof(markdown));
            }

            var lines = markdown.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
            if (lines.Length == 0 || lines[0].Trim() != "---")
            {
                throw new FormatException("Skill markdown phải bắt đầu bằng YAML frontmatter '---'.");
            }

            int endHeaderIndex = -1;
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Trim() == "---")
                {
                    endHeaderIndex = i;
                    break;
                }
            }

            if (endHeaderIndex == -1)
            {
                throw new FormatException("Skill markdown thiếu thẻ kết thúc YAML frontmatter '---'.");
            }

            string id = "";
            string version = "1.0.0";
            string owner = defaultOwner;
            string? draftType = null;
            string profile = "default";
            var tools = new List<string>();
            int maxToolRounds = 8;
            string? outputSchema = null;

            for (int i = 1; i < endHeaderIndex; i++)
            {
                var line = lines[i].Trim();
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#")) continue;

                var colonIndex = line.IndexOf(':');
                if (colonIndex <= 0) continue;

                var key = line.Substring(0, colonIndex).Trim();
                var value = line.Substring(colonIndex + 1).Trim();

                // Loại bỏ inline comment nếu có (e.g. # comment)
                var hashIndex = value.IndexOf('#');
                if (hashIndex >= 0)
                {
                    value = value.Substring(0, hashIndex).Trim();
                }

                switch (key.ToLowerInvariant())
                {
                    case "id":
                        id = value;
                        break;
                    case "version":
                        version = value;
                        break;
                    case "owner":
                        owner = string.IsNullOrWhiteSpace(value) ? defaultOwner : value;
                        break;
                    case "drafttype":
                        draftType = value;
                        break;
                    case "profile":
                        profile = value;
                        break;
                    case "maxtoolrounds":
                        if (int.TryParse(value, out var rounds)) maxToolRounds = rounds;
                        break;
                    case "outputschema":
                        outputSchema = value;
                        break;
                    case "tools":
                        // Hỗ trợ định dạng [tool1, tool2] hoặc tool1, tool2
                        value = value.Trim('[', ']');
                        var items = value.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
                        foreach (var item in items)
                        {
                            var trimmed = item.Trim();
                            if (!string.IsNullOrEmpty(trimmed)) tools.Add(trimmed);
                        }
                        break;
                }
            }

            if (string.IsNullOrWhiteSpace(id))
            {
                throw new FormatException("Skill frontmatter bắt buộc phải có thuộc tính 'id'.");
            }

            // Body là phần còn lại sau dòng closing '---'
            var bodyLines = lines.Skip(endHeaderIndex + 1);
            var instructions = string.Join(Environment.NewLine, bodyLines).Trim();

            return new SkillDefinition
            {
                Id = id,
                Version = version,
                Owner = owner,
                DraftType = draftType,
                Profile = profile,
                Tools = tools,
                MaxToolRounds = maxToolRounds,
                OutputSchema = outputSchema,
                Instructions = instructions
            };
        }
    }
}
