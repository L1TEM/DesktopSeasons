using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;

namespace DesktopSeasons;

internal enum PetSpecies { Cat, Dog, Rat }

internal sealed class PetMotion
{
    private enum Action { Walk, Run, Rest, Sniff, Groom, Stretch, Shake, Leap }

    private readonly PetSpecies species;
    private readonly bool facesRight;
    private readonly double width;
    private readonly ScaleTransform scale;
    private readonly RotateTransform tilt;
    private readonly TranslateTransform position = new();
    private Action action = Action.Walk;
    private double elapsed, duration = 2.4, x, velocity, stride;
    private double scaleX = 1, scaleY = 1, angle, lift;
    private bool right = true;
    private long lastFrame;

    private Transform Transform { get; }
    private PetLegs? legs;

    internal FrameworkElement Attach(System.Windows.Controls.Image sprite)
    {
        FrameworkElement visual = sprite;
        var expected = species switch
        {
            PetSpecies.Cat => (160, 130),
            PetSpecies.Dog => (475, 445),
            _ => (176, 58)
        };
        if (sprite.Source is System.Windows.Media.Imaging.BitmapSource bitmap &&
            (bitmap.PixelWidth, bitmap.PixelHeight) == expected)
        {
            sprite.RenderTransform = System.Windows.Media.Transform.Identity;
            legs = new PetLegs(sprite, bitmap, species);
            visual = legs.Visual;
        }
        visual.RenderTransform = Transform;
        return visual;
    }

    internal PetMotion(PetSpecies species, double width, double height, bool facesRight)
    {
        this.species = species;
        this.width = width;
        this.facesRight = facesRight;
        scale = new ScaleTransform(1, 1, width / 2, height);
        tilt = new RotateTransform(0, width / 2, height);
        Transform = new TransformGroup
        {
            Children = new TransformCollection { scale, tilt, position }
        };
    }

    private Window? host;
    private double floorY, frameRemainder, tailPhase;
    private long renderTimestamp;
    private bool rendering;
    internal bool LowResourceMode { get; set; }
    internal double GroundOffset => legs == null ? 0 : scale.CenterY - legs.Ground;

    internal void Start(Window window, double startX, double floor, bool paused)
    {
        host = window;
        floorY = floor;
        Place(startX, floor);
        SetPaused(paused);
    }

    internal void SetPaused(bool paused)
    {
        if (host == null || rendering == !paused) return;
        rendering = !paused;
        if (paused)
        {
            CompositionTarget.Rendering -= RenderFrame;
            return;
        }
        ResetClock();
        renderTimestamp = lastFrame;
        frameRemainder = 0;
        CompositionTarget.Rendering += RenderFrame;
    }

    internal void Stop()
    {
        SetPaused(true);
        host = null;
    }

    private void RenderFrame(object? sender, EventArgs e)
    {
        if (host == null || !rendering) return;
        long now = Stopwatch.GetTimestamp();
        frameRemainder += Stopwatch.GetElapsedTime(renderTimestamp, now).TotalSeconds;
        renderTimestamp = now;
        double interval = 1.0 / (LowResourceMode ? 30 : 60);
        if (frameRemainder < interval * .9) return;
        frameRemainder = Math.Clamp(frameRemainder - interval, -.1 * interval, .5 * interval);
        Tick(host.Width, floorY);
    }


    internal void Place(double startX, double floor)
    {
        x = startX;
        position.X = x;
        position.Y = floor;
        scale.ScaleX = facesRight ? 1 : -1;
        ResetClock();
    }

    internal void ResetClock() => lastFrame = Stopwatch.GetTimestamp();

    internal void Tick(double availableWidth, double floor)
    {
        long now = Stopwatch.GetTimestamp();
        double dt = Math.Clamp(Stopwatch.GetElapsedTime(lastFrame, now).TotalSeconds, 0, .05);
        lastFrame = now;
        elapsed += dt;
        double progress = Math.Min(1, elapsed / duration);
        double envelope = Math.Sin(Math.PI * progress);
        double facing = right ? 1 : -1;

        var (walk, run, baseStride, bob) = species switch
        {
            PetSpecies.Dog => (55.0, 144.0, 20.0, 1.25),
            PetSpecies.Rat => (70.0, 175.0, 15.0, .7),
            _ => (36.0, 104.0, 19.0, 1.05)
        };
        double targetVelocity = action switch
        {
            Action.Walk => walk * facing,
            Action.Run => run * facing,
            Action.Leap => run * .8 * facing,
            Action.Sniff when species == PetSpecies.Rat => walk * .18 * facing,
            _ => 0
        };
        double maxX = Math.Max(8, availableWidth - width - 8);
        double remaining = right ? maxX - x : x - 8;
        double brakingDistance = Math.Max(6, Math.Abs(targetVelocity) * .22);
        if (remaining < brakingDistance)
            targetVelocity *= Math.Sqrt(Math.Clamp(remaining / brakingDistance, 0, 1));

        double blend = 1 - Math.Exp(-dt * 14);
        double previousVelocity = velocity;
        velocity += (targetVelocity - velocity) * blend;
        if (Math.Abs(velocity) < .02) velocity = 0;

        double oldX = x;
        x = Math.Clamp(x + (previousVelocity + velocity) * .5 * dt, 8, maxX);
        if (maxX > 8 && (right ? x >= maxX - .05 : x <= 8.05) && action != Action.Leap)
        {
            right = !right;
            velocity = 0;
            Begin(Action.Walk);
        }
        facing = right ? 1 : -1;
        double speed = Math.Abs(velocity);
        double runningBlend = Math.Clamp((speed - walk) / (run - walk), 0, 1);
        double strideLength = baseStride * (1 + runningBlend * .32);
        stride = (stride + Math.Abs(x - oldX) / strideLength) % 1;
        double gait = Math.Min(1, speed / (walk * .55));
        double tuck = action == Action.Leap ? envelope : 0;
        double lag = species switch { PetSpecies.Cat => .16, PetSpecies.Dog => .085, _ => .12 };
        lag *= 1 - runningBlend * .8;
        double groom = action == Action.Groom ? envelope * (.72 + .28 * Math.Sin(elapsed * 12)) : 0;
        double tailRate = species switch { PetSpecies.Dog => 5.2, PetSpecies.Cat => 2.2, _ => 3.4 };
        tailPhase = (tailPhase + dt * (tailRate + speed * .038)) % Math.Tau;
        legs?.Pose(stride, gait * (1 - tuck), strideLength, tuck, lag, tailPhase, groom);

        double radians = Math.Tau * stride;

        double sx = 1, sy = 1, turn = 0, height = 0;
        switch (action)
        {
            case Action.Walk:
            case Action.Run:
                double running = 1 + .35 * runningBlend;
                double weight = Math.Cos(2 * radians + Math.Tau * lag) * gait;
                sy += weight * .012 * bob * running;
                sx -= weight * .008;
                turn = Math.Sin(radians) * .28 * facing * gait;
                break;
            case Action.Leap:
                height = 4 * progress * (1 - progress) * (species == PetSpecies.Cat ? 27 : 15);
                sx += envelope * .1;
                sy += envelope * .06;
                turn = facing * (progress - .5) * 17 * envelope;
                break;
            case Action.Sniff:
                sy -= (.10 + .023 * Math.Sin(elapsed * (species == PetSpecies.Rat ? 34 : 18))) * envelope;
                turn = 2.3 * facing * envelope;
                break;
            case Action.Groom:
                turn = (2 + 1.6 * Math.Sin(elapsed * 12)) * facing * envelope;
                sy -= .12 * envelope;
                break;
            case Action.Stretch:
                sx += .09 * envelope;
                sy -= .14 * envelope;
                turn = 3 * facing * envelope;
                break;
            case Action.Shake:
                turn = 4 * Math.Sin(elapsed * 24) * envelope;
                sx += .04 * Math.Cos(elapsed * 24) * envelope;
                break;
            case Action.Rest:
                sy -= (.13 - .018 * Math.Sin(elapsed * 4)) * envelope;
                sx += .045 * envelope;
                break;
        }

        scaleX += (sx - scaleX) * blend;
        scaleY += (sy - scaleY) * blend;
        angle += (turn - angle) * blend;
        lift += (height - lift) * blend;
        scale.ScaleX = right == facesRight ? scaleX : -scaleX;
        scale.ScaleY = scaleY;
        tilt.Angle = angle;
        position.X = x;
        position.Y = floor - lift;

        if (progress >= 1)
        {
            var next = NextAction();
            double room = right ? maxX - x : x - 8;
            Begin(next == Action.Leap && room < run * .6 ? Action.Walk : next);
        }
    }

    private Action NextAction()
    {
        if (action == Action.Leap) return Action.Walk;
        int choice = Random.Shared.Next(100);
        return (species, action, choice) switch
        {
            (PetSpecies.Cat, Action.Rest, _) => Action.Stretch,
            (PetSpecies.Cat, _, < 40) => Action.Walk,
            (PetSpecies.Cat, _, < 69) => Action.Groom,
            (PetSpecies.Cat, _, < 90) => Action.Rest,
            (PetSpecies.Cat, _, _) => Action.Leap,
            (PetSpecies.Dog, _, < 32) => Action.Walk,
            (PetSpecies.Dog, _, < 57) => Action.Run,
            (PetSpecies.Dog, _, < 83) => Action.Sniff,
            (PetSpecies.Dog, _, < 94) => Action.Shake,
            (PetSpecies.Dog, _, _) => Action.Rest,
            (PetSpecies.Rat, Action.Run, _) => Action.Sniff,
            (PetSpecies.Rat, _, < 18) => Action.Walk,
            (PetSpecies.Rat, _, < 59) => Action.Run,
            (PetSpecies.Rat, _, < 88) => Action.Sniff,
            (PetSpecies.Rat, _, < 97) => Action.Groom,
            _ => Action.Leap
        };
    }

    private void Begin(Action next)
    {
        action = next;
        elapsed = 0;
        duration = next switch
        {
            Action.Walk => 1.7 + Random.Shared.NextDouble() * 2.4,
            Action.Run => species == PetSpecies.Rat ? .55 + Random.Shared.NextDouble() : 1.6,
            Action.Rest => 2.1 + Random.Shared.NextDouble() * 1.7,
            Action.Stretch => 1.15,
            Action.Leap => .65,
            Action.Shake => .75,
            Action.Sniff => species == PetSpecies.Rat ? .75 : 1.55,
            _ => 1.35
        };
    }
}
