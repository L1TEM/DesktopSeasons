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
            var logPath = Path.Combine(AppContext.BaseDirectory, "startup-error.txt");
            File.WriteAllText(logPath, ex.ToString());
            System.Windows.MessageBox.Show(
                $"Не удалось запустить DesktopSeasons.\n\n{ex.Message}\n\nЛог: {logPath}",
                "Ошибка запуска",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(-1);
        }
    }
}
