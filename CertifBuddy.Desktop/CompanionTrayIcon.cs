using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Drawing = System.Drawing;
using Forms = System.Windows.Forms;

namespace CertifBuddy.Desktop;

/// <summary>Texts and availability of the notification area menu, computed by the main window.</summary>
internal sealed record CompanionMenuState(
    string? NextQuestionCountdown,
    string CompanionVisibilityText,
    bool CanToggleCompanionVisibility,
    string AssistantText,
    string ShowApplicationText,
    string CompanionSettingsText,
    string WanderingText,
    string ExitText);

/// <summary>
/// Notification area icon keeping Certif Buddy reachable while its main window is closed: it exposes
/// the companion context menu actions, can show the companion again and exits the application.
/// </summary>
internal sealed class CompanionTrayIcon : IDisposable
{
    private const string ApplicationIconUri = "pack://application:,,,/CertifBuddy.Desktop;component/Assets/app.ico";

    private readonly Dispatcher _dispatcher;
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Forms.ToolStripMenuItem _countdownItem;
    private readonly Forms.ToolStripMenuItem _companionVisibilityItem;
    private readonly Forms.ToolStripMenuItem _assistantItem;
    private readonly Forms.ToolStripMenuItem _showApplicationItem;
    private readonly Forms.ToolStripMenuItem _companionSettingsItem;
    private readonly Forms.ToolStripMenuItem _wanderingItem;
    private readonly Forms.ToolStripMenuItem _exitItem;
    private Drawing.Icon? _icon;
    private bool _isDisposed;

    public CompanionTrayIcon(string toolTip)
    {
        _dispatcher = Dispatcher.CurrentDispatcher;
        _countdownItem = new Forms.ToolStripMenuItem { Name = "NextQuestionCountdown", Enabled = false, Visible = false };
        _companionVisibilityItem = CreateItem("CompanionVisibility", () => CompanionVisibilityToggleRequested);
        _assistantItem = CreateItem("Assistant", () => AssistantToggleRequested);
        _showApplicationItem = CreateItem("ShowApplication", () => ShowApplicationRequested);
        _companionSettingsItem = CreateItem("CompanionSettings", () => CompanionSettingsRequested);
        _wanderingItem = CreateItem("CompanionWandering", () => WanderingToggleRequested);
        _exitItem = CreateItem("ExitApplication", () => ExitRequested);
        _menu = new Forms.ContextMenuStrip();
        _menu.Items.AddRange(
        [
            _showApplicationItem,
            new Forms.ToolStripSeparator(),
            _countdownItem,
            _companionVisibilityItem,
            _assistantItem,
            _companionSettingsItem,
            _wanderingItem,
            new Forms.ToolStripSeparator(),
            _exitItem
        ]);
        _menu.Opening += (_, _) => MenuOpening?.Invoke();
        _notifyIcon = new Forms.NotifyIcon
        {
            Text = toolTip.Length > 63 ? toolTip[..63] : toolTip,
            ContextMenuStrip = _menu
        };
        _notifyIcon.MouseClick += NotifyIcon_MouseClick;
        SetIcon(AvatarWindowIcon.Current);
        AvatarWindowIcon.Changed += SetIcon;
        _notifyIcon.Visible = true;
    }

    /// <summary>Raised just before the menu opens so that its content can be refreshed.</summary>
    public event Action? MenuOpening;

    public event Action? CompanionVisibilityToggleRequested;

    public event Action? AssistantToggleRequested;

    public event Action? ShowApplicationRequested;

    public event Action? CompanionSettingsRequested;

    public event Action? WanderingToggleRequested;

    public event Action? ExitRequested;

    internal Forms.ContextMenuStrip Menu => _menu;

    /// <summary>Gets whether right click exposes the notification icon menu.</summary>
    internal bool HasRightClickMenu => ReferenceEquals(_notifyIcon.ContextMenuStrip, _menu);

    private void NotifyIcon_MouseClick(object? sender, Forms.MouseEventArgs e)
    {
        if (e.Button == Forms.MouseButtons.Left)
        {
            ShowMenu(Forms.Cursor.Position);
        }
    }

    internal void ShowMenu(Drawing.Point screenPosition)
    {
        if (_isDisposed)
        {
            return;
        }

        // As NotifyIcon does for its own menu: bringing one of our windows to the foreground lets
        // the menu close when the user clicks elsewhere.
        NativeMethods.SetForegroundWindow(_menu.Handle);
        _menu.Show(screenPosition, Forms.ToolStripDropDownDirection.AboveLeft);
    }

    public void Update(CompanionMenuState state)
    {
        if (_isDisposed)
        {
            return;
        }

        _countdownItem.Text = state.NextQuestionCountdown ?? string.Empty;
        _countdownItem.Visible = state.NextQuestionCountdown is not null;
        _companionVisibilityItem.Text = state.CompanionVisibilityText;
        _companionVisibilityItem.Enabled = state.CanToggleCompanionVisibility;
        _assistantItem.Text = state.AssistantText;
        _showApplicationItem.Text = state.ShowApplicationText;
        _companionSettingsItem.Text = state.CompanionSettingsText;
        _wanderingItem.Text = state.WanderingText;
        _exitItem.Text = state.ExitText;
    }

    public void ShowNotice(string title, string text)
    {
        if (!_isDisposed)
        {
            _notifyIcon.ShowBalloonTip(5000, title, text, Forms.ToolTipIcon.Info);
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        AvatarWindowIcon.Changed -= SetIcon;
        // Hiding first removes the icon immediately instead of leaving a ghost until mouse-over.
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _icon?.Dispose();
    }

    private Forms.ToolStripMenuItem CreateItem(string name, Func<Action?> handler)
    {
        var item = new Forms.ToolStripMenuItem { Name = name };
        item.Click += (_, _) => Raise(handler());
        return item;
    }

    // Commands run after the WinForms menu has finished handling the click, because some of them
    // close the application and therefore dispose this menu.
    private void Raise(Action? handler)
    {
        if (handler is not null)
        {
            _dispatcher.BeginInvoke(() =>
            {
                if (!_isDisposed)
                {
                    handler();
                }
            });
        }
    }

    private void SetIcon(ImageSource? source)
    {
        if (_isDisposed)
        {
            return;
        }

        var icon = source is null ? LoadApplicationIcon() : CreateIcon(source);
        if (icon is null)
        {
            return;
        }

        var previous = _icon;
        _icon = icon;
        _notifyIcon.Icon = icon;
        previous?.Dispose();
    }

    private static Drawing.Icon? LoadApplicationIcon()
    {
        var resource = Application.GetResourceStream(new Uri(ApplicationIconUri, UriKind.Absolute));
        if (resource is null)
        {
            return null;
        }

        using var stream = resource.Stream;
        return new Drawing.Icon(stream, Forms.SystemInformation.SmallIconSize);
    }

    private static Drawing.Icon CreateIcon(ImageSource source)
    {
        var size = Forms.SystemInformation.SmallIconSize;
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
        using (var context = visual.RenderOpen())
        {
            context.DrawImage(source, new Rect(0, 0, size.Width, size.Height));
        }

        var rendered = new RenderTargetBitmap(size.Width, size.Height, 96, 96, PixelFormats.Pbgra32);
        rendered.Render(visual);
        var pixels = new FormatConvertedBitmap(rendered, PixelFormats.Bgra32, null, 0);
        using var bitmap = new Drawing.Bitmap(
            size.Width,
            size.Height,
            Drawing.Imaging.PixelFormat.Format32bppArgb);
        var data = bitmap.LockBits(
            new Drawing.Rectangle(0, 0, size.Width, size.Height),
            Drawing.Imaging.ImageLockMode.WriteOnly,
            Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            pixels.CopyPixels(Int32Rect.Empty, data.Scan0, data.Stride * size.Height, data.Stride);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        var handle = bitmap.GetHicon();
        try
        {
            using var borrowed = Drawing.Icon.FromHandle(handle);
            return (Drawing.Icon)borrowed.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(handle);
        }
    }
}
