using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CertifBuddy.AvatarAssets;

/// <summary>
/// Manifeste d'un preset avatar exporté : proposition de contrat commun issue du spike BETA-US-019,
/// à confirmer en BETA-US-020. Le lecteur n'a besoin que de ce fichier et des PNG RGBA référencés.
/// </summary>
internal sealed record AvatarAssetManifest(
    string ContractVersion,
    string PresetId,
    int LogicalWidth,
    int LogicalHeight,
    AssetProvenance Source,
    IReadOnlyList<AvatarAnimation> Animations)
{
    public const string SpikeContractVersion = "0.1-spike";
    public const string FileName = "manifest.json";

    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NewLine = "\n",
    };

    public static AvatarAssetManifest Load(string directory)
    {
        var json = File.ReadAllText(Path.Combine(directory, FileName));
        return JsonSerializer.Deserialize<AvatarAssetManifest>(json, JsonOptions)
            ?? throw new InvalidDataException($"Manifeste vide dans {directory}.");
    }

    public void Save(string directory) =>
        File.WriteAllText(Path.Combine(directory, FileName), JsonSerializer.Serialize(this, JsonOptions) + "\n");
}

internal sealed record AssetProvenance(string Tool, string ToolVersion, string Recipe);

internal sealed record AvatarAnimation(string Id, bool Loop, IReadOnlyList<AvatarFrame> Frames);

/// <param name="Path">Chemin relatif au dossier du manifeste, séparateur « / ».</param>
/// <param name="RgbaSha256">Empreinte des octets RGBA décodés, indépendante de l'encodage PNG.</param>
internal sealed record AvatarFrame(string Path, int DurationMs, string RgbaSha256);

/// <summary>Métadonnées « standard » écrites par <c>atelier doc_export op=sheet meta=standard</c>.</summary>
internal sealed record AtelierSheet(
    [property: JsonPropertyName("frames")] IReadOnlyDictionary<string, AtelierSheetFrame> Frames,
    [property: JsonPropertyName("meta")] AtelierSheetMeta Meta)
{
    public static AtelierSheet Load(string path) =>
        JsonSerializer.Deserialize<AtelierSheet>(File.ReadAllText(path))
        ?? throw new InvalidDataException($"Métadonnées de spritesheet vides : {path}.");

    /// <summary>Frames de la feuille dans l'ordre de la timeline Atelier (« sheet 0 », « sheet 1 », …).</summary>
    public IReadOnlyList<AtelierSheetFrame> OrderedFrames()
    {
        var ordered = new AtelierSheetFrame[Frames.Count];
        foreach (var (key, frame) in Frames)
        {
            var separator = key.LastIndexOf(' ');
            if (separator < 0
                || !int.TryParse(key.AsSpan(separator + 1), out var index)
                || index < 0
                || index >= ordered.Length
                || ordered[index] is not null)
            {
                throw new InvalidDataException($"Clé de frame inattendue ou dupliquée : « {key} ».");
            }

            ordered[index] = frame;
        }

        return ordered;
    }
}

internal sealed record AtelierSheetFrame(
    [property: JsonPropertyName("duration")] int Duration,
    [property: JsonPropertyName("frame")] AtelierRect Frame,
    [property: JsonPropertyName("trimmed")] bool Trimmed,
    [property: JsonPropertyName("rotated")] bool Rotated);

internal sealed record AtelierRect(
    [property: JsonPropertyName("x")] int X,
    [property: JsonPropertyName("y")] int Y,
    [property: JsonPropertyName("w")] int W,
    [property: JsonPropertyName("h")] int H);

internal sealed record AtelierSheetMeta(
    [property: JsonPropertyName("app")] string App,
    [property: JsonPropertyName("version")] string Version,
    [property: JsonPropertyName("format")] string Format,
    [property: JsonPropertyName("image")] string Image,
    [property: JsonPropertyName("scale")] string Scale,
    [property: JsonPropertyName("frameTags")] IReadOnlyList<AtelierFrameTag> FrameTags);

internal sealed record AtelierFrameTag(
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("from")] int From,
    [property: JsonPropertyName("to")] int To,
    [property: JsonPropertyName("direction")] string Direction);
