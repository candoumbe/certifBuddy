using System.Globalization;
using CertifBuddy.Core;

namespace CertifBuddy.Decks;

internal sealed record DeckCommandLine(string Name, string? Input, Dictionary<string, string?> Options)
{
    internal static readonly IReadOnlyDictionary<string, string> Commands = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["yaml validate"] = "<deck.yaml> --images <dossier>",
        ["yaml compile"] = "<deck.yaml> --images <dossier> --output <deck.bdeck> [--enriched-yaml <copie.yaml>] [--skip-validation] [--force]",
        ["bdeck validate"] = "<deck.bdeck>",
        ["bdeck decompile"] = "<deck.bdeck> --output <deck.yaml> --images <dossier> [--force]",
        ["bdeck info"] = "<deck.bdeck>",
        ["legacy validate"] = "<deck.json> [--language <BCP47>]",
        ["legacy convert"] = "<deck.json> --output <deck.bdeck> [--language <BCP47>] [--enriched-yaml <copie.yaml> --images <dossier>] [--skip-validation] [--force]",
        ["text escape"] = "[<fichier> | -] [--output <fichier>] [--keep-lists] [--no-slots]",
        ["text code"] = "[<fichier> | -] [--output <fichier>] [--tab-size <0..16>] [--no-slots]",
        ["text render"] = "[<fichier> | -] [--tokens]"
    };

    private static readonly string[] Families = ["yaml", "bdeck", "legacy", "text"];
    private static readonly string[] ValueOptions = ["--format", "--output", "--images", "--enriched-yaml", "--language", "--tab-size"];
    private static readonly string[] Flags = ["--help", "--version", "--skip-validation", "--force", "--keep-lists", "--no-slots", "--tokens"];

    public bool Has(string option) => Options.ContainsKey(option);
    public string? Value(string option) => Options.GetValueOrDefault(option);

    public static bool WantsJson(string[] args)
    {
        var found = false;
        for (var index = 0; index < args.Length; index++)
        {
            if (args[index] != "--format")
            {
                continue;
            }

            if (index + 1 >= args.Length || args[index + 1] is not ("text" or "json"))
            {
                return false;
            }

            found |= args[index + 1] == "json";
        }

        return found;
    }

    public static string? Recognize(string[] args)
    {
        var positional = new List<string>();
        for (var index = 0; index < args.Length; index++)
        {
            var name = ExpandAlias(args[index]);
            if (ValueOptions.Contains(name))
            {
                index++;
            }
            else if (!name.StartsWith('-') || name == "-")
            {
                positional.Add(name);
            }
        }

        if (positional.Count == 0)
        {
            return args.Contains("--version") ? "--version"
                : args.Any(arg => arg is "--help" or "-h") ? "help" : null;
        }

        if (positional[0] == "help")
        {
            return "help";
        }

        return positional.Count >= 2 && Commands.ContainsKey(positional[0] + " " + positional[1])
            ? positional[0] + " " + positional[1] : null;
    }

    public static DeckCommandLine Parse(string[] args)
    {
        var options = new Dictionary<string, string?>(StringComparer.Ordinal);
        var positional = new List<string>();
        for (var index = 0; index < args.Length; index++)
        {
            var name = ExpandAlias(args[index]);
            if (!name.StartsWith('-') || name == "-")
            {
                positional.Add(name);
                continue;
            }

            if (!ValueOptions.Contains(name) && !Flags.Contains(name))
            {
                throw Usage("USAGE_OPTION_UNKNOWN", $"Option inconnue : {name}. Utilisez --help.");
            }

            if (options.ContainsKey(name))
            {
                throw Usage("USAGE_OPTION_DUPLICATE", $"Option répétée : {name}.");
            }

            string? value = null;
            if (ValueOptions.Contains(name))
            {
                if (++index >= args.Length || args[index].StartsWith('-')
                    && !(name == "--tab-size" && int.TryParse(args[index], NumberStyles.Integer, CultureInfo.InvariantCulture, out _)))
                {
                    throw Usage("USAGE_OPTION_VALUE_MISSING", $"Valeur manquante pour {name}.");
                }

                value = args[index];
            }

            options.Add(name, value);
        }

        if (options.TryGetValue("--format", out var format) && format is not ("text" or "json"))
        {
            throw Usage("USAGE_OPTION_VALUE_INVALID", "--format attend text ou json.");
        }

        if (options.ContainsKey("--version") && positional.Count == 0)
        {
            RequireAllowed(options, ["--format", "--version"]);
            return new("--version", null, options);
        }

        var helpCommand = positional.FirstOrDefault() == "help";
        var help = options.ContainsKey("--help") || helpCommand;
        if (helpCommand)
        {
            positional.RemoveAt(0);
        }

        if (positional.Count == 0 && help)
        {
            RequireAllowed(options, ["--format", "--help"]);
            return new("help", "", options);
        }

        if (positional.Count == 0)
        {
            throw Usage("USAGE_VERB_UNKNOWN", "Commande requise. Utilisez help.");
        }

        var family = positional[0];
        if (!Families.Contains(family))
        {
            var suggestion = family switch
            {
                "compile" => "yaml compile ou legacy convert",
                "validate" => "yaml validate, bdeck validate ou legacy validate",
                "decompile" => "bdeck decompile",
                _ => "une famille connue : " + string.Join(", ", Families)
            };
            throw Usage("USAGE_FAMILY_UNKNOWN", $"Famille inconnue : {family}. Utilisez {suggestion}.");
        }

        if (positional.Count == 1 && help)
        {
            RequireAllowed(options, ["--format", "--help"]);
            return new("help", family, options);
        }

        var command = positional.Count > 1 ? family + " " + positional[1] : family;
        if (!Commands.ContainsKey(command))
        {
            throw Usage("USAGE_VERB_UNKNOWN", $"Verbe inconnu ou absent : {command}. Utilisez "
                + string.Join(", ", Commands.Keys.Where(key => key.StartsWith(family + " ", StringComparison.Ordinal))) + ".");
        }

        var allowed = command switch
        {
            "yaml validate" => new[] { "--images" },
            "yaml compile" => ["--images", "--output", "--enriched-yaml", "--skip-validation", "--force"],
            "bdeck decompile" => ["--images", "--output", "--force"],
            "legacy validate" => ["--language"],
            "legacy convert" => ["--output", "--language", "--enriched-yaml", "--images", "--skip-validation", "--force"],
            "text escape" => ["--output", "--keep-lists", "--no-slots"],
            "text code" => ["--output", "--tab-size", "--no-slots"],
            "text render" => ["--tokens"],
            _ => []
        };
        RequireAllowed(options, allowed.Concat(["--format", "--help"]));
        if (positional.Count > (helpCommand ? 2 : 3))
        {
            throw Usage("USAGE_OPTION_VALUE_INVALID", "Trop d’arguments positionnels. Utilisez help " + command + ".");
        }

        if (help)
        {
            return new("help", command, options);
        }

        var input = positional.Count == 3 ? positional[2] : null;
        if (family != "text" && input is null)
        {
            throw Usage("USAGE_INPUT_REQUIRED", "Fichier d’entrée requis pour " + command + ".");
        }

        if (family != "text" && input == "-")
        {
            throw Usage("USAGE_OPTION_VALUE_INVALID", "L’entrée standard est réservée à la famille text.");
        }

        if (command.StartsWith("yaml ", StringComparison.Ordinal) || command == "bdeck decompile")
        {
            RequireOption(options, "--images");
        }

        if (command is "yaml compile" or "legacy convert" or "bdeck decompile")
        {
            RequireOption(options, "--output");
        }

        if (command == "legacy convert" && options.ContainsKey("--images") && !options.ContainsKey("--enriched-yaml"))
        {
            throw Usage("USAGE_OPTION_INCOMPATIBLE", "--images nécessite --enriched-yaml pour legacy convert.");
        }

        if (command == "legacy convert" && options.ContainsKey("--enriched-yaml"))
        {
            RequireOption(options, "--images");
        }

        if (options.TryGetValue("--tab-size", out var size)
            && (!int.TryParse(size, NumberStyles.None, CultureInfo.InvariantCulture, out var tabSize) || tabSize is < 0 or > 16))
        {
            throw Usage("USAGE_OPTION_VALUE_INVALID", "--tab-size attend un entier entre 0 et 16 inclus.");
        }

        if (options.TryGetValue("--language", out var language)
            && (language is null || language.Length is < 2 or > 255 || !LanguageTagValidator.IsValid(language)))
        {
            throw Usage("USAGE_OPTION_VALUE_INVALID", "--language attend une balise BCP 47 valide.");
        }

        return new(command, input, options);
    }

    private static string ExpandAlias(string name) => name switch
    {
        "-o" => "--output",
        "-i" => "--images",
        "-h" => "--help",
        _ => name
    };

    private static void RequireAllowed(Dictionary<string, string?> options, IEnumerable<string> allowed)
    {
        foreach (var name in options.Keys)
        {
            if (!allowed.Contains(name))
            {
                throw Usage("USAGE_OPTION_INCOMPATIBLE", $"Option incompatible avec cette commande : {name}.");
            }
        }
    }

    private static void RequireOption(Dictionary<string, string?> options, string name)
    {
        if (!options.TryGetValue(name, out var value) || string.IsNullOrWhiteSpace(value))
        {
            throw Usage("USAGE_OPTION_REQUIRED", "Option obligatoire : " + name + ".");
        }
    }

    private static InvalidDataException Usage(string code, string message) => DeckDiagnostics.Invalid(code, message);
}
