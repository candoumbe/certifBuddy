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
            throw new InvalidDataException("Le fichier compilé dépasse 50 Mio.");
        }

        return output.ToArray();
    }

    public static DeckV2 Read(ReadOnlySpan<byte> fileData)
    {
        if (fileData.Length is 0 or > DeckV2Parser.MaximumCompiledSizeBytes)
        {
            throw new InvalidDataException("Le fichier compilé doit faire au maximum 50 Mio.");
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
                    throw new InvalidDataException($"Entrée compilée dupliquée : {entry.FullName}");
                }

                if (entry.FullName.Contains('\\')
                    || entry.FullName.StartsWith("/", StringComparison.Ordinal)
                    || entry.FullName.Split('/').Any(segment => segment is "" or "." or ".."))
                {
                    throw new InvalidDataException("Le fichier compilé contient un chemin d’entrée invalide.");
                }
            }

            if (!entries.TryGetValue(ManifestEntryName, out var manifestEntry)
                || manifestEntry.Length > DeckV2Parser.MaximumCompiledSizeBytes)
            {
                throw new InvalidDataException("Le manifeste compilé est absent ou dépasse la limite.");
            }

            var manifestBytes = ReadEntry(manifestEntry, DeckV2Parser.MaximumCompiledSizeBytes);
            using var document = JsonDocument.Parse(
                manifestBytes,
                new JsonDocumentOptions { MaxDepth = 32 });
            ValidateNoDuplicateProperties(document.RootElement, "$");
            var manifest = JsonSerializer.Deserialize<DeckManifest>(manifestBytes, JsonOptions)
                ?? throw new InvalidDataException("Le manifeste compilé est vide.");
            if (!string.Equals(manifest.Format, "certif-buddy-deck", StringComparison.Ordinal))
            {
                throw new InvalidDataException("Le type de fichier compilé n’est pas pris en charge.");
            }

            if (manifest.FileVersion != FileVersion)
            {
                throw new InvalidDataException(
                    $"La version du fichier compilé {manifest.FileVersion} n’est pas prise en charge.");
            }

            if (manifest.SchemaVersion != 2)
            {
                throw new InvalidDataException(
                    $"La version de schéma {manifest.SchemaVersion} n’est pas prise en charge.");
            }

            var deck = FromManifest(manifest, entries);
            DeckV2Validator.Validate(deck);
            return deck;
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception exception) when (
            exception is JsonException
                or IOException
                or InvalidOperationException
                or ArgumentException)
        {
            throw new InvalidDataException($"Le fichier compilé est invalide : {exception.Message}", exception);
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
                        Options = control.Options
                            .Select(option => new OptionManifest { Id = option.Id, Label = option.Label })
                            .ToList()
                    },
                    _ => throw new InvalidDataException("Type d’élément inconnu.")
                }).ToList()
            }).ToList()
        };

    private static DeckV2 FromManifest(
        DeckManifest manifest,
        IReadOnlyDictionary<string, ZipArchiveEntry> entries)
    {
        if (manifest.Cards is null || manifest.Cards.Count is < 1 or > DeckV2Parser.MaximumCards)
        {
            throw new InvalidDataException("Le manifeste doit contenir de 1 à 5 000 cartes.");
        }

        var imagePaths = new HashSet<string>(StringComparer.Ordinal)
        {
            ManifestEntryName
        };
        var totalImageBytes = 0L;
        var cards = new List<DeckCardV2>(manifest.Cards.Count);
        foreach (var card in manifest.Cards)
        {
            if (card is null || card.Elements is null || card.Tags is null)
            {
                throw new InvalidDataException("Une carte compilée ne contient pas ses listes obligatoires.");
            }

            if (card.Elements.Count > DeckV2Parser.MaximumElementsPerCard)
            {
                throw new InvalidDataException("La carte contient trop d’éléments.");
            }

            var elements = new List<DeckElementV2>(card.Elements.Count);
            foreach (var element in card.Elements)
            {
                if (element is null)
                {
                    throw new InvalidDataException("Le manifeste contient un élément nul.");
                }

                var section = element.Section switch
                {
                    "question" => DeckSection.Question,
                    "answer" => DeckSection.Answer,
                    _ => throw new InvalidDataException("La section d’un élément compilé est invalide.")
                };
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
                            throw new InvalidDataException($"L’image de l’élément « {element.Id} » est absente ou invalide.");
                        }

                        if (!imagePaths.Add(expectedPath))
                        {
                            throw new InvalidDataException("Une image compilée est référencée plusieurs fois.");
                        }

                        var imageData = ReadEntry(imageEntry, DeckV2Parser.MaximumImageBytes);
                        totalImageBytes += imageData.Length;
                        if (totalImageBytes > DeckV2Parser.MaximumTotalImageBytes)
                        {
                            throw new InvalidDataException("Les images compilées dépassent 50 Mio au total.");
                        }

                        elements.Add(new DeckImageV2(element.Id, section, expectedPath, element.Alt, imageData));
                        break;
                    }
                    case "checkbox":
                        if (section != DeckSection.Question || element.Label is null)
                        {
                            throw new InvalidDataException("La section ou le libellé du contrôle est invalide.");
                        }

                        elements.Add(new DeckCheckboxV2(
                            element.Id,
                            element.Label ?? string.Empty,
                            element.ExpectedBoolean));
                        break;
                    case "radio":
                    case "select":
                    {
                        if (section != DeckSection.Question || element.Options is null
                            || element.Options.Count is < 2 or > DeckV2Parser.MaximumOptionsPerControl
                            || element.Options.Any(option => option?.Id is null || option.Label is null))
                        {
                            throw new InvalidDataException("La section ou les options du contrôle sont invalides.");
                        }

                        var options = element.Options?
                            .Select(option => new DeckOptionV2(
                                option?.Id ?? string.Empty,
                                option?.Label ?? string.Empty))
                            .ToArray()
                            ?? throw new InvalidDataException("La liste des options est absente.");
                        elements.Add(new DeckChoiceControlV2(
                            element.Id,
                            element.Kind == "radio" ? DeckElementKind.Radio : DeckElementKind.Select,
                            element.Label,
                            options,
                            element.Expected));
                        break;
                    }
                    default:
                        throw new InvalidDataException($"Type d’élément inconnu : {element.Kind}");
                }
            }

            cards.Add(new DeckCardV2(
                DeckIdentifier.Normalize(card.Uid, "$.cards.uid"),
                card.Instructions,
                card.Question,
                card.Answer,
                elements,
                card.Tags));
        }

        if (entries.Keys.Any(name => !imagePaths.Contains(name)))
        {
            throw new InvalidDataException("Le fichier compilé contient des entrées non déclarées.");
        }

        return new DeckV2(DeckIdentifier.Normalize(manifest.Uid, "$.uid"), manifest.Title, manifest.Language, cards);
    }

    private static byte[] ReadEntry(ZipArchiveEntry entry, int maximumBytes)
    {
        if (entry.Length < 0 || entry.Length > maximumBytes)
        {
            throw new InvalidDataException($"L’entrée {entry.FullName} dépasse la taille autorisée.");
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
                throw new InvalidDataException($"L’entrée {entry.FullName} dépasse la taille autorisée.");
            }

            output.Write(buffer, 0, read);
        }

        if (total != entry.Length)
        {
            throw new InvalidDataException($"La taille de l’entrée {entry.FullName} est incohérente.");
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
                    throw new InvalidDataException($"{path}.{property.Name} est déclaré plusieurs fois.");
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
        public List<OptionManifest>? Options { get; set; }
    }

    private sealed class OptionManifest
    {
        public string Id { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
    }
}
