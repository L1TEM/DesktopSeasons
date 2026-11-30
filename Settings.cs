using System;
using System.IO;
using System.Text.Json;

namespace DesktopSeasons;

public class AppSettings
{
    public int Intensity { get; set; } = 80;

    public double Speed { get; set; } = 1.0;

    public bool SnowEnabled { get; set; } = true;

    public bool AutoStart { get; set; } = false;

    public int TargetFps { get; set; } = 30;

    public bool LowResourceMode { get; set; } = false;

    public bool SnowPaused { get; set; } = false;
}

public static class SettingsManager
{
    private static readonly string FolderPath =
        Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.ApplicationData),
            "DesktopSeasons");

    private static readonly string FilePath =
        Path.Combine(FolderPath, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath))
                return new AppSettings();

            string json = File.ReadAllText(FilePath);

            return JsonSerializer.Deserialize<AppSettings>(json)
                   ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(FolderPath);

            string json = JsonSerializer.Serialize(
                settings,
                new JsonSerializerOptions
                {
                    WriteIndented = true
                });

            File.WriteAllText(FilePath, json);
        }
        catch
        {
            // Ошибка сохранения не должна закрывать приложение
        }
    }
}