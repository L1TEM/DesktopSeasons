using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace DesktopSeasons;

internal sealed class SystemPawCursor : IDisposable
{
    private const int NormalCursor = 32512;
    private const uint CursorImage = 2;
    private const uint LoadFromFile = 0x0010;

    private readonly Mutex lease = new(false, @"Local\Wseasons.SystemPawCursor");
    private IntPtr original;

    internal bool TryEnable()
    {
        if (original != IntPtr.Zero)
            return true;

        try
        {
            if (!lease.WaitOne(0))
                return false;
        }
        catch (AbandonedMutexException)
        {
            // The previous owner exited without releasing the mutex.
        }

        bool enabled = false;
        try
        {
            IntPtr previous = CopyImage(LoadCursor(IntPtr.Zero, (IntPtr)NormalCursor), CursorImage, 0, 0, 0);
            if (previous == IntPtr.Zero)
                return false;

            try
            {
                IntPtr paw = LoadPaw();
                if (paw == IntPtr.Zero || !SetSystemCursor(paw, NormalCursor))
                    return false;

                original = previous;
                return enabled = true;
            }
            finally
            {
                if (!enabled)
                    DestroyCursor(previous);
            }
        }
        finally
        {
            if (!enabled)
                lease.ReleaseMutex();
        }
    }

    internal bool TryRestore()
    {
        if (original == IntPtr.Zero)
            return true;

        IntPtr copy = CopyImage(original, CursorImage, 0, 0, 0);
        if (copy == IntPtr.Zero || !SetSystemCursor(copy, NormalCursor))
            return false;

        DestroyCursor(original);
        original = IntPtr.Zero;
        lease.ReleaseMutex();
        return true;
    }

    public void Dispose()
    {
        if (!TryRestore())
        {
            DestroyCursor(original);
            original = IntPtr.Zero;
            lease.ReleaseMutex();
        }
        lease.Dispose();
    }

    private static IntPtr LoadPaw()
    {
        var resource = System.Windows.Application.GetResourceStream(
            new Uri("pack://application:,,,/Wseasons;component/Assets/Paw.cur"));
        if (resource == null)
            return IntPtr.Zero;

        using var source = resource.Stream;
        string path = Path.GetTempFileName();
        try
        {
            using (var file = File.Create(path))
                source.CopyTo(file);

            return LoadImage(IntPtr.Zero, path, CursorImage, 0, 0, LoadFromFile);
        }
        finally
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadCursor(IntPtr module, IntPtr name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr LoadImage(IntPtr module, string path, uint imageType, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr CopyImage(IntPtr handle, uint imageType, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern bool SetSystemCursor(IntPtr cursor, uint id);

    [DllImport("user32.dll")]
    private static extern bool DestroyCursor(IntPtr cursor);
}
