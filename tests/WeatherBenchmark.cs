using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Media;
using System.Windows.Threading;
using DesktopSeasons;

internal static class WeatherBenchmark
{
    internal static void CheckGpu()
    {
        foreach (var weather in new WeatherWindow[] { new SnowWindow(), new RainWindow(), new LeavesWindow(), new SakuraWindow(), new CometWindow() })
        {
            int frames = 0;
            weather.FrameAdvanced += () => frames++;
            weather.Width = 640;
            weather.Height = 360;
            weather.Opacity = 0;
            weather.Intensity = 0;
            weather.Show();
            try
            {
                Pump(120);
                if (!weather.UsingGpu || weather.IsRendering) throw new Exception("D3D11 startup or idle failed");
                foreach (int style in new[] { 0, 1, 2, 1, 0 })
                {
                    weather.WeatherStyle = style;
                    weather.Intensity = 300;
                    weather.TargetFps = style == 0 ? 30 : style == 1 ? 60 : 120;
                    weather.LowResourceMode = style == 1;
                    weather.SpeedMultiplier = style == 0 ? .3 : 3;
                    weather.SetPaused(false);
                    int previous = frames;
                    Pump(200);
                    if (!weather.UsingGpu || !weather.IsRendering || frames == previous)
                        throw new Exception($"GPU stalled: {weather.Kind}, {style}");
                    weather.SetPaused(true);
                    previous = frames;
                    Pump(80);
                    if (frames != previous || weather.IsRendering) throw new Exception("Frames during pause");
                    weather.Intensity = 0;
                    weather.SetPaused(false);
                    if (weather.IsRendering) throw new Exception("Frames at zero intensity");
                }
                weather.Intensity = 120;
                int start = frames;
                for (int i = 1; i <= 300; i++)
                {
                    weather.Intensity = i;
                    weather.WeatherStyle = i % 3;
                }
                weather.WeatherStyle = 2;
                Pump(180);
                if (frames == start || !weather.UsingGpu || weather.WeatherStyle != 2)
                    throw new Exception($"Live settings stalled: {weather.Kind}");
                weather.Intensity = 0;
                start = frames;
                Pump(80);
                if (weather.IsRendering || frames != start) throw new Exception("Timer active at zero");
                Console.WriteLine($"{weather.Kind} D3D11 controls OK");
            }
            finally { weather.Close(); }
            int before = frames;
            Pump(80);
            if (weather.UsingGpu || weather.IsRendering || before != frames) throw new Exception("GPU clock not stopped");
        }
    }

    internal static void Run(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        AppContext.SetSwitch("Wseasons.ForceWpf", Array.IndexOf(args, "--wpf") >= 0);
        int seconds = args.Length > 1 ? int.Parse(args[1]) : 8;
        int style = args.Length > 2 ? int.Parse(args[2]) : 2;
        int intensity = args.Length > 3 ? int.Parse(args[3]) : 300;
        int fps = args.Length > 4 ? int.Parse(args[4]) : 60;
        using var process = Process.GetCurrentProcess();
        Console.WriteLine($"pid={process.Id} tier={RenderCapability.Tier >> 16} cores={Environment.ProcessorCount} seconds={seconds} style={style} intensity={intensity} fps={fps}");
        Console.WriteLine("effect,backend,start,end,cpu_pct,ram_mib,updates_s,p95_ms,p99_ms,over33_pct,alloc_kib_s");
        foreach (var weather in new WeatherWindow[] { new SnowWindow(), new RainWindow(), new LeavesWindow(), new SakuraWindow(), new CometWindow() })
        {
            weather.WeatherStyle = style;
            weather.Intensity = intensity;
            weather.TargetFps = fps;
            weather.Show();
            try
            {
                Pump(2000);
                var intervals = new List<double>(seconds * 180);
                int frames = 0;
                long lastTime = 0;
                void Sample()
                {
                    frames++;
                    long now = Stopwatch.GetTimestamp();
                    if (lastTime != 0) intervals.Add(Stopwatch.GetElapsedTime(lastTime, now).TotalMilliseconds);
                    lastTime = now;
                }
                weather.FrameAdvanced += Sample;
                var start = DateTime.Now;
                long allocated = GC.GetTotalAllocatedBytes(true);
                var cpu = process.TotalProcessorTime;
                var sw = Stopwatch.StartNew();
                Pump(seconds * 1000);
                double elapsed = sw.Elapsed.TotalSeconds;
                var end = DateTime.Now;
                double usage = (process.TotalProcessorTime - cpu).TotalSeconds / elapsed * 100 / Environment.ProcessorCount;
                double kb = (GC.GetTotalAllocatedBytes(true) - allocated) / 1024d / elapsed;
                weather.FrameAdvanced -= Sample;
                if (intervals.Count < 2) throw new Exception("No frames");
                intervals.Sort();
                double P(double fraction) => intervals[(int)((intervals.Count - 1) * fraction)];
                double late = 100d * intervals.FindAll(ms => ms > 33.34).Count / intervals.Count;
                string renderer = weather.UsingGpu ? "D3D11" : "WPF";
                Console.WriteLine($"{weather.GetType().Name},{renderer},{start:HH:mm:ss.fff},{end:HH:mm:ss.fff},{usage:F3},{Environment.WorkingSet/1048576d:F1},{frames/elapsed:F2},{P(.95):F2},{P(.99):F2},{late:F2},{kb:F1}");
            }
            finally { weather.Close(); }
        }
    }

    private static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += (_, _) => { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }
}
