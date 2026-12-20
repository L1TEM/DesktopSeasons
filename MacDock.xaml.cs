using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DesktopSeasons;

public partial class MacDock : Window
{
    private const int SW_HIDE = 0, SW_SHOW = 5, SW_RESTORE = 9;
    private const uint WM_CLOSE = 0x0010;
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOOLWINDOW = 0x00000080L;

    [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr FindWindow(string? cls, string? title);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int command);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr extra);
    [DllImport("user32.dll")] private static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int max);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern bool GetWindow(IntPtr hWnd, uint command);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, uint msg, IntPtr wp, IntPtr lp);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtr")] private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int index);
    [DllImport("user32.dll", EntryPoint = "GetWindowLong")] private static extern int GetWindowLong32(IntPtr hWnd, int index);
    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr extra);

    private IntPtr taskbarHandle;
    private readonly DispatcherTimer refreshTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<DockEntry> entries = new();
    private readonly string pinsFile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopSeasons", "dock-apps.json");

    public MacDock()
    {
        InitializeComponent();
        LoadPins();
        Loaded += (_, _) => { HideWindowsTaskbar(); PositionDock(); RefreshEntries(); refreshTimer.Start(); };
        refreshTimer.Tick += (_, _) => RefreshEntries();
        SystemParameters.StaticPropertyChanged += SystemParameters_StaticPropertyChanged;
    }

    private sealed class DockEntry
    {
        public string Name { get; set; } = "";
        public string Path { get; set; } = "";
        public bool Pinned { get; set; }
        [JsonIgnore] public IntPtr Hwnd { get; set; }
    }

    private void LoadPins()
    {
        try
        {
            if (File.Exists(pinsFile))
                entries.AddRange(JsonSerializer.Deserialize<List<DockEntry>>(File.ReadAllText(pinsFile)) ?? new());
        }
        catch { }
        if (entries.Count == 0)
        {
            entries.Add(new DockEntry { Name = "Edge", Path = "microsoft-edge:", Pinned = true });
            entries.Add(new DockEntry { Name = "Проводник", Path = "explorer.exe", Pinned = true });
            entries.Add(new DockEntry { Name = "Параметры", Path = "ms-settings:", Pinned = true });
            SavePins();
        }
    }

    private void SavePins()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(pinsFile)!);
            File.WriteAllText(pinsFile, JsonSerializer.Serialize(entries.Where(x => x.Pinned && x.Hwnd == IntPtr.Zero).ToList(), new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    private void HideWindowsTaskbar()
    {
        taskbarHandle = FindWindow("Shell_TrayWnd", null);
        if (taskbarHandle != IntPtr.Zero) ShowWindow(taskbarHandle, SW_HIDE);
    }

    private void RestoreWindowsTaskbar()
    {
        if (taskbarHandle == IntPtr.Zero) taskbarHandle = FindWindow("Shell_TrayWnd", null);
        if (taskbarHandle != IntPtr.Zero) ShowWindow(taskbarHandle, SW_SHOW);
    }

    private void PositionDock()
    {
        Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
        Top = SystemParameters.PrimaryScreenHeight - Height - 8;
    }

    private void SystemParameters_StaticPropertyChanged(object? sender, EventArgs e) => PositionDock();

    private void RefreshEntries()
    {
        if (!IsLoaded) return;
        var windows = new List<DockEntry>();
        EnumWindows((hwnd, _) =>
        {
            if (!IsWindowVisible(hwnd) || GetWindowTextLength(hwnd) < 1) return true;
            if (GetWindow(hwnd, 4)) return true; // GW_OWNER
            long exStyle = IntPtr.Size == 8 ? GetWindowLongPtr64(hwnd, GWL_EXSTYLE).ToInt64() : GetWindowLong32(hwnd, GWL_EXSTYLE);
            if ((exStyle & WS_EX_TOOLWINDOW) != 0) return true;
            var title = new System.Text.StringBuilder(256);
            GetWindowText(hwnd, title, title.Capacity);
            string caption = title.ToString().Trim();
            if (string.IsNullOrWhiteSpace(caption)) return true;
            string processPath = "";
            try { processPath = Process.GetProcessById(GetWindowProcessId(hwnd)).MainModule?.FileName ?? ""; } catch { }
            string name = Path.GetFileNameWithoutExtension(processPath);
            if (string.IsNullOrWhiteSpace(name)) name = caption;
            if (!windows.Any(x => x.Hwnd == hwnd))
                windows.Add(new DockEntry { Name = name, Path = processPath, Hwnd = hwnd });
            return true;
        }, IntPtr.Zero);

        var pins = entries.Where(x => x.Pinned).ToList();
        foreach (var pin in pins)
        {
            var match = windows.FirstOrDefault(w => !string.IsNullOrEmpty(pin.Path) &&
                (string.Equals(w.Path, pin.Path, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(Path.GetFileName(w.Path), Path.GetFileName(pin.Path), StringComparison.OrdinalIgnoreCase)));
            if (match != null) pin.Hwnd = match.Hwnd;
        }
        var running = windows.Where(w => !pins.Any(p => p.Hwnd == w.Hwnd)).ToList();
        entries.Clear();
        entries.AddRange(pins);
        entries.AddRange(running);
        RenderDock();
    }

    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    private static int GetWindowProcessId(IntPtr hwnd)
    {
        GetWindowThreadProcessId(hwnd, out uint pid);
        return (int)pid;
    }

    private void RenderDock()
    {
        DockItems.Items.Clear();
        foreach (var entry in entries)
        {
            var button = new System.Windows.Controls.Button
            {
                Content = Glyph(entry.Name),
                ToolTip = entry.Name + (entry.Pinned ? " (закреплено)" : " (запущено)"),
                Tag = entry,
                Style = (Style)FindResource("DockButton")
            };
            button.Click += DockApp_Click;
            var menu = new ContextMenu();
            var pinItem = new MenuItem { Header = entry.Pinned ? "Открепить от Dock" : "Закрепить в Dock" };
            pinItem.Click += (_, _) =>
            {
                if (entry.Pinned) entry.Pinned = false;
                else
                {
                    entry.Pinned = true;
                    if (string.IsNullOrWhiteSpace(entry.Path)) entry.Path = ResolvePath(entry.Hwnd);
                }
                SavePins();
                RefreshEntries();
            };
            menu.Items.Add(pinItem);
            if (entry.Hwnd != IntPtr.Zero)
            {
                var close = new MenuItem { Header = "Закрыть окно" };
                close.Click += (_, _) => SendMessage(entry.Hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                menu.Items.Add(close);
            }
            button.ContextMenu = menu;
            var panel = new StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical, HorizontalAlignment = System.Windows.HorizontalAlignment.Center };
            panel.Children.Add(button);
            if (entry.Hwnd != IntPtr.Zero)
                panel.Children.Add(new Border { Width = 5, Height = 5, CornerRadius = new CornerRadius(3), Background = System.Windows.Media.Brushes.White, Margin = new Thickness(0, 2, 0, 0) });
            DockItems.Items.Add(panel);
        }
    }

    private static string Glyph(string name)
    {
        string n = name.ToLowerInvariant();
        if (n.Contains("edge")) return "🌐";
        if (n.Contains("explorer")) return "📁";
        if (n.Contains("chrome")) return "🌈";
        if (n.Contains("code")) return "〈〉";
        if (n.Contains("discord")) return "◉";
        if (n.Contains("terminal") || n.Contains("cmd") || n.Contains("powershell")) return ">_";
        if (n.Contains("settings")) return "⚙";
        if (n.Contains("desktopseasons")) return "❄";
        return "▣";
    }

    private static string ResolvePath(IntPtr hwnd)
    {
        try { return Process.GetProcessById(GetWindowProcessId(hwnd)).MainModule?.FileName ?? ""; }
        catch { return ""; }
    }

    private void DockApp_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button { Tag: DockEntry entry }) return;
        if (entry.Hwnd != IntPtr.Zero)
        {
            if (IsIconic(entry.Hwnd)) ShowWindow(entry.Hwnd, SW_RESTORE);
            else if (IsWindowVisible(entry.Hwnd)) ShowWindow(entry.Hwnd, SW_HIDE);
            SetForegroundWindow(entry.Hwnd);
        }
        else Launch(entry.Path);
    }

    private static void Launch(string file, string? arguments = null)
    {
        try
        {
            if (file.Contains(':') && !file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            else
                Process.Start(new ProcessStartInfo(file, arguments ?? "") { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"Не удалось запустить {file}\n{ex.Message}", "DesktopSeasons", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Start_Click(object sender, RoutedEventArgs e) => Launch("explorer.exe", "shell:AppsFolder");
    private void Search_Click(object sender, RoutedEventArgs e) => Launch("explorer.exe", "search-ms:");

    protected override void OnClosed(EventArgs e)
    {
        refreshTimer.Stop();
        SystemParameters.StaticPropertyChanged -= SystemParameters_StaticPropertyChanged;
        RestoreWindowsTaskbar();
        base.OnClosed(e);
    }
}
