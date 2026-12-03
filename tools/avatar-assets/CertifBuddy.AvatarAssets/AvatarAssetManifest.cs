using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CertifBuddy.AvatarAssets;

/// <summary>
/// Manifeste versionné d'un preset avatar exporté. Le lecteur n'a besoin que de ce fichier et des PNG RGBA référencés.
/// </summary>
internal sealed record AvatarAssetManifest(
    string ContractVersion,
    string PresetId,
    int LogicalWidth,
    int LogicalHeight,
    AssetProvenance Source,
    IReadOnlyList<AvatarAnimation> Animations,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool MirrorMoveWhenGoingLeft = false)
{
    public const string CurrentContractVersion = "1.0.0";
    public const string FileName = "manifest.json";

    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        NewLine = "\n",
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static bool IsStableIdentifier(string? value)
    {
        if (string.IsNullOrEmpty(value) || value[0] is < 'a' or > 'z')
        {
            return false;
        }

        var previousWasSeparator = false;
        for (var index = 1; index < value.Length; index++)
        {
            var character = value[index];
            if (character == '-')
            {
                if (previousWasSeparator)
                {
                    return false;
                }

                previousWasSeparator = true;
            }
            else if (character is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                previousWasSeparator = false;
            }
            else
            {
                return false;
            }
        }

        return !previousWasSeparator;
    }

    public static bool IsValidFramePath(string? path, string animationId)
    {
        if (!IsStableIdentifier(animationId))
        {
            return false;
        }

        var prefix = animationId + "/";
        if (path is null || !path.StartsWith(prefix, StringComparison.Ordinal) || path.Contains('\\'))
        {
            return false;
        }

        var fileName = path.AsSpan(prefix.Length);
        if (!fileName.EndsWith(".png", StringComparison.Ordinal))
        {
            return false;
        }

        var frameNumber = fileName[..^4];
        return frameNumber.Length >= 2 && frameNumber.IndexOfAnyExceptInRange('0', '9') < 0;
    }

    public static bool IsValidRgbaSha256(string? value) =>
        value is { Length: 64 }
        && value.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');

    public static bool IsSafeRelativePath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Contains('\\') || Path.IsPathRooted(value))
        {
            return false;
        }

        return value.Split('/').All(segment =>
            segment.Length > 0
            && segment is not "." and not ".."
            && segment.All(character =>
                character is >= 'a' and <= 'z'
                    or >= 'A' and <= 'Z'
                    or >= '0' and <= '9'
                    or '.' or '_' or '-'));
    }

    public static bool IsValidSourceToolId(string? value) =>
        value is { Length: > 0 }
        && value[0] is >= 'a' and <= 'z'
        && value.All(character =>
            character is >= 'a' and <= 'z'
                or >= '0' and <= '9'
                or '.' or '_' or '-');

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
