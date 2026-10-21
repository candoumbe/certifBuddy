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
        Assert.AreEqual(AvatarAssetManifest.CurrentContractVersion, manifest.ContractVersion);
        Assert.AreEqual(32, manifest.LogicalWidth);
        Assert.AreEqual(32, manifest.LogicalHeight);
        Assert.AreEqual("recipes/demo.recipe", manifest.Source.Recipe);
        var animation = manifest.Animations.Single();
        Assert.AreEqual("idle", animation.Id);
        Assert.IsTrue(animation.Loop);
        CollectionAssert.AreEqual(new[] { "idle/00.png", "idle/01.png" }, animation.Frames.Select(f => f.Path).ToArray());
        CollectionAssert.AreEqual(new[] { 400, 150 }, animation.Frames.Select(f => f.DurationMs).ToArray());
        CollectionAssert.AreEqual(
            new byte[] { 255, 0, 0, 255, 0, 0, 0, 0 },
            preset.Frames["idle/00.png"].Rgba[..8]);
        CollectionAssert.AreEqual(
            new byte[] { 0, 0, 255, 96, 0, 255, 0, 255 },
            preset.Frames["idle/01.png"].Rgba[..8]);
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
    public void Normalize_InvalidPresetIdentifier_IsRejected()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => AssetNormalizer.Normalize(CreateSheet(), CreateSheetImage(), "Demo", "r"));
    }

    [TestMethod]
    public void Load_NonRgbaPng_IsRejected()
    {
        var path = Path.Combine(_testDirectory, "rgb.png");
        var header = new byte[29];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(header, 0);
        header[11] = 13;
        "IHDR"u8.CopyTo(header.AsSpan(12, 4));
        header[19] = 32;
        header[23] = 32;
        header[24] = 8;
        header[25] = 2;
        File.WriteAllBytes(path, header);

        Assert.ThrowsExactly<InvalidDataException>(() => RgbaImage.Load(path));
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
    public void Verify_RejectsUnsupportedContractVersionAndUnsafeFramePath()
    {
        var preset = AssetNormalizer.Normalize(CreateSheet(), CreateSheetImage(), "demo", "r");
        var directory = Path.Combine(_testDirectory, "invalid");
        AssetNormalizer.Write(preset, directory);

        (preset.Manifest with { ContractVersion = "0.1-spike" }).Save(directory);
        Assert.IsTrue(AssetComparer.Verify(directory).Any(problem => problem.Contains("Version de contrat non prise en charge", StringComparison.Ordinal)));

        var animation = preset.Manifest.Animations.Single();
        var unsafeFrame = animation.Frames[0] with { Path = "../outside.png" };
        var invalidAnimation = animation with { Frames = [unsafeFrame] };
        (preset.Manifest with { Animations = [invalidAnimation] }).Save(directory);
        Assert.IsTrue(AssetComparer.Verify(directory).Any(problem => problem.Contains("chemin de frame invalide", StringComparison.Ordinal)));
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
        var changedPixels = (byte[])preset.Frames["idle/00.png"].Rgba.Clone();
        changedPixels[3] = 1;
        new RgbaImage(32, 32, changedPixels).SavePng(Path.Combine(pixelChanged, "idle", "00.png"));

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
        Assert.AreEqual(AvatarAssetManifest.CurrentContractVersion, manifest.ContractVersion);
        Assert.AreEqual(32, manifest.LogicalWidth);
        Assert.AreEqual(32, manifest.LogicalHeight);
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
                ["sheet 1"] = new(secondDuration, new AtelierRect(32, 0, 32, 32), Trimmed: false, Rotated: false),
                ["sheet 0"] = new(400, new AtelierRect(0, 0, 32, 32), Trimmed: false, Rotated: false),
            },
            new AtelierSheetMeta("atelier", "0.2.0", "RGBA8888", "sheet.png", "1", [new AtelierFrameTag("idle", 0, 1, direction)]));

    private static RgbaImage CreateSheetImage()
    {
        var pixels = new byte[64 * 32 * 4];
        SetPixel(pixels, 64, 0, 0, [255, 0, 0, 255]);
        SetPixel(pixels, 64, 1, 0, [0, 0, 0, 0]);
        SetPixel(pixels, 64, 32, 0, [0, 0, 255, 96]);
        SetPixel(pixels, 64, 33, 0, [0, 255, 0, 255]);
        return new RgbaImage(64, 32, pixels);
    }

    private static void SetPixel(byte[] pixels, int width, int x, int y, byte[] rgba) =>
        Buffer.BlockCopy(rgba, 0, pixels, ((y * width) + x) * 4, 4);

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
