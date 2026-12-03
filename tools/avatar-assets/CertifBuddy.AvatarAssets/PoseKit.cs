using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using CertifBuddy.Core;

namespace CertifBuddy.AvatarAssets;

/// <summary>
/// Source pixel art versionnée d'un preset : palette, grilles de parties et composition de chaque frame du
/// storyboard. Le kit est compilé en recette Atelier ; seule la recette est rejouée par Atelier pour l'export.
/// </summary>
internal sealed class PoseKit
{
    public const char Transparent = '.';
    private const int Size = AvatarStoryboard.LogicalSize;

    private PoseKit(
        string presetId,
        string documentId,
        IReadOnlyList<(char Key, string Color)> palette,
        IReadOnlyDictionary<string, string[]> parts,
        IReadOnlyDictionary<string, JsonArray> groups,
        IReadOnlyDictionary<string, JsonArray> animations,
        bool mirrorMoveWhenGoingLeft)
    {
        PresetId = presetId;
        DocumentId = documentId;
        Palette = palette;
        Parts = parts;
        Groups = groups;
        Animations = animations;
        MirrorMoveWhenGoingLeft = mirrorMoveWhenGoingLeft;
    }

    public string PresetId { get; }

    public string DocumentId { get; }

    public bool MirrorMoveWhenGoingLeft { get; }

    public IReadOnlyList<(char Key, string Color)> Palette { get; }

    public IReadOnlyDictionary<string, string[]> Parts { get; }

    public IReadOnlyDictionary<string, JsonArray> Groups { get; }

    public IReadOnlyDictionary<string, JsonArray> Animations { get; }

    public static PoseKit Load(string path)
    {
        var root = JsonNode.Parse(File.ReadAllText(path), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip })?.AsObject()
            ?? throw new InvalidDataException($"Kit de poses vide : {path}.");
        var presetId = root["presetId"]?.GetValue<string>() ?? throw new InvalidDataException("presetId requis.");
        if (!AvatarStoryboard.PresetIds.Contains(presetId))
        {
            throw new InvalidDataException($"Preset non approuvé : {presetId}.");
        }

        var mirrorMoveWhenGoingLeft = false;
        if (root.TryGetPropertyValue("mirrorMoveWhenGoingLeft", out var mirrorValue))
        {
            if (mirrorValue is not JsonValue jsonValue || !jsonValue.TryGetValue<bool>(out mirrorMoveWhenGoingLeft))
            {
                throw new InvalidDataException("mirrorMoveWhenGoingLeft doit être un booléen.");
            }
        }

        var documentId = root["documentId"]?.GetValue<string>() ?? throw new InvalidDataException("documentId requis.");
        if (!Guid.TryParseExact(documentId, "D", out _))
        {
            throw new InvalidDataException($"documentId doit être un UUID : {documentId}.");
        }

        var palette = new List<(char, string)>();
        foreach (var (key, value) in Required(root, "palette"))
        {
            var color = value?.GetValue<string>() ?? string.Empty;
            if (key.Length != 1 || key[0] == Transparent || char.IsWhiteSpace(key[0])
                || !(color.Length is 7 or 9) || color[0] != '#' || color.AsSpan(1).ContainsAnyExcept("0123456789abcdef"))
            {
                throw new InvalidDataException($"Entrée de palette invalide : « {key} » = « {color} » (#rrggbb ou #rrggbbaa minuscules).");
            }

            palette.Add((key[0], color));
        }

        var parts = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var (name, value) in Required(root, "parts"))
        {
            var rows = value?.AsArray().Select(row => row?.GetValue<string>() ?? string.Empty).ToArray() ?? [];
            if (rows.Length == 0 || rows.Any(row => row.Length != rows[0].Length || row.Length == 0))
            {
                throw new InvalidDataException($"Partie « {name} » : lignes absentes ou de longueurs différentes.");
            }

            var unknown = rows.SelectMany(row => row).FirstOrDefault(c => c != Transparent && palette.All(p => p.Item1 != c));
            if (unknown != default)
            {
                throw new InvalidDataException($"Partie « {name} » : couleur « {unknown} » absente de la palette.");
            }

            parts.Add(name, rows);
        }

        var groups = Required(root, "groups").ToDictionary(pair => pair.Key, pair => pair.Value!.AsArray(), StringComparer.Ordinal);
        var animations = Required(root, "animations").ToDictionary(pair => pair.Key, pair => pair.Value!.AsArray(), StringComparer.Ordinal);
        var expected = AvatarStoryboard.Animations.Select(a => a.Id).ToArray();
        if (!animations.Keys.Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal)))
        {
            throw new InvalidDataException($"Le kit doit définir exactement les animations : {string.Join(", ", expected)}.");
        }

        foreach (var spec in AvatarStoryboard.Animations)
        {
            if (animations[spec.Id].Count != spec.FrameDurationsMs.Count)
            {
                throw new InvalidDataException($"{spec.Id} : {animations[spec.Id].Count} frame(s) au lieu de {spec.FrameDurationsMs.Count}.");
            }
        }

        return new PoseKit(presetId, documentId, palette, parts, groups, animations, mirrorMoveWhenGoingLeft);
    }

    /// <summary>Compose toutes les frames dans l'ordre du storyboard, en grilles de caractères 32 × 32.</summary>
    public IReadOnlyList<(AvatarAnimationSpec Animation, int Index, char[,] Pixels)> ComposeAll()
    {
        var frames = new List<(AvatarAnimationSpec, int, char[,])>();
        foreach (var spec in AvatarStoryboard.Animations)
        {
            for (var index = 0; index < spec.FrameDurationsMs.Count; index++)
            {
                var canvas = NewCanvas();
                foreach (var layer in Animations[spec.Id][index]!.AsArray())
                {
                    Draw(canvas, layer!.AsArray(), 0, 0, [], depth: 0);
                }

                var flat = canvas.Cast<char>().ToArray();
                if (flat.All(c => c == Transparent) || flat.All(c => c != Transparent))
                {
                    throw new InvalidDataException($"{spec.Id}/{index:D2} : la frame doit contenir des pixels visibles et transparents.");
                }

                frames.Add((spec, index, canvas));
            }
        }

        return frames;
    }

    /// <summary>Convertit une grille composée en image RGBA non prémultipliée.</summary>
    public RgbaImage ToImage(char[,] pixels)
    {
        var colors = Palette.ToDictionary(p => p.Key, p => ParseColor(p.Color));
        var rgba = new byte[Size * Size * 4];
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                if (pixels[y, x] != Transparent)
                {
                    colors[pixels[y, x]].CopyTo(rgba, ((y * Size) + x) * 4);
                }
            }
        }

        return new RgbaImage(Size, Size, rgba);
    }

    /// <summary>Écrit la recette Atelier (JSONL, LF) qui reproduit le kit : une grille par frame et un tag par animation.</summary>
    public string CompileRecipe()
    {
        var lines = new List<JsonObject>
        {
            Call("doc_new", new() { ["height"] = Size, ["name"] = PresetId, ["width"] = Size }),
            Call("doc_palette", new() { ["colors"] = new JsonArray(Palette.Select(p => (JsonNode)p.Color).ToArray()), ["op"] = "set" }),
            Call("doc_layer", new() { ["index"] = 0, ["name"] = "sprite", ["op"] = "rename" }),
        };

        var frames = ComposeAll();
        var durations = frames.Select(f => f.Animation.FrameDurationsMs[f.Index]).ToArray();
        lines.Add(Call("doc_frame", new() { ["duration_ms"] = durations[0], ["frame"] = 0, ["op"] = "duration" }));
        lines.Add(Call("doc_frame", new() { ["count"] = durations.Length - 1, ["duration_ms"] = durations[1], ["op"] = "add" }));
        for (var frame = 2; frame < durations.Length; frame++)
        {
            lines.Add(Call("doc_frame", new() { ["duration_ms"] = durations[frame], ["frame"] = frame, ["op"] = "duration" }));
        }

        var legend = new JsonObject();
        for (var index = 0; index < Palette.Count; index++)
        {
            legend[Palette[index].Key.ToString()] = index;
        }

        for (var frame = 0; frame < frames.Count; frame++)
        {
            var pixels = frames[frame].Pixels;
            var rows = new JsonArray();
            for (var y = 0; y < Size; y++)
            {
                rows.Add(new string(Enumerable.Range(0, Size).Select(x => pixels[y, x]).ToArray()));
            }

            lines.Add(Call("doc_paint_grid", new()
            {
                ["frame"] = frame,
                ["layer"] = 0,
                ["legend"] = legend.DeepClone(),
                ["rows"] = rows,
                ["x"] = 0,
                ["y"] = 0,
            }));
        }

        var start = 0;
        foreach (var spec in AvatarStoryboard.Animations)
        {
            var end = start + spec.FrameDurationsMs.Count - 1;
            lines.Add(Call("doc_add_tag", new() { ["direction"] = "forward", ["from"] = start, ["name"] = spec.Id, ["to"] = end }));
            start = end + 1;
        }

        var options = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        var builder = new StringBuilder();
        foreach (var line in lines)
        {
            builder.Append(line.ToJsonString(options)).Append('\n');
        }

        return builder.ToString();
    }

    private JsonObject Call(string name, JsonObject arguments)
    {
        arguments["doc_id"] = DocumentId;
        var sorted = new JsonObject();
        foreach (var (key, value) in arguments.OrderBy(pair => pair.Key, StringComparer.Ordinal).ToList())
        {
            arguments.Remove(key);
            sorted[key] = value;
        }

        return new JsonObject { ["name"] = name, ["arguments"] = sorted };
    }

    /// <summary>
    /// Dessine une couche <c>[partie|@groupe, x, y, options…]</c>. Options : <c>flip</c> (miroir horizontal),
    /// <c>d50</c>/<c>d25</c> (tramage en coordonnées du canevas), <c>o:&lt;couleur&gt;</c> (contour posé
    /// uniquement sur les pixels encore transparents).
    /// </summary>
    private void Draw(char[,] canvas, JsonArray layer, int originX, int originY, IReadOnlyList<string> inherited, int depth)
    {
        if (layer.Count < 3)
        {
            throw new InvalidDataException($"Couche invalide : {layer.ToJsonString()}.");
        }

        var name = layer[0]!.GetValue<string>();
        var x = originX + layer[1]!.GetValue<int>();
        var y = originY + layer[2]!.GetValue<int>();
        var options = inherited.Concat(layer.Skip(3).Select(option => option!.GetValue<string>())).ToList();
        if (name.StartsWith('@'))
        {
            if (depth > 8 || !Groups.TryGetValue(name[1..], out var group))
            {
                throw new InvalidDataException($"Groupe inconnu ou récursif : {name}.");
            }

            foreach (var child in group)
            {
                Draw(canvas, child!.AsArray(), x, y, options, depth + 1);
            }

            return;
        }

        if (!Parts.TryGetValue(name, out var rows))
        {
            throw new InvalidDataException($"Partie inconnue : {name}.");
        }

        var flip = options.Contains("flip");
        var outline = options.LastOrDefault(option => option.StartsWith("o:", StringComparison.Ordinal)) is { Length: 3 } o ? o[2] : (char?)null;
        if (outline is { } outlineColor && Palette.All(p => p.Key != outlineColor))
        {
            throw new InvalidDataException($"Couleur de contour absente de la palette : {outlineColor}.");
        }

        var width = rows[0].Length;
        char At(int row, int column) => rows[row][flip ? width - 1 - column : column];

        if (outline is { } contour)
        {
            for (var row = -1; row <= rows.Length; row++)
            {
                for (var column = -1; column <= width; column++)
                {
                    if (IsInside(row, column, rows.Length, width) && At(row, column) != Transparent)
                    {
                        continue;
                    }

                    var touches = false;
                    for (var dy = -1; dy <= 1 && !touches; dy++)
                    {
                        for (var dx = -1; dx <= 1 && !touches; dx++)
                        {
                            touches = IsInside(row + dy, column + dx, rows.Length, width) && At(row + dy, column + dx) != Transparent;
                        }
                    }

                    if (touches)
                    {
                        Plot(canvas, x + column, y + row, contour, options, onlyTransparent: true);
                    }
                }
            }
        }

        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < width; column++)
            {
                var pixel = At(row, column);
                if (pixel != Transparent)
                {
                    Plot(canvas, x + column, y + row, pixel, options, onlyTransparent: false);
                }
            }
        }
    }

    private static void Plot(char[,] canvas, int x, int y, char pixel, IReadOnlyList<string> options, bool onlyTransparent)
    {
        if (x < 0 || y < 0 || x >= Size || y >= Size
            || (options.Contains("d50") && (x + y) % 2 != 0)
            || (options.Contains("d25") && (x % 2 != 0 || y % 2 != 0))
            || (onlyTransparent && canvas[y, x] != Transparent))
        {
            return;
        }

        canvas[y, x] = pixel;
    }

    private static bool IsInside(int row, int column, int height, int width) =>
        row >= 0 && column >= 0 && row < height && column < width;

    private static char[,] NewCanvas()
    {
        var canvas = new char[Size, Size];
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                canvas[y, x] = Transparent;
            }
        }

        return canvas;
    }

    private static byte[] ParseColor(string color) =>
    [
        Convert.ToByte(color[1..3], 16),
        Convert.ToByte(color[3..5], 16),
        Convert.ToByte(color[5..7], 16),
        color.Length == 9 ? Convert.ToByte(color[7..9], 16) : (byte)255,
    ];

    private static JsonObject Required(JsonObject root, string name) =>
        root[name] as JsonObject ?? throw new InvalidDataException($"Section « {name} » requise.");
}
