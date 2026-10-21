using CertifBuddy.AvatarAssets;

namespace CertifBuddy.Tests;

[TestClass]
public sealed class AvatarAssetsSpikeTests
{
    private string _testDirectory = null!;

    [TestInitialize]
    public void Initialize()
    {
        _testDirectory = Path.Combine(Path.GetTempPath(), "CertifBuddy.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDirectory);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, recursive: true);
        }
    }

    [TestMethod]
    public void Normalize_AtelierSheet_KeepsTimelineOrderDurationsAndTransparentPixels()
    {
        var preset = AssetNormalizer.Normalize(CreateSheet(), CreateSheetImage(), "demo", "recipes/demo.recipe");

        var manifest = preset.Manifest;
        Assert.AreEqual(AvatarAssetManifest.SpikeContractVersion, manifest.ContractVersion);
        Assert.AreEqual(2, manifest.LogicalWidth);
        Assert.AreEqual(1, manifest.LogicalHeight);
        Assert.AreEqual("recipes/demo.recipe", manifest.Source.Recipe);
        var animation = manifest.Animations.Single();
        Assert.AreEqual("idle", animation.Id);
        Assert.IsTrue(animation.Loop);
        CollectionAssert.AreEqual(new[] { "idle/00.png", "idle/01.png" }, animation.Frames.Select(f => f.Path).ToArray());
        CollectionAssert.AreEqual(new[] { 400, 150 }, animation.Frames.Select(f => f.DurationMs).ToArray());
        CollectionAssert.AreEqual(new byte[] { 255, 0, 0, 255, 0, 0, 0, 0 }, preset.Frames["idle/00.png"].Rgba);
        CollectionAssert.AreEqual(new byte[] { 0, 0, 255, 96, 0, 255, 0, 255 }, preset.Frames["idle/01.png"].Rgba);
        Assert.AreEqual(preset.Frames["idle/01.png"].Sha256(), animation.Frames[1].RgbaSha256);
    }

    [TestMethod]
    public void Normalize_NonPositiveDuration_IsRejected()
    {
        var sheet = CreateSheet(secondDuration: 0);

        Assert.ThrowsExactly<InvalidDataException>(() => AssetNormalizer.Normalize(sheet, CreateSheetImage(), "demo", "r"));
    }

    [TestMethod]
    public void Normalize_PingPongDirection_IsRejectedInsteadOfGuessed()
    {
        var sheet = CreateSheet(direction: "pingpong");

        Assert.ThrowsExactly<NotSupportedException>(() => AssetNormalizer.Normalize(sheet, CreateSheetImage(), "demo", "r"));
    }

    [TestMethod]
    public void WriteThenCompare_RoundTripsDecodedPixelsAndMetadata()
    {
        var preset = AssetNormalizer.Normalize(CreateSheet(), CreateSheetImage(), "demo", "r");
        var first = Path.Combine(_testDirectory, "first");
        var second = Path.Combine(_testDirectory, "second");

        AssetNormalizer.Write(preset, first);
        AssetNormalizer.Write(preset, second);

        Assert.IsEmpty(AssetComparer.Verify(first));
        Assert.IsEmpty(AssetComparer.Compare(first, second));
        CollectionAssert.AreEqual(preset.Frames["idle/01.png"].Rgba, RgbaImage.Load(Path.Combine(first, "idle", "01.png")).Rgba);
    }

    [TestMethod]
    public void Compare_ChangedPixelOrDuration_IsReported()
    {
        var preset = AssetNormalizer.Normalize(CreateSheet(), CreateSheetImage(), "demo", "r");
        var expected = Path.Combine(_testDirectory, "expected");
        var pixelChanged = Path.Combine(_testDirectory, "pixel");
        var durationChanged = Path.Combine(_testDirectory, "duration");
        AssetNormalizer.Write(preset, expected);
        AssetNormalizer.Write(preset, pixelChanged);
        AssetNormalizer.Write(AssetNormalizer.Normalize(CreateSheet(secondDuration: 151), CreateSheetImage(), "demo", "r"), durationChanged);
        new RgbaImage(2, 1, [255, 0, 0, 255, 0, 0, 0, 1]).SavePng(Path.Combine(pixelChanged, "idle", "00.png"));

        var pixelProblems = AssetComparer.Compare(expected, pixelChanged);
        var durationProblems = AssetComparer.Compare(expected, durationChanged);

        Assert.IsTrue(pixelProblems.Any(p => p.Contains("idle/00.png : pixels décodés différents", StringComparison.Ordinal)));
        Assert.IsTrue(durationProblems.Any(p => p.StartsWith("Manifestes différents", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void CommittedSpikePreset_IsValidAgainstItsManifest()
    {
        var directory = Path.Combine(FindRepositoryRoot(), "assets", "avatar-spike", "owl-demo");

        Assert.IsEmpty(AssetComparer.Verify(directory));
        var manifest = AvatarAssetManifest.Load(directory);
        Assert.AreEqual("atelier", manifest.Source.Tool);
        Assert.AreEqual("0.2.0", manifest.Source.ToolVersion);
        Assert.IsTrue(File.Exists(Path.Combine(FindRepositoryRoot(), manifest.Source.Recipe)));
    }

    [STATestMethod]
    public void WpfRender_CommittedSpikePreset_IsPixelExactAtIntegerDeviceScale()
    {
        var directory = Path.Combine(FindRepositoryRoot(), "assets", "avatar-spike", "owl-demo");

        var atScale4 = WpfRenderCheck.Render(directory, scale: 4, dpi: 120);
        var atScale3 = WpfRenderCheck.Render(directory, scale: 3, dpi: 120);

        Assert.IsEmpty(atScale4.Problems);
        Assert.AreEqual(0, atScale4.ForeignPixels);
        CollectionAssert.AreEqual(new[] { 5 }, atScale4.PixelWidths.ToArray());
        CollectionAssert.AreEqual(new[] { 3, 4 }, atScale3.PixelWidths.ToArray());
    }

    private static AtelierSheet CreateSheet(int secondDuration = 150, string direction = "forward") =>
        new(
            new Dictionary<string, AtelierSheetFrame>
            {
                // Ordre volontairement inversé : l'ordre doit venir de l'index de timeline, pas du dictionnaire.
                ["sheet 1"] = new(secondDuration, new AtelierRect(2, 0, 2, 1), Trimmed: false, Rotated: false),
                ["sheet 0"] = new(400, new AtelierRect(0, 0, 2, 1), Trimmed: false, Rotated: false),
            },
            new AtelierSheetMeta("atelier", "0.2.0", "RGBA8888", "sheet.png", "1", [new AtelierFrameTag("idle", 0, 1, direction)]));

    private static RgbaImage CreateSheetImage() =>
        new(4, 1, [255, 0, 0, 255, 0, 0, 0, 0, 0, 0, 255, 96, 0, 255, 0, 255]);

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
