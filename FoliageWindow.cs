using System.Windows.Media.Imaging;
using System.Windows.Media;
using Color = System.Windows.Media.Color;

namespace DesktopSeasons;

public abstract class FoliageWindow : WeatherWindow
{
    private readonly Palette palette;
    private readonly bool leaves;

    protected FoliageWindow(Palette palette, bool leaves)
        : base(leaves ? 260 : 300, leaves ? 90 : 100)
    {
        this.palette = palette;
        this.leaves = leaves;
    }

    internal override WeatherKind Kind => leaves ? WeatherKind.Leaves : WeatherKind.Sakura;
    internal override BitmapSource[] Sprites(int style) => style == 0
        ? Array.ConvertAll(palette.Dots, WeatherRenderer.Dot)
        : (style == 2 ? palette.Detailed : palette.Normal).Value.Cast<BitmapSource>().ToArray();

    protected sealed class Palette
    {
        internal readonly SolidColorBrush[] Dots;
        internal readonly Lazy<ImageSource[]> Normal, Detailed;

        internal Palette(Color[] colors, Func<Color, bool, ImageSource> draw)
        {
            Dots = Array.ConvertAll(colors, c => new SolidColorBrush(c));
            foreach (var brush in Dots) brush.Freeze();
            Normal = new(() => Array.ConvertAll(colors, c => draw(c, false)));
            Detailed = new(() => Array.ConvertAll(colors, c => draw(c, true)));
        }
    }

    protected override void InitializeParticle(Particle p)
    {
        var random = Random.Shared;
        p.Palette = random.Next(palette.Dots.Length);
        p.Fall = leaves ? random.NextDouble() * 1.4 + .7 : random.NextDouble() * 1.1 + .5;
        p.Drift = leaves ? random.NextDouble() * 1.1 + .3 : random.NextDouble() * 1.3 + .3;
        p.Spin = leaves ? random.NextDouble() * 5 - 2.5 : random.NextDouble() * 6 - 3;
        p.Size = random.NextDouble() * .8 + .65;
    }

    protected override void ConfigureParticle(Particle p)
    {
        if (p.Style == 0)
        {
            p.Dot(palette.Dots[p.Palette]);
            return;
        }
        bool detailed = p.Style == 2;
        double size = leaves ? p.Size * (detailed ? 23 : 17)
            : detailed ? Random.Shared.NextDouble() * 9 + 14 : Random.Shared.NextDouble() * 6 + 8;
        double opacity = detailed ? .75 + Random.Shared.NextDouble() * .23 : .62 + Random.Shared.NextDouble() * .33;
        p.Draw((detailed ? palette.Detailed : palette.Normal).Value[p.Palette], size, size * (leaves ? 1.17 : .92), opacity);
    }

    protected override void Advance(Particle p, double width, double height, double step, double scale)
    {
        p.Phase += .025 * step;
        if (p.Style == 0)
        {
            p.Y += p.Fall * step;
            p.X += p.Drift * step;
        }
        else
        {
            bool detailed = p.Style == 2;
            var (flutter, roll) = Math.SinCos(p.Phase * 2.1);
            p.X += (p.Drift + flutter * (detailed ? (leaves ? 1.35 : 1.05) : .75)) * step;
            p.Y += p.Fall * (1 + roll * (leaves ? .25 : .18)) * step;
            p.Angle = (p.Angle + (p.Spin * .42 + roll * .65) * step) % 360;
            p.Fold(1 - (detailed ? .53 : .22) * (1 - Math.Abs(roll)));
        }
        int edge = leaves ? 30 : 25;
        if (p.Y > height + edge)
        {
            p.Y = leaves ? -30 : -20;
            p.X = Random.Shared.NextDouble() * width;
        }
        if (p.X < -edge) p.X = width + edge - 10;
        if (p.X > width + edge) p.X = 10 - edge;
    }
}
