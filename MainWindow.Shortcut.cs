using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace DesktopSeasons;

public partial class MainWindow
{
    private const int WmHotkey = 0x0312;
    private const uint NoRepeat = 0x4000;
    private const string ShortcutHint = "Показать или скрыть окно";
    private HwndSource? shortcutSource;
    private int shortcutId;
    private bool recordingShortcut;

    [DllImport("user32.dll")]
    private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);

    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        shortcutSource = (HwndSource)PresentationSource.FromVisual(this);
        shortcutSource.AddHook(ShortcutMessage);
        if (settings.MenuKey != 0 && !TryBindShortcut(settings.MenuModifiers, settings.MenuKey))
            UpdateShortcut("Недоступно. Назначьте другое");
        else
            UpdateShortcut();
    }

    private IntPtr ShortcutMessage(IntPtr hwnd, int message, IntPtr id, IntPtr data, ref bool handled)
    {
        if (message != WmHotkey || shortcutId == 0 || id != shortcutId || allowExit)
            return IntPtr.Zero;

        handled = true;
        if (recordingShortcut) UpdateShortcut();
        else if (IsVisible && WindowState != WindowState.Minimized)
        {
            Hide();
            ShowInTaskbar = false;
        }
        else ShowMainWindow();
        return IntPtr.Zero;
    }

    private static bool ValidShortcut(int modifiers, int key) =>
        modifiers is > 0 and <= 7 && (modifiers != 4 || key is >= 0x70 and <= 0x7A) && key is (>= 0x30 and <= 0x39) or (>= 0x41 and <= 0x5A)
            or (>= 0x70 and <= 0x7A) or (>= 0x60 and <= 0x69) or 0x20;

    private bool TryBindShortcut(int modifiers, int key)
    {
        if (shortcutSource == null || !ValidShortcut(modifiers, key)) return false;
        if (shortcutId != 0 && modifiers == settings.MenuModifiers && key == settings.MenuKey) return true;

        // Reserve the new binding first so a conflict never loses the previous one.
        int next = shortcutId == 1 ? 2 : 1;
        if (!RegisterHotKey(shortcutSource.Handle, next, (uint)modifiers | NoRepeat, (uint)key))
            return false;
        ReleaseShortcut();
        shortcutId = next;
        settings.MenuModifiers = modifiers;
        settings.MenuKey = key;
        return true;
    }

    private void ReleaseShortcut()
    {
        if (shortcutId != 0 && shortcutSource is { IsDisposed: false })
            UnregisterHotKey(shortcutSource.Handle, shortcutId);
        shortcutId = 0;
    }

    private void UpdateShortcut(string hint = ShortcutHint)
    {
        recordingShortcut = false;
        ShortcutHelp.Text = hint;
        ClearShortcut.Visibility = settings.MenuKey == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (!ValidShortcut(settings.MenuModifiers, settings.MenuKey))
        {
            ShortcutButton.Content = "Назначить";
            return;
        }

        var mods = (ModifierKeys)settings.MenuModifiers;
        string key = settings.MenuKey switch
        {
            >= 0x30 and <= 0x39 => ((char)settings.MenuKey).ToString(),
            >= 0x60 and <= 0x69 => "Num " + (settings.MenuKey - 0x60),
            _ => KeyInterop.KeyFromVirtualKey(settings.MenuKey).ToString()
        };
        ShortcutButton.Content = (mods.HasFlag(ModifierKeys.Control) ? "Ctrl+" : "")
            + (mods.HasFlag(ModifierKeys.Alt) ? "Alt+" : "")
            + (mods.HasFlag(ModifierKeys.Shift) ? "Shift+" : "") + key;
    }

    private void RecordShortcut_Click(object sender, RoutedEventArgs e)
    {
        if (recordingShortcut) { UpdateShortcut(); return; }
        ShortcutButton.Focus();
        recordingShortcut = true;
        ShortcutButton.Content = "Нажмите клавиши";
        ShortcutHelp.Text = "Ctrl или Alt + клавиша · Esc";
    }

    private void ShortcutButton_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (recordingShortcut) UpdateShortcut();
    }

    private void ShortcutButton_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (!recordingShortcut) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key == Key.Tab) return;
        e.Handled = true;
        if (e.IsRepeat || key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift) return;
        if (key == Key.Escape) { UpdateShortcut(); return; }

        int mods = (int)Keyboard.Modifiers;
        int vk = KeyInterop.VirtualKeyFromKey(key);
        if (!ValidShortcut(mods, vk))
        {
            ShortcutHelp.Text = "Например, Ctrl + Alt + W";
            return;
        }
        if (!TryBindShortcut(mods, vk))
        {
            ShortcutHelp.Text = "Занято. Попробуйте другое";
            return;
        }
        UpdateShortcut();
        NotifyMenu(shortcutId == 0 ? "Сочетание удалено" : "Сочетание назначено");
        SaveSettings();
    }

    private void ClearShortcut_Click(object sender, RoutedEventArgs e)
    {
        ReleaseShortcut();
        settings.MenuKey = settings.MenuModifiers = 0;
        UpdateShortcut();
        NotifyMenu(shortcutId == 0 ? "Сочетание удалено" : "Сочетание назначено");
        SaveSettings();
    }
}
