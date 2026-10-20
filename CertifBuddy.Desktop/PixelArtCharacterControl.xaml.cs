using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

public partial class PixelArtCharacterControl : UserControl
{
    private static readonly double[] ReactionScaleFactors = [1.04, 1.08, 1.04, 1.01, 1.0];
    private static readonly IReadOnlyDictionary<(CompanionCharacterState State, bool Blink), BitmapSource> Sprites =
        CreateSprites();

    private readonly DispatcherTimer _animationTimer = new()
    {
        Interval = TimeSpan.FromSeconds(3.5)
    };
    private readonly DispatcherTimer _reactionAnimationTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(60)
    };

    private CompanionCharacterState _state = CompanionCharacterState.Idle;
    private bool _isPaused;
    private bool _isLoaded;
    private bool _isBlinking;
    private int _reactionAnimationFrame;

    public PixelArtCharacterControl()
    {
        InitializeComponent();
        _animationTimer.Tick += AnimationTimer_Tick;
        _reactionAnimationTimer.Tick += ReactionAnimationTimer_Tick;
        Loaded += PixelArtCharacterControl_Loaded;
        Unloaded += PixelArtCharacterControl_Unloaded;
        ShowCurrentSprite();
    }

    public CompanionCharacterState State
    {
        get => _state;
        set
        {
            if (_state == value)
            {
                return;
            }

            _state = value;
            _isBlinking = false;
            StopReactionAnimation();
            ShowCurrentSprite();

            if (IsReactionState(value) && _isLoaded && !_isPaused)
            {
                StartReactionAnimation();
            }
        }
    }

    public bool IsPaused
    {
        get => _isPaused;
        set
        {
            if (_isPaused == value)
            {
                return;
            }

            _isPaused = value;
            UpdateAnimation();
        }
    }

    private void PixelArtCharacterControl_Loaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = true;
        UpdateAnimation();
    }

    private void PixelArtCharacterControl_Unloaded(object sender, RoutedEventArgs e)
    {
        _isLoaded = false;
        _animationTimer.Stop();
        StopReactionAnimation();
        _isBlinking = false;
        ShowCurrentSprite();
    }

    private void AnimationTimer_Tick(object? sender, EventArgs e)
    {
        _isBlinking = !_isBlinking;
        CharacterImage.Source = Sprites[(_state, _isBlinking)];
        _animationTimer.Interval = _isBlinking
            ? TimeSpan.FromMilliseconds(120)
            : TimeSpan.FromSeconds(3.5);
    }

    private void ReactionAnimationTimer_Tick(object? sender, EventArgs e)
    {
        if (_reactionAnimationFrame >= ReactionScaleFactors.Length)
        {
            StopReactionAnimation();
            return;
        }

        SetCharacterScale(ReactionScaleFactors[_reactionAnimationFrame]);
        _reactionAnimationFrame++;
    }

    private void UpdateAnimation()
    {
        _animationTimer.Stop();
        _reactionAnimationTimer.Stop();
        _isBlinking = false;
        ShowCurrentSprite();

        if (_isLoaded && !_isPaused)
        {
            _animationTimer.Interval = TimeSpan.FromSeconds(3.5);
            _animationTimer.Start();

            if (_reactionAnimationFrame > 0)
            {
                _reactionAnimationTimer.Start();
            }
        }
    }

    private void StartReactionAnimation()
    {
        _reactionAnimationFrame = 1;
        SetCharacterScale(ReactionScaleFactors[0]);
        _reactionAnimationTimer.Start();
    }

    private void StopReactionAnimation()
    {
        _reactionAnimationTimer.Stop();
        _reactionAnimationFrame = 0;
        SetCharacterScale(1.0);
    }

    private void SetCharacterScale(double scale)
    {
        CharacterScaleTransform.ScaleX = scale;
        CharacterScaleTransform.ScaleY = scale;
    }

    private static bool IsReactionState(CompanionCharacterState state) =>
        state is CompanionCharacterState.NeedsReview
            or CompanionCharacterState.Difficult
            or CompanionCharacterState.Correct
            or CompanionCharacterState.Easy;

    private void ShowCurrentSprite()
    {
        CharacterImage.Source = Sprites[(_state, false)];
    }

    private static IReadOnlyDictionary<(CompanionCharacterState State, bool Blink), BitmapSource> CreateSprites()
    {
        var sprites = new Dictionary<(CompanionCharacterState State, bool Blink), BitmapSource>();
        foreach (var state in Enum.GetValues<CompanionCharacterState>())
        {
            var rows = GetRows(state);
            sprites.Add((state, false), CreateBitmap(rows));

            var blinkingRows = (string[])rows.Clone();
            blinkingRows[6] = ".NCCCCCCCCCCCCN.";
            sprites.Add((state, true), CreateBitmap(blinkingRows));
        }

        return sprites;
    }

    private static string[] GetRows(CompanionCharacterState state)
    {
        var mouth = state switch
        {
            CompanionCharacterState.Idle => "..NCCLLGGLLCCN..",
            CompanionCharacterState.Question => "..NCCLLWWLLCCN..",
            CompanionCharacterState.NeedsReview => "..NCCLLPPPPCCN..",
            CompanionCharacterState.Difficult => "..NCCLLRRLLCCN..",
            CompanionCharacterState.Correct => "..NCCLLLLLLCCN..",
            CompanionCharacterState.Easy => "..NCCGGGGGGCCN..",
            _ => throw new ArgumentOutOfRangeException(nameof(state), state, "État du personnage non pris en charge.")
        };

        var eyes = state switch
        {
            CompanionCharacterState.Question => ".NCCWWCCCCWWCCN.",
            CompanionCharacterState.Difficult => ".NCCICCCCCCICCN.",
            CompanionCharacterState.Easy => ".NCCGCCCCCCGCCN.",
            _ => ".NCCWCCCCCCWCCN."
        };

        return
        [
            "................",
            ".......G........",
            ".......N........",
            "....NNNNNNNN....",
            "...NNCCCCCCNN...",
            "..NCCCCCCCCCCN..",
            eyes,
            ".NCCCCCCCCCCCCN.",
            ".NCCCCCCCCCCCCN.",
            ".NCCCCCCCCCCCCN.",
            mouth,
            "..NCCCCCCCCCCN..",
            "....NNNNNNNN....",
            "...NN......NN...",
            "..NN........NN..",
            "..NN........NN.."
        ];
    }

    private static BitmapSource CreateBitmap(IReadOnlyList<string> rows)
    {
        const int size = 16;
        if (rows.Count != size || rows.Any(row => row.Length != size))
        {
            throw new InvalidOperationException("Les sprites du personnage doivent mesurer 16 × 16 pixels.");
        }

        var palette = new Dictionary<char, Color>
        {
            ['N'] = Color.FromRgb(24, 48, 78),
            ['C'] = Color.FromRgb(54, 190, 205),
            ['G'] = Color.FromRgb(255, 207, 83),
            ['W'] = Color.FromRgb(255, 255, 255),
            ['I'] = Color.FromRgb(24, 48, 78),
            ['L'] = Color.FromRgb(160, 235, 236),
            ['P'] = Color.FromRgb(239, 105, 130),
            ['R'] = Color.FromRgb(255, 159, 87)
        };
        var pixels = new byte[size * size * 4];

        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var pixel = rows[y][x];
                if (pixel == '.')
                {
                    continue;
                }

                if (!palette.TryGetValue(pixel, out var color))
                {
                    throw new InvalidOperationException($"Le sprite contient un pixel non reconnu : {pixel}.");
                }

                var offset = (y * size + x) * 4;
                pixels[offset] = color.B;
                pixels[offset + 1] = color.G;
                pixels[offset + 2] = color.R;
                pixels[offset + 3] = color.A;
            }
        }

        var bitmap = BitmapSource.Create(
            size,
            size,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            pixels,
            size * 4);
        bitmap.Freeze();
        return bitmap;
    }
}
