using System;
using System.IO;
using System.Threading;
using System.Windows;

namespace DesktopSeasons;

public partial class App : System.Windows.Application
{
    private EventWaitHandle? showRequest;
    private RegisteredWaitHandle? listener;

    protected override void OnExit(ExitEventArgs e)
    {
        listener?.Unregister(null);
        showRequest?.Dispose();
        base.OnExit(e);
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            // Keep a single tray icon, cursor owner and settings writer per desktop session.
            showRequest = new EventWaitHandle(false, EventResetMode.AutoReset,
                @"Local\Wseasons.ShowMenu", out bool firstInstance);
            if (!firstInstance)
            {
                showRequest.Set();
                Shutdown();
                return;
            }

            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            mainWindow.Show();
            listener = ThreadPool.RegisterWaitForSingleObject(showRequest, (_, _) =>
            {
                if (!Dispatcher.HasShutdownStarted)
                    Dispatcher.BeginInvoke(new Action(mainWindow.ShowMainWindow));
            }, null, Timeout.Infinite, false);
            // Local preview builds can replay the greeting without changing the saved version.
            if (File.Exists(Path.Combine(AppContext.BaseDirectory, "preview-greeting.flag")) ||
                SettingsManager.FirstLaunchOfVersion())
                mainWindow.ShowGreeting();
        }
        catch (Exception ex)
        {
            string? logPath = null;
            try
            {
                string logDirectory = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "DesktopSeasons");
                Directory.CreateDirectory(logDirectory);
                logPath = Path.Combine(logDirectory, "startup-error.txt");
                File.WriteAllText(logPath, ex.ToString());
            }
            catch
            {
                // Startup diagnostics must never hide the original startup error.
            }

            string logDetails = logPath is null ? string.Empty : $"\n\nЛог: {logPath}";
            System.Windows.MessageBox.Show(
                $"Не удалось запустить Wseasons.\n\n{ex.Message}{logDetails}",
                "Ошибка запуска",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }
}
