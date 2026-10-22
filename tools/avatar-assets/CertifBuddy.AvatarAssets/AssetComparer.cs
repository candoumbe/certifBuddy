using System.IO;
using CertifBuddy.Core;
using System.Text.Json;

namespace CertifBuddy.AvatarAssets;

/// <summary>
/// Vérifie un preset exporté et compare deux exports : métadonnées, ordre des frames, durées, boucles
/// et pixels décodés. L'identité binaire des fichiers PNG n'est pas exigée.
/// </summary>
internal static class AssetComparer
{
    public static IReadOnlyList<string> Verify(string directory, bool requireComplete = false)
    {
        var problems = new List<string>();
        var manifest = AvatarAssetManifest.Load(directory);
        if (requireComplete)
        {
            problems.AddRange(VerifyStoryboard(manifest, Path.GetFileName(Path.TrimEndingDirectorySeparator(directory))));
        }

        if (manifest.ContractVersion != AvatarAssetManifest.CurrentContractVersion)
        {
            problems.Add($"Version de contrat non prise en charge : {manifest.ContractVersion}.");
        }

        if (!AvatarAssetManifest.IsStableIdentifier(manifest.PresetId))
        {
            problems.Add($"Identifiant de preset invalide : {manifest.PresetId}.");
        }

        if (manifest.LogicalWidth != 32 || manifest.LogicalHeight != 32)
        {
            problems.Add($"Dimensions logiques attendues : 32x32 (reçu {manifest.LogicalWidth}x{manifest.LogicalHeight}).");
        }

        if (manifest.Source is null
            || !AvatarAssetManifest.IsValidSourceToolId(manifest.Source.Tool)
            || string.IsNullOrWhiteSpace(manifest.Source.ToolVersion)
            || !AvatarAssetManifest.IsSafeRelativePath(manifest.Source.Recipe))
        {
            problems.Add("Provenance source invalide (outil, version ou recette).");
        }

        if (manifest.Animations is not { Count: > 0 })
        {
            problems.Add("Le manifeste doit contenir au moins une animation.");
            return problems;
        }

        var animationIds = new HashSet<string>(StringComparer.Ordinal);
        var framePaths = new HashSet<string>(StringComparer.Ordinal);
        foreach (var animation in manifest.Animations)
        {
            if (animation is null)
            {
                problems.Add("Le manifeste contient une animation nulle.");
                continue;
            }

            if (!AvatarAssetManifest.IsStableIdentifier(animation.Id))
            {
                problems.Add($"Identifiant d’animation invalide : {animation.Id}.");
            }
            else if (!animationIds.Add(animation.Id))
            {
                problems.Add($"Identifiant d’animation dupliqué : {animation.Id}.");
            }

            if (animation.Frames is not { Count: > 0 })
            {
                problems.Add($"{animation.Id} : aucune frame.");
                continue;
            }

            foreach (var frame in animation.Frames)
            {
                if (frame is null)
                {
                    problems.Add($"{animation.Id} : frame nulle.");
                    continue;
                }

                if (!AvatarAssetManifest.IsValidFramePath(frame.Path, animation.Id))
                {
                    problems.Add($"{frame.Path} : chemin de frame invalide.");
                    continue;
                }

                if (!framePaths.Add(frame.Path))
                {
                    problems.Add($"{frame.Path} : chemin de frame dupliqué.");
                    continue;
                }

                if (frame.DurationMs <= 0)
                {
                    problems.Add($"{frame.Path} : durée non positive.");
                }

                if (!AvatarAssetManifest.IsValidRgbaSha256(frame.RgbaSha256))
                {
                    problems.Add($"{frame.Path} : empreinte SHA-256 invalide.");
                    continue;
                }

                var path = Path.Combine(directory, frame.Path.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(path))
                {
                    problems.Add($"{frame.Path} : fichier absent.");
                    continue;
                }

                var image = RgbaImage.Load(path);
                if (image.Width != manifest.LogicalWidth || image.Height != manifest.LogicalHeight)
                {
                    problems.Add($"{frame.Path} : {image.Width}x{image.Height} au lieu de {manifest.LogicalWidth}x{manifest.LogicalHeight}.");
                }

                var hasTransparency = false;
                var hasVisiblePixel = false;
                for (var alphaIndex = 3; alphaIndex < image.Rgba.Length; alphaIndex += 4)
                {
                    hasTransparency |= image.Rgba[alphaIndex] < byte.MaxValue;
                    hasVisiblePixel |= image.Rgba[alphaIndex] > 0;
                }

                if (!hasTransparency || !hasVisiblePixel)
                {
                    problems.Add($"{frame.Path} : l’image doit contenir des pixels visibles et transparents.");
                }

                if (image.Sha256() != frame.RgbaSha256)
                {
                    problems.Add($"{frame.Path} : pixels décodés différents de l'empreinte du manifeste.");
                }
            }
        }

        return problems;
    }

    /// <summary>
    /// Contrôle qu'un preset livré est complet : preset approuvé rangé dans son propre dossier, les huit animations
    /// du storyboard dans l'ordre, leurs boucles et durées, et aucune frame provenant d'un autre dossier.
    /// </summary>
    public static IReadOnlyList<string> VerifyStoryboard(AvatarAssetManifest manifest, string folderName)
    {
        var problems = new List<string>();
        if (!AvatarStoryboard.PresetIds.Contains(manifest.PresetId) || manifest.PresetId != folderName)
        {
            problems.Add($"Preset « {manifest.PresetId} » non approuvé ou rangé dans le dossier « {folderName} ».");
        }

        var actual = manifest.Animations?.Select(a => a?.Id).ToArray() ?? [];
        var expected = AvatarStoryboard.Animations.Select(spec => spec.Id).ToArray();
        if (!actual.SequenceEqual(expected))
        {
            problems.Add($"Animations [{string.Join(", ", actual)}] au lieu de [{string.Join(", ", expected)}] (storyboard).");
            return problems;
        }

        foreach (var (animation, spec) in manifest.Animations!.Zip(AvatarStoryboard.Animations))
        {
            if (animation.Loop != spec.Loop)
            {
                problems.Add($"{spec.Id} : boucle {animation.Loop} au lieu de {spec.Loop}.");
            }

            var durations = animation.Frames?.Select(frame => frame?.DurationMs ?? 0).ToArray() ?? [];
            if (!durations.SequenceEqual(spec.FrameDurationsMs))
            {
                problems.Add($"{spec.Id} : durées {string.Join("/", durations)} ms au lieu de {string.Join("/", spec.FrameDurationsMs)} ms.");
            }
        }

        return problems;
    }

    public static IReadOnlyList<string> Compare(string expectedDirectory, string actualDirectory)
    {
        var problems = new List<string>();
        problems.AddRange(Verify(expectedDirectory).Select(p => $"attendu : {p}"));
        problems.AddRange(Verify(actualDirectory).Select(p => $"obtenu : {p}"));
        if (problems.Count > 0)
        {
            return problems;
        }

        var expected = AvatarAssetManifest.Load(expectedDirectory);
        var actual = AvatarAssetManifest.Load(actualDirectory);
        var expectedJson = JsonSerializer.Serialize(expected, AvatarAssetManifest.JsonOptions);
        var actualJson = JsonSerializer.Serialize(actual, AvatarAssetManifest.JsonOptions);
        if (expectedJson != actualJson)
        {
            problems.Add("Manifestes différents (identifiants, ordre des frames, durées, boucles ou empreintes).");
        }

        foreach (var frame in expected.Animations.SelectMany(a => a.Frames))
        {
            var relative = frame.Path.Replace('/', Path.DirectorySeparatorChar);
            var actualPath = Path.Combine(actualDirectory, relative);
            if (!File.Exists(actualPath))
            {
                continue;
            }

            var left = RgbaImage.Load(Path.Combine(expectedDirectory, relative));
            var right = RgbaImage.Load(actualPath);
            if (left.Width != right.Width || left.Height != right.Height || !left.Rgba.AsSpan().SequenceEqual(right.Rgba))
            {
                problems.Add($"{frame.Path} : pixels décodés différents.");
            }
        }

        return problems;
    }
}
