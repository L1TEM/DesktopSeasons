using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace DesktopSeasons;

public partial class PixelCatWindow : Window
{
    private const double CatScale = 1.0 / 1.7;
    private const double CatWidth = 160 * CatScale;
    private const double CatHeight = 130 * CatScale;
    private readonly PetMotion motion = new(PetSpecies.Cat, CatWidth, CatHeight);
    private bool paused;

    public bool LowResourceMode
    {
        get => motion.LowResourceMode;
        set => motion.LowResourceMode = value;
    }

    public void SetPaused(bool value)
    {
        paused = value;
        motion.SetPaused(value);
    }

    public PixelCatWindow()
    {
        InitializeComponent();
        CatCanvas.Children.Add(motion.Visual);

        Loaded += (_, _) =>
        {
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;
            double floorY = SystemParameters.WorkArea.Bottom - SystemParameters.VirtualScreenTop - CatHeight;
            motion.Start(this, Math.Max(10, Width * 0.2), floorY, paused);
            SetClickThrough();
        };
        Closed += (_, _) => motion.Stop();
    }

    private void SetClickThrough()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        int ex = GetWindowLong(hwnd, -20);
        SetWindowLong(hwnd, -20, ex | 0x80000 | 0x20 | 0x80);
    }

    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hWnd, int nIndex);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

}
