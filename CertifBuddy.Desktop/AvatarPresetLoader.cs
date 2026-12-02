using System.IO;
using System.Security.Cryptography;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

/// <summary>Animation of a loaded preset: decoded frames and their timeline.</summary>
public sealed class AvatarSequence
{
    internal AvatarSequence(string id, AvatarAnimationTimeline timeline, IReadOnlyList<BitmapSource> frames)
    {
        Id = id;
        Timeline = timeline;
        Frames = frames;
    }

    public string Id { get; }

    public AvatarAnimationTimeline Timeline { get; }

    public IReadOnlyList<BitmapSource> Frames { get; }
}

/// <summary>Preset whose manifest and every frame were validated and decoded before display.</summary>
public sealed class LoadedAvatarPreset
{
    private readonly IReadOnlyDictionary<string, AvatarSequence> _sequences;

    internal LoadedAvatarPreset(string presetId, IReadOnlyDictionary<string, AvatarSequence> sequences, bool mirrorMoveWhenGoingLeft)
    {
        PresetId = presetId;
        _sequences = sequences;
        MirrorMoveWhenGoingLeft = mirrorMoveWhenGoingLeft;
    }

    public string PresetId { get; }

    public bool MirrorMoveWhenGoingLeft { get; }

    public IEnumerable<string> AnimationIds => _sequences.Keys;

    /// <exception cref="AvatarAssetException">The preset has no such animation.</exception>
    public AvatarSequence GetSequence(string animationId) =>
        _sequences.TryGetValue(animationId, out var sequence)
            ? sequence
            : throw new AvatarAssetException($"Animation « {animationId} » absente du preset « {PresetId} ».");
}

/// <summary>
/// Reads a preset exported with contract v1.0.0 (PNG RGBA frames + manifest) from the local application files.
/// It needs neither the authoring tool nor the network, and refuses any missing or altered resource.
/// </summary>
public static class AvatarPresetLoader
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Gets the folder where the presets are installed next to the application.</summary>
    public static string InstalledRoot => Path.Combine(AppContext.BaseDirectory, "Assets", "Avatars");

    /// <exception cref="AvatarAssetException">The manifest or a frame is missing, unreadable or invalid.</exception>
    public static LoadedAvatarPreset Load(string presetId, string? root = null)
    {
        if (!AvatarStoryboard.IsStableIdentifier(presetId))
        {
            throw new AvatarAssetException($"Identifiant de preset invalide : « {presetId} ».");
        }

        var directory = Path.Combine(root ?? InstalledRoot, presetId);
        var manifestPath = Path.Combine(directory, AvatarManifest.FileName);
        string json;
        try
        {
            json = File.ReadAllText(manifestPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new AvatarAssetException($"Manifeste illisible ou absent : {manifestPath} ({exception.Message})", exception);
        }

        var manifest = AvatarManifestReader.Parse(json, presetId);
        var sequences = new Dictionary<string, AvatarSequence>(StringComparer.Ordinal);
        foreach (var animation in manifest.Animations)
        {
            var frames = animation.Frames
                .Select(frame => LoadFrame(directory, presetId, frame))
                .ToArray();
            var timeline = new AvatarAnimationTimeline(animation.Frames.Select(frame => frame.DurationMs).ToArray(), animation.Loop);
            sequences.Add(animation.Id, new AvatarSequence(animation.Id, timeline, frames));
        }

        return new LoadedAvatarPreset(presetId, sequences, manifest.MirrorMoveWhenGoingLeft);
    }

    private static BitmapSource LoadFrame(string directory, string presetId, AvatarManifestFrame frame)
    {
        var label = $"{presetId}/{frame.Path}";
        byte[] data;
        try
        {
            data = File.ReadAllBytes(Path.Combine(directory, frame.Path.Replace('/', Path.DirectorySeparatorChar)));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new AvatarAssetException($"Frame absente ou illisible : {label} ({exception.Message})", exception);
        }

        // IHDR: bit depth 8, colour type 6 (RGBA), no interlacing.
        if (data.Length < 29
            || !data.AsSpan(0, PngSignature.Length).SequenceEqual(PngSignature)
            || !data.AsSpan(12, 4).SequenceEqual("IHDR"u8)
            || data[24] != 8
            || data[25] != 6
            || data[28] != 0)
        {
            throw new AvatarAssetException($"Frame invalide : {label} n’est pas un PNG RGBA 8 bits non entrelacé.");
        }

        BitmapSource decoded;
        try
        {
            using var stream = new MemoryStream(data, writable: false);
            decoded = new PngBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
        }
        catch (Exception exception) when (exception is NotSupportedException or FileFormatException or IOException or ArgumentException or InvalidOperationException)
        {
            throw new AvatarAssetException($"Frame indécodable : {label} ({exception.Message})", exception);
        }

        if (decoded.PixelWidth != AvatarStoryboard.LogicalSize || decoded.PixelHeight != AvatarStoryboard.LogicalSize)
        {
            throw new AvatarAssetException($"Frame invalide : {label} mesure {decoded.PixelWidth}x{decoded.PixelHeight} au lieu de 32x32.");
        }

        var bgra = decoded.Format == PixelFormats.Bgra32 ? decoded : new FormatConvertedBitmap(decoded, PixelFormats.Bgra32, null, 0);
        var stride = AvatarStoryboard.LogicalSize * 4;
        var pixels = new byte[stride * AvatarStoryboard.LogicalSize];
        bgra.CopyPixels(pixels, stride, 0);
        if (Convert.ToHexStringLower(SHA256.HashData(ToRgba(pixels))) != frame.RgbaSha256)
        {
            throw new AvatarAssetException($"Frame altérée : les pixels de {label} ne correspondent pas à l’empreinte du manifeste.");
        }

        var bitmap = BitmapSource.Create(AvatarStoryboard.LogicalSize, AvatarStoryboard.LogicalSize, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] ToRgba(byte[] bgra)
    {
        var rgba = (byte[])bgra.Clone();
        for (var index = 0; index < rgba.Length; index += 4)
        {
            (rgba[index], rgba[index + 2]) = (rgba[index + 2], rgba[index]);
        }

        return rgba;
    }
}
