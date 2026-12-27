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
            const int toolWindow = 0x80, noActivate = 0x08000000;
            int extra = pet ? noActivate : Transparent;
            SetWindowLong(handle, ExtendedStyle, GetWindowLong(handle, ExtendedStyle) | extra | toolWindow);
        };
    }

    private const int ExtendedStyle = -20, Transparent = 0x20;

    internal static void SetPetInput(Window window, bool enabled)
    {
        if (PresentationSource.FromVisual(window) is not HwndSource source || source.IsDisposed) return;
        int style = GetWindowLong(source.Handle, ExtendedStyle);
        int next = enabled ? style & ~Transparent : style | Transparent;
        if (next != style) SetWindowLong(source.Handle, ExtendedStyle, next);
    }

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
}
