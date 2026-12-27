using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Brushes = System.Windows.Media.Brushes;
using Image = System.Windows.Controls.Image;
using Point = System.Windows.Point;

namespace DesktopSeasons;

public partial class HolidayGreeting : System.Windows.Controls.UserControl
{
    private static readonly DrawingImage FineFlakes = MakeSnow(148, .8);
    private static readonly DrawingImage NearFlakes = MakeSnow(54, 1.4);

    public HolidayGreeting()
    {
        InitializeComponent();
        FineSnow.Source = FineFlakes;
        NearSnow.Source = NearFlakes;
        Loaded += ShowCard;
    }

    // Two frozen layers move at different speeds without a timer or per-frame particle allocations.
    private static DrawingImage MakeSnow(int count, double radius)
    {
        var random = new Random(count);
        var group = new DrawingGroup();
        using (var dc = group.Open())
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 472, 244));
            for (int i = 0; i < count; i++)
            {
                double size = (.5 + .5 * random.NextDouble()) * radius;
                var point = new Point(2 + random.NextDouble() * 468, 2 + random.NextDouble() * 240);
                dc.DrawEllipse(i % 3 == 0 ? Brushes.LightCyan : Brushes.White, null, point, size, size);
            }
        }
        var image = new DrawingImage(group);
        image.Freeze();
        return image;
    }

    private void ShowCard(object sender, RoutedEventArgs e)
    {
        Loaded -= ShowCard;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        CardOffset.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(8, 0, TimeSpan.FromMilliseconds(380)) { EasingFunction = ease });
        MessageCard.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(300)) { EasingFunction = ease });
        AnimateSky();
    }

    private void Sky_Click(object sender, System.Windows.Input.MouseButtonEventArgs e) => AnimateSky();

    private void AnimateSky()
    {
        CardStars.Play();
        // Replaying the stars should not reset snow already in mid-air.
        if (FineSnow.Opacity > 0) return;
        Drift(FineSnow, FineDrift, 74, 12, .54);
        Drift(NearSnow, NearDrift, 150, -13, .86);
        AuroraDrift.BeginAnimation(TranslateTransform.XProperty, Sway(30, 4));
        ChimneyDrift.BeginAnimation(TranslateTransform.XProperty, Sway(-3, 2));
        HearthLight.BeginAnimation(OpacityProperty, Sway(.58, 1));
    }

    private static DoubleAnimation Sway(double target, int seconds) => new(target, TimeSpan.FromSeconds(seconds))
    {
        AutoReverse = true, RepeatBehavior = new RepeatBehavior(4 / seconds),
        EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }, FillBehavior = FillBehavior.Stop
    };

    private static void Drift(Image layer, TranslateTransform offset, double fall, double wind, double opacity)
    {
        var time = TimeSpan.FromSeconds(8);
        offset.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, fall, time) { FillBehavior = FillBehavior.Stop });
        offset.BeginAnimation(TranslateTransform.XProperty, Sway(wind, 2));
        var fade = new DoubleAnimationUsingKeyFrames { Duration = time, FillBehavior = FillBehavior.Stop };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.Zero));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(opacity, TimeSpan.FromMilliseconds(600)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(opacity, TimeSpan.FromSeconds(6)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, time));
        layer.BeginAnimation(OpacityProperty, fade);
    }

    internal void PlayFarewell(HolidaySnow layer, Action dismiss)
    {
        if (!ContinueButton.IsHitTestVisible) return;
        if (!IsVisible)
        {
            dismiss();
            return;
        }

        ContinueButton.IsHitTestVisible = false;
        CardOffset.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(7, TimeSpan.FromMilliseconds(350))
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseIn }
        });
        MessageCard.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(350))
        {
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        });
        var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(440))
        {
            BeginTime = TimeSpan.FromMilliseconds(330),
            EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
        };
        fade.Completed += (_, _) => dismiss();
        CardLayer.BeginAnimation(OpacityProperty, fade);
        layer.Play(HolidayEffect.Party, ContinueButton);
    }
}
