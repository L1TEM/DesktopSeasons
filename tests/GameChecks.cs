using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using DesktopSeasons;

internal static class GameChecks
{
    private sealed class FakeInput : IGameInput
    {
        public nint Foreground { get; set; }
        internal int Key;
        internal readonly List<int> Events = new();
        public BindingProfile? Identify(nint window) => (int)window switch
        {
            1 => BindingProfile.CounterStrike2, 2 => BindingProfile.Roblox,
            3 => BindingProfile.ScpSl, _ => null
        };
        public bool Pressed(int key) => key == Key;
        public bool Send(int key, bool down, int dy = 0)
        {
            Events.Add(down ? key : -key);
            return true;
        }
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    internal static void Run()
    {
        var old = JsonSerializer.Deserialize<AppSettings>("""
            {"Intensity":123,"BlockAltTab":true,"ScpMacros":{
              "CsPrimary":{"Enabled":true},"RbHold":{"Enabled":true},"99":{},"Heal":{"Trigger":"bad"},
              "Door":{"Trigger":88,"Secondary":69,"Enabled":true}}}
            """);
        Require(old.GameBindings.Count == 1 && old.GameBindings[GameAction.Door].Enabled &&
            old.Intensity == 123 && old.BlockAltTab, "SCP settings migration");
        var saved = JsonSerializer.Serialize(old);
        Require(!saved.Contains("CsPrimary") && !saved.Contains("RbHold") &&
            JsonSerializer.Deserialize<AppSettings>(saved).GameBindings[GameAction.Door].Trigger == 'X', "Save and reload");
        Require(GameCommand.All.Length == 11, "Unexpected game commands");
        foreach (var action in Enum.GetValues<GameAction>())
        {
            var command = GameCommand.Get(action);
            Require(command.Profile == BindingProfile.ScpSl && !command.IsBind, "Unexpected profile");
            var b = GameBinding.Create(action);
            Require(!b.Enabled && !b.Ready(action), $"Default {action}");
            b.Trigger = 'Z';
            if (action == GameAction.ReloadCancel) b.Weapon = '1';
            Require(b.Ready(action), $"Setup {action}");
            var steps = GamePlan.Build(action, b);
            Require(steps.Length > 0 || action == GameAction.Recoil, $"Plan {action}");
            Require(steps.All(x => x.Key > 0 && x.Hold > 0 && x.Key != b.Trigger), $"Invalid output {action}");
        }
        var fake = new FakeInput();
        using var runner = new GameRunner(fake);
        runner.Configure(old.GameBindings);
        void Step(long ms, int window, int key = 0)
        {
            fake.Foreground = window;
            fake.Key = key;
            runner.Poll(ms);
        }
        Step(0, 1); Step(20, 1, 'X'); Step(400, 1);
        Step(500, 2); Step(530, 2, 'X'); Step(950, 2);
        Step(1000, 9); Step(1020, 9, 'X'); Step(1400, 9);
        Step(1500, 3, 'X'); Step(1900, 3, 'X');
        Require(fake.Events.Count == 0, "Other app or held during a switch");
        Step(2000, 3); Step(2020, 3, 'X'); Step(2370, 3); Step(2380, 1);
        Require(fake.Events.SequenceEqual(new int[] { 'E', -'E' }), "Release and cancel on focus change");
        Step(2500, 3); Step(2520, 3, 'X'); Step(2600, 2); Step(3000, 2);
        Require(fake.Events.Count == 2, "Pending SCP action leaked");
        Require(GameRunner.Conflicts(GameAction.Door, old.GameBindings[GameAction.Door],
            GameAction.Heal, new GameBinding { Trigger = 'X' }), "Same-game conflict");
        Console.WriteLine("Game commands, focus transitions and old settings OK");
    }
}
