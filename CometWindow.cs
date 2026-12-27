using System.Windows.Media.Imaging;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace DesktopSeasons;

public sealed class CometWindow : WeatherWindow
{
    private static readonly Color[] Tints =
    [
        Color.FromRgb(121, 206, 255), Color.FromRgb(185, 164, 255),
        Color.FromRgb(133, 252, 225), Color.FromRgb(255, 202, 141)
    ];

    private static readonly Lazy<Drawing[]>[] Artwork =
    [
        new(() => Array.ConvertAll(Tints, tint => BuildComet(tint, 0))),
        new(() => Array.ConvertAll(Tints, tint => BuildComet(tint, 1))),
        new(() => Array.ConvertAll(Tints, tint => BuildComet(tint, 2)))
    ];

    internal override WeatherKind Kind => WeatherKind.Comet;
    internal override BitmapSource[] Sprites(int style) =>
        Array.ConvertAll(Artwork[style].Value, drawing => WeatherRenderer.Raster(648, 96, dc =>
        {
            dc.PushTransform(new MatrixTransform(3, 0, 0, 3, 54, 48));
            dc.DrawDrawing(drawing);
            dc.Pop();
        }));

    public int CometStyle { get => WeatherStyle; set => WeatherStyle = value; }

    // One long trail occupies roughly the space of a dozen weather particles.
    protected override int ParticleCount(int intensity) => (intensity + 13) / 14;

    protected override void InitializeParticle(Particle p)
    {
        p.Palette = Random.Shared.Next(Tints.Length);
        p.Size = .68 + Random.Shared.NextDouble() * .58;
        p.Alpha = .67 + Random.Shared.NextDouble() * .33;
        StartFlight(p, Width, Height, initial: true);
    }

    protected override void ConfigureParticle(Particle p)
    {
        // Draw once in local coordinates with the head at the rotation origin.
        double length = p.Style switch { 0 => .52, 1 => .82, _ => 1 };
        using var dc = p.RenderOpen();
        var stretch = new ScaleTransform(length * p.Size, p.Size);
        stretch.Freeze();
        dc.PushTransform(stretch);
        dc.DrawDrawing(Artwork[p.Style].Value[p.Palette]);
        dc.Pop();
        p.Opacity = Brightness(p);
    }

    private static void StartFlight(Particle p, double width, double height, bool initial)
    {
        var random = Random.Shared;
        double angle = 24 + random.NextDouble() * 24;
        var (sin, cos) = Math.SinCos(angle * Math.PI / 180);
        double speed = 10 + p.Size * 7 + random.NextDouble() * 6;
        p.Drift = -speed * cos;
        p.Fall = speed * sin;
        // A comet keeps its exact heading for the entire flight.
        var heading = new RotateTransform(-angle);
        heading.Freeze();
        p.Transform = heading;

        // Phase and lifetime are in 30 Hz steps. Negative phase is the gap between flights.
        double duration = Math.Min(30 + random.NextDouble() * 29,
            Math.Min(.95 * width / -p.Drift, .95 * height / p.Fall));
        p.Spin = Math.Max(1, duration);
        p.Phase = initial ? random.NextDouble() * p.Spin * .72 : -5 - random.NextDouble() * 33;
        double dx = -p.Drift * p.Spin, dy = p.Fall * p.Spin;
        p.X = .74 * dx + random.NextDouble() * (width - .64 * dx);
        p.Y = -.1 * dy + random.NextDouble() * (height - .74 * dy);
        if (initial)
        {
            p.X += p.Drift * p.Phase;
            p.Y += p.Fall * p.Phase;
        }
    }

    protected override void Advance(Particle p, double width, double height, double step, double scale)
    {
        p.Phase += step;
        if (p.Phase <= 0) return;
        if (p.Phase >= p.Spin)
        {
            p.Opacity = 0;
            StartFlight(p, width, height, initial: false);
            return;
        }

        double travel = Math.Min(step, p.Phase);
        p.X += p.Drift * travel;
        p.Y += p.Fall * travel;
        p.Opacity = Brightness(p);
    }

    private static double Brightness(Particle p)
    {
        double t = p.Phase / p.Spin;
        double f = Math.Clamp(Math.Min(t / .16, (1 - t) / .34), 0, 1);
        return p.Alpha * f * f * (3 - 2 * f);
    }

    private static Drawing BuildComet(Color tint, int style)
    {
        Color Glow(byte alpha) => Color.FromArgb(alpha, tint.R, tint.G, tint.B);
        var trail = new LinearGradientBrush
        {
            StartPoint = new Point(0, .5), EndPoint = new Point(1, .5),
            GradientStops =
            {
                new GradientStop(Colors.White, 0), new GradientStop(Glow(220), .14),
                new GradientStop(Glow(75), .55), new GradientStop(Glow(0), 1)
            }
        };
        var body = new DrawingGroup();
        using (var dc = body.Open())
        {
            if (style > 0)
            {
                var halo = new RadialGradientBrush
                {
                    GradientStops =
                    {
                        new GradientStop(Glow(245), 0), new GradientStop(Glow(90), .28),
                        new GradientStop(Glow(0), 1)
                    }
                };
                dc.DrawEllipse(halo, null, new Point(0, 0), 15, 13);
                dc.PushOpacity(.25);
                dc.DrawGeometry(trail, null, Geometry.Parse("M0,-5 Q70,-4 194,0 Q70,4 0,5 Z"));
                dc.Pop();
            }
            dc.DrawGeometry(trail, null, Geometry.Parse("M0,-1.7 Q68,-1.2 183,0 Q68,1.2 0,1.7 Z"));
            if (style == 2)
            {
                dc.DrawGeometry(trail, null, Geometry.Parse("M8,-2 Q68,-6 143,-8 Q68,-4 8,-2 Z M14,2 Q62,6 115,6 Q62,4 14,2 Z"));
                var spark = new SolidColorBrush(Glow(205));
                dc.DrawGeometry(spark, null, Geometry.Parse("M0,-10 Q1,-1 10,0 Q1,1 0,10 Q-1,1 -10,0 Q-1,-1 0,-10 Z"));
                var streak = new Pen(spark, .85);
                foreach (var (x, y) in new[] { (18, 5), (28, -6), (50, 7), (69, -8), (92, 3), (122, -4) })
                {
                    dc.PushOpacity(1 - x / 155d);
                    dc.DrawLine(streak, new Point(x, y), new Point(x + 5, y));
                    dc.DrawEllipse(System.Windows.Media.Brushes.White, null, new Point(x, y), 1.1, .88);
                    dc.Pop();
                }
            }
            dc.DrawEllipse(System.Windows.Media.Brushes.White, null, new Point(0, 0), 2.5, 1.9);
        }
        body.Freeze();
        return body;
    }
}
