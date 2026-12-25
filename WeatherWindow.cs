using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Brush = System.Windows.Media.Brush;
using Point = System.Windows.Point;

namespace DesktopSeasons;

// One overlay owns the timer, the particle pool and the visual tree for the active weather.
public abstract class WeatherWindow : Window
{
    private readonly ParticleLayer layer = new();
    private readonly int maxCount, economyCount;
    private readonly DispatcherTimer timer = new();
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
        timer.Tick += Tick;
        Loaded += OnLoaded;
        Closed += (_, _) =>
        {
            initialized = false;
            timer.Stop();
            timer.Tick -= Tick;
        };
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        initialized = true;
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

    private void Refresh()
    {
        if (!initialized) return;
        int count = economy ? Math.Min(intensity, economyCount) : intensity;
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
        var interval = TimeSpan.FromSeconds(1d / Fps);
        if (timer.Interval != interval) timer.Interval = interval;
        timer.IsEnabled = !IsPaused && count > 0;
    }

    private void Configure(Particle p)
    {
        p.Style = style;
        p.Angle = 0;
        p.Splash = 0;
        ConfigureParticle(p);
        p.Offset = new Vector(p.X, p.Y);
    }

    protected void Tick(object? sender, EventArgs e)
    {
        double width = Width, height = Height;
        double scale = 30d / Fps, step = speed * scale;
        for (int i = 0; i < visibleCount; i++)
        {
            var p = particles[i];
            Advance(p, width, height, step, scale);
            p.Offset = new Vector(p.X, p.Y);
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
        private MatrixTransform? fold;
        private double cx, cy;

        public double Dot(Brush brush)
        {
            double size = Random.Shared.NextDouble() * 3 + 1;

            Opacity = Random.Shared.NextDouble() * .55 + .25;
            Transform = null;
            using var dc = RenderOpen();
            dc.DrawEllipse(brush, null, new Point(size / 2, size / 2), size / 2, size / 2);
            return size;
        }

        public void Draw(ImageSource image, double width, double height, double opacity, bool centered = true)
        {
            cx = centered ? width / 2 : 0;
            cy = centered ? height / 2 : 0;
            Opacity = opacity;
            Transform = null;
            using var dc = RenderOpen();
            dc.DrawImage(image, new Rect(0, 0, width, height));
        }

        public void Rotate(double angle)
        {
            rotation ??= new RotateTransform();
            if (Transform != rotation)
            {
                rotation.CenterX = cx;
                rotation.CenterY = cy;
                Transform = rotation;
            }
            rotation.Angle = angle;
        }

        public void Fold(double amount)
        {
            fold ??= new MatrixTransform();
            if (Transform != fold) Transform = fold;
            var (sin, cos) = Math.SinCos(Angle * Math.PI / 180);
            double a = cos * amount, b = sin * amount;
            fold.Matrix = new Matrix(a, b, -sin, cos, cx - cx * a + cy * sin, cy - cx * b - cy * cos);
        }
    }
}
