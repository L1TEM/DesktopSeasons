using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32.SafeHandles;
using Point = System.Windows.Point;

namespace DesktopSeasons;

// The order is shared with Weather.hlsl.
internal enum WeatherKind { Snow, Rain, Leaves, Sakura, Comet }

internal sealed class WeatherRenderer : SafeHandleZeroOrMinusOneIsInvalid
{
    private const string Library = "Wseasons.Graphics.dll";
    internal int RefreshRate { get; private set; } = 120;
    private int uploadedStyle = -1;
    private WeatherRenderer() : base(true) { }

    internal static WeatherRenderer? TryCreate(WeatherWindow window)
    {
        if (RuntimeInformation.ProcessArchitecture != Architecture.X64 ||
            AppContext.TryGetSwitch("Wseasons.ForceWpf", out bool off) && off) return null;
        try
        {
            int hr = CreateWeather(new WindowInteropHelper(window).Handle, window.Kind, out var renderer);
            if (hr >= 0)
            {
                nint dc = GetDC(0);
                if (dc != 0)
                {
                    int rate = GetDeviceCaps(dc, 116); // VREFRESH on primary display
                    ReleaseDC(0, dc);
                    if (rate >= 30) renderer.RefreshRate = rate;
                }
                return renderer;
            }
            renderer?.Dispose();
            System.Diagnostics.Trace.WriteLine($"Direct3D startup failed: 0x{hr:X8}");
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            System.Diagnostics.Trace.WriteLine(ex.Message);
        }
        return null;
    }

    protected override bool ReleaseHandle()
    {
        ReleaseWeather(handle);
        return true;
    }

    internal bool SetOpacity(double opacity) => WeatherOpacity(this, (float)opacity) >= 0;

    internal bool Render(WeatherWindow window, int count, double seconds)
    {
        int style = window.WeatherStyle;
        if (style != uploadedStyle)
        {
            try
            {
                if (!Upload(window.Sprites(style), style)) return false;
                uploadedStyle = style;
            }
            catch (Exception e) when (e is InvalidOperationException or ExternalException or NotSupportedException)
            {
                System.Diagnostics.Trace.WriteLine(e.Message);
                return false;
            }
        }
        return DrawWeather(this, count, (float)window.Width, (float)window.Height,
            (float)(seconds * 30), (float)window.SpeedMultiplier) >= 0;
    }

    // Only on a style change. Use the same frozen premultiplied images as WPF.
    private bool Upload(BitmapSource[] sprites, int style)
    {
        int w = sprites.Max(s => s.PixelWidth), h = sprites.Max(s => s.PixelHeight);
        int stride = w * 4;
        byte[] bytes = new byte[sprites.Length * h * stride];
        for (int i = 0; i < sprites.Length; i++)
        {
            var image = sprites[i];
            if (image.PixelWidth != w || image.PixelHeight != h)
            {
                var source = image;
                image = Raster(w, h, dc => dc.DrawImage(source, new Rect(0, 0, w, h)));
            }
            image.CopyPixels(Int32Rect.Empty, bytes, stride, i * h * stride);
        }
        return SetSprites(this, style, w, h, sprites.Length, bytes, bytes.Length) >= 0;
    }

    internal static BitmapSource Dot(SolidColorBrush brush) =>
        Raster(32, 32, dc => dc.DrawEllipse(brush, null, new Point(16, 16), 16, 16));

    internal static BitmapSource Raster(int width, int height, Action<DrawingContext> draw)
    {
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) draw(dc);
        var image = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        image.Freeze();
        return image;
    }

    [DllImport("user32.dll")] private static extern nint GetDC(nint hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(nint hwnd, nint dc);
    [DllImport("gdi32.dll")] private static extern int GetDeviceCaps(nint dc, int index);
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
    [DllImport(Library)] private static extern int CreateWeather(nint window, WeatherKind kind, out WeatherRenderer renderer);
    [DllImport(Library)] private static extern void ReleaseWeather(nint renderer);
    [DllImport(Library)] private static extern int WeatherOpacity(WeatherRenderer renderer, float opacity);
    [DllImport(Library)] private static extern int SetSprites(WeatherRenderer renderer, int style,
        int width, int height, int slices, byte[] pixels, int bytes);
    [DllImport(Library)] private static extern int DrawWeather(WeatherRenderer renderer, int count,
        float width, float height, float dt, float speed);
}
