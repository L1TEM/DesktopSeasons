using System.Windows;
using System.Windows.Media;

namespace DesktopSeasons;

internal enum PetSpecies { Cat, Dog, Rat }

internal sealed class PetMotion
{
    private enum Action { Walk, Run, Rest, Sniff, Groom, Stretch, Shake, Leap, Turn }

    private readonly PetSpecies species;
    private readonly PetModel model;
    private readonly TranslateTransform position = new();
    private readonly double walk, run, strideLength, runStride, turnDuration;
    private Action action = Action.Walk;
    private double elapsed, duration = 2.4, x, speed, stride, time, tailPhase;
    private double nextBlink = Random.Shared.NextDouble() * 2 + 1;
    private double nextTwitch = Random.Shared.NextDouble() * 3 + .8;
    private bool right = true;
    private TimeSpan? lastRender;
    private Window? host;
    private double floorY, frameRemainder, timeSincePose;
    private bool rendering;

    internal bool LowResourceMode { get; set; }
    internal FrameworkElement Visual => model;

    internal PetMotion(PetSpecies species, double width, double height)
    {
        this.species = species;
        model = new PetModel(species, width, height) { RenderTransform = position };
        (walk, run, strideLength, runStride, turnDuration) = species switch
        {
            PetSpecies.Dog => (55, 134, 30, 42, .42),
            PetSpecies.Rat => (70, 154, 23, 33, .34),
            _ => (36, 90, 25, 34, .48)
        };
        model.Update(new PetPose { Facing = 1 });
    }

    internal void Start(Window window, double startX, double floor, bool paused)
    {
        host = window;
        floorY = floor;
        Place(startX, floor);
        SetPaused(paused);
    }

    internal void SetPaused(bool paused)
    {
        bool shouldRender = !paused;
        if (host == null || rendering == shouldRender) return;
        rendering = shouldRender;
        if (paused)
        {
            CompositionTarget.Rendering -= RenderFrame;
            return;
        }
        lastRender = null;
        timeSincePose = 0;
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
        if (host == null || !rendering || e is not RenderingEventArgs frame) return;
        TimeSpan now = frame.RenderingTime;
        TimeSpan previous = lastRender ?? now;
        lastRender = now;
        if (now <= previous) return;

        // Advance on presentation timestamps. A new subscription after a pause
        // starts its own clock instead of consuming the time spent paused.
        double delta = (now - previous).TotalSeconds;
        timeSincePose += delta;
        frameRemainder += delta;
        double interval = 1.0 / (LowResourceMode ? 30 : 60);
        if (frameRemainder < interval - .001) return;
        double dt = Math.Min(timeSincePose, .05);
        frameRemainder = Math.Clamp(frameRemainder - interval, -.0009, interval * .5);
        timeSincePose = 0;
        Advance(dt, host.Width, floorY);
    }

    private void Place(double startX, double floor)
    {
        position.X = x = startX;
        position.Y = floor;
    }
    // Smooth ramps end with zero velocity. Use separate attack and release
    // windows so that a resting animal can actually hold its pose.
    private static double Ramp(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }

    private void Advance(double dt, double availableWidth, double floor)
    {
        elapsed += dt;
        time += dt;
        double p = Math.Min(1, elapsed / duration);
        double envelope = Ramp(p * 4) * Ramp((1 - p) * 4);
        double facing = right ? 1 : -1;
        double turn = 0;
        if (action == Action.Turn)
        {
            facing *= Math.Cos(Math.PI * p);
            turn = Math.Sin(Math.PI * p);
        }

        // Keep enough room for the long rat tail even when it turns around.
        double margin = Math.Min(Math.Max(0, (availableWidth - model.Width) * .5),
            species == PetSpecies.Rat ? 25 : 14);
        double maxX = Math.Max(margin, availableWidth - model.Width - margin);
        double room = right ? maxX - x : x - margin;
        double target = action switch
        {
            Action.Walk => walk,
            Action.Run => run,
            Action.Leap => run * .74 * Ramp((p - .1) * 7) * Ramp((1 - p) * 7),
            Action.Sniff when species == PetSpecies.Rat => walk * .18,
            _ => 0
        };
        double braking = Math.Max(6, target * .23);
        target *= Math.Sqrt(Math.Clamp(room / braking, 0, 1));
        double oldSpeed = speed;
        speed += (target - speed) * (1 - Math.Exp(-dt * 14));
        if (speed < .01) speed = 0;
        double oldX = x;
        x = Math.Clamp(x + facing * (oldSpeed + speed) * dt * .5, margin, maxX);
        double distance = Math.Abs(x - oldX);
        double running = Ramp((speed - walk) / (run - walk));
        double length = strideLength + (runStride - strideLength) * running;
        stride = (stride + distance / length) % 1;
        double gait = Ramp(speed / (walk * .68));

        double jump = 0, tuck = 0, crouch = 0;
        if (action == Action.Leap)
        {
            double flight = Math.Clamp((p - .20) / .60, 0, 1);
            jump = 4 * flight * (1 - flight);
            tuck = Math.Sin(Math.PI * flight);
            crouch = Ramp(p / .12) * Ramp((.2 - p) / .08)
                + Ramp((p - .8) / .08) * Ramp((1 - p) / .12);
        }
        double groom = action == Action.Groom ? envelope * (.84 + .16 * Math.Sin(elapsed * 12)) : 0;
        double shake = action == Action.Shake ? envelope * Math.Sin(elapsed * 22) : 0;
        double tailRate = species switch { PetSpecies.Dog => 6.1, PetSpecies.Cat => 2.2, _ => 3.9 };
        tailPhase = (tailPhase + dt * (tailRate + speed * .038 + Math.Abs(shake) * 3)) % Math.Tau;

        if (time > nextBlink + .16) nextBlink = time + Random.Shared.NextDouble() * 3.1 + 1.7;
        if (time > nextTwitch + .32) nextTwitch = time + Random.Shared.NextDouble() * 4.2 + 1;
        double blink = Ramp((time - nextBlink) / .06) * Ramp((nextBlink + .16 - time) / .10);
        double twitch = Ramp((time - nextTwitch) / .09) * Ramp((nextTwitch + .32 - time) / .23);
        double rest = action == Action.Rest ? envelope : 0;
        var pose = new PetPose(time, facing, stride, length, gait * (1 - tuck), running, x - oldX,
            tailPhase, jump, tuck, crouch, rest,
            action == Action.Stretch ? envelope : 0, action == Action.Sniff ? envelope : 0,
            groom, shake, blink, twitch, turn, right ? 1 : -1);
        model.Update(pose);
        position.X = x;
        position.Y = floor - jump * (species == PetSpecies.Cat ? 28 : 15);

        room = right ? maxX - x : x - margin;
        if (action == Action.Turn)
        {
            if (p >= 1)
            {
                right = !right;
                Begin(Action.Walk);
            }
        }
        else if (room <= .1 && maxX > margin && action != Action.Leap)
        {
            speed = 0;
            Begin(Action.Turn);
        }
        else if (p >= 1)
        {
            var next = NextAction();
            Begin(next == Action.Leap && room < run * .64 ? Action.Walk : next);
        }
    }

    private Action NextAction()
    {
        if (action == Action.Leap) return Action.Walk;
        int choice = Random.Shared.Next(100);
        return (species, action, choice) switch
        {
            (PetSpecies.Cat, Action.Rest, _) => Action.Stretch,
            (PetSpecies.Cat, _, < 33) => Action.Walk,
            (PetSpecies.Cat, _, < 40) => Action.Run,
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
            Action.Leap => .81,
            Action.Turn => turnDuration,
            Action.Shake => .75,
            Action.Sniff => species == PetSpecies.Rat ? .75 : 1.55,
            _ => 1.35
        };
    }
}
