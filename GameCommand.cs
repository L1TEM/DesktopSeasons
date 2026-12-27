namespace DesktopSeasons;

// Existing action names are persisted in the 1.5 settings file.
public enum GameAction
{
    Recoil, Door, Adrenaline, Heal, Grenade, Escape, ReloadCancel, Strafe, Jump,
    Panacea, Painkillers
}

internal sealed record GameCommand(GameAction Action, BindingProfile Profile, string Title,
    string Hint, string? First, bool IsBind = false)
{
    private const BindingProfile Scp = BindingProfile.ScpSl;

    internal static readonly GameCommand[] All =
    [
        new(GameAction.Door, Scp, "Quick Door", "Карта → дверь → оружие", "Карта"),
        new(GameAction.Adrenaline, Scp, "Quick Adrenaline", "Адреналин → использование", "Адреналин"),
        new(GameAction.Heal, Scp, "Quick Heal", "Медикамент → лечение", "Медикамент"),
        new(GameAction.Panacea, Scp, "Quick SCP-500", "Выбрать и принять SCP-500", "SCP-500"),
        new(GameAction.Painkillers, Scp, "Quick Painkillers", "Выбрать и принять обезболивающее", "Обезболивающее"),
        new(GameAction.Grenade, Scp, "Quick Grenade", "Граната → бросок → оружие", "Граната"),
        new(GameAction.Escape, Scp, "Quick Escape", "SCP-268 → использование", "SCP-268"),
        new(GameAction.ReloadCancel, Scp, "Quick Reload Cancel", "Другой предмет → оружие", "Другой предмет"),
        new(GameAction.Strafe, Scp, "Auto Strafe", "Удерживайте для движения влево и вправо", "Влево"),
        new(GameAction.Jump, Scp, "Auto Jump", "Удерживайте для повторных прыжков", "Прыжок"),
        new(GameAction.Recoil, Scp, "Anti-Recoil", "Удерживайте при стрельбе с ЛКМ", null)
    ];

    private static readonly Dictionary<GameAction, GameCommand> Index = All.ToDictionary(x => x.Action);
    internal static GameCommand Get(GameAction action) => Index[action];
}
