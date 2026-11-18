using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using CertifBuddy.Core;

namespace CertifBuddy.Decks;

public static class DeckTool
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private static readonly object Tool = new
    {
        name = "CertifBuddy.Decks",
        version = typeof(DeckTool).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion,
        schemaVersion = 2,
        bdeckFileVersion = 1
    };

    public static int Run(string[] args, TextWriter output, TextWriter error, TextReader? input = null)
    {
        var json = DeckCommandLine.WantsJson(args);
        var commandName = DeckCommandLine.Recognize(args);
        var diagnostics = new List<DeckDiagnostic>();
        object? result = null;
        string? text = null;
        var exitCode = 0;
        try
        {
            var command = DeckCommandLine.Parse(args);
            commandName = command.Name;
            (result, text) = Execute(command, input ?? Console.In, diagnostics);
        }
        catch (Exception exception)
        {
            var diagnostic = DeckDiagnostics.Get(exception) ?? exception switch
            {
                FileNotFoundException or DirectoryNotFoundException => new("error", "INPUT_NOT_FOUND", "Le fichier d’entrée est introuvable."),
                IOException or UnauthorizedAccessException or DecoderFallbackException => new("error", "INPUT_READ_FAILED", "L’entrée ne peut pas être lue en UTF-8."),
                _ => new DeckDiagnostic("error", "INTERNAL_ERROR", "Incident interne inattendu dans l’outil de decks.")
            };
            diagnostics.Clear();
            diagnostics.Add(diagnostic);
            exitCode = ExitCode(diagnostic.Code);
        }

        if (json)
        {
            output.Write(JsonSerializer.Serialize(new
            {
                tool = Tool,
                command = commandName,
                ok = exitCode == 0,
                exitCode,
                diagnostics,
                result = exitCode == 0 ? result : null
            }, JsonOptions));
            output.Write('\n');
        }
        else
        {
            foreach (var diagnostic in diagnostics)
            {
                error.Write($"[{diagnostic.Code}] {diagnostic.Severity}: ");
                if (diagnostic.Path is not null)
                {
                    error.Write(diagnostic.Path + (diagnostic.Line is { } line ? $", ligne {line}" : "") + ": ");
                }
                error.Write(diagnostic.Message);
                error.Write('\n');
            }

            if (exitCode == 0 && text is not null)
            {
                output.Write(text);
            }
        }

        return exitCode;
    }

    private static (object? Result, string? Text) Execute(DeckCommandLine command, TextReader input, List<DeckDiagnostic> diagnostics)
    {
        if (command.Name == "--version")
        {
            var version = typeof(DeckTool).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
            return (Tool, $"CertifBuddy.Decks {version} (schemaVersion 2, bdeck 1)\n");
        }

        if (command.Name == "help")
        {
            var entries = DeckCommandLine.Commands.Where(entry => string.IsNullOrEmpty(command.Input)
                || entry.Key == command.Input || entry.Key.StartsWith(command.Input + " ", StringComparison.Ordinal));
            var help = "CertifBuddy.Decks (Windows win-x64, runtime .NET 10 ou ultérieur)\n"
                + string.Join('\n', entries.Select(entry => "  " + entry.Key + " " + entry.Value))
                + "\n  help [<famille> [<verbe>]]\n  --version\n"
                + "Options globales : --format text|json, --help (-h). Alias : -o (--output), -i (--images).\n"
                + "Codes : 0 = succès, 1 = données invalides, 2 = usage invalide, 3 = environnement/E/S.\n";
            return (new { text = help }, help);
        }

        if (command.Name.StartsWith("text ", StringComparison.Ordinal))
        {
            return TransformText(command, input, diagnostics);
        }

        var source = FullPath(command.Input!);
        var family = command.Name.Split(' ')[0];
        RequireExtension(source, family switch
        {
            "yaml" => [".yaml", ".yml"],
            "bdeck" => [".bdeck"],
            _ => [".json"]
        });
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var destination = command.Value("--output") is { } path ? FullPath(path) : null;
        var enriched = command.Value("--enriched-yaml") is { } yaml ? FullPath(yaml) : null;
        var imageDirectory = command.Value("--images") is { } directory ? FullPath(directory) : null;
        if (destination is not null)
        {
            RequireExtension(destination, command.Name == "bdeck decompile" ? [".yaml", ".yml"] : [".bdeck"]);
        }
        if (enriched is not null)
        {
            RequireExtension(enriched, [".yaml", ".yml"]);
        }

        var maximum = family == "legacy" ? PackageImportParser.MaximumFileSizeBytes : DeckV2Parser.MaximumSourceSizeBytes;
        var sizeCode = family switch { "yaml" => "YAML_TOO_LARGE", "legacy" => "LEGACY_JSON_TOO_LARGE", _ => "BDECK_INVALID" };
        var bytes = LocalFilePaths.ReadAllBytes(source, maximum, sizeCode);
        var skip = command.Has("--skip-validation");
        var deck = family switch
        {
            "yaml" => new DeckV2Parser().Parse(bytes, imageDirectory!, validateBusiness: !skip),
            "legacy" => LegacyDeckConverter.Convert(bytes, command.Value("--language"), validateBusiness: !skip),
            _ => BdeckSerializer.Read(bytes)
        };

        if (command.Name.EndsWith(" validate", StringComparison.Ordinal))
        {
            return (null, "Validation réussie. Aucun fichier écrit.\n");
        }

        var images = deck.Cards.Sum(card => card.Elements.OfType<DeckImageV2>().Count());
        if (command.Name == "bdeck info")
        {
            return (new { uid = deck.Uid, title = deck.Title, language = deck.Language, cards = deck.Cards.Count,
                images, sizeBytes = bytes.Length, schemaVersion = 2, bdeckFileVersion = 1 },
                $"{deck.Title}\nUID : {deck.Uid}\nLangue : {deck.Language}\nCartes : {deck.Cards.Count}\n"
                + $"Images : {images}\nTaille : {bytes.Length} octets\nschemaVersion : 2\nbdeckFileVersion : 1\n");
        }

        if (command.Name == "bdeck decompile")
        {
            deck = ExtractImages(deck, imageDirectory!, destination!, files);
            AddOutput(files, destination!, DeckYamlSerializer.Write(deck));
        }
        else
        {
            AddOutput(files, destination!, BdeckSerializer.Write(deck, validateBusiness: !skip));
            if (enriched is not null)
            {
                if (family == "legacy")
                {
                    deck = ExtractImages(deck, imageDirectory!, enriched, files);
                }
                AddOutput(files, enriched, DeckYamlSerializer.Write(deck));
            }
        }

        Publish(files, source, command.Has("--force"), diagnostics);
        if (skip)
        {
            diagnostics.Add(new("warning", "VALIDATION_SKIPPED",
                "La validation métier est ignorée. L’application validera intégralement le deck."));
        }
        var published = files.Keys.ToArray();
        return command.Name == "bdeck decompile"
            ? (new { paths = published }, $"Opération réussie : {files.Count} fichier(s) publié(s).\n")
            : (new { paths = published, uid = deck.Uid, cards = deck.Cards.Count, images },
                $"Opération réussie : {files.Count} fichier(s) publié(s). UID : {deck.Uid}\n");
    }

    private static (object Result, string? Text) TransformText(DeckCommandLine command, TextReader input, List<DeckDiagnostic> diagnostics)
    {
        var source = command.Input is null or "-" ? null : FullPath(command.Input);
        var text = DeckText.NormalizeInput(source is null ? input.ReadToEnd()
            : Utf8.GetString(LocalFilePaths.ReadAllBytes(source, int.MaxValue)));
        if (command.Name == "text render")
        {
            var tokens = DeckMarkdown.Parse(text);
            if (command.Has("--tokens"))
            {
                var structured = tokens.Select(token => new { kind = token.Kind.ToString(), token.Value,
                    token.Bold, token.Italic, token.Start, token.Length }).ToArray();
                return (new { tokens = structured }, tokens.Count == 0 ? "\n" : string.Concat(tokens.Select(token =>
                    $"{token.Kind,-10} {(token.Bold ? "B" : "")}{(token.Italic ? "I" : "")} {JsonSerializer.Serialize(token.Value)}\n")));
            }
            text = DeckText.Display(tokens);
        }
        else
        {
            text = command.Name == "text escape"
                ? DeckText.Escape(text, command.Has("--keep-lists"), !command.Has("--no-slots"))
                : DeckText.Code(text, command.Value("--tab-size") is { } size
                    ? int.Parse(size, CultureInfo.InvariantCulture) : 4, !command.Has("--no-slots"));
        }

        text += "\n";
        if (command.Value("--output") is { } path)
        {
            Publish(new Dictionary<string, byte[]> { [FullPath(path)] = Utf8.GetBytes(text) }, source, false, diagnostics);
            return (new { text }, null);
        }
        return (new { text }, text);
    }

    private static DeckV2 ExtractImages(DeckV2 deck, string imageDirectory, string yamlPath, Dictionary<string, byte[]> files)
    {
        var root = FullPath(imageDirectory);
        if (string.Equals(root, yamlPath, StringComparison.OrdinalIgnoreCase))
        {
            throw DeckDiagnostics.Invalid("USAGE_PATH_COLLISION", "Le YAML et le dossier d’images ciblent le même chemin.");
        }
        return deck with
        {
            Cards = deck.Cards.Select(card => card with
            {
                Elements = card.Elements.Select(element =>
                {
                    if (element is not DeckImageV2 image)
                    {
                        return element;
                    }
                    var extension = image.ImageData[0] == 0x89 ? ".png" : ".jpg";
                    var relative = $"{card.Uid}/{image.Id}{extension}";
                    AddOutput(files, Path.Combine(root, card.Uid, image.Id + extension), image.ImageData);
                    return image with { AssetName = relative };
                }).ToArray()
            }).ToArray()
        };
    }

    private static void Publish(IReadOnlyDictionary<string, byte[]> files, string? source, bool overwrite, List<DeckDiagnostic> diagnostics)
    {
        if (source is not null && files.Keys.Any(path => string.Equals(path, source, StringComparison.OrdinalIgnoreCase)))
        {
            throw DeckDiagnostics.Invalid("SOURCE_OUTPUT_CONFLICT", "La source ne peut jamais être une sortie, même avec --force.");
        }
        OutputPublication.Write(files, overwrite, diagnostics.Add);
    }

    private static void AddOutput(Dictionary<string, byte[]> files, string path, byte[] bytes)
    {
        if (!files.TryAdd(path, bytes))
        {
            throw DeckDiagnostics.Invalid("USAGE_PATH_COLLISION", $"Plusieurs sorties désignent le même fichier : {path}");
        }
    }

    private static string FullPath(string path)
    {
        try
        {
            var fullPath = Path.GetFullPath(path);
            if (fullPath.StartsWith(@"\\", StringComparison.Ordinal))
            {
                throw DeckDiagnostics.Invalid("USAGE_OPTION_VALUE_INVALID", "Les chemins réseau ou de périphérique ne sont pas pris en charge.");
            }
            return fullPath;
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            throw DeckDiagnostics.Invalid("USAGE_OPTION_VALUE_INVALID", "Chemin invalide.");
        }
    }

    private static void RequireExtension(string path, string[] extensions)
    {
        if (!extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
        {
            var suggestion = Path.GetExtension(path).ToLowerInvariant() switch
            {
                ".yaml" or ".yml" => "yaml validate ou yaml compile",
                ".bdeck" => "bdeck validate, bdeck info ou bdeck decompile",
                ".json" => "legacy validate ou legacy convert",
                _ => "help"
            };
            throw DeckDiagnostics.Invalid("USAGE_EXTENSION_MISMATCH",
                $"Extension attendue : {string.Join(", ", extensions)}. Consultez {suggestion}.");
        }
    }

    private static int ExitCode(string code) => code switch
    {
        "SOURCE_OUTPUT_CONFLICT" => 2,
        _ when code.StartsWith("USAGE_", StringComparison.Ordinal) => 2,
        "INPUT_NOT_FOUND" or "INPUT_READ_FAILED" or "IMAGE_DECODER_UNAVAILABLE" or "IMAGE_DIRECTORY_NOT_FOUND"
            or "OUTPUT_PATH_UNSAFE" or "OUTPUT_EXISTS" or "OUTPUT_WRITE_FAILED" or "OUTPUT_RESTORE_FAILED" or "INTERNAL_ERROR" => 3,
        _ => 1
    };
}
