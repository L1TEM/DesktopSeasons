using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DesktopSeasons;

public partial class PixelCatWindow : Window
{
    private const double CatScale = 1.0 / 1.7;
    private const double CatWidth = 160 * CatScale;
    private const double CatHeight = 130 * CatScale;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(35) };
    private readonly System.Windows.Controls.Image catImage;
    private readonly PetMotion motion = new(PetSpecies.Cat, CatWidth, CatHeight, facesRight: false);
    private double floorY;
    private bool paused;
    private bool lowResourceMode;

    public bool LowResourceMode
    {
        get => lowResourceMode;
        set { lowResourceMode = value; timer.Interval = TimeSpan.FromMilliseconds(value ? 60 : 35); }
    }

    public void SetPaused(bool value)
    {
        paused = value;
        if (paused) timer.Stop();
        else if (IsLoaded && !timer.IsEnabled)
        {
            motion.ResetClock();
            timer.Start();
        }
    }

    public PixelCatWindow()
    {
        InitializeComponent();
        catImage = new System.Windows.Controls.Image
        {
            Width = CatWidth,
            Height = CatHeight,
            Stretch = System.Windows.Media.Stretch.Fill,
            SnapsToDevicePixels = true,
        };
        System.Windows.Media.RenderOptions.SetBitmapScalingMode(catImage, BitmapScalingMode.NearestNeighbor);
        catImage.Source = PetSprite.Load("PixelCat.png");
        CatCanvas.Children.Add(motion.Attach(catImage));

        Loaded += (_, _) =>
        {
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;
            floorY = SystemParameters.WorkArea.Bottom - SystemParameters.VirtualScreenTop - CatHeight + 4;
            motion.Place(Math.Max(10, Width * 0.2), floorY);
            SetClickThrough();
            timer.Tick += Tick;
            if (!paused) timer.Start();
        };
        Closed += (_, _) => timer.Stop();
    }

    private void SetClickThrough()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int ex = GetWindowLong(hwnd, -20);
        SetWindowLong(hwnd, -20, ex | 0x80000 | 0x20 | 0x80);
    }

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    private void Tick(object? sender, EventArgs e) => motion.Tick(Width, floorY);
}
