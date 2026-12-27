using System;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using DesktopSeasons;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        if (args.Length != 0 && args[0] == "--bench")
        {
            WeatherBenchmark.Run(args);
            app.Shutdown();
            return;
        }
        if (Array.IndexOf(args, "--gpu-check") >= 0) WeatherBenchmark.CheckGpu();
        AppContext.SetSwitch("Wseasons.ForceWpf", true);
        CheckSettings();
        var folder = System.IO.Directory.CreateTempSubdirectory("WseasonsTest-");
        try
        {
            if (!SettingsManager.MarkGreetingShown(folder.FullName, "1.5.0-beta") ||
                SettingsManager.MarkGreetingShown(folder.FullName, "1.5.0-beta") ||
                !SettingsManager.MarkGreetingShown(folder.FullName, "1.5.1-beta") ||
                SettingsManager.MarkGreetingShown(folder.FullName, "1.5.1-beta"))
                throw new InvalidOperationException("Greeting frequency");
            Console.WriteLine("Greeting once per version OK");
        }
        finally { folder.Delete(true); }
        CheckGameBindings();
        GameChecks.Run();
        foreach (var profile in Enum.GetValues<BindingProfile>())
        foreach (var (name, game) in new[] { ("cs2", BindingProfile.CounterStrike2),
            ("SCPSL", BindingProfile.ScpSl), ("RobloxPlayerBeta", BindingProfile.Roblox),
            ("explorer", BindingProfile.Windows) })
        {
            if (BindingScope.Matches(profile, name) != (profile == BindingProfile.Windows || profile == game))
                throw new InvalidOperationException($"Unexpected profile match: {profile}, {name}");
        }
        Console.WriteLine("Binding profiles OK");
        CheckFrameTiming();
        CheckPetInput(new PixelCatWindow());
        CheckPetInput(new PetWindow(PetKind.Dog));
        CheckPetInput(new PetWindow(PetKind.Rat));
        CheckPetInput(new PetWindow(PetKind.Pigeon));
        Check(new SnowWindow(), 300, 100);
        Check(new RainWindow(), 300, 100);
        Check(new LeavesWindow(), 260, 90);
        Check(new SakuraWindow(), 300, 100);
        Check(new CometWindow(), 22, 8);
        app.Shutdown();
    }

    private static void CheckGameBindings()
    {
        static void Expect(GameAction action, GameBinding config, int startDelay, params int[] keys)
        {
            if (!config.Ready(action) || GamePlan.InitialDelay(action, config) != startDelay)
                throw new InvalidOperationException($"Invalid setup for {action}");
            var steps = GamePlan.Build(action, config);
            if (steps.Length != keys.Length) throw new InvalidOperationException($"Step count for {action}");
            for (int i = 0; i < keys.Length; i++)
                if (steps[i].Key != keys[i]) throw new InvalidOperationException($"Wrong key for {action}");
        }
        var card = GameBinding.Create(GameAction.Door);
        card.Trigger = 5;
        Expect(GameAction.Door, card, 350, 'E');
        card.Primary = 5;
        card.Weapon = '1';
        Expect(GameAction.Door, card, 350, 'E', '1');
        card.Primary = 'X';
        Expect(GameAction.Door, card, 0, 'X', 'E', '1');
        card.Trigger = 'E';
        if (card.Ready(GameAction.Door)) throw new InvalidOperationException("Action re-triggers itself");
        foreach (var action in new[] { GameAction.Escape, GameAction.Heal, GameAction.Adrenaline })
            Expect(action, new GameBinding { Trigger = 'H' }, 350, 1);
        var frag = new GameBinding { Trigger = 'G', Weapon = '2', RightClick = true };
        Expect(GameAction.Grenade, frag, 350, 2, '2');
        frag.RightClick = false;
        Expect(GameAction.Grenade, frag, 350, 1, '2');
        Expect(GameAction.ReloadCancel, new GameBinding { Trigger = 'K', Primary = '3', Weapon = '1' }, 0, '3', '1');
        Expect(GameAction.Strafe, new GameBinding { Trigger = 'B', Primary = 'A', Secondary = 'D' }, 0, 'A', 'D');
        Expect(GameAction.Jump, new GameBinding { Trigger = 'J', Primary = 32 }, 0, 32);
        Expect(GameAction.Recoil, new GameBinding { Trigger = 1 }, 0);
        var config = new AppSettings();
        config.GameBindings[GameAction.Grenade] = frag;
        var copy = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(config));
        Expect(GameAction.Grenade, copy.GameBindings[GameAction.Grenade], 350, 1, '2');
        Console.WriteLine("SCP plans, native keys and saved macros OK");
    }

    private static void CheckFrameTiming()
    {
        foreach (int hz in new[] { 30, 32, 50, 60, 64, 75, 90, 120, 128, 144, 165, 240 })
        foreach (int fps in new[] { 30, 60, 120 })
        {
            AnimationClock clock = default;
            int frames = 0;
            double seconds = 0;
            for (int i = 0; i <= 10 * hz; i++)
            {
                var time = TimeSpan.FromSeconds((double)i / hz);
                double dt = clock.Step(time, fps);
                if (dt > 0) frames++;
                seconds += dt;
                if (clock.Step(time, fps) != 0)
                    throw new InvalidOperationException("Duplicate presentation timestamp");
            }
            if (frames != 10 * Math.Min(hz, fps) || Math.Abs(seconds - 10) > .0001)
                throw new InvalidOperationException($"Clock at {hz} Hz, target {fps}: {frames} frames in {seconds} s");
            if (clock.Step(TimeSpan.FromSeconds(30), fps) > .05)
                throw new InvalidOperationException("Animation jumps after a stall");
            clock = default;
            if (clock.Step(TimeSpan.FromSeconds(60), fps) != 0)
                throw new InvalidOperationException("Clock advanced on resume");
        }
        // A 60 Hz presentation clock can alternate between 15 and 18 ms.
        AnimationClock jitter = default;
        jitter.Step(TimeSpan.Zero, 60);
        for (int i = 1; i <= 600; i++)
        {
            var timestamp = TimeSpan.FromSeconds(i / 60d - (i % 2) * .0015);
            if (jitter.Step(timestamp, 60) <= 0)
                throw new InvalidOperationException("Skipped a frame due to presentation jitter");
        }
        // A busy 75 Hz display alternates between one and two refresh periods.
        AnimationClock busy = default;
        busy.Step(TimeSpan.Zero, 60);
        for (int i = 1; i <= 90; i++)
        {
            var timestamp = TimeSpan.FromSeconds((i + (i + 1) / 2) / 75d);
            if (busy.Step(timestamp, 60) <= 0)
                throw new InvalidOperationException("Skipped a short frame following a delayed frame");
        }
        Console.WriteLine("Frame timing OK");
    }

    private static void CheckPetInput(Window window)
    {
        window.Opacity = 0;
        window.Show();
        try
        {
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var canvas = (System.Windows.Controls.Canvas)window.Content;
            var pet = (FrameworkElement)canvas.Children[0];
            Point body = pet.TranslatePoint(new Point(pet.Width * .5, pet.Height * .68), canvas);
            if (canvas.InputHitTest(body) == null || canvas.InputHitTest(new Point(5, 5)) != null)
                throw new InvalidOperationException("Incorrect pet hit area");
        }
        finally
        {
            window.Close();
        }
    }

    private static void CheckSettings()
    {
        var previous = JsonSerializer.Deserialize<AppSettings>("""{"LowResourceMode":true,"SnowStyle":2}""");
        if (previous.BlockAltTab || !previous.PetInteraction || previous.SnowStyle != 2)
            throw new InvalidOperationException("Upgrade from previous settings");

        previous.ActiveWeather = "Comet";
        previous.CometStyle = 2;
        previous.BlockAltTab = true;
        previous.PetInteraction = false;
        var restored = JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(previous));
        if (restored.ActiveWeather != "Comet" || restored.CometStyle != 2 || restored.PetInteraction
            || !restored.BlockAltTab || !restored.LowResourceMode)
            throw new InvalidOperationException("Settings round trip");
    }

    private static void Check(WeatherWindow weather, int limit, int economyLimit)
    {
        weather.Opacity = 0;
        weather.Intensity = 0;
        weather.Show();
        try
        {
            weather.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var layer = (Visual)weather.Content;
            void ExpectCount(int expected)
            {
                int count = VisualTreeHelper.GetChildrenCount(layer);
                if (count != expected)
                    throw new InvalidOperationException($"{weather.GetType().Name}: expected {expected}, got {count}");
            }

            void CheckDrawings(int count)
            {
                ExpectCount(count);
                if (weather.IsRendering != (count > 0 && !weather.IsPaused))
                    throw new InvalidOperationException("Unexpected rendering state");
                for (int i = 0; i < count; i++)
                {
                    var particle = (DrawingVisual)VisualTreeHelper.GetChild(layer, i);
                    if (particle.Drawing.Bounds.IsEmpty || !double.IsFinite(particle.Offset.X + particle.Offset.Y)
                        || (particle.Transform is { } transform && !transform.Value.HasInverse))
                        throw new InvalidOperationException("Invalid particle drawing");
                }
            }

            ExpectCount(0);
            foreach (int style in new[] { 0, 1, 2, 0 })
            {
                weather.WeatherStyle = style;
                weather.Intensity = 300;
                CheckDrawings(limit);
                // Exercise animated transforms, wrap-around and rain splashes in each style.
                weather.SpeedMultiplier = 3;
                for (int frame = 0; frame < 60; frame++) weather.AdvanceFrame(1d / 30);
                CheckDrawings(limit);
                weather.LowResourceMode = true;
                CheckDrawings(economyLimit);
                weather.SetPaused(true);
                weather.LowResourceMode = false;
                CheckDrawings(limit);
                if (!weather.IsPaused || weather.WeatherStyle != style)
                    throw new InvalidOperationException("Economy switch changed pause or particle style");
                weather.Intensity = 12;
                weather.SetPaused(false);
                CheckDrawings(weather is CometWindow ? 1 : 12);
                weather.Intensity = 0;
                CheckDrawings(0);
            }
            weather.Intensity = 10;
            if (weather.ShowActivated || weather.IsPaused || !weather.IsRendering)
                throw new InvalidOperationException("Overlay state");
            Console.WriteLine($"{weather.GetType().Name} OK");
        }
        finally
        {
            weather.Close();
            if (weather.IsRendering) throw new InvalidOperationException("Overlay still rendering after close");
        }
    }
}
