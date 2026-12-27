using System.Windows.Media.Imaging;
using System.Windows;
using System.Windows.Media;
using Brush = System.Windows.Media.Brush;
using Point = System.Windows.Point;

namespace DesktopSeasons;

// One overlay owns the timer, the particle pool and the visual tree for the active weather.
public abstract class WeatherWindow : Window
{
    internal abstract WeatherKind Kind { get; }
    internal abstract BitmapSource[] Sprites(int style);
    private WeatherRenderer? renderer;
    private GpuFrameClock? gpuClock;
    internal bool UsingGpu => renderer != null;
    private readonly ParticleLayer layer = new();
    private readonly int maxCount, economyCount;
    private AnimationClock clock;
    private double frameDuration;
    private int renderFps;
    private readonly List<Particle> particles = new();
    private int intensity = 80, targetFps = 30, style, visibleCount;
    private bool initialized, economy;
    private double speed = 1;

    protected WeatherWindow(int maxCount = 300, int economyCount = 100)
    {
        this.maxCount = maxCount;
        this.economyCount = economyCount;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        Focusable = ShowActivated = ShowInTaskbar = false;
        Topmost = true;
        Content = layer;
        OverlayWindow.Configure(this, pet: false);
        Loaded += OnLoaded;
        Closed += (_, _) =>
        {
            Loaded -= OnLoaded;
            initialized = false;
            SetRenderRate(0);
            renderer?.Dispose();
            renderer = null;
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        renderer = WeatherRenderer.TryCreate(this);
        layer.IsVisibleChanged += (_, _) => SyncOpacity();
        initialized = true;
        SyncOpacity();
        Refresh();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == OpacityProperty) SyncOpacity();
    }

    private void SyncOpacity()
    {
        if (renderer != null && !renderer.SetOpacity(layer.IsVisible ? Opacity : 0))
            FallBack();
    }

    private void FallBack()
    {
        SetRenderRate(0);
        renderer?.Dispose();
        renderer = null;
        visibleCount = 0;
        Refresh();
    }

    public int Intensity
    {
        get => intensity;
        set
        {
            int next = Math.Clamp(value, 0, maxCount);
            if (next == intensity) return;
            intensity = next;
            Refresh();
        }
    }

    public double SpeedMultiplier
    {
        get => speed;
        set => speed = double.IsFinite(value) ? Math.Clamp(value, .3, 3) : 1;
    }

    public int TargetFps
    {
        get => targetFps;
        set
        {
            int next = value is 30 or 60 or 120 ? value : 30;
            if (next == targetFps) return;
            targetFps = next;
            Refresh();
        }
    }

    public bool LowResourceMode
    {
        get => economy;
        set
        {
            if (economy == value) return;
            economy = value;
            Refresh();
        }
    }

    public int WeatherStyle
    {
        get => style;
        set
        {
            int next = Math.Clamp(value, 0, 2);
            if (style == next) return;
            style = next;
            if (renderer != null) { Refresh(); return; }
            for (int i = 0; i < visibleCount; i++) Configure(particles[i]);
        }
    }

    public bool IsPaused { get; private set; }

    public void SetPaused(bool value)
    {
        if (IsPaused == value) return;
        IsPaused = value;
        Refresh();
    }

    private int Fps => economy ? Math.Min(targetFps, 30) : targetFps;

    protected virtual int ParticleCount(int intensity) => intensity;

    private void Refresh()
    {
        if (!initialized) return;
        int count = ParticleCount(economy ? Math.Min(intensity, economyCount) : intensity);
        if (renderer != null)
        {
            // Merge slider and style changes into the next frame. Clear immediately
            // when switching to zero because there will be no next frame.
            bool needsFrame = !IsRendering && !IsPaused && count > 0;
            bool clear = visibleCount > 0 && count == 0;
            visibleCount = count;
            if ((needsFrame || clear) && !renderer.Render(this, count, 0)) { FallBack(); return; }
            SetRenderRate(!IsPaused && count > 0 ? Fps : 0);
            return;
        }
        while (visibleCount > count) layer.RemoveAt(--visibleCount);
        while (visibleCount < count)
        {
            if (particles.Count == visibleCount)
            {
                var p = new Particle
                {
                    X = Random.Shared.NextDouble() * Width,
                    Y = Random.Shared.NextDouble() * Height,
                    Phase = Random.Shared.NextDouble() * Math.Tau
                };
                InitializeParticle(p);
                particles.Add(p);
            }
            var particle = particles[visibleCount++];
            if (particle.Style != style) Configure(particle);
            layer.Add(particle);
        }
        SetRenderRate(!IsPaused && count > 0 ? Fps : 0);
    }

    internal event Action? FrameAdvanced;
    internal bool IsRendering => renderFps != 0;

    private void SetRenderRate(int fps)
    {
        if (renderFps == fps) return;
        gpuClock?.Dispose();
        gpuClock = null;
        CompositionTarget.Rendering -= RenderFrame;
        renderFps = fps;
        if (fps > 0)
        {
            if (renderer != null)
                gpuClock = GpuFrameClock.Start(Math.Min(fps, renderer.RefreshRate), Step, UseWpfClock);
            if (gpuClock == null) CompositionTarget.Rendering += RenderFrame;
        }
        clock = default;
        frameDuration = 0;
    }

    private void UseWpfClock()
    {
        gpuClock?.Dispose();
        gpuClock = null;
        CompositionTarget.Rendering += RenderFrame;
    }

    private void Configure(Particle p)
    {
        p.Style = style;
        p.Angle = 0;
        p.Splash = 0;
        ConfigureParticle(p);
        p.Move();
    }

    private void RenderFrame(object? sender, EventArgs e)
    {
        if (!IsRendering || e is not RenderingEventArgs frame) return;
        double dt = clock.Step(frame.RenderingTime, renderFps);
        if (dt > 0) Step(dt);
    }

    private void Step(double dt)
    {

        // Distribute small scheduling delays over successive frames.
        // Reset on pause or FPS changes so there is no catch-up on resume.
        frameDuration = frameDuration == 0 ? dt : frameDuration + (dt - frameDuration) * .4;
        AdvanceFrame(frameDuration);
        FrameAdvanced?.Invoke();
    }

    internal void AdvanceFrame(double elapsed)
    {
        if (renderer != null)
        {
            if (!renderer.Render(this, visibleCount, elapsed)) FallBack();
            return;
        }
        double width = Width, height = Height;
        double scale = 30 * elapsed, step = speed * scale;
        for (int i = 0; i < visibleCount; i++)
        {
            var p = particles[i];
            Advance(p, width, height, step, scale);
            p.Move();
        }
    }

    protected virtual void InitializeParticle(Particle p) { }
    protected abstract void ConfigureParticle(Particle p);
    protected abstract void Advance(Particle p, double width, double height, double step, double scale);

    private sealed class ParticleLayer : FrameworkElement
    {
        private readonly VisualCollection children;
        internal ParticleLayer()
        {
            children = new VisualCollection(this);
            IsHitTestVisible = false;
            ClipToBounds = true;
        }
        internal void Add(Particle particle) => children.Add(particle);
        internal void RemoveAt(int index) => children.RemoveAt(index);
        protected override int VisualChildrenCount => children.Count;
        protected override Visual GetVisualChild(int index) => children[index];
    }

    // DrawingVisual.Offset moves the particle without layout or boxed X/Y dependency properties.
    protected sealed class Particle : DrawingVisual
    {
        public int Style = -1, Palette;
        public double X, Y, Fall, Drift, Phase, Spin, Size, Alpha, Splash, Angle;
        private RotateTransform? rotation;
        private object? lastAngle;
        private MatrixTransform? fold;
        private Vector center;

        internal void Move() => Offset = new Vector(X, Y) + center;

        public double Dot(Brush brush)
        {
            center = default;
            double size = Random.Shared.NextDouble() * 3 + 1;

            Opacity = Random.Shared.NextDouble() * .55 + .25;
            Transform = null;
            using var dc = RenderOpen();
            dc.DrawEllipse(brush, null, new Point(size / 2, size / 2), size / 2, size / 2);
            return size;
        }

        public void Draw(ImageSource image, double width, double height, double opacity, bool centered = true)
        {
            center = centered ? new Vector(width / 2, height / 2) : default;
            Opacity = opacity;
            Transform = null;
            using var dc = RenderOpen();
            dc.DrawImage(image, new Rect(-center.X, -center.Y, width, height));
        }

        public void Rotate(double angle)
        {
            rotation ??= new RotateTransform();
            if (Transform != rotation) Transform = rotation;
            object value = DisplayAngles.Get(angle);
            if (ReferenceEquals(value, lastAngle)) return;
            rotation.SetValue(RotateTransform.AngleProperty, value);
            lastAngle = value;
        }

        public void Fold(double amount)
        {
            fold ??= new MatrixTransform();
            if (Transform != fold) Transform = fold;
            var (sin, cos) = Math.SinCos(Angle * Math.PI / 180);
            fold.Matrix = new Matrix(cos * amount, sin * amount, -sin, cos, 0, 0);
        }
    }

    // WPF boxes each animated double. Reuse a bounded set only for display,
    // keeping full precision for the simulation. The largest displacement
    // at a 42 DIP radius is under 0.024 DIP (half of a 1/16 degree step).
    private static class DisplayAngles
    {
        private const int Steps = 16;
        private static readonly object[] Angles = new object[360 * Steps];

        static DisplayAngles()
        {
            for (int i = 0; i < Angles.Length; i++) Angles[i] = (double)i / Steps;
        }

        internal static object Get(double degrees)
        {
            int i = (int)Math.Round(degrees * Steps) % Angles.Length;
            return Angles[i < 0 ? i + Angles.Length : i];
        }
    }
}
