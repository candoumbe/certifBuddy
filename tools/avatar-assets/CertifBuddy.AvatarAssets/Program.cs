using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace CertifBuddy.AvatarAssets;

/// <summary>
/// Outil d'auteur Windows des assets avatar (spike BETA-US-019). Il ne fait pas partie de l'application
/// livrée et n'accède pas au réseau.
/// </summary>
internal static class Program
{
    private const string Usage = """
        Usage :
          compile   <kit.json> <recette.recipe> [--check]
          draft     <kit.json> <dossier-sortie>
          normalize <sheet.json> <dossier-sortie> --preset <id> --recipe <chemin-relatif> [--kit <kit.json>] [--complete]
          verify    <dossier-preset> [--complete]
          compare   <dossier-attendu> <dossier-obtenu>
          planche   <dossier-preset> <planche.png> [--scale 4]
          render    <dossier-preset> <capture.png> [--scale 4] [--dpi 96]
          show      <dossier-preset> [--animation idle] [--scale 4] [--seconds 3] [--screenshot capture.png]
        """;

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            return args.FirstOrDefault() switch
            {
                "compile" when args.Length >= 3 => Compile(args),
                "draft" when args.Length == 3 => Draft(args),
                "normalize" when args.Length >= 3 => Normalize(args),
                "verify" when args.Length >= 2 => Report(AssetComparer.Verify(args[1], args.Contains("--complete")), $"Preset valide : {args[1]}"),
                "compare" when args.Length == 3 => Report(AssetComparer.Compare(args[1], args[2]), "Exports identiques : métadonnées et pixels décodés."),
                "planche" when args.Length >= 3 => Planche(args),
                "render" when args.Length >= 3 => Render(args),
                "show" when args.Length >= 2 => ShowPreview(args),
                _ => UsageError(),
            };
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or NotSupportedException or ArgumentException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or FormatException)
        {
            Console.Error.WriteLine($"Erreur : {ex.Message}");
            return 1;
        }
    }

    private static int Compile(string[] args)
    {
        var recipe = PoseKit.Load(args[1]).CompileRecipe();
        if (args.Contains("--check"))
        {
            var current = File.Exists(args[2]) ? File.ReadAllText(args[2]).ReplaceLineEndings("\n") : null;
            return Report(
                current == recipe ? [] : [$"{args[2]} ne correspond pas au kit {args[1]} : relancer « compile »."],
                $"Recette à jour : {args[2]}");
        }

        File.WriteAllText(args[2], recipe);
        Console.WriteLine($"Recette écrite : {args[2]}");
        return 0;
    }

    private static int Draft(string[] args)
    {
        PresetSheet.WriteDraft(PoseKit.Load(args[1]), args[2]);
        return Report(AssetComparer.Verify(args[2], requireComplete: false), $"Brouillon écrit : {args[2]}");
    }

    private static int Planche(string[] args)
    {
        PresetSheet.Render(args[1], int.Parse(Option(args, "--scale") ?? "4")).SavePng(args[2]);
        Console.WriteLine($"Planche écrite : {args[2]}");
        return 0;
    }

    private static int Normalize(string[] args)
    {
        var sheetPath = args[1];
        var sheet = AtelierSheet.Load(sheetPath);
        var image = RgbaImage.Load(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(sheetPath))!, sheet.Meta.Image));
        var complete = args.Contains("--complete");
        var presetId = Option(args, "--preset") ?? throw new ArgumentException("--preset requis.");
        var kitPath = Option(args, "--kit");
        if (args.Contains("--kit") && (kitPath is null || kitPath.StartsWith("--", StringComparison.Ordinal)))
        {
            throw new ArgumentException("--kit exige un chemin.");
        }

        var kit = kitPath is null ? null : PoseKit.Load(kitPath);
        if (kit is not null && kit.PresetId != presetId)
        {
            throw new InvalidDataException($"Le kit « {kit.PresetId} » ne correspond pas au preset « {presetId} ».");
        }

        var preset = AssetNormalizer.Normalize(sheet, image, presetId, Option(args, "--recipe") ?? throw new ArgumentException("--recipe requis."), complete, kit?.MirrorMoveWhenGoingLeft ?? false);
        AssetNormalizer.Write(preset, args[2]);
        Console.WriteLine($"{preset.Frames.Count} frame(s) écrite(s) dans {args[2]}");
        return Report(AssetComparer.Verify(args[2], complete), "Export normalisé vérifié.");
    }

    private static int Render(string[] args)
    {
        var scale = int.Parse(Option(args, "--scale") ?? "4");
        var dpi = double.Parse(Option(args, "--dpi") ?? "96", System.Globalization.CultureInfo.InvariantCulture);
        var result = WpfRenderCheck.Render(args[1], scale, dpi);
        result.Rendered.SavePng(args[2]);
        Console.WriteLine($"Rendu WPF {result.Rendered.Width}x{result.Rendered.Height} (échelle {scale}, {dpi} dpi) : {result.SampledPixels} pixels logiques contrôlés, {result.ForeignPixels} pixel(s) interpolé(s), largeur écran d'un pixel logique : {string.Join("/", result.PixelWidths)} px.");
        return Report(result.Problems, "Rendu WPF conforme : transparence, couleurs et netteté pixel art.");
    }

    private static int ShowPreview(string[] args)
    {
        var window = new PreviewWindow(args[1], Option(args, "--animation") ?? "idle", int.Parse(Option(args, "--scale") ?? "4"))
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
        };
        var screenshot = Option(args, "--screenshot");
        var application = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        var closer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(double.Parse(Option(args, "--seconds") ?? "3", System.Globalization.CultureInfo.InvariantCulture)) };
        closer.Tick += (_, _) =>
        {
            closer.Stop();
            if (screenshot is not null)
            {
                window.CaptureScreen(screenshot, margin: 24);
            }

            window.Close();
        };
        window.Loaded += (_, _) => closer.Start();
        application.Run(window);

        foreach (var (frame, elapsed) in window.Timeline)
        {
            Console.WriteLine($"frame {frame} à {elapsed} ms");
        }

        return 0;
    }

    private static string? Option(string[] args, string name)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static int Report(IReadOnlyList<string> problems, string success)
    {
        foreach (var problem in problems)
        {
            Console.Error.WriteLine($"ÉCART : {problem}");
        }

        if (problems.Count == 0)
        {
            Console.WriteLine(success);
        }

        return problems.Count == 0 ? 0 : 1;
    }

    private static int UsageError()
    {
        Console.Error.WriteLine(Usage);
        return 2;
    }
}
