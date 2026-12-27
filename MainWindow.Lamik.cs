using System.Windows;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Point = System.Windows.Point;

namespace DesktopSeasons;

public partial class MainWindow
{
    private const string Introduction = "Привет, меня зовут Ламик, я помогаю расти этому проекту!";
    private const string UpdateHint = "Следующее обновление БУДЕТ ГРАНДИОЗНЫМ !!!";
    private readonly DispatcherTimer gazeTimer = new(DispatcherPriority.Background)
    {
        Interval = TimeSpan.FromMilliseconds(20)
    };
    private static readonly TimeSpan ThoughtFade = TimeSpan.FromMilliseconds(500);
    private readonly DispatcherTimer thoughtTimer = new() { Interval = TimeSpan.FromSeconds(10) - ThoughtFade };
    private bool showUpdate;

    private void InitializeLamik()
    {
        gazeTimer.Tick += (_, _) => FollowPointer();
        thoughtTimer.Tick += (_, _) => FadeThought();
        LocationChanged += (_, _) => HideThought();
        SizeChanged += (_, _) => HideThought();
        Deactivated += (_, _) => HideThought();
        Closed += (_, _) => { gazeTimer.Stop(); HideThought(); };
    }

    private void UpdateLamik()
    {
        if (allowExit || !IsVisible || WindowState == WindowState.Minimized)
        {
            gazeTimer.Stop();
            HideThought();
            return;
        }
        gazeTimer.Start();
    }

    private void FollowPointer()
    {
        if (!Lamik.IsVisible || PresentationSource.FromVisual(Lamik) == null) return;
        var cursor = System.Windows.Forms.Cursor.Position;
        var point = Lamik.PointFromScreen(new Point(cursor.X, cursor.Y));
        double x = point.X - Lamik.ActualWidth / 2;
        double y = point.Y - Lamik.ActualHeight / 2;
        double distance = Math.Sqrt(x * x + y * y + 1600);
        double dx = 13 * x / distance - LamikGaze.X;
        double dy = 12 * y / distance - LamikGaze.Y;
        bool moving = Math.Abs(dx) + Math.Abs(dy) > .12;
        if (moving)
        {
            LamikGaze.X += dx * .42;
            LamikGaze.Y += dy * .42;
        }
        gazeTimer.Interval = TimeSpan.FromMilliseconds(moving ? 20 : 80);
    }

    private void Lamik_Click(object sender, RoutedEventArgs e)
    {
        ThoughtText.Text = showUpdate ? UpdateHint : Introduction;
        showUpdate = !showUpdate;
        bool opening = !LamikThought.IsOpen;
        thoughtTimer.Stop();
        LamikThought.IsOpen = true;
        AnimateThought(opening ? 0 : ThoughtPanel.Opacity, opening ? .91 : ThoughtScale.ScaleX, false);
        thoughtTimer.Start();
    }

    private void FadeThought()
    {
        thoughtTimer.Stop();
        AnimateThought(1, 1, true);
    }

    private void AnimateThought(double opacity, double scale, bool closing)
    {
        // Anchor both transitions at the dots, including when Windows flips the popup.
        DoubleAnimation Transition(double from, double to) => new(from, to,
            closing ? ThoughtFade : TimeSpan.FromMilliseconds(240))
        {
            EasingFunction = new SineEase { EasingMode = closing ? EasingMode.EaseInOut : EasingMode.EaseOut }
        };

        var fade = Transition(opacity, closing ? 0 : 1);
        if (closing)
        {
            fade.Completed += (_, _) =>
            {
                if (!thoughtTimer.IsEnabled) HideThought();
            };
        }
        var resize = Transition(scale, closing ? .86 : 1);
        ThoughtScale.BeginAnimation(ScaleTransform.ScaleXProperty, resize);
        ThoughtScale.BeginAnimation(ScaleTransform.ScaleYProperty, resize);
        ThoughtPanel.BeginAnimation(OpacityProperty, fade);
    }

    private void LamikThought_Opened(object? sender, EventArgs e)
    {
        // Windows places the popup below the mascot when there is no space above it.
        bool below = ThoughtPanel.PointToScreen(default).Y > Lamik.PointToScreen(default).Y;
        ThoughtPanel.RenderTransformOrigin = new Point(.5, below ? 0 : 1);
        int index = below ? 0 : 1;
        if (ThoughtPanel.Children.IndexOf(ThoughtDots) == index) return;
        ThoughtPanel.Children.Remove(ThoughtDots);
        ThoughtPanel.Children.Insert(index, ThoughtDots);
        ThoughtDots.LayoutTransform = new System.Windows.Media.ScaleTransform(1, below ? -1 : 1);
    }

    private void HideThought()
    {
        thoughtTimer.Stop();
        if (!LamikThought.IsOpen) return;
        LamikThought.IsOpen = false;
        ThoughtPanel.BeginAnimation(OpacityProperty, null);
        ThoughtScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        ThoughtScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
    }
}
