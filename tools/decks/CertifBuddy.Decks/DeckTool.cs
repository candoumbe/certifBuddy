using CertifBuddy.Core;

namespace CertifBuddy.Decks;

public static class DeckTool
{
    private const string Usage = """
        CertifBuddy.Decks (Windows, .NET 10)
          compile <source.yaml> --images <dossier> --output <deck.bdeck>
                  [--enriched-yaml <copie.yaml>] [--skip-validation] [--force]
          compile <legacy.json> --legacy --output <deck.bdeck> [--language <BCP47>]
                  [--enriched-yaml <copie.yaml> --images <dossier>] [--skip-validation] [--force]
          validate <source.yaml> --images <dossier>
          validate <deck.bdeck>
          decompile <deck.bdeck> --output <deck.yaml> --images <dossier> [--force]
        Codes : 0 = succès, 1 = entrée invalide ou erreur d'E/S, 2 = usage invalide.
        """;

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        try
        {
            if (args is ["--help"] or ["-h"])
            {
                output.WriteLine(Usage);
                return 0;
            }

            if (args.Length < 2 || args[0] is not ("compile" or "validate" or "decompile"))
            {
                throw new ArgumentException(Usage);
            }

            var command = args[0];
            var input = Path.GetFullPath(args[1]);
            var options = ReadOptions(args[2..], command);
            var skip = options.ContainsKey("--skip-validation");
            if (command == "validate")
            {
                if (IsCompiled(input))
                {
                    if (options.ContainsKey("--images"))
                    {
                        throw new ArgumentException("--images ne concerne que la validation YAML.");
                    }

                    BdeckSerializer.Read(LocalFilePaths.ReadAllBytes(input, DeckV2Parser.MaximumCompiledSizeBytes));
                }
                else
                {
                    RequireExtension(input, ".yaml", ".yml");
                    new DeckV2Parser().Parse(LocalFilePaths.ReadAllBytes(input, DeckV2Parser.MaximumSourceSizeBytes),
                        Required(options, "--images"));
                }

                output.WriteLine("Validation réussie. Aucun fichier écrit.");
                return 0;
            }

            var destination = Path.GetFullPath(Required(options, "--output"));
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            if (command == "decompile")
            {
                RequireExtension(input, ".bdeck");
                RequireExtension(destination, ".yaml", ".yml");
                var deck = BdeckSerializer.Read(LocalFilePaths.ReadAllBytes(input, DeckV2Parser.MaximumCompiledSizeBytes));
                deck = ExtractImages(deck, Required(options, "--images"), files);
                AddOutput(files, destination, DeckYamlSerializer.Write(deck));
            }
            else
            {
                RequireExtension(destination, ".bdeck");
                DeckV2 deck;
                if (options.ContainsKey("--legacy"))
                {
                    RequireExtension(input, ".json");
                    deck = LegacyDeckConverter.Convert(
                        LocalFilePaths.ReadAllBytes(input, PackageImportParser.MaximumFileSizeBytes),
                        options.GetValueOrDefault("--language"), validateBusiness: !skip);
                }
                else
                {
                    RequireExtension(input, ".yaml", ".yml");
                    deck = new DeckV2Parser().Parse(LocalFilePaths.ReadAllBytes(input, DeckV2Parser.MaximumSourceSizeBytes),
                        Required(options, "--images"), validateBusiness: !skip);
                }

                if (skip)
                {
                    error.WriteLine("Avertissement : validation métier ignorée. L’application validera intégralement le deck.");
                }

                AddOutput(files, destination, BdeckSerializer.Write(deck, validateBusiness: !skip));
                if (options.TryGetValue("--enriched-yaml", out var enriched))
                {
                    RequireExtension(enriched!, ".yaml", ".yml");
                    if (options.ContainsKey("--legacy"))
                    {
                        deck = ExtractImages(deck, Required(options, "--images"), files);
                    }

                    AddOutput(files, Path.GetFullPath(enriched!), DeckYamlSerializer.Write(deck));
                }
            }

            if (files.ContainsKey(input))
            {
                throw new ArgumentException("La source ne peut jamais être une sortie, même avec --force.");
            }

            OutputPublication.Write(files, options.ContainsKey("--force"), error);
            output.WriteLine($"Opération réussie : {files.Count} fichier(s) publié(s).");
            return 0;
        }
        catch (ArgumentException exception)
        {
            error.WriteLine($"Usage invalide : {exception.Message}");
            return 2;
        }
        catch (Exception exception) when (exception is DeckSourceException or PackageImportException
            or InvalidDataException or IOException or UnauthorizedAccessException or NotSupportedException or AggregateException)
        {
            error.WriteLine($"Erreur : {exception.Message}");
            if (exception is AggregateException aggregate)
            {
                foreach (var cause in aggregate.InnerExceptions)
                {
                    error.WriteLine(cause.Message);
                }
            }

            return 1;
        }
    }

    private static DeckV2 ExtractImages(DeckV2 deck, string imageDirectory, Dictionary<string, byte[]> files)
    {
        var root = Path.GetFullPath(imageDirectory);
        var cards = deck.Cards.Select(card => card with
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
        }).ToArray();
        return deck with { Cards = cards };
    }

    private static void AddOutput(Dictionary<string, byte[]> files, string path, byte[] bytes)
    {
        if (!files.TryAdd(path, bytes))
        {
            throw new ArgumentException($"Plusieurs sorties désignent le même fichier : {path}");
        }
    }

    private static Dictionary<string, string?> ReadOptions(string[] args, string command)
    {
        var allowed = command switch
        {
            "compile" => new[] { "--images", "--output", "--enriched-yaml", "--skip-validation", "--force", "--legacy", "--language" },
            "decompile" => ["--images", "--output", "--force"],
            _ => ["--images"]
        };
        var flags = new[] { "--force", "--skip-validation", "--legacy" };
        var result = new Dictionary<string, string?>(StringComparer.Ordinal);
        for (var index = 0; index < args.Length; index++)
        {
            var name = args[index];
            if (!allowed.Contains(name) || result.ContainsKey(name))
            {
                throw new ArgumentException($"Option inconnue, incompatible ou répétée : {name}");
            }

            string? value = null;
            if (!flags.Contains(name))
            {
                if (++index >= args.Length || args[index].StartsWith("--", StringComparison.Ordinal))
                {
                    throw new ArgumentException($"Valeur manquante : {name}");
                }

                value = args[index];
            }

            result.Add(name, value);
        }

        if (result.ContainsKey("--language") && !result.ContainsKey("--legacy"))
        {
            throw new ArgumentException("--language nécessite --legacy.");
        }

        if (result.ContainsKey("--legacy") && result.ContainsKey("--images") && !result.ContainsKey("--enriched-yaml"))
        {
            throw new ArgumentException("--images en mode legacy nécessite --enriched-yaml.");
        }

        return result;
    }

    private static string Required(IReadOnlyDictionary<string, string?> options, string name) =>
        options.TryGetValue(name, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException($"Option obligatoire : {name}");

    private static bool IsCompiled(string path) => string.Equals(Path.GetExtension(path), ".bdeck", StringComparison.OrdinalIgnoreCase);

    private static void RequireExtension(string path, params string[] extensions)
    {
        if (!extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"Extension attendue : {string.Join(", ", extensions)} ({path}).");
        }
    }
}
