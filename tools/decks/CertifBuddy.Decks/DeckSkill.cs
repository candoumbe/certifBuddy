using ModelContextProtocol.Extensions.Skills;

namespace CertifBuddy.Decks;

internal static class DeckSkill
{
#pragma warning disable MCPEXP005
    internal static McpServerSkillPackage Create()
    {
        string[] paths =
        [
            "SKILL.md",
            "references/correspondances.md",
            "references/pseudo-markdown-et-yaml.md",
            "references/traitement-source.md"
        ];
        var assembly = typeof(DeckSkill).Assembly;
        var files = paths.Select(path =>
        {
            var name = "DeckSkill." + path.Replace('/', '.');
            using var source = assembly.GetManifestResourceStream(name)
                ?? throw new InvalidOperationException($"La ressource du skill est introuvable : {name}");
            using var content = new MemoryStream();
            source.CopyTo(content);
            return new McpServerSkillFile { Path = path, Content = content.ToArray() };
        }).ToArray();
        return McpServerSkillPackage.Create(files);
    }
#pragma warning restore MCPEXP005
}
