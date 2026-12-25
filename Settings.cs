using System;
using System.IO;
using System.Text.Json;

namespace DesktopSeasons;

public class AppSettings
{
    public int Intensity { get; set; } = 80;
    public double Speed { get; set; } = 1.0;
    public bool SnowEnabled { get; set; } = true; // legacy compatibility
    public int? MenuLeft { get; set; }
    public int? MenuTop { get; set; }
    public int MenuKey { get; set; }
    public int MenuModifiers { get; set; }
    public bool AutoStart { get; set; }
    public int TargetFps { get; set; } = 60;
    public bool LowResourceMode { get; set; }
    public bool PauseInFullscreen { get; set; } = true;
    public bool PawCursor { get; set; }

    public string ActiveWeather { get; set; } = "Snow";
    public bool WeatherEnabled { get; set; } = false;
    public bool CatEnabled { get; set; }
    public bool DogEnabled { get; set; }
    public bool RatEnabled { get; set; }
    public bool PigeonEnabled { get; set; }
    public int SnowStyle { get; set; }
    public int RainStyle { get; set; }
    public int LeavesStyle { get; set; }
    public int SakuraStyle { get; set; }
}

public static class SettingsManager
{
    private static readonly string FolderPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopSeasons");
    private static readonly string FilePath = Path.Combine(FolderPath, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AppSettings();
            var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
            loaded.Intensity = Math.Clamp(loaded.Intensity, 0, 300);
            loaded.Speed = double.IsFinite(loaded.Speed) ? Math.Clamp(loaded.Speed, 0.3, 3.0) : 1.0;
            loaded.TargetFps = loaded.TargetFps is 30 or 60 or 120 ? loaded.TargetFps : 60;
            loaded.SnowStyle = Math.Clamp(loaded.SnowStyle, 0, 2);
            loaded.RainStyle = Math.Clamp(loaded.RainStyle, 0, 2);
            loaded.LeavesStyle = Math.Clamp(loaded.LeavesStyle, 0, 2);
            loaded.SakuraStyle = Math.Clamp(loaded.SakuraStyle, 0, 2);
            if (loaded.ActiveWeather is not ("Snow" or "Rain" or "Leaves" or "Sakura"))
                loaded.ActiveWeather = "Snow";
            return loaded;
        }
        catch
        {
            // Preserve a damaged settings file for manual recovery.
            try { if (File.Exists(FilePath)) File.Copy(FilePath, FilePath + ".corrupt", true); } catch { }
            return new AppSettings();
        }
    }

    private static readonly JsonSerializerOptions SaveOptions = new() { WriteIndented = true };

    public static void Save(AppSettings settings)
    {
        string tempPath = Path.Combine(FolderPath, Path.GetRandomFileName());
        try
        {
            Directory.CreateDirectory(FolderPath);

            string json = JsonSerializer.Serialize(settings, SaveOptions);
            File.WriteAllText(tempPath, json);
            if (File.Exists(FilePath)) File.Replace(tempPath, FilePath, null);
            else File.Move(tempPath, FilePath);
        }
        catch
        {
            // Settings failures must not terminate the app.
            try { File.Delete(tempPath); } catch { }
        }
    }
}
