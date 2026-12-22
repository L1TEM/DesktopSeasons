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
        double dt = Math.Clamp(Stopwatch.GetElapsedTime(lastFrame, now).TotalSeconds, 0, .1);
        lastFrame = now;
        elapsed += dt;
        double progress = Math.Min(1, elapsed / duration);
        double envelope = Math.Sin(Math.PI * progress);
        double facing = right ? 1 : -1;

        var (walk, run, pace, bob) = species switch
        {
            PetSpecies.Dog => (55.0, 144.0, .036, 2.1),
            PetSpecies.Rat => (70.0, 175.0, .042, .85),
            _ => (36.0, 104.0, .043, 1.15)
        };
        double targetVelocity = action switch
        {
            Action.Walk => walk * facing,
            Action.Run => run * facing,
            Action.Leap => run * .8 * facing,
            Action.Sniff when species == PetSpecies.Rat => walk * .18 * facing,
            _ => 0
        };
        double blend = 1 - Math.Exp(-dt * 14);
        velocity += (targetVelocity - velocity) * blend;

        double maxX = Math.Max(8, availableWidth - width - 8);
        x += velocity * dt;
        if ((x <= 8 && velocity < 0) || (x >= maxX && velocity > 0))
        {
            right = x <= 8;
            velocity = 0;
            if (action == Action.Run) Begin(Action.Walk);
        }
        x = Math.Clamp(x, 8, maxX);
        facing = right ? 1 : -1;
        stride = (stride + Math.Abs(velocity) * pace * dt * 2 * Math.PI) % (2 * Math.PI);

        double gait = Math.Min(1, Math.Abs(velocity) / walk);
        double tuck = action == Action.Leap ? envelope : 0;
        double lag = species switch { PetSpecies.Cat => .75, PetSpecies.Dog => .38, _ => .55 };
        legs?.Pose(stride, gait * (1 - tuck), facesRight ? 1 : -1, tuck, lag);

        double sx = 1, sy = 1, turn = 0, height = 0;
        switch (action)
        {
            case Action.Walk:
            case Action.Run:
                double running = action == Action.Run ? 1.5 : 1;
                double weight = Math.Cos(2 * stride + lag) * gait;
                sy += weight * .012 * bob * running;
                sx -= weight * .008;
                turn = Math.Sin(stride) * .45 * facing * gait;
                break;
            case Action.Leap:
                height = 4 * progress * (1 - progress) * (species == PetSpecies.Cat ? 27 : 15);
                sx += envelope * .1;
                sy += envelope * .06;
                turn = facing * (progress - .5) * 17 * envelope;
                break;
            case Action.Sniff:
                sy -= (.10 + .023 * Math.Sin(elapsed * (species == PetSpecies.Rat ? 34 : 18))) * envelope;
                turn = 6 * facing * envelope;
                break;
            case Action.Groom:
                turn = (4 + 2.5 * Math.Sin(elapsed * 20)) * facing * envelope;
                sy -= .12 * envelope;
                break;
            case Action.Stretch:
                sx += .18 * envelope;
                sy -= .21 * envelope;
                turn = 3 * facing * envelope;
                break;
            case Action.Shake:
                turn = 7 * Math.Sin(elapsed * 40) * envelope;
                sx += .04 * Math.Cos(elapsed * 40) * envelope;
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
            Begin(NextAction());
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
