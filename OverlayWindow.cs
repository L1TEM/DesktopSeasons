using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace DesktopSeasons;

internal static class OverlayWindow
{
    internal static void Configure(Window window, bool pet)
    {
        window.ShowActivated = false;
        window.Left = SystemParameters.VirtualScreenLeft;
        window.Width = SystemParameters.VirtualScreenWidth;
        // The tallest pet and its jump fit in 120 DIPs. Keep a margin for the tail and taskbar.
        window.Top = pet ? SystemParameters.WorkArea.Bottom - 144 : SystemParameters.VirtualScreenTop;
        window.Height = pet ? 160 : SystemParameters.VirtualScreenHeight;
        window.SourceInitialized += (_, _) =>
        {
            var handle = new WindowInteropHelper(window).Handle;
            const int extendedStyle = -20, transparent = 0x20, toolWindow = 0x80;
            SetWindowLong(handle, extendedStyle, GetWindowLong(handle, extendedStyle) | transparent | toolWindow);
        };
    }

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
}
