using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;

namespace DesktopSeasons;

internal static class WeatherArtwork
{
    internal static BitmapSource Leaf(Color color, bool detailed) => Draw(24, 28, dc =>
    {
        const string oval = "M12,23 C3,20 2,12 7,7 Q10,4 17,2 C21,8 22,14 17,19 Q15,22 12,23 Z";
        const string maple = "M12,23 L5,20 6,17 2,12 7,12 6,7 10,10 12,2 15,9 19,5 18,11 23,10 21,14 18,17 19,19 Z";
        dc.DrawGeometry(Gradient(Lighten(color, .35), color, Shade(color, .66)),
            new Pen(Solid(Shade(color, .66)), .55), Geometry.Parse(detailed ? maple : oval));
        var veins = new Pen(Solid(Shade(color, .55)), detailed ? .64 : .55);
        dc.DrawGeometry(null, veins, Geometry.Parse(detailed
            ? "M10,27 Q12,22 12,17 L12,7 M12,19 Q8,17 5,14 M12,18 Q15,16 20,13 M12,16 L8,11 M12,15 L16,10"
            : "M10,27 Q12,21 14,15 L17,5 M13,18 Q10,16 8,12 M14,15 L18,12"));
        if (detailed)
            dc.DrawGeometry(null, new Pen(Solid(Lighten(color, .34)), .45),
                Geometry.Parse("M7,13 L10,15 M16,14 L18,12 M8,19 L11,20"));
    });

    internal static BitmapSource Petal(Color color, bool detailed) => Draw(24, 22, dc =>
    {
        const string rim = "M17,19 C11,22 3,18 2,12 C1,7 5,3 10,4 Q12,4 13,7 Q14,4 18,5 C25,7 24,16 17,19 Z";
        dc.DrawGeometry(Gradient(Lighten(color, .54), color, Shade(color, .84)),
            new Pen(Solid(Color.FromArgb(120, 181, 85, 123)), .65), Geometry.Parse(rim));
        dc.DrawGeometry(null, new Pen(Solid(Lighten(color, .72)), .8),
            Geometry.Parse("M3.5,11 Q5,6 10,6"));
        if (detailed)
        {
            dc.DrawGeometry(Solid(Color.FromArgb(65, 171, 49, 102)), null,
                Geometry.Parse("M17,19 Q13,17 8,15 Q12,20 17,19 Z"));
            dc.DrawGeometry(null, new Pen(Solid(Color.FromArgb(108, 182, 59, 115)), .53),
                Geometry.Parse("M16,18 Q12,16 8,14 M16,17 Q14,13 13,10 M16,17 Q18,14 19,11"));
        }
    });

    internal static BitmapSource Snowflake(bool detailed) => Draw(32, 32, dc =>
    {
        var core = new Pen(Solid(Color.FromRgb(224, 243, 255)), detailed ? 1.05 : 1.35)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        var branch = Geometry.Parse(detailed
            ? "M16,16 L16,2 M16,6 L12.6,3.8 M16,6 L19.4,3.8 M16,10 L11,6.8 M16,10 L21,6.8 M16,13 L13,11.3 M16,13 L19,11.3"
            : "M16,16 L16,3 M16,9 L11.6,5.4 M16,9 L20.4,5.4");
        for (int i = 0; i < 6; i++)
        {
            dc.PushTransform(new RotateTransform(i * 60, 16, 16));
            dc.DrawGeometry(null, core, branch);
            dc.Pop();
        }
        if (detailed)
            dc.DrawGeometry(Solid(Color.FromArgb(112, 121, 186, 239)), core,
                Geometry.Parse("M16,12 L19.5,14 L19.5,18 L16,20 L12.5,18 L12.5,14 Z"));
    });

    internal static BitmapSource Raindrop(bool detailed) => Draw(8, 36, dc =>
    {
        var body = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        body.GradientStops.Add(new GradientStop(Color.FromArgb(12, 144, 183, 219), 0));
        body.GradientStops.Add(new GradientStop(Color.FromArgb(150, 155, 199, 236), .67));
        body.GradientStops.Add(new GradientStop(Color.FromArgb(235, 213, 237, 255), 1));
        if (detailed)
            dc.DrawGeometry(Solid(Color.FromArgb(39, 130, 186, 248)), null,
                Geometry.Parse("M4,1 C5,10 7.5,26 7.5,31 C7.5,36 .5,36 .5,31 C.5,26 3,10 4,1 Z"));
        dc.DrawGeometry(body, null, Geometry.Parse("M4,1 C4.3,12 6,25 6,31 Q6,35 4,35 Q2,35 2,31 C2,25 3.6,12 4,1 Z"));
        if (detailed)
            dc.DrawGeometry(null, new Pen(Solid(Color.FromArgb(194, 237, 246, 255)), .75),
                Geometry.Parse("M3.3,28 Q3,31 3.7,33"));
    });

    internal static BitmapSource RaindropSplash { get; } = Draw(24, 10, dc =>
    {
        var pen = new Pen(Solid(Color.FromArgb(188, 184, 219, 250)), .9)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        dc.DrawEllipse(null, new Pen(Solid(Color.FromArgb(98, 149, 193, 230)), .7), new Point(12, 8), 11, 1.2);
        dc.DrawGeometry(null, pen, Geometry.Parse("M7,7 Q6,4 3,3 M17,7 Q18,4 21,3 M12,6 L12,2"));
    });

    // Rasterize each shared design once. Extra resolution keeps the veins,
    // snowflake tips and fine outlines smooth during scaling and rotation.
    private static BitmapSource Draw(int width, int height, Action<DrawingContext> paint)
    {
        const int scale = 3;
        var drawing = new DrawingVisual();
        using (var context = drawing.RenderOpen()) paint(context);
        var image = new RenderTargetBitmap(width * scale, height * scale, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        image.Render(drawing);
        image.Freeze();
        return image;
    }

    private static Brush Solid(Color color) => new SolidColorBrush(color);

    private static Brush Gradient(Color highlight, Color center, Color shadow)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        brush.GradientStops.Add(new GradientStop(highlight, 0));
        brush.GradientStops.Add(new GradientStop(center, .5));
        brush.GradientStops.Add(new GradientStop(shadow, 1));
        return brush;
    }

    private static Color Shade(Color c, double factor) =>
        Color.FromRgb((byte)(c.R * factor), (byte)(c.G * factor), (byte)(c.B * factor));

    private static Color Lighten(Color c, double factor) =>
        Color.FromRgb((byte)(c.R + (255 - c.R) * factor), (byte)(c.G + (255 - c.G) * factor), (byte)(c.B + (255 - c.B) * factor));
}
