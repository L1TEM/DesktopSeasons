using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DesktopSeasons;

public partial class LeavesWindow : Window
{
    private const int MaxParticles = 260;
    private readonly Random random = new();
    private readonly List<LeafParticle> particles = new();
    private readonly DispatcherTimer timer = new();
    private int intensity = 80, targetFps = 30, leavesStyle;
    private double speedMultiplier = 1;
    private bool initialized, paused, lowResourceMode;
    private static readonly Color[] LeafColors = { Color.FromRgb(218,150,48), Color.FromRgb(238,100,43), Color.FromRgb(177,70,42), Color.FromRgb(202,177,62), Color.FromRgb(139,91,47) };
    private static readonly DrawingImage[] NormalArtwork =
        Array.ConvertAll(LeafColors, color => WeatherArtwork.Leaf(color, detailed: false));
    private static readonly DrawingImage[] DetailedArtwork =
        Array.ConvertAll(LeafColors, color => WeatherArtwork.Leaf(color, detailed: true));


    public int Intensity { get => intensity; set { intensity = Math.Clamp(value, 0, MaxParticles); UpdateVisibility(); } }
    public double SpeedMultiplier { get => speedMultiplier; set => speedMultiplier = Math.Clamp(value, .3, 3.0); }
    public int TargetFps { get => targetFps; set { targetFps = value is 30 or 60 or 120 ? value : 30; UpdateTimer(); } }
    public bool LowResourceMode { get => lowResourceMode; set { lowResourceMode = value; UpdateVisibility(); UpdateTimer(); } }
    /// <summary>0: snow-like light dots, 1: normal leaves, 2: larger detailed leaves.</summary>
    public int LeavesStyle { get => leavesStyle; set { leavesStyle = Math.Clamp(value, 0, 2); RebuildVisuals(); } }
    public bool IsPaused => paused;

    public LeavesWindow()
    {
        InitializeComponent(); Left = SystemParameters.VirtualScreenLeft; Top = SystemParameters.VirtualScreenTop; Width = SystemParameters.VirtualScreenWidth; Height = SystemParameters.VirtualScreenHeight;
        Loaded += LoadedHandler; Closed += (_, _) => timer.Stop();
    }

    public void SetPaused(bool value) { paused = value; if (paused || ActiveCount == 0) timer.Stop(); else if (initialized) timer.Start(); }
    private int ActiveCount => lowResourceMode ? Math.Min(intensity, 90) : intensity;
    private int ActiveFps => lowResourceMode ? Math.Min(targetFps, 30) : targetFps;
    private void LoadedHandler(object sender, RoutedEventArgs e) { MakeClickThrough(); timer.Tick += Tick; UpdateTimer(); initialized = true; UpdateVisibility(); }
    private void UpdateTimer() { timer.Interval = TimeSpan.FromMilliseconds(1000.0 / ActiveFps); if (initialized && !paused && ActiveCount > 0 && !timer.IsEnabled) timer.Start(); }

    private void EnsureParticleCapacity()
    {
        int first = particles.Count;
        for (int i = first; i < ActiveCount; i++)
        {
            var p = new LeafParticle { Color = LeafColors[random.Next(LeafColors.Length)], X = random.NextDouble() * Math.Max(1, Width), Y = random.NextDouble() * Math.Max(1, Height), Fall = random.NextDouble() * 1.4 + .7, Drift = random.NextDouble() * 1.1 + .3, Phase = random.NextDouble() * Math.PI * 2, RotationSpeed = random.NextDouble() * 5 - 2.5, Size = random.NextDouble() * .8 + .65 };
            particles.Add(p);
        }
        AddVisuals(first);
    }

    private FrameworkElement CreateVisual(LeafParticle p)
    {
        FrameworkElement element;
        if (leavesStyle == 0)
        {
            double size = random.NextDouble() * 3.0 + 1.0;
            element = new Ellipse { Width = size, Height = size, Fill = new SolidColorBrush(p.Color), Opacity = random.NextDouble() * .55 + .25 };
        }
        else
        {
            bool detailed = leavesStyle == 2;
            double size = p.Size * (detailed ? 23 : 17);
            int paletteIndex = Array.IndexOf(LeafColors, p.Color);
            element = new System.Windows.Controls.Image
            {
                Source = (detailed ? DetailedArtwork : NormalArtwork)[paletteIndex],
                Width = size,
                Height = size * 1.17,
                Opacity = detailed ? .75 + random.NextDouble() * .23 : .62 + random.NextDouble() * .33,
                RenderTransformOrigin = new System.Windows.Point(.5, .5),
                RenderTransform = new TransformGroup
                {
                    Children = new TransformCollection { p.Fold, p.Rotation }
                }
            };
        }
        element.Visibility = Visibility.Collapsed;
        return element;
    }

    private void RebuildVisuals()
    {
        if (LeavesCanvas == null || particles.Count == 0) return;
        LeavesCanvas.Children.Clear();
        AddVisuals(0);
    }

    private void AddVisuals(int first)
    {
        for (int i = first; i < particles.Count; i++)
        {
            var p = particles[i];
            p.Rotation = new RotateTransform();
            p.Shape = CreateVisual(p);
            p.Shape.Visibility = i < ActiveCount ? Visibility.Visible : Visibility.Collapsed;
            var transforms = new TransformGroup();
            transforms.Children.Add(p.Shape.RenderTransform);
            p.Position.X = p.X;
            p.Position.Y = p.Y;
            transforms.Children.Add(p.Position);
            p.Shape.RenderTransform = transforms;
            LeavesCanvas.Children.Add(p.Shape);
        }
    }

    private int visibleCount;

    private void UpdateVisibility()
    {
        if (!initialized) return;
        int count = ActiveCount;
        if (count > particles.Count) EnsureParticleCapacity();
        for (int i = Math.Min(visibleCount, count); i < Math.Max(visibleCount, count); i++)
            particles[i].Shape.Visibility = i < count ? Visibility.Visible : Visibility.Collapsed;
        visibleCount = count;
        if (paused || count == 0) timer.Stop();
        else if (!timer.IsEnabled) timer.Start();
    }

    private void Tick(object? sender, EventArgs e)
    {
        double w = Math.Max(1, ActualWidth), h = Math.Max(1, ActualHeight);
        double frameScale = 30.0 / ActiveFps;
        for (int i = 0; i < ActiveCount; i++)
        {
            var p = particles[i];
            double step = speedMultiplier * frameScale;
            p.Phase += .025 * speedMultiplier * frameScale;
            if (leavesStyle == 0)
            {
                p.Y += p.Fall * speedMultiplier * frameScale;
                p.X += p.Drift * speedMultiplier * frameScale;
            }
            else
            {
                bool detailed = leavesStyle == 2;
                var (flutter, roll) = Math.SinCos(p.Phase * 2.1);
                p.X += (p.Drift + flutter * (detailed ? 1.35 : .75)) * step;
                p.Y += p.Fall * (1 + roll * .25) * step;
                p.Rotation.Angle = (p.Rotation.Angle + p.RotationSpeed * .42 * step + roll * .65 * step) % 360;
                p.Fold.ScaleX = 1 - (detailed ? .53 : .22) * (1 - Math.Abs(roll));
            }
            if (p.Y > h + 30) { p.Y = -30; p.X = random.NextDouble() * w; }
            if (p.X < -30) p.X = w + 20; if (p.X > w + 30) p.X = -20;
            p.Position.X = p.X;
            p.Position.Y = p.Y;
        }
    }

    private void MakeClickThrough() { var hwnd = new WindowInteropHelper(this).Handle; SetWindowLong(hwnd, GWL_EXSTYLE, GetWindowLong(hwnd, GWL_EXSTYLE) | WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_TOOLWINDOW); }
    private const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_TOOLWINDOW = 0x80;
    [DllImport("user32.dll", EntryPoint = "GetWindowLong", SetLastError = true)] private static extern int GetWindowLong(IntPtr h, int n);
    [DllImport("user32.dll", EntryPoint = "SetWindowLong", SetLastError = true)] private static extern int SetWindowLong(IntPtr h, int n, int v);
    private sealed class LeafParticle { public FrameworkElement Shape = null!; public RotateTransform Rotation = new(); public readonly TranslateTransform Position = new(); public readonly ScaleTransform Fold = new(); public Color Color; public double X,Y,Fall,Drift,Phase,RotationSpeed,Size; }
}
