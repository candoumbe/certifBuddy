using System.IO;

namespace CertifBuddy.AvatarAssets;

/// <summary>Convertit une spritesheet Atelier en frames PNG RGBA et manifeste du contrat commun.</summary>
internal static class AssetNormalizer
{
    public sealed record NormalizedPreset(AvatarAssetManifest Manifest, IReadOnlyDictionary<string, RgbaImage> Frames);

    public static NormalizedPreset Normalize(AtelierSheet sheet, RgbaImage sheetImage, string presetId, string recipe)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(presetId);
        if (sheet.Meta.App != "atelier" || sheet.Meta.Format != "RGBA8888" || sheet.Meta.Scale != "1")
        {
            throw new InvalidDataException(
                $"Export Atelier attendu en RGBA8888 à l'échelle 1 (reçu {sheet.Meta.App}/{sheet.Meta.Format}/échelle {sheet.Meta.Scale}).");
        }

        if (sheet.Meta.FrameTags is not { Count: > 0 })
        {
            throw new InvalidDataException("La spritesheet ne déclare aucune animation (tag Atelier).");
        }

        var timeline = sheet.OrderedFrames();
        var size = timeline[0].Frame;
        var frames = new Dictionary<string, RgbaImage>(StringComparer.Ordinal);
        var animations = new List<AvatarAnimation>();

        foreach (var tag in sheet.Meta.FrameTags)
        {
            if (tag.From < 0 || tag.To >= timeline.Count || tag.From > tag.To)
            {
                throw new InvalidDataException($"Plage invalide pour l'animation « {tag.Name} » : {tag.From}..{tag.To}.");
            }

            var indexes = tag.Direction switch
            {
                "forward" => Enumerable.Range(tag.From, tag.To - tag.From + 1),
                "reverse" => Enumerable.Range(tag.From, tag.To - tag.From + 1).Reverse(),
                _ => throw new NotSupportedException($"Direction « {tag.Direction} » non prise en charge par le spike."),
            };

            var animationFrames = new List<AvatarFrame>();
            foreach (var (index, position) in indexes.Select((index, position) => (index, position)))
            {
                var source = timeline[index];
                if (source.Trimmed || source.Rotated || source.Frame.W != size.W || source.Frame.H != size.H)
                {
                    throw new InvalidDataException($"Frame {index} rognée, pivotée ou de taille différente.");
                }

                if (source.Duration <= 0)
                {
                    throw new InvalidDataException($"Frame {index} : durée non positive ({source.Duration} ms).");
                }

                var image = sheetImage.Crop(source.Frame.X, source.Frame.Y, source.Frame.W, source.Frame.H);
                var path = $"{tag.Name}/{position:D2}.png";
                frames.Add(path, image);
                animationFrames.Add(new AvatarFrame(path, source.Duration, image.Sha256()));
            }

            // Atelier n'exporte pas de nombre de boucles dans ses métadonnées : le spike boucle toujours.
            animations.Add(new AvatarAnimation(tag.Name, Loop: true, animationFrames));
        }

        var manifest = new AvatarAssetManifest(
            AvatarAssetManifest.SpikeContractVersion,
            presetId,
            size.W,
            size.H,
            new AssetProvenance(sheet.Meta.App, sheet.Meta.Version, recipe),
            animations);

        return new NormalizedPreset(manifest, frames);
    }

    public static void Write(NormalizedPreset preset, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory))
        {
            Directory.Delete(outputDirectory, recursive: true);
        }

        Directory.CreateDirectory(outputDirectory);
        foreach (var (path, image) in preset.Frames)
        {
            var target = Path.Combine(outputDirectory, path.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            image.SavePng(target);
        }

        preset.Manifest.Save(outputDirectory);
    }
}
