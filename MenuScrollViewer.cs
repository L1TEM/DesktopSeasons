using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DesktopSeasons;

public sealed class MenuScrollViewer : ScrollViewer
{
    private double target;
    private double offset;
    private long lastFrame;
    private bool scrolling;

    public MenuScrollViewer()
    {
        Unloaded += (_, _) => StopScrolling();
        IsVisibleChanged += (_, _) => { if (!IsVisible) StopScrolling(); };
        PreviewMouseDown += (_, _) => StopScrolling();
        PreviewKeyDown += (_, _) => StopScrolling();
    }

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        int lines = SystemParameters.WheelScrollLines;
        if (lines == 0 || ScrollableHeight <= 0 || e.Handled)
        {
            StopScrolling();
            base.OnMouseWheel(e);
            return;
        }

        double distance = lines < 0 ? ViewportHeight : lines * 16.0;
        double delta = -e.Delta / 120.0 * distance;
        if (!scrolling) offset = target = VerticalOffset;
        // Discard pending travel when the wheel changes direction.
        if ((target - offset) * delta < 0) target = offset;
        target = Math.Clamp(target + delta, 0, ScrollableHeight);
        e.Handled = true;
        if (scrolling || target == offset) return;

        scrolling = true;
        lastFrame = Stopwatch.GetTimestamp();
        CompositionTarget.Rendering += Advance;
    }

    private void Advance(object? sender, EventArgs args)
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = Stopwatch.GetElapsedTime(lastFrame, now).TotalSeconds;
        lastFrame = now;
        target = Math.Min(target, ScrollableHeight);
        offset += (target - offset) * (1 - Math.Exp(-25 * elapsed));
        if (Math.Abs(target - offset) < .5)
        {
            offset = target;
            StopScrolling();
        }
        ScrollToVerticalOffset(offset);
    }

    private void StopScrolling()
    {
        if (!scrolling) return;
        CompositionTarget.Rendering -= Advance;
        scrolling = false;
    }
}
