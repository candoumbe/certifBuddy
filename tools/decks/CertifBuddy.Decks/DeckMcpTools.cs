using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CertifBuddy.Decks;

[McpServerToolType]
internal sealed class DeckMcpTools
{
    [McpServerTool(Name = "deck_yaml_validate", ReadOnly = true, OpenWorld = false), Description("Validate a YAML deck and its image directory without writing files.")]
    public static CallToolResult YamlValidate(
        [Description("Absolute path to the YAML source.")] string sourcePath,
        [Description("Absolute path to the images directory, required even for a deck without images.")] string imagesPath)
        => Run(["yaml", "validate", PathArgument(sourcePath), "--images", PathArgument(imagesPath)]);

    [McpServerTool(Name = "deck_yaml_compile", Destructive = true, OpenWorld = false), Description("Compile a YAML deck to a .bdeck file. Existing output is replaced only when force is true.")]
    public static CallToolResult YamlCompile(
        [Description("Absolute path to the YAML source.")] string sourcePath,
        [Description("Absolute path to the images directory.")] string imagesPath,
        [Description("Absolute path to the .bdeck output.")] string outputPath,
        [Description("Optional absolute path for a separate YAML copy containing generated UIDs.")] string? enrichedYamlPath = null,
        [Description("Explicitly skip business validation, not security checks.")] bool skipValidation = false,
        [Description("Allow replacing existing outputs.")] bool force = false)
    {
        List<string> args = ["yaml", "compile", PathArgument(sourcePath), "--images", PathArgument(imagesPath), "--output", PathArgument(outputPath)];
        AddPath(args, "--enriched-yaml", enrichedYamlPath);
        AddFlag(args, "--skip-validation", skipValidation);
        AddFlag(args, "--force", force);
        return Run(args);
    }

    [McpServerTool(Name = "deck_bdeck_validate", ReadOnly = true, OpenWorld = false), Description("Validate a compiled .bdeck without writing files.")]
    public static CallToolResult BdeckValidate([Description("Absolute path to the .bdeck file.")] string sourcePath)
        => Run(["bdeck", "validate", PathArgument(sourcePath)]);

    [McpServerTool(Name = "deck_bdeck_info", ReadOnly = true, OpenWorld = false), Description("Read the identity and summary of a compiled .bdeck.")]
    public static CallToolResult BdeckInfo([Description("Absolute path to the .bdeck file.")] string sourcePath)
        => Run(["bdeck", "info", PathArgument(sourcePath)]);

    [McpServerTool(Name = "deck_bdeck_decompile", Destructive = true, OpenWorld = false), Description("Extract a .bdeck to YAML and images. Existing outputs are replaced only when force is true.")]
    public static CallToolResult BdeckDecompile(
        [Description("Absolute path to the .bdeck file.")] string sourcePath,
        [Description("Absolute path to the YAML output.")] string outputPath,
        [Description("Absolute path to the output images directory.")] string imagesPath,
        [Description("Allow replacing existing outputs.")] bool force = false)
    {
        List<string> args = ["bdeck", "decompile", PathArgument(sourcePath), "--output", PathArgument(outputPath), "--images", PathArgument(imagesPath)];
        AddFlag(args, "--force", force);
        return Run(args);
    }

    [McpServerTool(Name = "deck_legacy_validate", ReadOnly = true, OpenWorld = false), Description("Validate a legacy v1 JSON deck without writing files.")]
    public static CallToolResult LegacyValidate(
        [Description("Absolute path to the legacy JSON file.")] string sourcePath,
        [Description("Optional BCP 47 language to resolve ambiguous sources.")] string? language = null)
    {
        List<string> args = ["legacy", "validate", PathArgument(sourcePath)];
        AddValue(args, "--language", language);
        return Run(args);
    }

    [McpServerTool(Name = "deck_legacy_convert", Destructive = true, OpenWorld = false), Description("Convert a legacy v1 JSON deck to .bdeck. Existing outputs are replaced only when force is true.")]
    public static CallToolResult LegacyConvert(
        [Description("Absolute path to the legacy JSON file.")] string sourcePath,
        [Description("Absolute path to the .bdeck output.")] string outputPath,
        [Description("Optional BCP 47 language to resolve ambiguous sources.")] string? language = null,
        [Description("Optional absolute path for YAML output; imagesPath is also required.")] string? enrichedYamlPath = null,
        [Description("Optional absolute path for extracted images; requires enrichedYamlPath.")] string? imagesPath = null,
        [Description("Explicitly skip business validation, not security checks.")] bool skipValidation = false,
        [Description("Allow replacing existing outputs.")] bool force = false)
    {
        List<string> args = ["legacy", "convert", PathArgument(sourcePath), "--output", PathArgument(outputPath)];
        AddValue(args, "--language", language);
        AddPath(args, "--enriched-yaml", enrichedYamlPath);
        AddPath(args, "--images", imagesPath);
        AddFlag(args, "--skip-validation", skipValidation);
        AddFlag(args, "--force", force);
        return Run(args);
    }

    [McpServerTool(Name = "deck_text_escape", ReadOnly = true, OpenWorld = false), Description("Escape plain text for Certif Buddy pseudo-Markdown.")]
    public static CallToolResult TextEscape(
        [Description("Plain text to transform.")] string text,
        [Description("Preserve list markers at the beginning of lines.")] bool keepLists = false,
        [Description("Keep slot markers literal instead of converting them to references.")] bool noSlots = false)
    {
        List<string> args = ["text", "escape", "-"];
        AddFlag(args, "--keep-lists", keepLists);
        AddFlag(args, "--no-slots", noSlots);
        return Run(args, TextArgument(text));
    }

    [McpServerTool(Name = "deck_text_code", ReadOnly = true, OpenWorld = false), Description("Convert source code to inline pseudo-Markdown code.")]
    public static CallToolResult TextCode(
        [Description("Code to transform.")] string text,
        [Description("Tab width between 0 and 16; 0 preserves tabs.")] int tabSize = 4,
        [Description("Keep slot markers literal instead of converting them to references.")] bool noSlots = false)
    {
        List<string> args = ["text", "code", "-", "--tab-size", tabSize.ToString(CultureInfo.InvariantCulture)];
        AddFlag(args, "--no-slots", noSlots);
        return Run(args, TextArgument(text));
    }

    [McpServerTool(Name = "deck_text_render", ReadOnly = true, OpenWorld = false), Description("Render pseudo-Markdown as displayed text or inspect parser tokens.")]
    public static CallToolResult TextRender(
        [Description("Pseudo-Markdown text to render.")] string text,
        [Description("Return parser tokens instead of displayed text.")] bool tokens = false)
    {
        List<string> args = ["text", "render", "-"];
        AddFlag(args, "--tokens", tokens);
        return Run(args, TextArgument(text));
    }

    private static CallToolResult Run(List<string> args, string? input = null)
    {
        args.AddRange(["--format", "json"]);
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        using var reader = new StringReader(input ?? "");
        var exitCode = DeckTool.Run(args.ToArray(), output, error, reader);
        var json = output.ToString();
        using var document = JsonDocument.Parse(json);
        return new CallToolResult
        {
            IsError = exitCode != 0,
            Content = [new TextContentBlock { Text = json }],
            StructuredContent = document.RootElement.Clone()
        };
    }

    internal static string PathArgument(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path))
        {
            throw new McpException("A non-empty absolute local path is required.");
        }
        var fullPath = Path.GetFullPath(path);
        if (fullPath.StartsWith(@"\\", StringComparison.Ordinal))
        {
            throw new McpException("Network and device paths are not supported.");
        }
        return fullPath;
    }

    private static string TextArgument(string text) => text
        ?? throw new McpException("Text is required; use an empty string for empty input.");

    private static void AddPath(List<string> args, string option, string? path)
    {
        if (path is not null)
        {
            AddValue(args, option, PathArgument(path));
        }
    }

    private static void AddValue(List<string> args, string option, string? value)
    {
        if (value is not null)
        {
            args.Add(option);
            args.Add(value);
        }
    }

    private static void AddFlag(List<string> args, string option, bool enabled)
    {
        if (enabled)
        {
            args.Add(option);
        }
    }
}
