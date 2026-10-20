using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using CertifBuddy.Core;

namespace CertifBuddy.Desktop;

/// <summary>A monitor and its work area (screen without the taskbar) in device-independent units.</summary>
internal sealed record MonitorWorkArea(string DeviceId, ScreenRect WorkArea, bool IsPrimary);

/// <summary>Reads monitor work areas and converts between device pixels and WPF units.</summary>
internal static class ScreenMonitors
{
    public static IReadOnlyList<MonitorWorkArea> GetAll(Visual visual)
    {
        var scale = GetDeviceScale(visual);
        var monitors = new List<MonitorWorkArea>();
        NativeMethods.MonitorEnumProc callback = (IntPtr monitor, IntPtr _, ref NativeMethods.RECT _, IntPtr _) =>
        {
            if (TryRead(monitor, scale) is { } workArea)
            {
                monitors.Add(workArea);
            }

            return true;
        };
        NativeMethods.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, callback, IntPtr.Zero);
        GC.KeepAlive(callback);
        return monitors;
    }

    public static MonitorWorkArea FromPoint(Visual visual, ScreenPoint point)
    {
        var scale = GetDeviceScale(visual);
        var monitor = NativeMethods.MonitorFromPoint(
            new NativeMethods.POINT
            {
                X = (int)Math.Round(point.X * scale.X),
                Y = (int)Math.Round(point.Y * scale.Y)
            },
            NativeMethods.MONITOR_DEFAULTTONEAREST);
        return TryRead(monitor, scale)
            ?? new MonitorWorkArea(
                string.Empty,
                new ScreenRect(
                    SystemParameters.WorkArea.Left,
                    SystemParameters.WorkArea.Top,
                    SystemParameters.WorkArea.Width,
                    SystemParameters.WorkArea.Height),
                IsPrimary: true);
    }

    /// <summary>Gets the work area, in device pixels, of the monitor under the mouse cursor.</summary>
    public static NativeMethods.RECT? GetDeviceWorkAreaUnderCursor()
    {
        if (!NativeMethods.GetCursorPos(out var cursor))
        {
            return null;
        }

        var info = CreateMonitorInfo();
        var monitor = NativeMethods.MonitorFromPoint(cursor, NativeMethods.MONITOR_DEFAULTTONEAREST);
        return NativeMethods.GetMonitorInfo(monitor, ref info) ? info.WorkArea : null;
    }

    private static (double X, double Y) GetDeviceScale(Visual visual)
    {
        var transform = PresentationSource.FromVisual(visual)?.CompositionTarget?.TransformToDevice;
        return transform is { } matrix && matrix.M11 > 0 && matrix.M22 > 0
            ? (matrix.M11, matrix.M22)
            : (1, 1);
    }

    private static MonitorWorkArea? TryRead(IntPtr monitor, (double X, double Y) scale)
    {
        var info = CreateMonitorInfo();
        if (monitor == IntPtr.Zero || !NativeMethods.GetMonitorInfo(monitor, ref info))
        {
            return null;
        }

        var area = info.WorkArea;
        return new MonitorWorkArea(
            info.DeviceName,
            new ScreenRect(
                area.Left / scale.X,
                area.Top / scale.Y,
                (area.Right - area.Left) / scale.X,
                (area.Bottom - area.Top) / scale.Y),
            (info.Flags & NativeMethods.MONITORINFOF_PRIMARY) != 0);
    }

    private static NativeMethods.MONITORINFOEX CreateMonitorInfo() =>
        new()
        {
            Size = Marshal.SizeOf<NativeMethods.MONITORINFOEX>(),
            DeviceName = string.Empty
        };
}

/// <summary>Makes a WPF window a tool overlay that never takes the keyboard focus.</summary>
internal static class NonActivatingWindow
{
    public static HwndSource Apply(Window window)
    {
        var handle = new WindowInteropHelper(window).EnsureHandle();
        NativeMethods.SetExtendedStyle(
            handle,
            NativeMethods.GetExtendedStyle(handle)
                | NativeMethods.WS_EX_NOACTIVATE
                | NativeMethods.WS_EX_TOOLWINDOW);
        var source = HwndSource.FromHwnd(handle)
            ?? throw new InvalidOperationException("La fenêtre du compagnon n’a pas de source Win32.");
        source.AddHook(PreventActivationHook);
        return source;
    }

    private static IntPtr PreventActivationHook(
        IntPtr hwnd,
        int message,
        IntPtr wParam,
        IntPtr lParam,
        ref bool handled)
    {
        if (message == NativeMethods.WM_MOUSEACTIVATE)
        {
            handled = true;
            return new IntPtr(NativeMethods.MA_NOACTIVATE);
        }

        return IntPtr.Zero;
    }
}
