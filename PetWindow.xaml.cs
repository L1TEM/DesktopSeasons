using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using WpfColor = System.Windows.Media.Color;
using WpfRectangle = System.Windows.Shapes.Rectangle;

namespace DesktopSeasons;

public enum PetKind { Dog, Rat, Pigeon }

public partial class PetWindow : Window
{

    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(35) };
    private readonly Random random = new();
    private const int BirdWidth = 90, BirdHeight = 80;
    private readonly PetMotion? motion;
    private readonly TranslateTransform move = new();
    private readonly RotateTransform rotate = new();
    private readonly ScaleTransform flip = new(1, 1);
    private readonly TransformGroup transforms = new();
    private double x = 80, floorY, jumpHeight, jumpSpeed;
    private double ticks;
    private long lastTick;
    private int duration = 100;
    private readonly PetInteraction interaction;
    private bool right = true, paused, lowResourceMode;
    private enum AnimationState { Walk, Pause, Hop, Shake, Sit, Groom, Lie }
    private AnimationState state = AnimationState.Walk;
    private const int Pixel = 5;

    public bool InteractionEnabled { get => interaction.Enabled; set => interaction.Enabled = value; }


    public bool LowResourceMode
    {
        get => lowResourceMode;
        set
        {
            lowResourceMode = value;
            if (motion != null) motion.LowResourceMode = value;
            else timer.Interval = TimeSpan.FromMilliseconds(value ? 60 : 35);
        }
    }
    public void SetPaused(bool value)
    {
        paused = value;
        interaction.SetPaused(value);
        if (motion != null) motion.SetPaused(value);
        else if (paused) timer.Stop();
        else if (IsLoaded && !timer.IsEnabled) StartBirdClock();
    }

    public PetWindow(PetKind petKind)
    {

        InitializeComponent();
        OverlayWindow.Configure(this, pet: true);
        if (petKind == PetKind.Pigeon)
        {
            rotate.CenterX = flip.CenterX = BirdWidth / 2.0;
            rotate.CenterY = flip.CenterY = BirdHeight / 2.0;
            transforms.Children.Add(rotate);
            transforms.Children.Add(flip);
            transforms.Children.Add(move);
            PetCanvas.Children.Add(DrawPigeon());
        }
        else
        {
            motion = petKind == PetKind.Dog
                ? new PetMotion(PetSpecies.Dog, 79, 74)
                : new PetMotion(PetSpecies.Rat, 150, 62);
            PetCanvas.Children.Add(motion.Visual);
        }
        interaction = new PetInteraction(this, PetCanvas, motion?.Visual.Width ?? BirdWidth);
        if (motion != null) motion.Interaction = interaction;
        Loaded += (_, _) =>
        {
            floorY = SystemParameters.WorkArea.Bottom - Top - (motion?.Visual.Height ?? BirdHeight - 4);
            x = Math.Max(10, Width * 0.18);
            if (motion != null)
            {
                motion.Start(this, Width * (petKind == PetKind.Dog ? .35 : .48), floorY, paused);
                return;
            }
            Render();
            timer.Tick += Tick;
            if (!paused) StartBirdClock();
        };
        Closed += (_, _) => { motion?.Stop(); timer.Stop(); };
    }

    // Голубь оставлен в пиксельном стиле; крылья меняют положение в каждом кадре.
    private Canvas DrawPigeon()
    {
        var bird = new Canvas { Width = BirdWidth, Height = BirdHeight, RenderTransform = transforms };
        WpfColor dark = WpfColor.FromRgb(58, 65, 73), gray = WpfColor.FromRgb(135, 146, 153), pale = WpfColor.FromRgb(190, 194, 198);
        void P(int gx, int gy, int w, int h, WpfColor c)
        {
            var r = new WpfRectangle { Width = w * Pixel, Height = h * Pixel, Fill = new SolidColorBrush(c), SnapsToDevicePixels = true };
            Canvas.SetLeft(r, gx * Pixel); Canvas.SetTop(r, gy * Pixel); bird.Children.Add(r);
        }
        P(5,7,8,6,dark); P(6,8,6,4,gray); P(4,9,3,3,gray); P(8,10,4,2,pale);
        P(10,4,4,5,dark); P(11,5,2,3,gray); P(4,6,3,3,dark); P(5,7,2,2,gray);
        P(13,7,3,1,WpfColor.FromRgb(219,148,80)); P(8,6,1,1,dark);
        P(6,13,1,3,dark); P(10,13,1,3,dark); P(5,15,3,1,WpfColor.FromRgb(219,148,80)); P(9,15,3,1,WpfColor.FromRgb(219,148,80));
        return bird;
    }

    private void StartBirdClock()
    {
        lastTick = System.Diagnostics.Stopwatch.GetTimestamp();
        timer.Start();
    }

    private void Tick(object? sender, EventArgs e)
    {
        if (paused) return;
        long now = System.Diagnostics.Stopwatch.GetTimestamp();
        double dt = Math.Min(.08, System.Diagnostics.Stopwatch.GetElapsedTime(lastTick, now).TotalSeconds);
        lastTick = now;
        interaction.Advance(dt, ref x, 8);
        if (interaction.Held)
        {
            Render();
            return;
        }
        // Animation durations are expressed in the original 35 ms steps.
        double step = dt / .035;
        ticks = Math.Min(duration, ticks + step);
        switch (state)
        {
            case AnimationState.Walk:
                x += step * (right ? 1.65 : -1.65) * (1 - .9 * interaction.Attention) * (1 - interaction.Joy);
                if (x >= Width - BirdWidth - 8) { x = Width - BirdWidth - 8; right = false; }
                if (x <= 8) { x = 8; right = true; }
                break;
            case AnimationState.Hop:
                x += jumpSpeed * step; jumpHeight = Math.Sin(Math.PI * ticks / duration) * 38;
                if (x < 8) { x = 8; jumpSpeed = Math.Abs(jumpSpeed); right = true; }
                if (x > Width - BirdWidth - 8) { x = Width - BirdWidth - 8; jumpSpeed = -Math.Abs(jumpSpeed); right = false; }
                if (ticks >= duration) { jumpHeight = 0; NextState(); }
                break;

        }
        if (state != AnimationState.Hop && ticks >= duration) NextState();
        Render();
    }

    private void NextState()
    {
        ticks = 0;
        int n = random.Next(100);
        if (n < 38) { state = AnimationState.Walk; duration = random.Next(65, 160); }
        else if (n < 52) { state = AnimationState.Pause; duration = random.Next(45, 115); }
        else if (n < 64) { state = AnimationState.Hop; duration = random.Next(32, 48); jumpSpeed = right ? random.Next(4, 7) : -random.Next(4, 7); }
        else if (n < 73) { state = AnimationState.Shake; duration = random.Next(18, 30); }
        else if (n < 82) { state = AnimationState.Sit; duration = random.Next(35, 65); }
        else if (n < 96) { state = AnimationState.Groom; duration = random.Next(45, 90); }
        else { state = AnimationState.Lie; duration = random.Next(55, 110); }
    }

    private void Render()
    {
        interaction.Track(x);
        double angle = (state == AnimationState.Shake ? Math.Sin(ticks * 2.2) * 5 : 0)
            + (right ? 1 : -1) * interaction.Gaze * 8 + Math.Sin(ticks * .62) * interaction.Joy * 6;
        double direction = right ? 1 : -1;
        double y = floorY - jumpHeight + interaction.Landing * 4 - interaction.Joy * 4 + (state switch
        {
            AnimationState.Walk => Math.Sin(ticks / 3.2) * 2.5,
            AnimationState.Groom => Math.Sin(ticks / 2.7) * 1.5,
            _ => 0
        });
        if (rotate.Angle != angle) rotate.Angle = angle;
        if (move.X != x) move.X = x;
        if (flip.ScaleX != direction) flip.ScaleX = direction;
        if (move.Y != y) move.Y = y;
    }
}
