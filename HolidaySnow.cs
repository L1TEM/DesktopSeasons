using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Brushes = System.Windows.Media.Brushes;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace DesktopSeasons;

internal enum HolidayEffect { Party, Sparkles }

// One finite clock per burst. No rendering subscription while the menu is idle.
public sealed class HolidaySnow : FrameworkElement
{
    private static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        "Progress", typeof(double), typeof(HolidaySnow),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly record struct Particle(double Delay, double Spread, double Rise, double Size, double Phase);
    private const int ParticleCount = 138;
    private readonly Particle[] particles = new Particle[ParticleCount];
    private readonly MatrixTransform?[] poses = new MatrixTransform?[ParticleCount];
    private HolidayEffect effect;
    private Point origin;
    private static readonly LinearGradientBrush[] Foil = Array.ConvertAll(
        new[] { Brushes.Aquamarine, Brushes.Orchid, Brushes.Gold, Brushes.DeepSkyBlue, Brushes.HotPink,
            Brushes.LightSalmon, Brushes.MediumSpringGreen, Brushes.CornflowerBlue, Brushes.Khaki },
        brush =>
        {
            var sheen = new LinearGradientBrush(brush.Color, brush.Color, 68);
            sheen.GradientStops.Add(new GradientStop(brush.Color, .22));
            sheen.GradientStops.Add(new GradientStop(Brushes.FloralWhite.Color, .42));
            sheen.GradientStops.Add(new GradientStop(brush.Color, .59));
            sheen.Freeze();
            return sheen;
        });

    internal void Play(HolidayEffect kind, FrameworkElement source)
    {
        if (!IsVisible || !source.IsVisible) return;
        effect = kind;
        origin = source.TranslatePoint(new Point(source.ActualWidth / 2, source.ActualHeight / 2), this);
        var random = Random.Shared;
        for (int i = 0; i < (kind == HolidayEffect.Party ? particles.Length : 24); i++)
            particles[i] = new Particle(random.NextDouble() * .15, random.NextDouble() * 2 - 1,
                .45 + random.NextDouble() * .55, .55 + random.NextDouble() * .65, random.NextDouble() * Math.Tau);

        double ms = kind == HolidayEffect.Party ? 1880 : 1150;
        var flight = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { FillBehavior = FillBehavior.Stop };
        BeginAnimation(ProgressProperty, flight);
    }

    internal void Stop() => BeginAnimation(ProgressProperty, null);

    private static readonly Geometry Crystal = Geometry.Parse(
        "M0,-8V8 M-3,-6L0,-3 3,-6 M-3,6L0,3 3,6 " +
        "M-7,-4L7,4 M-6,0L-3,-1.7 -3,-5 M6,0L3,1.7 3,5 " +
        "M-7,4L7,-4 M-6,0L-3,1.7 -3,5 M6,0L3,-1.7 3,-5");
    private static readonly Geometry Spark = Geometry.Parse("M0,-6 Q1,-1 5,0 Q1,1 0,6 Q-1,1 -5,0 Q-1,-1 0,-6Z");
    private static readonly Pen Ice = new(Brushes.LightCyan, 1.15);

    private static readonly Geometry Cone = Geometry.Parse("M-12,0 L0,36 12,0Z");
    private static readonly Geometry Stripes = Geometry.Parse("M-10,6H10L8,12H-8Z M-6,18H6L4,24H-4Z");

    private static readonly Geometry Ribbon = Geometry.Parse(
        "M-2,-14 C13,-8 -12,-6 -2,0 S7,8 -3,14 L1,15 C12,9 6,4 1,0 S14,-10 1,-15Z");
    private static readonly RadialGradientBrush Glow = new(
        System.Windows.Media.Color.FromArgb(190, 255, 219, 127), System.Windows.Media.Color.FromArgb(0, 255, 161, 67));
    private static readonly LinearGradientBrush Gold = new(Brushes.LemonChiffon.Color, Brushes.Orange.Color, 30);
    private static readonly LinearGradientBrush Violet = new(Brushes.Orchid.Color, Brushes.SlateBlue.Color, 0);
    private static readonly LinearGradientBrush Mint = new(Brushes.Aquamarine.Color, Brushes.DarkCyan.Color, 0);

    private static double Smooth(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double p = (double)GetValue(ProgressProperty);
        if (p <= 0 || p >= 1) return;
        bool party = effect == HolidayEffect.Party;
        if (party)
        {
            DrawPopper(dc, p, 1);
            DrawPopper(dc, p, -1);
        }

        for (int i = 0; i < (party ? particles.Length : 24); i++)
        {
            var f = particles[i];
            bool confetti = party && i >= 60;
            double t = confetti ? (p - f.Delay * .52 - .085) / .835 : (p - f.Delay) / .85;
            if (t <= 0 || t >= 1) continue;
            double lift = t * (2 - t);
            double x, y;
            if (confetti)
            {
                int side = i % 2 == 0 ? 1 : -1;
                // Drag slows the outward flight. Pieces start to flutter as they fall.
                double drift = t * (1.45 - .45 * t);
                double flutter = Smooth((t - .25) * 2);
                x = ActualWidth / 2 + side * (44 - ActualWidth / 2 + ActualWidth * (.43 + f.Spread * .32) * drift)
                    + (4 * t + 16 * flutter) * Math.Sin(f.Phase + t * 9);
                double height = (ActualHeight - 68) * (.28 + .66 * f.Rise);
                double arc = (t - .44) / (t < .44 ? .44 : .56);
                y = ActualHeight - 55 - height * (1 - arc * arc)
                    + 8 * flutter * Math.Sin(f.Phase + 13 * t);
            }
            else if (party)
            {
                x = origin.X + f.Spread * (42 + ActualWidth * .4 * lift) + Math.Sin(f.Phase + t * 6) * (7 + 22 * t);
                y = origin.Y - origin.Y * f.Rise * lift + 9 * Math.Cos(f.Phase + t * 5);
            }
            else
            {
                double radius = 15 + f.Rise * lift * 78;
                x = origin.X + radius * Math.Cos(f.Phase + .45 * t);
                y = origin.Y + radius * Math.Sin(f.Phase + .45 * t);
            }

            dc.PushOpacity(Smooth(t * 9) * Smooth((1 - t) * 2.8));
            if (!confetti && i % 3 != 0)
                dc.DrawEllipse(i % 2 == 0 ? Brushes.White : Brushes.PaleTurquoise, null, new Point(x, y), 2 * f.Size, 2 * f.Size);
            else
            {
                bool ribbon = confetti && i % 7 == 0;
                double angle = f.Phase + t * f.Spread * (confetti ? 10 : 4);
                double a = Math.Cos(angle) * f.Size, b = Math.Sin(angle) * f.Size;
                double length = ribbon ? .18 + .82 * Smooth(t * 3.5) : 1;
                double width = ribbon ? .75 + .25 * Math.Sin(f.Phase + 14 * t) : 1;
                var pose = poses[i] ??= new MatrixTransform();
                pose.Matrix = new Matrix(a * width, b * width, -b * length, a * length, x, y);
                dc.PushTransform(pose);
                if (ribbon)
                    dc.DrawGeometry(Foil[i % Foil.Length], null, Ribbon);
                else if (confetti)
                {
                    double w = .9 + 4.1 * Math.Abs(Math.Cos(t * 10 + f.Phase));
                    dc.DrawRoundedRectangle(Foil[i % Foil.Length], null, new Rect(-w, -2, 2 * w, 4), 1, 1);
                }
                else if (i % 2 == 0) dc.DrawGeometry(null, Ice, Crystal);
                else
                {
                    double halo = 8 + 4 * Math.Sin(f.Phase + 9 * t);
                    dc.DrawEllipse(Glow, null, default, halo, halo);
                    dc.DrawGeometry(Brushes.LemonChiffon, null, Spark);
                }
                dc.Pop();
            }
            dc.Pop();
        }
    }

    private void DrawPopper(DrawingContext dc, double p, int side)
    {
        double scale = Smooth(p / .08) * Smooth((.49 - p) / .23);
        if (scale <= 0) return;
        double x = side == 1 ? 44 : ActualWidth - 44;
        dc.PushTransform(new MatrixTransform(.84 * scale, .54 * side * scale, -.54 * side * scale,
            .84 * scale, x, ActualHeight - 55 + 7 * Math.Sin(scale * Math.PI)));
        double burst = (p - .07) / .22;
        if (burst > 0 && burst < 1)
        {
            dc.PushOpacity(Math.Sin(Math.PI * burst));
            dc.DrawEllipse(Glow, null, new Point(0,-12), 42, 42);
            for (int j = -3; j <= 3; j++)
            {
                double angle = .31 * j;
                double length = (j % 2 == 0 ? 57 : 38) * Math.Sqrt(burst);
                dc.PushTransform(new TranslateTransform(Math.Sin(angle) * length, -Math.Cos(angle) * length));
                dc.DrawGeometry(Brushes.LemonChiffon, null, Spark);
                dc.Pop();
            }
            dc.Pop();
        }
        dc.DrawGeometry(side == 1 ? Violet : Mint, null, Cone);
        dc.DrawGeometry(Gold, null, Stripes);
        dc.DrawEllipse(Gold, null, default, 13, 4);
        dc.DrawEllipse(Brushes.DarkSlateBlue, null, default, 10, 2);
        dc.Pop();
    }
}
