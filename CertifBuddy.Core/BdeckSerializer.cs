using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CertifBuddy.Core;

public static class BdeckSerializer
{
    private const string ManifestEntryName = "manifest.json";
    private const int FileVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static byte[] Write(DeckV2 deck, bool validateBusiness = true)
    {
        ArgumentNullException.ThrowIfNull(deck);
        DeckV2Validator.Validate(deck, validateBusiness);
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var manifest = ToManifest(deck);
            var manifestEntry = archive.CreateEntry(ManifestEntryName, CompressionLevel.Optimal);
            using (var stream = manifestEntry.Open())
            {
                JsonSerializer.Serialize(stream, manifest, JsonOptions);
            }

            foreach (var card in deck.Cards)
            {
                foreach (var image in card.Elements.OfType<DeckImageV2>())
                {
                    var entry = archive.CreateEntry(GetImageEntryName(card.Uid.ToUpperInvariant(), image.Id), CompressionLevel.NoCompression);
                    using var stream = entry.Open();
                    stream.Write(image.ImageData);
                }
            }
        }

        if (output.Length > DeckV2Parser.MaximumCompiledSizeBytes)
        {
            throw Invalid("Le fichier compilé dépasse 50 Mio.");
        }

        return output.ToArray();
    }

    public static DeckV2 Read(ReadOnlySpan<byte> fileData)
    {
        if (fileData.Length is 0 or > DeckV2Parser.MaximumCompiledSizeBytes)
        {
            throw Invalid("Le fichier compilé doit faire au maximum 50 Mio.");
        }

        try
        {
            using var input = new MemoryStream(fileData.ToArray(), writable: false);
            using var archive = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: false);
            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.Ordinal);
            foreach (var entry in archive.Entries)
            {
                if (!entries.TryAdd(entry.FullName, entry))
                {
                    throw Invalid($"Entrée compilée dupliquée : {entry.FullName}");
                }

                if (entry.FullName.Contains('\\')
                    || entry.FullName.StartsWith("/", StringComparison.Ordinal)
                    || entry.FullName.Split('/').Any(segment => segment is "" or "." or ".."))
                {
                    throw Invalid("Le fichier compilé contient un chemin d’entrée invalide.");
                }
            }

            if (!entries.TryGetValue(ManifestEntryName, out var manifestEntry)
                || manifestEntry.Length > DeckV2Parser.MaximumCompiledSizeBytes)
            {
                throw Invalid("Le manifeste compilé est absent ou dépasse la limite.");
            }

            var manifestBytes = ReadEntry(manifestEntry, DeckV2Parser.MaximumCompiledSizeBytes);
            using var document = JsonDocument.Parse(
                manifestBytes,
                new JsonDocumentOptions { MaxDepth = 32 });
            ValidateNoDuplicateProperties(document.RootElement, "$");
            var manifest = JsonSerializer.Deserialize<DeckManifest>(manifestBytes, JsonOptions)
                ?? throw Invalid("Le manifeste compilé est vide.");
            if (!string.Equals(manifest.Format, "certif-buddy-deck", StringComparison.Ordinal))
            {
                throw Invalid("Le type de fichier compilé n’est pas pris en charge.");
            }

            if (manifest.FileVersion != FileVersion)
            {
                throw Invalid(
                    $"La version du fichier compilé {manifest.FileVersion} n’est pas prise en charge.", "BDECK_VERSION_UNSUPPORTED");
            }

            if (manifest.SchemaVersion != 2)
            {
                throw Invalid(
                    $"La version de schéma {manifest.SchemaVersion} n’est pas prise en charge.", "BDECK_VERSION_UNSUPPORTED");
            }

            _ = DeckIdentifier.Normalize(manifest.Uid, "$.uid");
            var deck = FromManifest(manifest, entries);
            DeckV2Validator.Validate(deck);
            return deck;
        }
        catch (InvalidDataException exception)
        {
            if (DeckDiagnostics.Get(exception) is null)
            {
                DeckDiagnostics.Attach(exception, new DeckDiagnostic("error", "BDECK_INVALID", exception.Message));
            }
            throw;
        }
        catch (Exception exception) when (
            exception is JsonException
                or IOException
                or InvalidOperationException
                or ArgumentException)
        {
            throw DeckDiagnostics.Attach(
                new InvalidDataException($"Le fichier compilé est invalide : {exception.Message}", exception),
                new DeckDiagnostic("error", "BDECK_INVALID", $"Le fichier compilé est invalide : {exception.Message}"));
        }
    }

    private static DeckManifest ToManifest(DeckV2 deck) =>
        new()
        {
            Format = "certif-buddy-deck",
            FileVersion = FileVersion,
            SchemaVersion = 2,
            Uid = deck.Uid.ToUpperInvariant(),
            Title = deck.Title,
            Language = deck.Language,
            Cards = deck.Cards.Select(card => new CardManifest
            {
                Uid = card.Uid.ToUpperInvariant(),
                Instructions = card.Instructions,
                Question = card.Question,
                Answer = card.Answer,
                Tags = card.Tags.ToList(),
                Elements = card.Elements.Select(element => element switch
                {
                    DeckImageV2 image => new ElementManifest
                    {
                        Id = image.Id,
                        Kind = "image",
                        Section = SectionText(image.Section),
                        Asset = GetImageEntryName(card.Uid.ToUpperInvariant(), image.Id),
                        Alt = image.Alt
                    },
                    DeckCheckboxV2 checkbox => new ElementManifest
                    {
                        Id = checkbox.Id,
                        Kind = "checkbox",
                        Section = "question",
                        Label = checkbox.Label,
                        ExpectedBoolean = checkbox.Expected
                    },
                    DeckChoiceControlV2 control => new ElementManifest
                    {
                        Id = control.Id,
                        Kind = control.Kind == DeckElementKind.Radio ? "radio" : "select",
                        Section = "question",
                        Label = control.Label,
                        Expected = control.Expected,
                        Layout = control.Kind == DeckElementKind.Radio
                            ? control.Layout == DeckRadioLayout.Inline ? "inline" : "stacked"
                            : null,
                        Options = control.Options
                            .Select(option => new OptionManifest { Id = option.Id, Label = option.Label })
                            .ToList()
                    },
                    _ => throw Invalid("Type d’élément inconnu.", "ELEMENT_KIND_UNSUPPORTED")
                }).ToList()
            }).ToList()
        };

    private static DeckV2 FromManifest(
        DeckManifest manifest,
        IReadOnlyDictionary<string, ZipArchiveEntry> entries)
    {
        if (manifest.Cards is null || manifest.Cards.Count is < 1 or > DeckV2Parser.MaximumCards)
        {
            throw Invalid("Le manifeste doit contenir de 1 à 5 000 cartes.", "DECK_CARD_COUNT_INVALID");
        }

        var imagePaths = new HashSet<string>(StringComparer.Ordinal)
        {
            ManifestEntryName
        };
        var totalImageBytes = 0L;
        var cards = new List<DeckCardV2>(manifest.Cards.Count);
        for (var cardIndex = 0; cardIndex < manifest.Cards.Count; cardIndex++)
        {
            var card = manifest.Cards[cardIndex];
            if (card is null || card.Elements is null || card.Tags is null)
            {
                throw Invalid("Une carte compilée ne contient pas ses listes obligatoires.");
            }

            var uid = DeckIdentifier.Normalize(card.Uid, $"$.cards[{cardIndex}].uid");
            if (card.Elements.Count > DeckV2Parser.MaximumElementsPerCard)
            {
                throw Invalid("La carte contient trop d’éléments.", "ELEMENT_COUNT_INVALID");
            }

            var elements = new List<DeckElementV2>(card.Elements.Count);
            foreach (var element in card.Elements)
            {
                if (element is null)
                {
                    throw Invalid("Le manifeste contient un élément nul.", "ELEMENT_INVALID");
                }

                var section = element.Section switch
                {
                    "question" => DeckSection.Question,
                    "answer" => DeckSection.Answer,
                    _ => throw Invalid("La section d’un élément compilé est invalide.", "ELEMENT_SECTION_INVALID")
                };
                if (element.Layout is not null && element.Kind != "radio")
                {
                    throw Invalid("layout est réservé aux groupes radio.", "ELEMENT_INVALID");
                }

                switch (element.Kind)
                {
                    case "image":
                    {
                        // Previously compiled decks use the original UID casing in their image paths.
                        var expectedPath = GetImageEntryName(card.Uid, element.Id);
                        if (!string.Equals(element.Asset, expectedPath, StringComparison.Ordinal)
                            || !entries.TryGetValue(expectedPath, out var imageEntry)
                            || imageEntry.Length is < 1 or > DeckV2Parser.MaximumImageBytes)
                        {
                            throw Invalid($"L’image de l’élément « {element.Id} » est absente ou invalide.");
                        }

                        if (!imagePaths.Add(expectedPath))
                        {
                            throw Invalid("Une image compilée est référencée plusieurs fois.");
                        }

                        var imageData = ReadEntry(imageEntry, DeckV2Parser.MaximumImageBytes);
                        totalImageBytes += imageData.Length;
                        if (totalImageBytes > DeckV2Parser.MaximumTotalImageBytes)
                        {
                            throw Invalid("Les images compilées dépassent 50 Mio au total.", "IMAGE_TOTAL_SIZE_EXCEEDED");
                        }

                        elements.Add(new DeckImageV2(element.Id, section, expectedPath, element.Alt, imageData));
                        break;
                    }
                    case "checkbox":
                        if (section != DeckSection.Question)
                        {
                            throw Invalid("La section du contrôle est invalide.", "ELEMENT_SECTION_INVALID");
                        }

                        elements.Add(new DeckCheckboxV2(
                            element.Id,
                            element.Label ?? string.Empty,
                            element.ExpectedBoolean));
                        break;
                    case "radio":
                    case "select":
                    {
                        if (section != DeckSection.Question)
                        {
                            throw Invalid("La section du contrôle est invalide.", "ELEMENT_SECTION_INVALID");
                        }

                        if (element.Options is null || element.Options.Count is < 2 or > DeckV2Parser.MaximumOptionsPerControl)
                        {
                            throw Invalid("Le nombre d’options est invalide.", "OPTION_COUNT_INVALID");
                        }

                        var options = element.Options.Select(option => option is null
                            ? throw Invalid("Une option est nulle.", "ELEMENT_INVALID")
                            : new DeckOptionV2(option.Id ?? string.Empty, option.Label ?? string.Empty)).ToArray();
                        elements.Add(new DeckChoiceControlV2(
                            element.Id,
                            element.Kind == "radio" ? DeckElementKind.Radio : DeckElementKind.Select,
                            element.Label,
                            options,
                            element.Expected,
                            element.Layout switch
                            {
                                null or "stacked" => DeckRadioLayout.Stacked,
                                "inline" => DeckRadioLayout.Inline,
                                _ => throw Invalid("La disposition du groupe radio est invalide.", "ELEMENT_INVALID")
                            }));
                        break;
                    }
                    default:
                        throw Invalid($"Type d’élément inconnu : {element.Kind}", "ELEMENT_KIND_UNSUPPORTED");
                }
            }

            cards.Add(new DeckCardV2(
                uid,
                card.Instructions,
                card.Question,
                card.Answer,
                elements,
                card.Tags));
        }

        if (entries.Keys.Any(name => !imagePaths.Contains(name)))
        {
            throw Invalid("Le fichier compilé contient des entrées non déclarées.");
        }

        return new DeckV2(DeckIdentifier.Normalize(manifest.Uid, "$.uid"), manifest.Title, manifest.Language, cards);
    }

    private static byte[] ReadEntry(ZipArchiveEntry entry, int maximumBytes)
    {
        if (entry.Length < 0 || entry.Length > maximumBytes)
        {
            throw Invalid($"L’entrée {entry.FullName} dépasse la taille autorisée.");
        }

        using var source = entry.Open();
        using var output = new MemoryStream((int)entry.Length);
        var buffer = new byte[81920];
        var total = 0;
        while (true)
        {
            var read = source.Read(buffer);
            if (read == 0)
            {
                break;
            }

            total = checked(total + read);
            if (total > maximumBytes)
            {
                throw Invalid($"L’entrée {entry.FullName} dépasse la taille autorisée.");
            }

            output.Write(buffer, 0, read);
        }

        if (total != entry.Length)
        {
            throw Invalid($"La taille de l’entrée {entry.FullName} est incohérente.");
        }

        return output.ToArray();
    }

    private static string GetImageEntryName(string cardUid, string elementId) =>
        $"images/{cardUid}/{elementId}.bin";

    private static string SectionText(DeckSection section) =>
        section == DeckSection.Question ? "question" : "answer";

    private static void ValidateNoDuplicateProperties(JsonElement element, string path)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name))
                {
                    throw Invalid($"{path}.{property.Name} est déclaré plusieurs fois.");
                }

                ValidateNoDuplicateProperties(property.Value, $"{path}.{property.Name}");
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            var index = 0;
            foreach (var child in element.EnumerateArray())
            {
                ValidateNoDuplicateProperties(child, $"{path}[{index++}]");
            }
        }
    }

    private sealed class DeckManifest
    {
        public string Format { get; set; } = string.Empty;
        public int FileVersion { get; set; }
        public int SchemaVersion { get; set; }
        public string Uid { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Language { get; set; }
        public List<CardManifest>? Cards { get; set; }
    }

    private static InvalidDataException Invalid(string message, string code = "BDECK_INVALID") =>
        DeckDiagnostics.Invalid(code, message);

    private sealed class CardManifest
    {
        public string Uid { get; set; } = string.Empty;
        public string? Instructions { get; set; }
        public string? Question { get; set; }
        public string? Answer { get; set; }
        public List<string>? Tags { get; set; }
        public List<ElementManifest>? Elements { get; set; }
    }

    private sealed class ElementManifest
    {
        public string Id { get; set; } = string.Empty;
        public string Kind { get; set; } = string.Empty;
        public string Section { get; set; } = string.Empty;
        public string? Asset { get; set; }
        public string? Alt { get; set; }
        public string? Label { get; set; }
        public bool? ExpectedBoolean { get; set; }
        public string? Expected { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Layout { get; set; }
        public List<OptionManifest>? Options { get; set; }
    }

    private sealed class OptionManifest
    {
        public string Id { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
    }
}
