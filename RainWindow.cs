using System.Windows.Media.Imaging;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace DesktopSeasons;

public sealed class RainWindow : WeatherWindow
{
    private const double SplashDuration = 5.5;
    private static readonly SolidColorBrush DotBrush = new(Color.FromRgb(190, 215, 245));
    private static readonly Lazy<ImageSource> Normal = new(() => WeatherArtwork.Raindrop(false));
    private static readonly Lazy<ImageSource> Detailed = new(() => WeatherArtwork.Raindrop(true));

    static RainWindow() => DotBrush.Freeze();

    internal override WeatherKind Kind => WeatherKind.Rain;
    internal override BitmapSource[] Sprites(int style) => style switch
    {
        0 => [WeatherRenderer.Dot(DotBrush)],
        1 => [(BitmapSource)Normal.Value],
        _ => [(BitmapSource)Detailed.Value, (BitmapSource)WeatherArtwork.RaindropSplash]
    };

    public int RainStyle { get => WeatherStyle; set => WeatherStyle = value; }

    protected override void InitializeParticle(Particle p) => p.Alpha = Random.Shared.NextDouble() * .45 + .35;

    protected override void ConfigureParticle(Particle p)
    {
        var random = Random.Shared;
        if (p.Style == 0)
        {
            p.Size = p.Dot(DotBrush);
            p.Fall = random.NextDouble() * 1.1 + .25;
            p.Drift = random.NextDouble() * .45 - .225;
            return;
        }
        p.Size = p.Style == 1 ? random.Next(13, 27) : random.Next(22, 42);
        p.Fall = p.Style == 1 ? random.NextDouble() * 7 + 6 : random.NextDouble() * 10 + 8;
        p.Drift = random.NextDouble() * 1.25 + .55;
        DrawDrop(p);
    }

    private static void DrawDrop(Particle p)
    {
        bool detailed = p.Style == 2;
        p.Draw((detailed ? Detailed : Normal).Value, (detailed ? 4.8 : 3) + p.Alpha, p.Size,
            detailed ? Math.Min(1, p.Alpha + .22) : p.Alpha, centered: false);
        p.Rotate(-8);
    }

    protected override void Advance(Particle p, double width, double height, double step, double scale)
    {
        if (p.Splash > 0)
        {
            p.Splash -= step;
            if (p.Splash > 0)
            {
                p.Opacity = p.Alpha * p.Splash / SplashDuration;
                return;
            }
            DrawDrop(p);
            Respawn(p, width);
            return;
        }

        p.Y += p.Fall * step;
        if (p.Style == 0)
        {
            p.Phase += .025 * step;
            p.X += p.Drift * step + Math.Sin(p.Phase) * .03 * scale;
        }
        else
        {
            p.Phase += .021 * step;
            double drift = p.Drift + Math.Sin(p.Phase) * (p.Style == 2 ? .55 : .32);
            double tilt = Math.Atan2(drift, p.Fall);
            p.X += drift * step;
            if (p.Style == 2 && p.Alpha > .64 && p.Y + p.Size >= height - 3)
            {
                p.X += Math.Sin(tilt) * p.Size - 8;
                p.Y = height - 10;
                p.Splash = SplashDuration;
                p.Draw(WeatherArtwork.RaindropSplash, 20, 8, p.Alpha);
            }
            else p.Rotate(-tilt * 180 / Math.PI);
        }
        if (p.Y > height + p.Size) Respawn(p, width);
        if (p.X > width + 20) p.X = -10;
        if (p.X < -20) p.X = width + 10;
    }

    private static void Respawn(Particle p, double width)
    {
        p.Y = -p.Size - Random.Shared.NextDouble() * 100;
        p.X = Random.Shared.NextDouble() * width;
    }
}
