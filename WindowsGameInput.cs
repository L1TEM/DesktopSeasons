using System.Runtime.InteropServices;

namespace DesktopSeasons;

internal interface IGameInput
{
    nint Foreground { get; }
    BindingProfile? Identify(nint window);
    bool Pressed(int key);
    bool Send(int key, bool down, int dy = 0);
}

internal sealed class WindowsGameInput : IGameInput
{
    public nint Foreground => GetForegroundWindow();
    public BindingProfile? Identify(nint window) => BindingScope.ForegroundGame(window);
    public bool Pressed(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    // INPUT contains a pointer-aligned union of MOUSEINPUT and KEYBDINPUT.
    [StructLayout(LayoutKind.Sequential)]
    private struct Input { public uint Type; public Payload Data; }
    [StructLayout(LayoutKind.Explicit)]
    private struct Payload
    {
        [FieldOffset(0)] public MouseData Mouse;
        [FieldOffset(0)] public KeyData Key;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct MouseData { public int X, Y, Button, Flags, Time; public nuint Extra; }
    [StructLayout(LayoutKind.Sequential)]
    private struct KeyData { public ushort Vk, Scan; public int Flags, Time; public nuint Extra; }
    private static readonly int InputSize = Marshal.SizeOf<Input>();

    public bool Send(int key, bool down, int dy = 0)
    {
        Input input = default;
        if (dy != 0)
        {
            input.Data.Mouse.Y = dy;
            input.Data.Mouse.Flags = 1;
        }
        else if (key is 1 or 2 or 4 or 5 or 6)
        {
            int flag = key switch { 1 => 2, 2 => 8, 4 => 32, _ => 128 };
            input.Data.Mouse.Flags = down ? flag : flag * 2;
            if (key >= 5) input.Data.Mouse.Button = key - 4;
        }
        else
        {
            input.Type = 1;
            input.Data.Key.Vk = (ushort)key;
            input.Data.Key.Flags = down ? 0 : 2;
        }
        return SendInput(1, ref input, InputSize) == 1;
    }

    [DllImport("user32.dll")] private static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] private static extern uint SendInput(uint count, ref Input input, int size);
}
