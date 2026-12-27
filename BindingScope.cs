using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace DesktopSeasons;

public enum BindingProfile { Windows, CounterStrike2, ScpSl, Roblox }

internal static class BindingScope
{
    internal static bool IsActive(BindingProfile profile) =>
        profile == BindingProfile.Windows || ForegroundGame(GetForegroundWindow()) == profile;

    internal static BindingProfile? ForegroundGame(nint window)
    {
        if (window == 0 || GetWindowThreadProcessId(window, out int pid) == 0) return null;
        try
        {
            using var process = Process.GetProcessById(pid);
            var name = process.ProcessName;
            if (window != GetForegroundWindow()) return null;
            if (Matches(BindingProfile.CounterStrike2, name)) return BindingProfile.CounterStrike2;
            if (Matches(BindingProfile.ScpSl, name)) return BindingProfile.ScpSl;
            if (Matches(BindingProfile.Roblox, name)) return BindingProfile.Roblox;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception)
        {
            // Access denied or game closed.
        }
        return null;
    }

    internal static bool Matches(BindingProfile profile, string? processName) => profile switch
    {
        BindingProfile.Windows => true,
        BindingProfile.CounterStrike2 => string.Equals(processName, "cs2", StringComparison.OrdinalIgnoreCase),
        BindingProfile.ScpSl => string.Equals(processName, "SCPSL", StringComparison.OrdinalIgnoreCase),
        BindingProfile.Roblox => string.Equals(processName, "RobloxPlayerBeta", StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(nint window, out int pid);
}

// Installed only while the user has enabled the Windows Alt+Tab binding.
internal sealed class AltTabBlocker : IDisposable
{
    private const int WhKeyboardLl = 13, Tab = 0x09, AltDown = 0x20, KeyUp = 0x80;
    private readonly KeyboardProc callback;
    private nint hook;
    private bool blockedTab;

    internal AltTabBlocker() => callback = Filter;
    internal bool Enabled { get; private set; }

    internal bool SetEnabled(bool value)
    {
        if (value)
        {
            if (hook == 0) hook = SetWindowsHookExW(WhKeyboardLl, callback, GetModuleHandleW(null), 0);
            return Enabled = hook != 0;
        }

        Enabled = blockedTab = false;
        if (hook != 0 && UnhookWindowsHookEx(hook)) hook = 0;
        return true;
    }

    internal bool ShouldBlockTab(int flags)
    {
        if (!Enabled) return false;
        if ((flags & KeyUp) != 0)
        {
            bool suppressRelease = blockedTab;
            blockedTab = false;
            return suppressRelease;
        }
        // Keep suppressing repeats if Alt is released before Tab.
        blockedTab |= (flags & AltDown) != 0 && BindingScope.IsActive(BindingProfile.Windows);
        return blockedTab;
    }

    private nint Filter(int code, nint message, nint data)
    {
        // KBDLLHOOKSTRUCT: vkCode at offset 0, flags at offset 8.
        if (code == 0 && Enabled && Marshal.ReadInt32(data) == Tab &&
            ShouldBlockTab(Marshal.ReadInt32(data, 8))) return 1;
        return CallNextHookEx(hook, code, message, data);
    }

    public void Dispose() => SetEnabled(false);

    private delegate nint KeyboardProc(int code, nint message, nint data);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint GetModuleHandleW(string? module);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SetWindowsHookExW(int id, KeyboardProc proc, nint module, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(nint hook);
    [DllImport("user32.dll")] private static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);
}
