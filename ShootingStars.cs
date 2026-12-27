using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Image = System.Windows.Controls.Image;
using Point = System.Windows.Point;

namespace DesktopSeasons;

// The same three streaks are composited behind the mountains in both winter landscapes.
public sealed class ShootingStars : System.Windows.Controls.Canvas
{
    private static readonly ImageSource[] Streaks =
    [
        MakeStreak(Color.FromRgb(144, 239, 251)),
        MakeStreak(Color.FromRgb(255, 207, 142)),
        MakeStreak(Color.FromRgb(203, 174, 255))
    ];

    public ShootingStars()
    {
        ClipToBounds = true;
        UseLayoutRounding = false;
        SnapsToDevicePixels = false;
        foreach (var source in Streaks)
            Children.Add(new Image { Source = source, Opacity = 0 });
    }

    private static DrawingImage MakeStreak(Color tint)
    {
        var clear = Color.FromArgb(0, tint.R, tint.G, tint.B);
        var glow = new RadialGradientBrush(tint, clear);
        var tail = new LinearGradientBrush(tint, clear, 0);
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            dc.DrawGeometry(tail, null, Geometry.Parse("M0,-1.3 L54,0 0,1.3Z"));
            dc.DrawGeometry(tail, null, Geometry.Parse("M1,-.44 L35,0 1,.44Z"));
            dc.DrawEllipse(glow, null, default, 11, 11);
            dc.DrawEllipse(glow, null, default, 5, 5);
            dc.DrawGeometry(Brushes.White, null, Geometry.Parse("M0,-5 Q.6,-.6 5,0 Q.6,.6 0,5 Q-.6,.6 -5,0 Q-.6,-.6 0,-5Z"));
            dc.DrawEllipse(Brushes.LightCyan, null, new Point(9, 2.8), .8, .8);
            dc.DrawEllipse(Brushes.LemonChiffon, null, new Point(16, -2.6), .65, .65);
            dc.DrawEllipse(Brushes.White, null, new Point(25, 1.8), .5, .5);
        }
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    internal void Play()
    {
        if (!IsVisible) return;
        bool wide = Width > 200;
        Fly(0, .70, .12, .23, .86, 1.00, 0, 1020);
        Fly(1, .44, .03, .01, .59, .76, 325, 850);
        Fly(2, .99, .25, .53, 1.04, .88, 485, 1090);

        void Fly(int index, double x, double y, double endX, double endY, double size, int delay, int duration)
        {
            var star = (Image)Children[index];
            double dx = (endX - x) * Width, dy = (endY - y) * Height;
            double scale = size * (wide ? 1.08 : .88);
            var position = new TranslateTransform();
            var transform = new TransformGroup();
            transform.Children.Add(new TranslateTransform(-11, -11));
            transform.Children.Add(new ScaleTransform(scale, scale));
            transform.Children.Add(new RotateTransform(Math.Atan2(-dy, -dx) * 180 / Math.PI));
            transform.Children.Add(position);
            star.RenderTransform = transform;
            var start = TimeSpan.FromMilliseconds(delay);
            var time = TimeSpan.FromMilliseconds(duration);
            DoubleAnimation Travel(double from, double distance) => new(from, from + distance, time)
            {
                BeginTime = start, AccelerationRatio = .22, FillBehavior = FillBehavior.Stop
            };
            var fade = new DoubleAnimationUsingKeyFrames
            {
                BeginTime = start, Duration = time, FillBehavior = FillBehavior.Stop
            };
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, KeyTime.FromPercent(0)));
            fade.KeyFrames.Add(new SplineDoubleKeyFrame(1, KeyTime.FromPercent(.22), new KeySpline(.2, 0, .4, 1)));
            fade.KeyFrames.Add(new LinearDoubleKeyFrame(.94, KeyTime.FromPercent(.60)));
            fade.KeyFrames.Add(new SplineDoubleKeyFrame(0, KeyTime.FromPercent(1), new KeySpline(.4, 0, .7, 1)));
            position.BeginAnimation(TranslateTransform.XProperty, Travel(x * Width, dx));
            position.BeginAnimation(TranslateTransform.YProperty, Travel(y * Height, dy));
            star.BeginAnimation(OpacityProperty, fade);
        }
    }
}
