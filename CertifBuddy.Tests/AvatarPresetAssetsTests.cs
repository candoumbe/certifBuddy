using CertifBuddy.AvatarAssets;
using CertifBuddy.Core;

namespace CertifBuddy.Tests;

/// <summary>Production checks of the delivered presets (BETA-US-021, BETA-US-022, BETA-US-023 and preset-sun).</summary>
[TestClass]
public sealed class AvatarPresetAssetsTests
{
    public static IEnumerable<object[]> Presets => AvatarStoryboard.PresetIds.Select(id => new object[] { id });

    [TestMethod]
    [DynamicData(nameof(Presets))]
    public void DeliveredPreset_MatchesTheStoryboardAndItsManifest(string presetId)
    {
        var directory = PresetDirectory(presetId);

        Assert.IsEmpty(AssetComparer.Verify(directory, requireComplete: true));
        var manifest = AvatarAssetManifest.Load(directory);
        Assert.AreEqual(presetId, manifest.PresetId);
        Assert.AreEqual("atelier", manifest.Source.Tool);
        Assert.AreEqual("0.2.0", manifest.Source.ToolVersion);
        Assert.AreEqual($"tools/avatar-assets/atelier/{presetId}.recipe", manifest.Source.Recipe);
        Assert.AreEqual(33, manifest.Animations.Sum(animation => animation.Frames.Count));
    }

    [TestMethod]
    [DynamicData(nameof(Presets))]
    public void VersionedRecipe_IsTheCompilationOfThePoseKit(string presetId)
    {
        var kit = PoseKit.Load(KitPath(presetId));
        var recipe = File.ReadAllText(Path.Combine(RepositoryRoot, "tools", "avatar-assets", "atelier", $"{presetId}.recipe"));

        Assert.AreEqual(kit.CompileRecipe(), recipe.ReplaceLineEndings("\n"));
        Assert.AreEqual(presetId, kit.PresetId);
    }

    [TestMethod]
    [DynamicData(nameof(Presets))]
    public void AtelierExports_ReproduceTheKitPixelsFrameByFrame(string presetId)
    {
        var kit = PoseKit.Load(KitPath(presetId));
        var directory = PresetDirectory(presetId);

        foreach (var (animation, index, pixels) in kit.ComposeAll())
        {
            var exported = RgbaImage.Load(Path.Combine(directory, animation.Id, $"{index:D2}.png"));
            CollectionAssert.AreEqual(kit.ToImage(pixels).Rgba, exported.Rgba, $"{presetId} {animation.Id}/{index:D2}");
        }
    }

    [TestMethod]
    public void DeliveredPresets_AreDistinctAndNeverShareAFrame()
    {
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var presetId in AvatarStoryboard.PresetIds)
        {
            var manifest = AvatarAssetManifest.Load(PresetDirectory(presetId));
            foreach (var frame in manifest.Animations.SelectMany(animation => animation.Frames))
            {
                if (owners.TryGetValue(frame.RgbaSha256, out var owner) && owner != presetId)
                {
                    Assert.Fail($"{presetId}/{frame.Path} reprend une frame de {owner}.");
                }

                owners[frame.RgbaSha256] = presetId;
            }
        }

        CollectionAssert.AreEquivalent(
            AvatarStoryboard.PresetIds.ToArray(),
            Directory.GetDirectories(Path.Combine(RepositoryRoot, "assets", "avatars")).Select(Path.GetFileName).ToArray());
    }

    [TestMethod]
    [DynamicData(nameof(Presets))]
    public void PoseKit_UsesOnlyItsOwnApprovedPalette(string presetId)
    {
        var palettes = AvatarStoryboard.PresetIds.ToDictionary(
            id => id,
            id => PoseKit.Load(KitPath(id)).Palette.Select(entry => entry.Color[..7]).ToHashSet(StringComparer.Ordinal));
        var approved = new Dictionary<string, string[]>
        {
            ["preset-owl"] = ["#283657", "#eab45e", "#f4e7c9"],
            ["preset-fox"] = ["#c85b35", "#f2c35d", "#fff0d7"],
            ["preset-axolotl"] = ["#4d9f98", "#e77991", "#e9f4f2"],
            ["preset-sun"] = ["#c4a854", "#f0f0f0", "#375f8c", "#d7263d", "#fff8f8"],
            ["preset-cat"] = ["#a3a8c0", "#f8f3fa", "#ef8fb0"],
            ["preset-dog"] = ["#b98154", "#3f7fd1", "#f6e3c6"],
            ["preset-panda"] = ["#f7f7f2", "#2c2c34", "#6cbf4a"],
            ["preset-gibbon"] = ["#7a5a43", "#efe2cf", "#f3d34a"],
            ["preset-chameleon"] = ["#66ba4f", "#2c7a35", "#9c6b45"],
        };

        foreach (var color in approved[presetId])
        {
            Assert.Contains(color, palettes[presetId]);
            foreach (var other in AvatarStoryboard.PresetIds.Where(id => id != presetId))
            {
                Assert.DoesNotContain(color, palettes[other], $"{color} de {presetId} apparaît dans {other}.");
            }
        }
    }

    [STATestMethod]
    [DynamicData(nameof(Presets))]
    public void WpfRender_DeliveredPreset_IsPixelExactAtTargetScale(string presetId)
    {
        var result = WpfRenderCheck.Render(PresetDirectory(presetId), scale: AvatarStoryboard.DisplayScale, dpi: 120);

        Assert.IsEmpty(result.Problems);
        Assert.AreEqual(0, result.ForeignPixels);
        CollectionAssert.AreEqual(new[] { 5 }, result.PixelWidths.ToArray());
    }

    internal static string RepositoryRoot { get; } = FindRepositoryRoot();

    internal static string PresetDirectory(string presetId) => Path.Combine(RepositoryRoot, "assets", "avatars", presetId);

    private static string KitPath(string presetId) =>
        Path.Combine(RepositoryRoot, "tools", "avatar-assets", "presets", $"{presetId}.kit.json");

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CertifBuddy.sln")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Racine du dépôt introuvable.");
    }
}
