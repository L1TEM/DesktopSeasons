using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Button = System.Windows.Controls.Button;
using TextBlock = System.Windows.Controls.TextBlock;
using Orientation = System.Windows.Controls.Orientation;
using Brush = System.Windows.Media.Brush;

namespace DesktopSeasons;

public partial class MainWindow
{
    private readonly GameRunner gameRunner = new();
    private Button? recordingMacro;

    private void InitGameBindings()
    {
        settings.GameBindings ??= new();
        gameRunner.Configure(settings.GameBindings);
        foreach (Button button in BindingProfiles.Children)
        {
            var profile = (BindingProfile)button.Tag;
            int count = profile == BindingProfile.Windows ? 1 : GameCommand.All.Count(x => x.Profile == profile);
            string status = count switch
            {
                0 => "Пусто",
                1 => "1 команда",
                2 or 3 or 4 => $"{count} команды",
                _ => $"{count} команд"
            };
            System.Windows.Automation.AutomationProperties.SetItemStatus(button, status);
        }
        CommandRows.Children.Clear();
    }

    private void ShowGameProfile(BindingProfile profile)
    {
        bool global = profile == BindingProfile.Windows;
        CommandTitle.Text = global ? "Бинды" : "Бинды и Макросы";
        WindowsBinds.Visibility = global ? Visibility.Visible : Visibility.Collapsed;
        HighMacros.Visibility = global ? Visibility.Collapsed : Visibility.Visible;
        CommandSection.IsExpanded = global;
        HighMacros.IsExpanded = false;
        ProfileScroll.ScrollToTop();
        ProfileHint.Text = profile switch
        {
            BindingProfile.Windows => "Действует в Windows и во всех играх.",
            BindingProfile.ScpSl => "Макросы работают только в активном окне SCP: SL.",
            _ => "В этом профиле пока нет команд."
        };
        CommandRows.Children.Clear();
        foreach (var command in GameCommand.All)
        {
            if (command.Profile != profile) continue;
            if (!settings.GameBindings.TryGetValue(command.Action, out var m) || m == null)
                settings.GameBindings[command.Action] = m = GameBinding.Create(command.Action);
            CommandRows.Children.Add(MacroCard(command, m));
        }
        int count = global ? 1 : CommandRows.Children.Count;
        CommandCount.Text = count.ToString();
        EmptyCommands.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private TextBlock MacroText(string text, bool secondary = false) => new()
    {
        Text = text, FontSize = secondary ? 11 : 13,
        Foreground = (Brush)FindResource(secondary ? "SecondaryBrush" : "TextBrush"),
        FontWeight = secondary ? FontWeights.Normal : FontWeights.SemiBold,
        TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center
    };

    private Border MacroCard(GameCommand command, GameBinding m)
    {
        var (action, _, title, hint, first, isBind) = command;
        var body = new StackPanel();
        var header = new DockPanel();
        var toggle = new ToggleButton { Style = (Style)FindResource("EffectToggleStyle"), IsChecked = m.Enabled,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8,0,0,0) };
        System.Windows.Automation.AutomationProperties.SetName(toggle, title);
        DockPanel.SetDock(toggle, Dock.Right);
        header.Children.Add(toggle);
        var details = new StackPanel { Visibility = Visibility.Collapsed };
        var labels = new StackPanel();
        var name = MacroText(title);
        var caption = MacroText(hint, true);
        caption.Margin = new Thickness(0,3,0,0);
        labels.Children.Add(name);
        labels.Children.Add(caption);
        var chevron = MacroText("", true);
        chevron.FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets");
        chevron.Margin = new Thickness(8,0,4,0);
        DockPanel.SetDock(chevron, Dock.Right);
        var summary = new DockPanel();
        summary.Children.Add(chevron);
        summary.Children.Add(labels);
        var expand = new Button { Style = (Style)FindResource("EffectCardButton"), Content = summary,
            Background = System.Windows.Media.Brushes.Transparent, BorderThickness = new Thickness(0),
            Padding = new Thickness(3,5,3,5), ToolTip = isBind ? "Настроить бинд" : "Настроить макрос" };

        System.Windows.Automation.AutomationProperties.SetName(expand, title);
        header.Children.Add(expand);
        body.Children.Add(header);
        body.Children.Add(details);

        void Refresh()
        {
            bool conflict = settings.GameBindings.Any(pair => pair.Key != action && pair.Value is { Enabled: true } other
                && GameRunner.Conflicts(action, m, pair.Key, other));
            if (m.Enabled && (!m.Ready(action) || conflict))
            {
                m.Enabled = false;
                details.Visibility = Visibility.Visible;
                body.BringIntoView();
                NotifyMenu(conflict ? "Клавиша занята другой командой" : "Проверьте клавиши запуска и действий");
            }

            toggle.IsChecked = m.Enabled;
            Label();
            gameRunner.Configure(settings.GameBindings);
            ScheduleSave();
        }
        void Label()
        {
            name.Text = title + (m.Trigger == 0 ? "" : "  ·  " + KeyName(m.Trigger));
            chevron.Text = details.Visibility == Visibility.Visible ? "\uE70E" : "\uE70D";
        }
        Label();
        expand.Click += (_, _) =>
        {
            details.Visibility = details.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            Label();
            if (details.IsVisible) body.BringIntoView();
        };
        toggle.Click += (_, _) => { m.Enabled = toggle.IsChecked == true; Refresh(); };

        void Field(string label, FrameworkElement control)
        {
            var line = new DockPanel { Margin = new Thickness(4,6,2,0) };
            DockPanel.SetDock(control, Dock.Right);
            line.Children.Add(control);
            line.Children.Add(MacroText(label, true));
            details.Children.Add(line);
        }
        Button Choice() => new() { Style = (Style)FindResource("StyleChoiceButton"), Width = 112, Height = 28, Padding = new Thickness(3) };
        void KeyField(string label, Func<int> read, Action<int> write, bool left = false, string empty = "Назначить")
        {
            var b = Choice();
            b.Content = read() == 0 ? empty : KeyName(read());
            System.Windows.Automation.AutomationProperties.SetName(b, label);
            b.ToolTip = "Нажмите клавишу или боковую кнопку мыши. Del — очистить, Esc — отменить";
            void Finish(int key)
            {
                if (recordingMacro != b) return;
                recordingMacro = null;
                if (key >= 0) { write(key); Refresh(); }
                b.Content = read() == 0 ? empty : KeyName(read());
            }
            b.Click += (_, _) =>
            {
                b.Focus();
                recordingMacro = b;
                b.Content = "Нажмите…";
            };
            b.LostKeyboardFocus += (_, _) => Finish(-1);
            b.PreviewKeyDown += (_, e) =>
            {
                if (recordingMacro != b) return;
                e.Handled = true;
                if (e.IsRepeat) return;
                int key = KeyInterop.VirtualKeyFromKey(e.Key);
                if (e.Key == Key.Escape) Finish(-1);
                else if (e.Key == Key.Delete) Finish(0);
                else if (GameBinding.ValidKey(key)) Finish(key);
                else NotifyMenu("Буква, цифра, Tab, пробел или F1–F12");
            };
            b.PreviewMouseDown += (_, e) =>
            {
                if (recordingMacro != b) return;
                e.Handled = true;
                int key = e.ChangedButton switch
                {
                    MouseButton.XButton1 => 5, MouseButton.XButton2 => 6, MouseButton.Middle => 4,
                    MouseButton.Left when left => 1, _ => -1
                };
                Finish(key);
            };
            Field(label, b);
        }
        void Range(string label, int min, int max, int value, int tick, Action<int> write)
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal };
            var number = MacroText(Math.Clamp(value, min, max).ToString());
            number.Width = 42;
            number.Margin = new Thickness(0,0,10,0);
            number.TextAlignment = TextAlignment.Right;
            number.FontSize = 12;
            number.Foreground = (Brush)FindResource("ActionBrush");
            var slider = new Slider { Minimum = min, Maximum = max, Width = 112, TickFrequency = tick,
                IsSnapToTickEnabled = true, Value = value, Style = (Style)FindResource("IOSSlider") };
            slider.ValueChanged += (_, _) =>
            {
                int next = (int)slider.Value;
                number.Text = next.ToString();
                write(next);
                Refresh();
            };
            panel.Children.Add(number);
            panel.Children.Add(slider);
            Field(label, panel);
        }
        bool item = GameBinding.SelectsItem(action);
        if (item)
        {
            var tip = MacroText("Назначьте клавишу предмета на запуск. Если предмет уже выбран этой клавишей, повторного нажатия не будет.", true);
            tip.Margin = new Thickness(4,5,4,3);
            details.Children.Add(tip);
        }
        KeyField(item ? "Запуск / предмет" : "Запуск", () => m.Trigger, x => m.Trigger = x, action == GameAction.Recoil);
        if (first != null) KeyField(first, () => m.Primary, x => m.Primary = x, empty: item ? "Как запуск" : "Назначить");
        if (action is GameAction.Door or GameAction.Strafe)
            KeyField(action == GameAction.Door ? "Открыть дверь" : "Вправо", () => m.Secondary, x => m.Secondary = x);
        if (action is GameAction.Door or GameAction.Grenade or GameAction.ReloadCancel)
            KeyField("Оружие", () => m.Weapon, x => m.Weapon = x, empty: action == GameAction.ReloadCancel ? "Назначить" : "Не возвращать");
        if (action == GameAction.Grenade)
        {
            var button = Choice();
            button.Content = m.RightClick ? "ПКМ" : "ЛКМ";
            button.Click += (_, _) =>
            {
                m.RightClick = !m.RightClick;
                button.Content = m.RightClick ? "ПКМ" : "ЛКМ";
                Refresh();
            };
            Field("Бросок", button);
        }
        if (action == GameAction.Recoil) Range("Сила", 1, 12, m.Strength, 1, x => m.Strength = x);
        if (!isBind)
            Range("Интервал, мс",
                20, action == GameAction.Recoil ? 200 : 2000, m.Delay,
                action == GameAction.Recoil ? 1 : 10, x => m.Delay = x);
        return new Border { Child = body, Style = (Style)FindResource("CardStyle"), Padding = new Thickness(10,6,10,7),
            Margin = new Thickness(0,0,0,8) };
    }

    private static string KeyName(int key) => key switch
    {
        0 => "Назначить", 9 => "Tab", 1 => "ЛКМ", 4 => "СКМ", 5 => "Мышь 4", 6 => "Мышь 5", 32 => "Пробел",
        >= 48 and <= 57 => ((char)key).ToString(), _ => KeyInterop.KeyFromVirtualKey(key).ToString()
    };
}
