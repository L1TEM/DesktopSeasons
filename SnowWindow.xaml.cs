using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DesktopSeasons;

public partial class SnowWindow : Window
{
    private const int MaxParticles = 300;
    private const int DefaultFps = 30;

    private readonly Random random = new();
    private readonly List<SnowParticle> particles = new();
    private readonly DispatcherTimer timer = new();

    private int intensity = 80;
    private double speedMultiplier = 1.0;
    private int targetFps = DefaultFps;
    private int snowStyle;
    private bool initialized;
    private bool paused;
    private bool lowResourceMode;

    private static readonly SolidColorBrush SnowBrush = new SolidColorBrush(Colors.White);

    public int Intensity
    {
        get => intensity;
        set
        {
            intensity = Math.Clamp(value, 0, MaxParticles);
            UpdateParticleVisibility();
        }
    }

    public double SpeedMultiplier
    {
        get => speedMultiplier;
        set => speedMultiplier = Math.Clamp(value, 0.3, 3.0);
    }

    /// <summary>0: simple dots, 1: detailed snowflakes, 2: large flakes.</summary>
    public int SnowStyle
    {
        get => snowStyle;
        set
        {
            int newStyle = Math.Clamp(value, 0, 2);
            if (snowStyle == newStyle) return;
            snowStyle = newStyle;
            if (initialized) RebuildParticleVisuals();
        }
    }

    public int TargetFps
    {
        get => targetFps;
        set
        {
            targetFps = value switch { 30 or 60 or 120 => value, _ => 30 };
            UpdateTimerInterval();
        }
    }

    public bool LowResourceMode
    {
        get => lowResourceMode;
        set
        {
            lowResourceMode = value;
            UpdateParticleVisibility();
            UpdateTimerInterval();
        }
    }

    public bool IsPaused => paused;

    public SnowWindow()
    {
        InitializeComponent();
        Left = SystemParameters.VirtualScreenLeft;
        Top = SystemParameters.VirtualScreenTop;
        Width = SystemParameters.VirtualScreenWidth;
        Height = SystemParameters.VirtualScreenHeight;
        Loaded += OnLoaded;
        Closed += OnClosed;
        SnowBrush.Freeze();
    }

    public void SetPaused(bool value)
    {
        paused = value;
        if (paused || EffectiveParticleCount == 0)
            timer.Stop();
        else if (initialized && !timer.IsEnabled)
            timer.Start();
    }

    private int EffectiveParticleCount =>
        lowResourceMode ? Math.Min(intensity, 100) : intensity;

    private int EffectiveFps =>
        lowResourceMode ? Math.Min(targetFps, 30) : targetFps;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        EnableClickThrough();

        timer.Tick += UpdateSnow;
        UpdateTimerInterval();

        CreateParticles();

        // Важно: сначала завершаем инициализацию, затем обновляем видимость.
        initialized = true;
        UpdateParticleVisibility();

        if (EffectiveParticleCount > 0 && !paused)
            timer.Start();
    }

    private void UpdateTimerInterval()
    {
        timer.Interval = TimeSpan.FromMilliseconds(1000.0 / EffectiveFps);

        if (initialized && EffectiveParticleCount > 0 && !paused && !timer.IsEnabled)
            timer.Start();
    }

    private static readonly DrawingImage NormalArtwork = WeatherArtwork.Snowflake(detailed: false);
    private static readonly DrawingImage DetailedArtwork = WeatherArtwork.Snowflake(detailed: true);

    private FrameworkElement CreateVisual()
    {
        double size;
        FrameworkElement element;
        double opacity;

        if (snowStyle == 0)
        {
            size = random.NextDouble() * 3.0 + 1.0;
            opacity = random.NextDouble() * 0.55 + 0.25;
            element = new Ellipse
            {
                Width = size,
                Height = size,
                Fill = SnowBrush,
                Opacity = opacity
            };
        }
        else
        {
            size = snowStyle == 1
                ? random.NextDouble() * 7.0 + 9.0
                : random.NextDouble() * 13.0 + 17.0;

            opacity = snowStyle == 1
                ? random.NextDouble() * 0.45 + 0.45
                : random.NextDouble() * 0.3 + 0.65;

            element = new System.Windows.Controls.Image
            {
                Source = snowStyle == 2 ? DetailedArtwork : NormalArtwork,
                Opacity = opacity,
                Width = size,
                Height = size
            };
        }

        return element;
    }

    private void CreateParticles()
    {
        for (int i = 0; i < MaxParticles; i++)
        {
            var visual = CreateVisual();
            visual.Visibility = Visibility.Collapsed;

            var particle = new SnowParticle
            {
                Element = visual,
                X = random.NextDouble() * Width,
                Y = random.NextDouble() * Height,
                BaseSpeed = random.NextDouble() * (snowStyle == 2 ? 0.75 : 1.1) + 0.25,
                Drift = random.NextDouble() * 0.45 - 0.225,
                Phase = random.NextDouble() * Math.PI * 2
            };

            particles.Add(particle);
            AttachVisual(particle, visual);
        }
    }

    private void RebuildParticleVisuals()
    {
        SnowCanvas.Children.Clear();

        for (int i = 0; i < particles.Count; i++)
        {
            var particle = particles[i];
            var visual = CreateVisual();

            visual.Visibility = i < EffectiveParticleCount
                ? Visibility.Visible
                : Visibility.Collapsed;

            AttachVisual(particle, visual);
        }
    }

    private void AttachVisual(SnowParticle particle, FrameworkElement visual)
    {
        particle.Element = visual;
        particle.Position.X = particle.X;
        particle.Position.Y = particle.Y;
        var transforms = new TransformGroup();
        if (snowStyle != 0)
        {
            visual.RenderTransformOrigin = new System.Windows.Point(0.5, 0.5);
            transforms.Children.Add(particle.Rotation);
        }
        transforms.Children.Add(particle.Position);
        visual.RenderTransform = transforms;
        SnowCanvas.Children.Add(visual);
    }

    private void UpdateParticleVisibility()
    {
        if (particles.Count == 0)
            return;

        int visibleCount = EffectiveParticleCount;

        for (int i = 0; i < particles.Count; i++)
        {
            particles[i].Element.Visibility =
                i < visibleCount ? Visibility.Visible : Visibility.Collapsed;
        }

        if (visibleCount == 0 || paused)
        {
            timer.Stop();
        }
        else if (initialized && !timer.IsEnabled)
        {
            timer.Start();
        }
    }

    private void UpdateSnow(object? sender, EventArgs e)
    {
        int count = EffectiveParticleCount;
        double frameScale = DefaultFps / (double)EffectiveFps;

        for (int i = 0; i < count; i++)
        {
            var particle = particles[i];

            particle.Phase += 0.025 * speedMultiplier * frameScale;

            if (snowStyle == 0)
            {
                particle.Y += particle.BaseSpeed * speedMultiplier * frameScale;
                particle.X += particle.Drift * speedMultiplier * frameScale;
            }
            else
            {
                bool detailed = snowStyle == 2;
                double sway = Math.Sin(particle.Phase * 1.45);
                double drift = Math.Cos(particle.Phase * .67);
                double step = speedMultiplier * frameScale;
                particle.Y += particle.BaseSpeed * (1 + drift * .2) * step;
                particle.X += (particle.Drift + sway * (detailed ? .93 : .57)) * step;
                particle.Rotation.Angle = (particle.Phase * (detailed ? 39 : 22) + sway * 13) % 360;
            }

            if (particle.Y > Height)
            {
                particle.Y = -30;
                particle.X = random.NextDouble() * Width;
            }

            if (particle.X > Width) particle.X = 0;
            if (particle.X < 0) particle.X = Width;

            particle.Position.X = particle.X;
            particle.Position.Y = particle.Y;
        }
    }

    private void EnableClickThrough()
    {
        IntPtr hwnd = new WindowInteropHelper(this).Handle;
        int style = GetWindowLong(hwnd, GWL_EXSTYLE);
        SetWindowLong(hwnd, GWL_EXSTYLE, style | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW);
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        timer.Stop();
        timer.Tick -= UpdateSnow;
    }

    private sealed class SnowParticle
    {
        public FrameworkElement Element = null!;
        public double X, Y, BaseSpeed, Drift, Phase;
        public readonly RotateTransform Rotation = new();
        public readonly TranslateTransform Position = new();
    }

    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TRANSPARENT = 0x20;
    private const int WS_EX_TOOLWINDOW = 0x80;

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int index);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int index, int value);
}
