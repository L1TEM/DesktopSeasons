using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using DesktopSeasons;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        Check(new SnowWindow(), 300, 100);
        Check(new RainWindow(), 300, 100);
        Check(new LeavesWindow(), 260, 90);
        Check(new SakuraWindow(), 300, 100);
        app.Shutdown();
    }

    private static void Check(WeatherWindow weather, int limit, int economyLimit)
    {
        weather.Opacity = 0;
        weather.Intensity = 0;
        weather.Show();
        try
        {
            weather.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var layer = (Visual)weather.Content;
            void ExpectCount(int expected)
            {
                int count = VisualTreeHelper.GetChildrenCount(layer);
                if (count != expected)
                    throw new InvalidOperationException($"{weather.GetType().Name}: expected {expected}, got {count}");
            }

            ExpectCount(0);
            foreach (int style in new[] { 0, 1, 2, 0 })
            {
                weather.WeatherStyle = style;
                weather.Intensity = 300;
                ExpectCount(limit);
                weather.LowResourceMode = true;
                ExpectCount(economyLimit);
                weather.SetPaused(true);
                weather.LowResourceMode = false;
                ExpectCount(limit);
                weather.Intensity = 12;
                weather.SetPaused(false);
                ExpectCount(12);
                weather.Intensity = 0;
                ExpectCount(0);
            }
            if (weather.ShowActivated || weather.IsPaused) throw new InvalidOperationException("Overlay state");
            Console.WriteLine($"{weather.GetType().Name} OK");
        }
        finally
        {
            weather.Close();
        }
    }
}
