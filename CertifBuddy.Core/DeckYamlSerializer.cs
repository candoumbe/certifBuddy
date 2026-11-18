using System.Text;
using YamlDotNet.Serialization;

namespace CertifBuddy.Core;

public static class DeckYamlSerializer
{
    public static byte[] Write(DeckV2 deck)
    {
        DeckV2Validator.Validate(deck, validateBusiness: false);
        var source = Map(
            ("schemaVersion", 2),
            ("uid", deck.Uid.ToUpperInvariant()),
            ("title", deck.Title),
            ("language", deck.Language),
            ("cards", deck.Cards.Select(card => Map(
                ("uid", card.Uid.ToUpperInvariant()),
                ("instructions", card.Instructions),
                ("question", card.Question),
                ("answer", card.Answer),
                ("elements", card.Elements.Select(Element).ToArray()),
                ("tags", card.Tags))).ToArray()));
        var yaml = new SerializerBuilder()
            .WithQuotingNecessaryStrings()
            .DisableAliases()
            .Build()
            .Serialize(source);
        var bytes = Encoding.UTF8.GetBytes(yaml);
        if (bytes.Length > DeckV2Parser.MaximumSourceSizeBytes)
        {
            throw new InvalidDataException("Le YAML produit dépasse 50 Mio.");
        }

        return bytes;
    }

    private static Dictionary<string, object?> Element(DeckElementV2 element) =>
        element switch
        {
            DeckImageV2 image => Map(
                ("id", image.Id), ("kind", "image"),
                ("section", image.Section == DeckSection.Question ? "question" : "answer"),
                ("asset", image.AssetName), ("alt", image.Alt)),
            DeckCheckboxV2 checkbox => Map(
                ("id", checkbox.Id), ("kind", "checkbox"), ("section", "question"),
                ("label", checkbox.Label), ("expected", checkbox.Expected)),
            DeckChoiceControlV2 control => Map(
                ("id", control.Id),
                ("kind", control.Kind == DeckElementKind.Radio ? "radio" : "select"),
                ("section", "question"), ("label", control.Label),
                ("layout", control.Kind == DeckElementKind.Radio
                    ? control.Layout == DeckRadioLayout.Inline ? "inline" : "stacked"
                    : null),
                ("expected", control.Expected),
                ("options", control.Options.Select(option =>
                    Map(("id", option.Id), ("label", option.Label))).ToArray())),
            _ => throw new InvalidDataException("Type d’élément inconnu.")
        };

    private static Dictionary<string, object?> Map(params (string Key, object? Value)[] fields) =>
        fields.Where(field => field.Value is not null)
            .ToDictionary(field => field.Key, field => field.Value, StringComparer.Ordinal);
}
