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
    private readonly Random random = new();
    private readonly System.Windows.Controls.Image catImage;
    private readonly TranslateTransform moveTransform = new();
    private readonly TransformGroup transforms = new();
    private readonly RotateTransform shakeTransform = new(0, CatWidth / 2, CatHeight / 2);
    private double x;
    private double floorY;
    private int ticks;
    private int duration = 100;
    private State state = State.Walk;
    private bool right = true;
    private double jumpHeight;
    private double jumpSpeed;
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
        else if (IsLoaded && !timer.IsEnabled) timer.Start();
    }

    private enum State { Walk, Pause, Jump, Shake, PlayPaw, Sit, Groom, Lie }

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
        // Load the sprite defensively: a missing PNG must never crash the main app.
        try
        {
            // Search common locations. This also works when launched from the IDE,
            // the build output folder, or the project root.
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string currentDir = Environment.CurrentDirectory;
            string[] candidates =
            {
                System.IO.Path.Combine(baseDir, "PixelCat.png"),
                System.IO.Path.Combine(baseDir, "Assets", "PixelCat.png"),
                System.IO.Path.Combine(currentDir, "PixelCat.png"),
                System.IO.Path.Combine(currentDir, "Assets", "PixelCat.png"),
            };
            string? spritePath = null;
            // Prefer the packaged WPF resource so the sprite works in published builds.
            try
            {
                var packaged = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/PixelCat.png"));
                if (packaged != null)
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.StreamSource = packaged.Stream;
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                    bitmap.EndInit();
                    bitmap.Freeze();
                    catImage.Source = bitmap;
                }
            }
            catch { }
            foreach (string candidate in candidates)
            {
                if (catImage.Source != null) break;
                if (System.IO.File.Exists(candidate)) { spritePath = candidate; break; }
            }
            // Walk parent folders from the output directory to find a project-root asset.
            if (spritePath == null)
            {
                var dir = new System.IO.DirectoryInfo(baseDir);
                for (int i = 0; i < 6 && dir != null; i++, dir = dir.Parent)
                {
                    string candidate = System.IO.Path.Combine(dir.FullName, "PixelCat.png");
                    string assetsCandidate = System.IO.Path.Combine(dir.FullName, "Assets", "PixelCat.png");
                    if (System.IO.File.Exists(candidate)) { spritePath = candidate; break; }
                    if (System.IO.File.Exists(assetsCandidate)) { spritePath = assetsCandidate; break; }
                }
            }
            if (spritePath != null)
            {
                var image = new BitmapImage();
                image.BeginInit();
                image.UriSource = new Uri(spritePath, UriKind.Absolute);
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                image.EndInit();
                image.Freeze();
                catImage.Source = image;
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("PixelCat.png not found. Put it beside the exe or in an Assets folder.");
            }
        }
        catch (Exception ex)
        {
            // Fail gracefully so the cat toggle cannot terminate DesktopSeasons.
            System.Diagnostics.Debug.WriteLine($"Pixel cat sprite load failed: {ex}");
            catImage.Source = null;
        }
        transforms.Children.Add(moveTransform);
        transforms.Children.Add(shakeTransform);
        transforms.Children.Add(new ScaleTransform(1, 1, CatWidth / 2, CatHeight / 2));
        catImage.RenderTransform = transforms;
        CatCanvas.Children.Add(catImage);

        Loaded += (_, _) =>
        {
            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;
            floorY = SystemParameters.WorkArea.Bottom - SystemParameters.VirtualScreenTop - CatHeight + 4;
            x = Math.Max(10, Width * 0.2);
            SetClickThrough();
            Render();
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

    private void Tick(object? sender, EventArgs e)
    {
        if (paused) return;
        try
        {
        ticks++;
        switch (state)
        {
            case State.Walk:
                x += right ? 1.65 : -1.65;
                if (x >= Width - CatWidth - 8) { x = Width - CatWidth - 8; right = false; }
                if (x <= 8) { x = 8; right = true; }
                moveTransform.Y = Math.Sin(ticks / 3.2) * 2.5;
                if (ticks >= duration) NextState();
                break;
            case State.Jump:
                x += jumpSpeed;
                jumpHeight = Math.Sin(Math.PI * ticks / duration) * 42;
                if (x < 8) { x = 8; jumpSpeed = Math.Abs(jumpSpeed); right = true; }
                if (x > Width - CatWidth - 8) { x = Width - CatWidth - 8; jumpSpeed = -Math.Abs(jumpSpeed); right = false; }
                if (ticks >= duration) { jumpHeight = 0; NextState(); }
                break;
            case State.Shake:
                shakeTransform.Angle = Math.Sin(ticks * 2.2) * 5;
                if (ticks >= duration) NextState();
                break;
            default:
                moveTransform.Y = 0;
                if (ticks >= duration) NextState();
                break;
        }
        Render();
        }
        catch (Exception ex)
        {
            // Animation errors are contained instead of bubbling into the app dispatcher.
            timer.Stop();
            System.Diagnostics.Debug.WriteLine($"Pixel cat animation stopped: {ex}");
        }
    }

    private void NextState()
    {
        ticks = 0;
        int n = random.Next(100);
        if (n < 38) { state = State.Walk; duration = random.Next(65, 160); }
        else if (n < 52) { state = State.Pause; duration = random.Next(45, 115); }
        else if (n < 64) { state = State.Jump; duration = random.Next(32, 48); jumpSpeed = right ? random.Next(4, 7) : -random.Next(4, 7); }
        else if (n < 73) { state = State.Shake; duration = random.Next(18, 30); }
        else if (n < 82) { state = State.PlayPaw; duration = random.Next(35, 65); }
        else if (n < 90) { state = State.Sit; duration = random.Next(50, 100); }
        else if (n < 96) { state = State.Groom; duration = random.Next(45, 90); }
        else { state = State.Lie; duration = random.Next(55, 110); }
        catImage.RenderTransform = transforms;
    }

    private void Render()
    {
        Canvas.SetLeft(catImage, x);
        Canvas.SetTop(catImage, floorY - jumpHeight);
        shakeTransform.Angle = state == State.Shake ? Math.Sin(ticks * 2.2) * 5 : 0;
        var flip = transforms.Children[2] as ScaleTransform;
        if (flip != null) flip.ScaleX = right ? -1 : 1;
        catImage.RenderTransform = transforms;
        moveTransform.Y = state == State.Walk ? Math.Sin(ticks / 3.2) * 2.5 : 0;
    }
}
