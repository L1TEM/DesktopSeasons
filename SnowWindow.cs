using System.Windows.Media.Imaging;
using System.Windows.Media;

namespace DesktopSeasons;

public sealed class SnowWindow : WeatherWindow
{
    private static readonly Lazy<ImageSource> Normal = new(() => WeatherArtwork.Snowflake(false));
    private static readonly Lazy<ImageSource> Detailed = new(() => WeatherArtwork.Snowflake(true));

    internal override WeatherKind Kind => WeatherKind.Snow;
    internal override BitmapSource[] Sprites(int style) => style == 0
        ? [WeatherRenderer.Dot(System.Windows.Media.Brushes.White)]
        : [(BitmapSource)(style == 2 ? Detailed : Normal).Value];

    public int SnowStyle { get => WeatherStyle; set => WeatherStyle = value; }

    protected override void InitializeParticle(Particle p)
    {
        p.Fall = Random.Shared.NextDouble();
        p.Drift = Random.Shared.NextDouble() * .45 - .225;
    }

    protected override void ConfigureParticle(Particle p)
    {
        if (p.Style == 0)
        {
            p.Dot(System.Windows.Media.Brushes.White);
            return;
        }
        bool detailed = p.Style == 2;
        double size = detailed ? Random.Shared.NextDouble() * 13 + 17 : Random.Shared.NextDouble() * 7 + 9;
        double opacity = detailed ? Random.Shared.NextDouble() * .3 + .65 : Random.Shared.NextDouble() * .45 + .45;
        p.Draw((detailed ? Detailed : Normal).Value, size, size, opacity);
    }

    protected override void Advance(Particle p, double width, double height, double step, double scale)
    {
        bool detailed = p.Style == 2;
        double fall = p.Fall * (detailed ? .75 : 1.1) + .25;
        p.Phase += .025 * step;
        if (p.Style == 0)
        {
            p.Y += fall * step;
            p.X += p.Drift * step;
        }
        else
        {
            double sway = Math.Sin(p.Phase * 1.45);
            double drift = Math.Cos(p.Phase * .67);
            p.Y += fall * (1 + drift * .2) * step;
            p.X += (p.Drift + sway * (detailed ? .93 : .57)) * step;
            p.Rotate((p.Phase * (detailed ? 39 : 22) + sway * 13) % 360);
        }
        if (p.Y > height)
        {
            p.Y = -30;
            p.X = Random.Shared.NextDouble() * width;
        }
        if (p.X > width) p.X = 0;
        if (p.X < 0) p.X = width;
    }
}
