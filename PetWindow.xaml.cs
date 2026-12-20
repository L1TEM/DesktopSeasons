using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using WpfColor = System.Windows.Media.Color;
using WpfRectangle = System.Windows.Shapes.Rectangle;

namespace DesktopSeasons;

public enum PetKind { Dog, Rat, Pigeon }

public partial class PetWindow : Window
{
    private readonly PetKind kind;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(35) };
    private readonly Random random = new();
    private readonly System.Windows.Controls.Image sprite = new();
    private Canvas? pigeonVisual;
    private readonly TranslateTransform move = new();
    private readonly RotateTransform rotate = new();
    private readonly ScaleTransform flip = new(1, 1);
    private readonly TransformGroup transforms = new();
    private double x = 80, floorY, jumpHeight, jumpSpeed;
    private int ticks, duration = 100, frame;
    private bool right = true, paused, lowResourceMode;
    private enum AnimationState { Walk, Pause, Hop, Shake, Sit, Groom, Lie }
    private AnimationState state = AnimationState.Walk;
    private const int Pixel = 5;
    private const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_TOOLWINDOW = 0x80;

    public bool LowResourceMode
    {
        get => lowResourceMode;
        set { lowResourceMode = value; timer.Interval = TimeSpan.FromMilliseconds(value ? 60 : 35); }
    }

    public void SetPaused(bool value)
    {
        paused = value;
        if (paused) timer.Stop();
        else if (IsLoaded && !timer.IsEnabled) timer.Start();
    }

    public PetWindow(PetKind petKind)
    {
        kind = petKind;
        InitializeComponent();
        sprite.Stretch = Stretch.Uniform;
        sprite.Width = kind == PetKind.Dog ? 79 : 150;
        sprite.Height = kind == PetKind.Dog ? 74 : 62;
        RenderOptions.SetBitmapScalingMode(sprite, BitmapScalingMode.NearestNeighbor);
        transforms.Children.Add(move);
        transforms.Children.Add(rotate);
        transforms.Children.Add(flip);
        sprite.RenderTransform = transforms;
        if (kind != PetKind.Pigeon) LoadSprite(kind == PetKind.Dog ? "PetDog.png" : "PetRat.png");
        else { sprite.Width = 90; sprite.Height = 80; DrawPigeon(); }
        if (kind == PetKind.Pigeon && pigeonVisual != null) PetCanvas.Children.Add(pigeonVisual);
        else PetCanvas.Children.Add(sprite);
        Loaded += (_, _) =>
        {
            Left = SystemParameters.VirtualScreenLeft; Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth; Height = SystemParameters.VirtualScreenHeight;
            floorY = SystemParameters.WorkArea.Bottom - SystemParameters.VirtualScreenTop - sprite.Height + 4;
            x = Math.Max(10, Width * 0.18);
            SetClickThrough(); Render(); timer.Tick += Tick; if (!paused) timer.Start();
        };
        Closed += (_, _) => timer.Stop();
    }

    private void LoadSprite(string file)
    {
        try
        {
            var resource = System.Windows.Application.GetResourceStream(new Uri($"pack://application:,,,/Assets/{file}"));
            if (resource != null)
            {
                var bmp = new BitmapImage(); bmp.BeginInit(); bmp.StreamSource = resource.Stream;
                bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit(); bmp.Freeze(); sprite.Source = bmp; return;
            }
        }
        catch { }
        string[] paths = { System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", file), System.IO.Path.Combine(Environment.CurrentDirectory, "Assets", file) };
        foreach (var path in paths)
        {
            if (!File.Exists(path)) continue;
            var bmp = new BitmapImage(); bmp.BeginInit(); bmp.UriSource = new Uri(path, UriKind.Absolute);
            bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.EndInit(); bmp.Freeze(); sprite.Source = bmp; return;
        }
    }

    // Голубь оставлен в пиксельном стиле; крылья меняют положение в каждом кадре.
    private void DrawPigeon()
    {
        var bird = new Canvas { Width = 90, Height = 80, RenderTransform = transforms };
        WpfColor dark = WpfColor.FromRgb(58, 65, 73), gray = WpfColor.FromRgb(135, 146, 153), pale = WpfColor.FromRgb(190, 194, 198);
        void P(int gx, int gy, int w, int h, WpfColor c)
        {
            var r = new WpfRectangle { Width = w * Pixel, Height = h * Pixel, Fill = new SolidColorBrush(c), SnapsToDevicePixels = true };
            Canvas.SetLeft(r, gx * Pixel); Canvas.SetTop(r, gy * Pixel); bird.Children.Add(r);
        }
        P(5,7,8,6,dark); P(6,8,6,4,gray); P(4,9,3,3,gray); P(8,10,4,2,pale);
        P(10,4,4,5,dark); P(11,5,2,3,gray); P(4,6,3,3,dark); P(5,7,2,2,gray);
        P(13,7,3,1,WpfColor.FromRgb(219,148,80)); P(8,6,1,1,dark);
        P(6,13,1,3,dark); P(10,13,1,3,dark); P(5,15,3,1,WpfColor.FromRgb(219,148,80)); P(9,15,3,1,WpfColor.FromRgb(219,148,80));
        pigeonVisual = bird;
    }

    private void Tick(object? sender, EventArgs e)
    {
        if (paused) return;
        ticks++; frame++;
        switch (state)
        {
            case AnimationState.Walk:
                x += right ? 1.65 : -1.65;
                move.Y = Math.Sin(ticks / 3.2) * 2.5;
                if (x >= Width - sprite.Width - 8) { x = Width - sprite.Width - 8; right = false; }
                if (x <= 8) { x = 8; right = true; }
                break;
            case AnimationState.Hop:
                x += jumpSpeed; jumpHeight = Math.Sin(Math.PI * ticks / duration) * (kind == PetKind.Rat ? 20 : 38);
                if (x < 8) { x = 8; jumpSpeed = Math.Abs(jumpSpeed); right = true; }
                if (x > Width - sprite.Width - 8) { x = Width - sprite.Width - 8; jumpSpeed = -Math.Abs(jumpSpeed); right = false; }
                if (ticks >= duration) { jumpHeight = 0; NextState(); }
                break;
            case AnimationState.Shake: rotate.Angle = Math.Sin(ticks * 2.2) * 5; break;
            case AnimationState.Groom: move.Y = Math.Sin(ticks / 2.7) * 1.5; break;
            default: move.Y = 0; break;
        }
        if (kind == PetKind.Pigeon && pigeonVisual != null)
            pigeonVisual.RenderTransform = transforms;
        if (state != AnimationState.Hop && ticks >= duration) NextState();
        Render();
    }

    private void NextState()
    {
        ticks = 0; rotate.Angle = 0; move.Y = 0;
        int n = random.Next(100);
        if (n < 38) { state = AnimationState.Walk; duration = random.Next(65, 160); }
        else if (n < 52) { state = AnimationState.Pause; duration = random.Next(45, 115); }
        else if (n < 64) { state = AnimationState.Hop; duration = random.Next(32, 48); jumpSpeed = right ? random.Next(4, 7) : -random.Next(4, 7); }
        else if (n < 73) { state = AnimationState.Shake; duration = random.Next(18, 30); }
        else if (n < 82) { state = AnimationState.Sit; duration = random.Next(35, 65); }
        else if (n < 96) { state = AnimationState.Groom; duration = random.Next(45, 90); }
        else { state = AnimationState.Lie; duration = random.Next(55, 110); }
    }

    private void Render()
    {
        var target = kind == PetKind.Pigeon ? (FrameworkElement?)pigeonVisual : sprite;
        if (target != null) { Canvas.SetLeft(target, x); Canvas.SetTop(target, floorY - jumpHeight); target.RenderTransform = transforms; }
        flip.ScaleX = kind == PetKind.Dog ? (right ? -1 : 1) : (right ? 1 : -1);
        move.Y = state == AnimationState.Walk ? Math.Sin(ticks / 3.2) * 2.5 : state == AnimationState.Groom ? Math.Sin(ticks / 2.7) * 1.5 : 0;
    }

    private void SetClickThrough()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW);
    }
    [DllImport("user32.dll", EntryPoint="GetWindowLong", SetLastError=true)] private static extern int GetWindowLong(IntPtr h, int n);
    [DllImport("user32.dll", EntryPoint="SetWindowLong", SetLastError=true)] private static extern int SetWindowLong(IntPtr h, int n, int v);
}
