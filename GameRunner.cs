using System.Windows.Threading;

namespace DesktopSeasons;

public sealed class GameBinding
{
    public int Trigger { get; set; }
    public bool Enabled { get; set; }
    public int Primary { get; set; }
    public int Secondary { get; set; }
    public int Weapon { get; set; }
    public int Delay { get; set; } = 350;
    public int Strength { get; set; } = 2;
    public bool RightClick { get; set; }

    internal static GameBinding Create(GameAction action) => action switch
    {
        GameAction.Door => new() { Secondary = 'E' },
        GameAction.Grenade => new() { Delay = 650 },
        GameAction.Strafe => new() { Primary = 'A', Secondary = 'D', Delay = 180 },
        GameAction.Jump => new() { Primary = 32, Delay = 120 },
        GameAction.Recoil => new() { Delay = 32 },
        _ => new()
    };

    internal static bool ValidKey(int k) => k is 4 or 5 or 6 or 9 or 32 or >= 48 and <= 57
        or >= 65 and <= 90 or >= 96 and <= 105 or >= 112 and <= 123;

    internal static bool SelectsItem(GameAction action) => action is GameAction.Door or
        GameAction.Panacea or GameAction.Painkillers or GameAction.Adrenaline or GameAction.Heal or GameAction.Grenade or GameAction.Escape or GameAction.ReloadCancel;

    // Physical input already reaches the game. Sending the same key a second
    // time can put the selected item away before the use action.
    internal bool NativeSelection(GameAction action) =>
        SelectsItem(action) && (Primary == 0 || Primary == Trigger);

    internal bool Ready(GameAction action)
    {
        if (!ValidKey(Trigger) && !(action == GameAction.Recoil && Trigger == 1)) return false;
        if (Outputs(action, Trigger)) return false;
        if (action == GameAction.Recoil) return true;
        int item = NativeSelection(action) ? Trigger : Primary;
        if (!ValidKey(item)) return false;
        if (action is GameAction.Strafe or GameAction.Door && (!ValidKey(Secondary) || Secondary == item))
            return false;
        if (action is GameAction.Door or GameAction.Grenade or GameAction.ReloadCancel)
        {
            if (Weapon == 0) return action != GameAction.ReloadCancel;
            return ValidKey(Weapon) && Weapon != item && (action != GameAction.Door || Weapon != Secondary);
        }
        return true;
    }

    internal bool Outputs(GameAction action, int key) =>
        (action != GameAction.Recoil && !NativeSelection(action) && key == Primary) ||
        (action is GameAction.Door or GameAction.Strafe && key == Secondary) ||
        (action is GameAction.Door or GameAction.Grenade or GameAction.ReloadCancel && key == Weapon);
}

internal readonly record struct GameStep(int Key, int Hold, int Wait);

internal static class GamePlan
{
    internal static GameStep[] Build(GameAction action, GameBinding m)
    {
        int delay = Math.Clamp(m.Delay, 20, 2000);
        if (GameCommand.Get(action).IsBind) return [new(m.Primary, 55, 0)];
        if (action == GameAction.Strafe) return [new(m.Primary, delay, 0), new(m.Secondary, delay, 0)];
        if (action == GameAction.Jump) return [new(m.Primary, 35, delay)];
        if (action == GameAction.Recoil) return [];

        var steps = new List<GameStep>(3);
        if (!m.NativeSelection(action)) steps.Add(new(m.Primary, 40, delay));
        switch (action)
        {
            case GameAction.Door: steps.Add(new(m.Secondary, 65, delay)); break;
            case GameAction.Grenade: steps.Add(new(m.RightClick ? 2 : 1, 120, delay)); break;
            case GameAction.Panacea:
            case GameAction.Painkillers:
            case GameAction.Heal:
            case GameAction.Adrenaline:
            case GameAction.Escape: steps.Add(new(1, 90, 0)); break;
        }
        if (m.Weapon != 0 && action is GameAction.Door or GameAction.Grenade or GameAction.ReloadCancel)
            steps.Add(new(m.Weapon, 40, 0));
        return steps.ToArray();
    }

    internal static int InitialDelay(GameAction action, GameBinding m) =>
        m.NativeSelection(action) ? Math.Clamp(m.Delay, 20, 2000) : 0;
}

// One dispatcher for assigned shortcuts. It sleeps when no macros are enabled.
internal sealed class GameRunner : IDisposable
{
    private sealed class Slot(GameAction action, GameBinding macro)
    {
        internal readonly BindingProfile Profile = GameCommand.Get(action).Profile;
        internal readonly GameAction Action = action;
        internal readonly GameBinding Macro = macro;
        internal readonly GameStep[] Steps = GamePlan.Build(action, macro);
        internal bool Down, Armed;
        internal long Due;
        internal int Index, Held;
    }

    private readonly DispatcherTimer timer = new(DispatcherPriority.Input);
    private readonly List<Slot> slots = new();
    private BindingProfile? activeProfile;
    private nint game;
    private Slot? sequence;
    private static readonly TimeSpan Idle = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan Active = TimeSpan.FromMilliseconds(15);
    private readonly IGameInput input;
    internal GameRunner(IGameInput? input = null)
    {
        this.input = input ?? new WindowsGameInput();
        timer.Tick += Tick;
    }

    internal void Configure(Dictionary<GameAction, GameBinding> options)
    {
        Stop();
        foreach (var (action, m) in options)
        {
            if (!Enum.IsDefined(action) || m == null || !m.Enabled) continue;
            if (!m.Ready(action) || slots.Any(s => Conflicts(action, m, s.Action, s.Macro)))
            {
                m.Enabled = false;
                continue;
            }
            slots.Add(new(action, m));
        }
        if (slots.Count == 0) return;
        timer.Interval = Idle;
        timer.Start();
    }

    internal static bool Conflicts(GameAction a, GameBinding x, GameAction b, GameBinding y) =>
        GameCommand.Get(a).Profile == GameCommand.Get(b).Profile &&
        (x.Trigger == y.Trigger || x.Outputs(a, y.Trigger) || y.Outputs(b, x.Trigger));

    private void Tick(object? sender, EventArgs e) => Poll(Environment.TickCount64);

    internal void Poll(long now)
    {
        var foreground = input.Foreground;
        if (foreground != game)
        {
            Reset();
            game = foreground;
            var profile = input.Identify(game);
            if (profile == null || !slots.Any(s => s.Profile == profile) || game != input.Foreground)
            {
                timer.Interval = Idle;
                return;
            }
            activeProfile = profile;
            timer.Interval = Active;
            foreach (var s in slots)
                if (s.Profile == activeProfile) s.Down = input.Pressed(s.Macro.Trigger);
            return;
        }
        if (activeProfile == null) return;

        foreach (var s in slots)
        {
            if (s.Profile != activeProfile) continue;
            bool down = input.Pressed(s.Macro.Trigger);
            bool start = down && !s.Down;
            s.Down = down;
            bool continuous = s.Action is GameAction.Strafe or GameAction.Jump or GameAction.Recoil;
            // Ignore Alt and Ctrl combinations, including Alt+Tab and menu shortcuts.
            if (start && (continuous || sequence == null) && !s.Armed &&
                !input.Pressed(0x12) && !input.Pressed(0x11))
            {
                s.Armed = true;
                s.Due = now + GamePlan.InitialDelay(s.Action, s.Macro);
                if (!continuous) sequence = s;
            }
            if (!s.Armed) continue;
            if (continuous && !down) { Cancel(s); continue; }
            if (now < s.Due) continue;
            if (game != input.Foreground) { Reset(); return; }
            if (s.Action == GameAction.Recoil)
            {
                if (input.Pressed(1) && sequence == null)
                    input.Send(0, false, Math.Clamp(s.Macro.Strength, 1, 12));
                s.Due = now + Math.Clamp(s.Macro.Delay, 20, 2000);
                continue;
            }
            if (s.Held != 0)
            {
                if (!input.Send(s.Held, false)) { Cancel(s); continue; }
                s.Held = 0;
                int wait = s.Steps[s.Index++].Wait;
                if (s.Index == s.Steps.Length)
                {
                    if (!continuous) { Cancel(s); continue; }
                    s.Index = 0;
                }
                s.Due = now + wait;
                if (wait != 0) continue;
            }
            var step = s.Steps[s.Index];
            if (input.Pressed(step.Key) || game != input.Foreground || !input.Send(step.Key, true))
            {
                Cancel(s);
                continue;
            }
            s.Held = step.Key;
            s.Due = now + step.Hold;
        }
    }

    private void Cancel(Slot s)
    {
        if (s.Held != 0) input.Send(s.Held, false);
        if (sequence == s) sequence = null;
        s.Armed = false;
        s.Held = s.Index = 0;
        s.Due = 0;
    }

    private void Reset()
    {
        foreach (var s in slots) Cancel(s);
        activeProfile = null;
        game = 0;
    }

    private void Stop()
    {
        timer.Stop();
        Reset();
        slots.Clear();
    }

    public void Dispose()
    {
        Stop();
        timer.Tick -= Tick;
    }
}
