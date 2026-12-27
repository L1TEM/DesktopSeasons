using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;

namespace DesktopSeasons;

// WPF can throttle Rendering when the DirectComposition surface is the only content.
// Wake the UI thread once per frame, without spinning or changing system timer resolution.
internal sealed class GpuFrameClock : IDisposable
{
    private readonly Dispatcher dispatcher;
    private readonly Action<double> draw;
    private readonly Action failed, tick;
    private readonly EventWaitHandle pulse = new(false, EventResetMode.AutoReset);
    private readonly RegisteredWaitHandle registration;
    private readonly double period;
    private readonly Stopwatch time = Stopwatch.StartNew();
    private double previous, due;
    private volatile bool disposed;

    internal static GpuFrameClock? Start(int fps, Action<double> draw, Action failed)
    {
        const int highResolution = 2, access = 0x100002; // SYNCHRONIZE | TIMER_MODIFY_STATE
        var handle = CreateWaitableTimerExW(0, 0, highResolution, access);
        if (handle.IsInvalid)
        {
            handle.Dispose();
            return null;
        }
        var clock = new GpuFrameClock(handle, fps, draw, failed);
        if (clock.Schedule()) return clock;
        clock.Dispose();
        return null;
    }

    private GpuFrameClock(SafeWaitHandle handle, int fps, Action<double> draw, Action failed)
    {
        dispatcher = Dispatcher.CurrentDispatcher;
        this.draw = draw;
        this.failed = failed;
        tick = Tick;
        pulse.SafeWaitHandle = handle;
        registration = ThreadPool.RegisterWaitForSingleObject(pulse, Wake, null, Timeout.Infinite, false);
        period = 1d / fps;
        time.Restart();
    }

    private bool Schedule()
    {
        double now = time.Elapsed.TotalSeconds;
        due += period;
        if (due < now + period * .35) due = now + period;
        long relative = -(long)((due - now) * TimeSpan.TicksPerSecond);
        return SetWaitableTimer(pulse.SafeWaitHandle, ref relative, 0, 0, 0, false);
    }

    private void Wake(object? state, bool timeout)
    {
        if (!disposed && !dispatcher.HasShutdownStarted)
            dispatcher.BeginInvoke(DispatcherPriority.Render, tick);
    }

    private void Tick()
    {
        if (disposed) return;
        double now = time.Elapsed.TotalSeconds;
        double dt = Math.Min(now - previous, .05);
        previous = now;
        draw(dt);
        if (!disposed && !Schedule()) failed();
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        registration.Unregister(null);
        pulse.Dispose();
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern SafeWaitHandle CreateWaitableTimerExW(nint attributes, nint name, int flags, int access);
    [DllImport("kernel32.dll")]
    private static extern bool SetWaitableTimer(SafeWaitHandle timer, ref long due, int period, nint callback, nint state, bool resume);
}
