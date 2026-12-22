using System;
using System.Runtime.InteropServices;

namespace DesktopSeasons;

internal static class FullscreenWindow
{
    private const int ExtendedFrameBounds = 9;
    private const int WindowStyleIndex = -16;
    private const int CaptionStyle = 0x00C00000;

    internal static bool IsForegroundFullscreen()
    {
        IntPtr window = GetForegroundWindow();
        if (window == IntPtr.Zero || window == GetShellWindow() || IsIconic(window))
            return false;

        GetWindowThreadProcessId(window, out uint processId);
        if (processId == Environment.ProcessId)
            return false;

        // A regular maximized window can cover the screen when the taskbar auto-hides.
        if (IsZoomed(window) && (GetWindowLong(window, WindowStyleIndex) & CaptionStyle) == CaptionStyle)
            return false;

        IntPtr monitor = MonitorFromWindow(window, 2);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
            return false;

        if (DwmGetWindowAttribute(window, ExtendedFrameBounds, out Rect bounds, Marshal.SizeOf<Rect>()) != 0 &&
            !GetWindowRect(window, out bounds))
            return false;

        const int tolerance = 1;
        return bounds.Left <= info.Monitor.Left + tolerance &&
            bounds.Top <= info.Monitor.Top + tolerance &&
            bounds.Right >= info.Monitor.Right - tolerance &&
            bounds.Bottom >= info.Monitor.Bottom - tolerance;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo { public int Size; public Rect Monitor, Work; public uint Flags; }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr window);
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr window, int index);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Auto)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window, out Rect bounds);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect bounds, int size);
}
