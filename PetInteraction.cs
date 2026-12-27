using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Canvas = System.Windows.Controls.Canvas;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using Path = System.Windows.Shapes.Path;
using Point = System.Windows.Point;

namespace DesktopSeasons;

// Transparent pixels of a layered WPF window stay click-through. Only the painted
// pet receives input. Dragging moves the existing narrow overlay up and down.
internal sealed class PetInteraction
{
    private readonly Window host;
    private readonly double homeTop;
    private readonly TranslateTransform heartPosition = new();
    private readonly Path heart;
    private readonly double width;
    private bool enabled = true, paused, pressed, dragging, pendingDrag;
    private Point anchor, previous;
    private double anchorX, anchorTop, targetX, lift, fallSpeed;
    private double interest, affection, stroke, aim, landing;

    internal double Attention { get; private set; }
    internal double Gaze { get; private set; }
    internal double Joy { get; private set; }
    internal double Tuck { get; private set; }
    internal double Landing { get; private set; }
    internal bool Held => pressed || lift > 0;
    internal bool Enabled
    {
        get => enabled;
        set
        {
            if (enabled == value) return;
            enabled = value;
            SyncInput();
        }
    }

    internal PetInteraction(Window window, Canvas canvas, double petWidth)
    {
        host = window;
        width = petWidth;
        homeTop = window.Top;
        heart = new Path
        {
            Data = Heart,
            Fill = System.Windows.Media.Brushes.LightPink,
            Stroke = System.Windows.Media.Brushes.IndianRed,
            StrokeThickness = .9,
            RenderTransform = heartPosition,
            Opacity = 0,
            IsHitTestVisible = false
        };
        canvas.Children.Add(heart);
        host.SourceInitialized += (_, _) =>
        {
            SyncInput();
            if (PresentationSource.FromVisual(host) is System.Windows.Interop.HwndSource source)
                source.AddHook(HeartHitTest);
        };
        host.PreviewMouseLeftButtonDown += Press;
        host.PreviewMouseLeftButtonUp += Release;
        host.PreviewMouseMove += Move;
        host.LostMouseCapture += (_, _) => CancelPress();
        host.MouseLeave += (_, _) => { interest = stroke = 0; };
        host.Closed += (_, _) => CancelPress();
    }

    // The heart is decorative. Let the desktop receive clicks through it.
    private IntPtr HeartHitTest(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int hitTest = 0x84;
        if (message != hitTest || heart.Opacity == 0 || pressed) return IntPtr.Zero;
        int packed = unchecked((int)lParam.ToInt64());
        var point = host.PointFromScreen(new Point((short)packed, (short)(packed >> 16)));
        if (((Canvas)host.Content).InputHitTest(point) != null) return IntPtr.Zero;
        handled = true;
        return new IntPtr(-1); // HTTRANSPARENT
    }

    private static readonly Geometry Heart = CreateHeart();

    private static Geometry CreateHeart()
    {
        var shape = Geometry.Parse("M7,13 C3,10 0,7 0,4 C0,0 5,-1 7,3 C9,-1 14,0 14,4 C14,7 11,10 7,13 Z");
        shape.Freeze();
        return shape;
    }

    internal void SetPaused(bool value)
    {
        if (paused == value) return;
        paused = value;
        SyncInput();
    }

    private void SyncInput()
    {
        bool active = enabled && !paused;
        OverlayWindow.SetPetInput(host, active);
        if (active) return;
        CancelPress();
        pendingDrag = false;
        if (host.Top != homeTop) host.Top = homeTop;
        interest = affection = stroke = aim = lift = fallSpeed = landing = 0;
        Attention = Joy = Gaze = Tuck = Landing = heart.Opacity = 0;
    }

    private void CancelPress()
    {
        pressed = dragging = false;
        if (host.IsMouseCaptured) host.ReleaseMouseCapture();
    }

    private Point Pointer(Point local) => new(local.X, local.Y + host.Top);

    private void Press(object sender, MouseButtonEventArgs e)
    {
        if (!enabled || paused || !host.CaptureMouse()) return;
        pressed = true;
        dragging = false;
        anchor = Pointer(e.GetPosition(host));
        anchorTop = host.Top;
        anchorX = targetX;
        fallSpeed = 0;
        e.Handled = true;
    }

    private void Release(object sender, MouseButtonEventArgs e)
    {
        if (!pressed) return;
        DragTo(Pointer(e.GetPosition(host)));
        if (!dragging) Pet();
        CancelPress();
        e.Handled = true;
    }

    private void Pet()
    {
        affection = 1.15;
        stroke = 0;
    }

    private void Move(object sender, MouseEventArgs e)
    {
        if (!enabled || paused) return;
        var point = Pointer(e.GetPosition(host));
        if (pressed)
        {
            if (e.LeftButton == MouseButtonState.Pressed) DragTo(point);
            else CancelPress();
            return;
        }
        if (interest > 0 && point == previous) return;
        aim = Math.Clamp((point.X - targetX - width / 2) / 30, -1, 1);
        if (interest > 0 && affection < .6)
        {
            stroke += Math.Min(15, (point - previous).Length);
            if (stroke > 32) Pet();
        }
        previous = point;
        interest = 1;
    }

    private void DragTo(Point point)
    {
        Vector delta = point - anchor;
        if (!dragging && delta.LengthSquared < 25) return;
        dragging = pendingDrag = true;
        targetX = anchorX + delta.X;
        double top = Math.Clamp(anchorTop + delta.Y, SystemParameters.VirtualScreenTop - 48, homeTop);
        lift = homeTop - top;
    }

    internal void Track(double x) => targetX = x;

    // Runs on the pet's existing frame clock. No mouse polling when idle.
    internal void Advance(double dt, ref double x, double margin)
    {
        if (!enabled || paused) return;
        if (!pressed && !pendingDrag && lift == 0 && landing == 0 && interest == 0 && affection == 0 &&
            Joy < .001 && Attention < .001 && Tuck == 0)
        {
            targetX = x;
            Joy = Attention = Gaze = Landing = 0;
            return;
        }
        if (pressed)
        {
            if (Mouse.LeftButton != MouseButtonState.Pressed) CancelPress();
            else DragTo(Pointer(Mouse.GetPosition(host)));
        }
        // The entire drag, including button-up, can fit between two frames.
        if (pendingDrag)
        {
            x = Math.Clamp(targetX, margin, Math.Max(margin, host.Width - width - margin));
            pendingDrag = false;
        }
        targetX = x;

        if (lift > 0 && !pressed)
        {
            fallSpeed += 2600 * dt;
            lift = Math.Max(0, lift - fallSpeed * dt);
            if (lift == 0)
            {
                landing = .27;
                fallSpeed = 0;
            }
        }
        if (Math.Abs(host.Top - (homeTop - lift)) > .01)
            host.Top = homeTop - lift;

        double mix = 1 - Math.Exp(-dt * 14);
        interest = Math.Max(0, interest - dt);
        affection = Math.Max(0, affection - dt);
        landing = Math.Max(0, landing - dt);
        Landing = Math.Sin(Math.PI * landing / .27);
        Tuck += (Math.Min(1, lift / 20) - Tuck) * mix;
        if (Tuck < .001) Tuck = 0;
        Attention += (Math.Min(1, interest * 4) - Attention) * mix;
        Gaze += (aim * Attention - Gaze) * mix;
        Joy += (Math.Min(1, affection * 3) - Joy) * mix;
        if (affection > .15)
        {
            double progress = 1.15 - affection;
            heart.Opacity = Math.Min(1, Math.Min(progress, 1 - progress) * 5);
            heartPosition.X = x + width * .5 - 7 + 4 * Math.Sin(progress * 5);
            heartPosition.Y = 48 - progress * 29;
        }
        else if (heart.Opacity != 0) heart.Opacity = 0;
    }
}
