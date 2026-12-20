using System;
using System.IO;
using System.Windows;

namespace DesktopSeasons;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            var mainWindow = new MainWindow();
            MainWindow = mainWindow;
            mainWindow.Show();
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
                $"Не удалось запустить DesktopSeasons.\n\n{ex.Message}{logDetails}",
                "Ошибка запуска",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }
}
