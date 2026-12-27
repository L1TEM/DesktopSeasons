using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace DesktopSeasons;

public partial class MainWindow
{
    private readonly DispatcherTimer usageTimer = new(DispatcherPriority.Background)
    {
        Interval = TimeSpan.FromSeconds(1)
    };
    private readonly Process currentProcess = Process.GetCurrentProcess();
    private TimeSpan previousCpu;
    private long previousSample;
    private IntPtr menuHandle;

    private void InitializeMenuFeedback()
    {
        InitializeLamik();
        usageTimer.Tick += (_, _) => SampleUsage();
        IsVisibleChanged += (_, _) => UpdateMonitoring();
        StateChanged += (_, _) => UpdateMonitoring();
        SourceInitialized += (_, _) =>
        {
            menuHandle = new WindowInteropHelper(this).Handle;
            RestoreMenuPosition();
        };
        Loaded += (_, _) =>
        {
            LocationChanged += RememberMenuPosition;
            UpdateMonitoring();
        };
        Closed += (_, _) =>
        {
            usageTimer.Stop();
            currentProcess.Dispose();
        };
    }

    private void UpdateMonitoring()
    {
        UpdateLamik();
        if (allowExit || !IsVisible || WindowState == WindowState.Minimized)
        {
            usageTimer.Stop();
            Notice.BeginAnimation(OpacityProperty, null);
            return;
        }
        if (usageTimer.IsEnabled) return;
        previousSample = 0;
        SampleUsage();
        usageTimer.Start();
    }

    private void SampleUsage()
    {
        var now = Stopwatch.GetTimestamp();
        var cpu = currentProcess.TotalProcessorTime;
        var elapsed = Stopwatch.GetElapsedTime(previousSample, now).TotalSeconds;
        if (previousSample != 0 && elapsed > 0)
        {
            double percent = 100 * (cpu - previousCpu).TotalSeconds / elapsed / Environment.ProcessorCount;
            CpuValue.Text = $"{Math.Clamp(percent, 0, 100):0.#}%";
        }
        else CpuValue.Text = "—";
        RamValue.Text = $"{Environment.WorkingSet / 1048576d:0} МБ";
        previousCpu = cpu;
        previousSample = now;
    }

    private void NotifyMenu(string message)
    {
        if (!IsVisible || WindowState == WindowState.Minimized || allowExit) return;
        NoticeText.Text = message;
        var fade = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop };
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(Notice.Opacity, TimeSpan.Zero));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(150)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(1850)));
        fade.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(2100)));
        Notice.BeginAnimation(OpacityProperty, fade);
        if (!settings.LowResourceMode && SystemParameters.ClientAreaAnimation)
            NoticeOffset.BeginAnimation(System.Windows.Media.TranslateTransform.YProperty, CreateTransition(-4, 0, 180));
    }

    // Window bounds and Screen.WorkingArea use physical pixels, including negative desktop coordinates.
    [StructLayout(LayoutKind.Sequential)]
    private struct WindowBounds { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out WindowBounds bounds);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

    private void RestoreMenuPosition()
    {
        if (settings.MenuLeft is not int x || settings.MenuTop is not int y) return;
        var area = Forms.Screen.FromPoint(new System.Drawing.Point(x, y)).WorkingArea;
        // A move to another monitor can change the DPI and therefore the actual window size.
        for (int pass = 0; pass < 2; pass++)
        {
            if (!GetWindowRect(menuHandle, out var rect)) return;
            int left = Math.Clamp(x, area.Left, Math.Max(area.Left, area.Right - (rect.Right - rect.Left)));
            int top = Math.Clamp(y, area.Top, Math.Max(area.Top, area.Bottom - (rect.Bottom - rect.Top)));
            if (rect.Left == left && rect.Top == top) break;
            const uint noSizeZOrderOrActivation = 0x0001 | 0x0004 | 0x0010;
            if (!SetWindowPos(menuHandle, IntPtr.Zero, left, top, 0, 0, noSizeZOrderOrActivation)) break;
        }
    }

    private void RememberMenuPosition(object? sender, EventArgs e)
    {
        if (!IsVisible || WindowState != WindowState.Normal || allowExit ||
            !GetWindowRect(menuHandle, out var rect) || rect.Left == -32000 || rect.Top == -32000) return;
        if (settings.MenuLeft == rect.Left && settings.MenuTop == rect.Top) return;
        settings.MenuLeft = rect.Left;
        settings.MenuTop = rect.Top;
        ScheduleSave();
    }

    private void ScheduleSave()
    {
        if (loadingSettings || allowExit) return;
        saveTimer.Stop();
        saveTimer.Start();
    }
}
