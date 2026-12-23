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
    private static readonly DrawingImage NormalArtwork = WeatherArtwork.Raindrop(detailed: false);
    private static readonly DrawingImage DetailedArtwork = WeatherArtwork.Raindrop(detailed: true);
    private const double SplashDuration = 5.5;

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
            var drop = new System.Windows.Controls.Image { Stretch = Stretch.Fill, Visibility = Visibility.Collapsed };
            var p = new RainParticle
            {
                Dot = dot,
                Drop = drop,
                X = random.NextDouble() * Width,
                Y = random.NextDouble() * Height,
                Length = random.Next(13, 27),
                BaseSpeed = random.NextDouble() * 1.1 + .25,
                Drift = random.NextDouble() * .45 - .225,
                Opacity = random.NextDouble() * .45 + .35,
                Phase = random.NextDouble() * Math.PI * 2
            };
            dot.RenderTransform = p.Position;
            drop.RenderTransform = new TransformGroup
            {
                Children = new TransformCollection { p.Wind, p.Position }
            };
            RainCanvas.Children.Add(dot);
            RainCanvas.Children.Add(drop);
            particles.Add(p);
            ConfigureParticle(p);
            PositionParticle(p);
        }
    }

    private int visibleCount;

    private void UpdateParticleVisibility()
    {
        if (!initialized) return;
        EnsureParticleCapacity();
        int count = EffectiveParticleCount;
        for (int i = Math.Min(visibleCount, count); i < Math.Max(visibleCount, count); i++)
            ApplyVisibility(particles[i], i < count);
        visibleCount = count;
        if (EffectiveParticleCount == 0 || paused) timer.Stop(); else if (initialized && !timer.IsEnabled) timer.Start();
    }

    private void ApplyVisibility(RainParticle p, bool active)
    {
        p.Dot.Visibility = active && rainStyle == 0 ? Visibility.Visible : Visibility.Collapsed;
        p.Drop.Visibility = active && rainStyle != 0 ? Visibility.Visible : Visibility.Collapsed;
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
            p.Length = size; p.SplashTime = 0;
            p.BaseSpeed = random.NextDouble() * 1.1 + .25; p.Drift = random.NextDouble() * .45 - .225;
        }
        else
        {
            p.Length = rainStyle == 1 ? random.Next(13, 27) : random.Next(22, 42);
            p.BaseSpeed = random.NextDouble() * (rainStyle == 1 ? 7 : 10) + (rainStyle == 1 ? 6 : 8);
            p.Drift = random.NextDouble() * 1.25 + .55;
            SetDropAppearance(p);
        }
    }

    private void SetDropAppearance(RainParticle particle)
    {
        bool detailed = rainStyle == 2;
        particle.SplashTime = 0;
        particle.Drop.Source = detailed ? DetailedArtwork : NormalArtwork;
        particle.Drop.Width = detailed ? 4.8 + particle.Opacity : 3.0 + particle.Opacity;
        particle.Drop.Height = particle.Length;
        particle.Drop.Opacity = detailed ? Math.Min(1, particle.Opacity + .22) : particle.Opacity;
        particle.Wind.Angle = -8;
    }

    private void UpdateRain(object? sender, EventArgs e)
    {
        double width = Width, height = Height;
        double frameScale = DefaultFps / (double)EffectiveFps;
        double step = speedMultiplier * frameScale;
        int count = EffectiveParticleCount;
        for (int i = 0; i < count; i++)
        {
            var p = particles[i];
            if (rainStyle == 0)
            {
                p.Phase += .025 * step;
                p.Y += p.BaseSpeed * step;
                p.X += p.Drift * step;
                p.X += Math.Sin(p.Phase) * .03 * frameScale;
                if (p.Y > height + p.Length) { p.Y = -p.Length - random.NextDouble() * 100; p.X = random.NextDouble() * width; }
            }
            else
            {
                AdvanceDrop(p, step, height);
            }

            if (p.X > width + 20) p.X = -10;
            if (p.X < -20) p.X = width + 10;
            PositionParticle(p);
        }
    }

    private void AdvanceDrop(RainParticle p, double step, double height)
    {
        if (p.SplashTime > 0)
        {
            p.SplashTime -= step;
            if (p.SplashTime <= 0)
            {
                SetDropAppearance(p);
                Respawn(p);
            }
            else
            {
                p.Drop.Opacity = p.Opacity * p.SplashTime / SplashDuration;
            }
            return;
        }

        p.Phase += .021 * step;
        double drift = p.Drift + Math.Sin(p.Phase) * (rainStyle == 2 ? .55 : .32);
        p.Wind.Angle = -Math.Atan2(drift, p.BaseSpeed) * 180 / Math.PI;
        p.X += drift * step;
        p.Y += p.BaseSpeed * step;

        double ground = height - 3;
        if (rainStyle == 2 && p.Opacity > .64 && p.Y + p.Length >= ground)
        {
            p.X += -Math.Sin(p.Wind.Angle * Math.PI / 180) * p.Length - 8;
            p.Y = ground - 7;
            p.SplashTime = SplashDuration;
            p.Drop.Source = WeatherArtwork.RaindropSplash;
            p.Drop.Width = 20;
            p.Drop.Height = 8;
            p.Drop.Opacity = p.Opacity;
            p.Wind.Angle = 0;
        }
        else if (p.Y > height + p.Length)
        {
            Respawn(p);
        }
    }

    private void Respawn(RainParticle particle)
    {
        particle.Y = -particle.Length - random.NextDouble() * 100;
        particle.X = random.NextDouble() * Width;
    }

    private static void PositionParticle(RainParticle p)
    {
        p.Position.X = p.X;
        p.Position.Y = p.Y;
    }

    private void EnableClickThrough() { IntPtr hwnd = new WindowInteropHelper(this).Handle; int style = GetWindowLong(hwnd, GWL_EXSTYLE); SetWindowLong(hwnd, GWL_EXSTYLE, style | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW); }
    private void OnClosed(object? sender, EventArgs e) { timer.Stop(); timer.Tick -= UpdateRain; }
    private sealed class RainParticle
    {
        public readonly TranslateTransform Position = new();
        public readonly RotateTransform Wind = new();
        public Ellipse Dot = null!;
        public System.Windows.Controls.Image Drop = null!;
        public double X, Y, Length, BaseSpeed, Drift, Opacity, Phase, SplashTime;
    }

    private const int GWL_EXSTYLE = -20, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80;
    [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
}
