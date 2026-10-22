using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CertifBuddy.AvatarAssets;
using CertifBuddy.Core;
using CertifBuddy.Desktop;

namespace CertifBuddy.Tests;

/// <summary>WPF reader of the local avatar assets (BETA-US-024).</summary>
[TestClass]
public sealed class AvatarPresetPlaybackTests
{
    private string _testDirectory = null!;
    private TimeSpan _now;

    [TestInitialize]
    public void Initialize()
    {
        _testDirectory = Path.Combine(Path.GetTempPath(), "CertifBuddy.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDirectory);
        _now = TimeSpan.Zero;
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, recursive: true);
        }
    }

    [STATestMethod]
    public void Load_InstalledPresets_DecodesEveryAnimationWithoutAuthoringFiles()
    {
        foreach (var presetId in AvatarStoryboard.PresetIds)
        {
            var preset = AvatarPresetLoader.Load(presetId);

            Assert.AreEqual(presetId, preset.PresetId);
            foreach (var spec in AvatarStoryboard.Animations)
            {
                var sequence = preset.GetSequence(spec.Id);
                Assert.HasCount(spec.FrameDurationsMs.Count, sequence.Frames);
                Assert.AreEqual(spec.Loop, sequence.Timeline.Loop);
                Assert.IsTrue(sequence.Frames.All(frame => frame.IsFrozen && frame.PixelWidth == 32 && frame.Format == PixelFormats.Bgra32));
            }
        }

        var installed = Directory.GetFiles(AvatarPresetLoader.InstalledRoot, "*", SearchOption.AllDirectories);
        Assert.HasCount(3 * 34, installed);
        Assert.IsTrue(installed.All(path => path.EndsWith(".png", StringComparison.Ordinal) || path.EndsWith("manifest.json", StringComparison.Ordinal)));
    }

    [STATestMethod]
    public void Load_MissingFrame_ReportsTheFrame()
    {
        var root = CopyPreset();
        File.Delete(Path.Combine(root, "preset-owl", "sleep", "03.png"));

        var exception = Assert.ThrowsExactly<AvatarAssetException>(() => AvatarPresetLoader.Load("preset-owl", root));

        StringAssert.Contains(exception.Message, "Frame absente ou illisible : preset-owl/sleep/03.png");
    }

    [STATestMethod]
    public void Load_MissingOrInvalidManifest_IsDiagnosed()
    {
        var root = CopyPreset();
        var manifest = Path.Combine(root, "preset-owl", AvatarManifest.FileName);
        File.WriteAllText(manifest, "{ \"contractVersion\": ");
        StringAssert.Contains(Assert.ThrowsExactly<AvatarAssetException>(() => AvatarPresetLoader.Load("preset-owl", root)).Message, "Manifeste JSON invalide");

        File.Delete(manifest);
        StringAssert.Contains(Assert.ThrowsExactly<AvatarAssetException>(() => AvatarPresetLoader.Load("preset-owl", root)).Message, "Manifeste illisible ou absent");
    }

    [STATestMethod]
    public void Load_AlteredOrNonRgbaFrame_IsRejected()
    {
        var root = CopyPreset();
        var altered = Path.Combine(root, "preset-owl", "idle", "00.png");
        var image = RgbaImage.Load(altered);
        image.Rgba[3] = 7;
        image.SavePng(altered);
        StringAssert.Contains(Assert.ThrowsExactly<AvatarAssetException>(() => AvatarPresetLoader.Load("preset-owl", root)).Message, "Frame altérée : les pixels de preset-owl/idle/00.png");

        CopyPreset();
        var rgb = BitmapSource.Create(32, 32, 96, 96, PixelFormats.Rgb24, null, new byte[32 * 32 * 3], 32 * 3);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(rgb));
        using (var stream = File.Create(Path.Combine(root, "preset-owl", "move", "01.png")))
        {
            encoder.Save(stream);
        }

        StringAssert.Contains(Assert.ThrowsExactly<AvatarAssetException>(() => AvatarPresetLoader.Load("preset-owl", root)).Message, "preset-owl/move/01.png n’est pas un PNG RGBA 8 bits");
    }

    [STATestMethod]
    public void Load_UnsafePresetIdentifier_IsRejectedBeforeAnyFileAccess()
    {
        Assert.ThrowsExactly<AvatarAssetException>(() => AvatarPresetLoader.Load("../preset-owl", _testDirectory));
    }

    [STATestMethod]
    public void Control_LoopingSequence_FollowsTheClockAndWraps()
    {
        RunWithShownControl(control =>
        {
            var idle = control.Preset!.GetSequence("idle");
            Assert.AreEqual("idle", control.AnimationId);
            Assert.AreEqual(0, control.FrameIndex);
            Assert.AreSame(idle.Frames[0], control.CharacterImage.Source);
            Assert.IsTrue(control.IsAnimationTimerRunning);

            Advance(control, 400);
            Assert.AreEqual(1, control.FrameIndex);
            Advance(control, 760);
            Assert.AreEqual(0, control.FrameIndex, "1160 ms : la boucle repart sur la première frame.");
            Assert.AreSame(idle.Frames[0], control.CharacterImage.Source);
            Assert.IsTrue(control.IsAnimationTimerRunning);
        });
    }

    [STATestMethod]
    public void Control_OneShotReaction_CompletesThenReturnsToStableIdle()
    {
        RunWithShownControl(control =>
        {
            var completed = new List<string>();
            control.AnimationCompleted += completed.Add;

            control.State = CompanionCharacterState.Correct;
            Assert.AreEqual("celebrate", control.AnimationId);
            Advance(control, 600);
            Assert.AreEqual(4, control.FrameIndex);
            Advance(control, 120);

            CollectionAssert.AreEqual(new[] { "celebrate" }, completed);
            Assert.AreEqual("idle", control.AnimationId);
            Assert.AreEqual(0, control.FrameIndex);
            Assert.IsTrue(control.IsAnimationTimerRunning);
        });
    }

    [STATestMethod]
    public void Control_Disappear_HoldsItsLastFrameWithoutResidualTimer()
    {
        RunWithShownControl(control =>
        {
            control.Play("disappear");
            Advance(control, 1000);

            Assert.AreEqual("disappear", control.AnimationId);
            Assert.AreEqual(3, control.FrameIndex);
            Assert.IsFalse(control.IsAnimationTimerRunning);
        });
    }

    [STATestMethod]
    public void Control_PauseFreezesTheFrameAndResumesWhereItStopped()
    {
        RunWithShownControl(control =>
        {
            control.Play("sleep");
            Advance(control, 600);
            control.IsPaused = true;
            Assert.IsFalse(control.IsAnimationTimerRunning);

            Advance(control, 10_000);
            Assert.AreEqual(1, control.FrameIndex);

            control.IsPaused = false;
            Assert.IsTrue(control.IsAnimationTimerRunning);
            Assert.AreEqual(1, control.FrameIndex);
            Advance(control, 400);
            Assert.AreEqual(2, control.FrameIndex, "600 ms avant la pause + 400 ms après : troisième frame.");
        });
    }

    [STATestMethod]
    public void Control_ReplacingTheSequenceRestartsIt_AndUnloadOrHideStopsTheTimer()
    {
        RunWithShownControl((control, window) =>
        {
            control.Play("think");
            Advance(control, 200);
            Assert.AreEqual(1, control.FrameIndex);

            control.Play("move");
            Assert.AreEqual("move", control.AnimationId);
            Assert.AreEqual(0, control.FrameIndex);
            Assert.AreSame(control.Preset!.GetSequence("move").Frames[0], control.CharacterImage.Source);

            window.Hide();
            Pump();
            Assert.IsFalse(control.IsAnimationTimerRunning);
            window.Show();
            Pump();
            Assert.IsTrue(control.IsAnimationTimerRunning);

            window.Content = null;
            Pump();
            Assert.IsFalse(control.IsAnimationTimerRunning);
        });
    }

    [STATestMethod]
    public void Control_PresetChangeKeepsTheAnimation_AndLoadErrorShowsNoSprite()
    {
        RunWithShownControl(control =>
        {
            control.Play("request");
            var fox = AvatarPresetLoader.Load("preset-fox");
            control.Preset = fox;
            Assert.AreEqual("request", control.AnimationId);
            Assert.AreSame(fox.GetSequence("request").Frames[0], control.CharacterImage.Source);

            control.ShowLoadError("Frame absente : preset-fox/request/00.png");
            Assert.IsNull(control.CharacterImage.Source);
            Assert.AreEqual(-1, control.FrameIndex);
            Assert.IsFalse(control.IsAnimationTimerRunning);
            Assert.AreEqual("Frame absente : preset-fox/request/00.png", AutomationProperties.GetHelpText(control));
        });
    }

    private void RunWithShownControl(Action<PixelArtCharacterControl> test) =>
        RunWithShownControl((control, _) => test(control));

    private void RunWithShownControl(Action<PixelArtCharacterControl, Window> test)
    {
        var control = new PixelArtCharacterControl { Clock = () => _now };
        control.Preset = AvatarPresetLoader.Load("preset-owl");
        var window = new Window
        {
            Content = control,
            Width = 160,
            Height = 160,
            Left = -10_000,
            Top = -10_000,
            ShowActivated = false,
            ShowInTaskbar = false,
            WindowStyle = WindowStyle.None,
        };
        try
        {
            window.Show();
            Pump();
            test(control, window);
        }
        finally
        {
            window.Close();
        }
    }

    private void Advance(PixelArtCharacterControl control, int milliseconds)
    {
        _now += TimeSpan.FromMilliseconds(milliseconds);
        control.Refresh();
    }

    private static void Pump()
    {
        var frame = new DispatcherFrame();
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, () => frame.Continue = false);
        Dispatcher.PushFrame(frame);
    }

    private string CopyPreset()
    {
        var source = AvatarPresetAssetsTests.PresetDirectory("preset-owl");
        var target = Path.Combine(_testDirectory, "preset-owl");
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var destination = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(file, destination, overwrite: true);
        }

        return _testDirectory;
    }
}
