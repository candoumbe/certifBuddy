using System.IO;
using System.Text.Json;

namespace CertifBuddy.AvatarAssets;

/// <summary>
/// Vérifie un preset exporté et compare deux exports : métadonnées, ordre des frames, durées, boucles
/// et pixels décodés. L'identité binaire des fichiers PNG n'est pas exigée.
/// </summary>
internal static class AssetComparer
{
    public static IReadOnlyList<string> Verify(string directory)
    {
        var problems = new List<string>();
        var manifest = AvatarAssetManifest.Load(directory);
        if (manifest.LogicalWidth <= 0 || manifest.LogicalHeight <= 0)
        {
            problems.Add("Dimensions logiques non positives.");
        }

        foreach (var animation in manifest.Animations)
        {
            if (animation.Frames.Count == 0)
            {
                problems.Add($"{animation.Id} : aucune frame.");
            }

            foreach (var frame in animation.Frames)
            {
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

                if (frame.DurationMs <= 0)
                {
                    problems.Add($"{frame.Path} : durée non positive.");
                }

                if (image.Sha256() != frame.RgbaSha256)
                {
                    problems.Add($"{frame.Path} : pixels décodés différents de l'empreinte du manifeste.");
                }
            }
        }

        return problems;
    }

    public static IReadOnlyList<string> Compare(string expectedDirectory, string actualDirectory)
    {
        var problems = new List<string>();
        problems.AddRange(Verify(expectedDirectory).Select(p => $"attendu : {p}"));
        problems.AddRange(Verify(actualDirectory).Select(p => $"obtenu : {p}"));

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
