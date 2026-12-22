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

public partial class RainWindow : Window
{
    private const int MaxParticles = 300;
    private const int DefaultFps = 30;
    private readonly Random random = new();
    private readonly List<RainParticle> particles = new();
    private readonly DispatcherTimer timer = new();
    private int intensity = 80;
    private double speedMultiplier = 1.0;
    private int targetFps = DefaultFps;
    private int rainStyle;
    private bool initialized, paused, lowResourceMode;

    private static readonly SolidColorBrush DotBrush = CreateFrozenBrush(Color.FromRgb(190, 215, 245));
    private static readonly SolidColorBrush MainBrush = CreateFrozenBrush(Color.FromArgb(150, 190, 215, 245));
    private static readonly SolidColorBrush GlowBrush = CreateFrozenBrush(Color.FromArgb(35, 155, 195, 245));

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    public int Intensity { get => intensity; set { intensity = Math.Clamp(value, 0, MaxParticles); UpdateParticleVisibility(); } }
    public double SpeedMultiplier { get => speedMultiplier; set => speedMultiplier = Math.Clamp(value, 0.3, 3.0); }
    public int TargetFps { get => targetFps; set { targetFps = value is 30 or 60 or 120 ? value : 30; UpdateTimerInterval(); } }
    public bool LowResourceMode { get => lowResourceMode; set { lowResourceMode = value; UpdateParticleVisibility(); UpdateTimerInterval(); } }
    /// <summary>0: snow-like light dots, 1: rain streaks, 2: detailed rain.</summary>
    public int RainStyle { get => rainStyle; set { rainStyle = Math.Clamp(value, 0, 2); UpdateStyle(); } }
    public bool IsPaused => paused;

    public RainWindow()
    {
        InitializeComponent();
        Left = SystemParameters.VirtualScreenLeft; Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth; Height = SystemParameters.VirtualScreenHeight;
        Loaded += OnLoaded; Closed += OnClosed;
    }

    public void SetPaused(bool value) { paused = value; if (paused || EffectiveParticleCount == 0) timer.Stop(); else if (initialized && !timer.IsEnabled) timer.Start(); }
    private int EffectiveParticleCount => lowResourceMode ? Math.Min(intensity, 100) : intensity;
    private int EffectiveFps => lowResourceMode ? Math.Min(targetFps, 30) : targetFps;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        EnableClickThrough(); timer.Tick += UpdateRain; UpdateTimerInterval(); initialized = true; UpdateParticleVisibility();
        if (EffectiveParticleCount > 0 && !paused && !timer.IsEnabled) timer.Start();
    }

    private void UpdateTimerInterval() { timer.Interval = TimeSpan.FromMilliseconds(1000.0 / EffectiveFps); if (initialized && EffectiveParticleCount > 0 && !paused && !timer.IsEnabled) timer.Start(); }

    private void EnsureParticleCapacity()
    {
        while (particles.Count < EffectiveParticleCount)
        {
            var dot = new Ellipse { Fill = DotBrush, Visibility = Visibility.Collapsed };
            var main = new Line { Stroke = MainBrush, StrokeThickness = 1.0, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Visibility = Visibility.Collapsed };
            var glow = new Line { Stroke = GlowBrush, StrokeThickness = 3.0, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Visibility = Visibility.Collapsed };
            RainCanvas.Children.Add(dot); RainCanvas.Children.Add(glow); RainCanvas.Children.Add(main);
            var p = new RainParticle { Dot = dot, Main = main, Glow = glow, X = random.NextDouble() * Width, Y = random.NextDouble() * Height, Length = random.Next(13, 27), BaseSpeed = random.NextDouble() * 1.1 + .25, Drift = random.NextDouble() * .45 - .225, Opacity = random.NextDouble() * .45 + .35, Phase = random.NextDouble() * Math.PI * 2 };
            dot.RenderTransform = p.Position;
            main.RenderTransform = p.Position;
            glow.RenderTransform = p.Position;
            particles.Add(p);
            ConfigureParticle(p);
            PositionParticle(p);
        }
    }

    private void UpdateParticleVisibility()
    {
        if (!initialized) return;
        EnsureParticleCapacity();
        for (int i = 0; i < particles.Count; i++) ApplyVisibility(particles[i], i < EffectiveParticleCount);
        if (EffectiveParticleCount == 0 || paused) timer.Stop(); else if (initialized && !timer.IsEnabled) timer.Start();
    }

    private void ApplyVisibility(RainParticle p, bool active)
    {
        p.Dot.Visibility = active && rainStyle == 0 ? Visibility.Visible : Visibility.Collapsed;
        p.Main.Visibility = active && rainStyle != 0 ? Visibility.Visible : Visibility.Collapsed;
        p.Glow.Visibility = active && rainStyle == 2 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateStyle()
    {
        if (particles.Count == 0) return;
        for (int i = 0; i < particles.Count; i++)
        {
            var p = particles[i];
            ConfigureParticle(p);
            ApplyVisibility(p, i < EffectiveParticleCount);
            PositionParticle(p);
        }
    }

    private void ConfigureParticle(RainParticle p)
    {
        if (rainStyle == 0)
        {
            double size = random.NextDouble() * 3.0 + 1.0;
            p.Dot.Width = size; p.Dot.Height = size; p.Dot.Opacity = random.NextDouble() * .55 + .25;
            p.Length = size; p.Main.StrokeThickness = 1; p.Glow.StrokeThickness = 1;
            p.BaseSpeed = random.NextDouble() * 1.1 + .25; p.Drift = random.NextDouble() * .45 - .225;
        }
        else
        {
            p.Length = rainStyle == 1 ? random.Next(13, 27) : random.Next(22, 42);
            p.Main.StrokeThickness = rainStyle == 1 ? 1.0 : 1.4;
            p.Main.Opacity = rainStyle == 1 ? p.Opacity : Math.Min(1, p.Opacity + .15);
            p.Glow.StrokeThickness = rainStyle == 2 ? 3.2 : 1.0;
            p.BaseSpeed = random.NextDouble() * (rainStyle == 1 ? 8 : 11) + (rainStyle == 1 ? 5 : 7);
            p.Drift = random.NextDouble() * 1.2 + .5;
        }
        p.Main.X2 = p.Glow.X2 = p.Length * .18;
        p.Main.Y2 = p.Glow.Y2 = p.Length;
    }

    private void UpdateRain(object? sender, EventArgs e)
    {
        double frameScale = DefaultFps / (double)EffectiveFps;
        for (int i = 0; i < EffectiveParticleCount; i++)
        {
            var p = particles[i];
            if (rainStyle == 0) p.Phase += .025 * speedMultiplier * frameScale;
            p.Y += p.BaseSpeed * speedMultiplier * frameScale;
            p.X += p.Drift * speedMultiplier * frameScale;
            if (rainStyle == 0) p.X += Math.Sin(p.Phase) * .03 * frameScale;
            if (p.Y > Height + p.Length) { p.Y = -p.Length - random.NextDouble() * 100; p.X = random.NextDouble() * Width; }
            if (p.X > Width + 20) p.X = -10;
            if (p.X < -20) p.X = Width + 10;
            PositionParticle(p);
        }
    }

    private static void PositionParticle(RainParticle p)
    {
        p.Position.X = p.X;
        p.Position.Y = p.Y;
    }

    private void EnableClickThrough() { IntPtr hwnd = new WindowInteropHelper(this).Handle; int style = GetWindowLong(hwnd, GWL_EXSTYLE); SetWindowLong(hwnd, GWL_EXSTYLE, style | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW); }
    private void OnClosed(object? sender, EventArgs e) { timer.Stop(); timer.Tick -= UpdateRain; }
    private sealed class RainParticle { public readonly TranslateTransform Position = new(); public Ellipse Dot = null!; public Line Main = null!; public Line Glow = null!; public double X, Y, Length, BaseSpeed, Drift, Opacity, Phase; }
    private const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80;
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
}
