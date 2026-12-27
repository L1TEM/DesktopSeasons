using System;
using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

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
    [JsonPropertyName("ScpMacros")]
    [JsonConverter(typeof(GameBindingsConverter))]
    public Dictionary<GameAction, GameBinding> GameBindings { get; set; } = new();
    public bool BlockAltTab { get; set; }
    public bool AutoStart { get; set; }
    public int TargetFps { get; set; } = 60;
    public bool PetInteraction { get; set; } = true;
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
    public int CometStyle { get; set; } = 1;
    public int SakuraStyle { get; set; }
}

// Keep the other preferences when a saved command was removed or cannot be read.
internal sealed class GameBindingsConverter : JsonConverter<Dictionary<GameAction, GameBinding>>
{
    public override bool HandleNull => true;

    public override Dictionary<GameAction, GameBinding> Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var bindings = new Dictionary<GameAction, GameBinding>();
        using var data = JsonDocument.ParseValue(ref reader);
        if (data.RootElement.ValueKind != JsonValueKind.Object) return bindings;
        foreach (var item in data.RootElement.EnumerateObject())
        {
            if (!Enum.TryParse<GameAction>(item.Name, out var action) ||
                !Enum.IsDefined(action) || action.ToString() != item.Name) continue;
            try
            {
                if (item.Value.Deserialize<GameBinding>(options) is { } binding)
                    bindings[action] = binding;
            }
            catch (JsonException)
            {
                // A malformed entry must not reset unrelated commands.
            }
        }
        return bindings;
    }

    public override void Write(Utf8JsonWriter writer, Dictionary<GameAction, GameBinding> value, JsonSerializerOptions options)
        => JsonSerializer.Serialize(writer, value, options);
}

public static class SettingsManager
{
    private static readonly string FolderPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopSeasons");
    private static readonly string FilePath = Path.Combine(FolderPath, "settings.json");

    internal static bool FirstLaunchOfVersion()
    {
        var assembly = typeof(App).Assembly;
        var info = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>();
        // Ignore the source commit added by the SDK to the product version.
        string version = info?.InformationalVersion.Split('+')[0] ?? assembly.GetName().Version!.ToString();
        return MarkGreetingShown(FolderPath, version);
    }

    internal static bool MarkGreetingShown(string folder, string version)
    {
        try
        {
            string path = Directory.CreateDirectory(Path.Combine(folder, "Greetings")).FullName;
            using var marker = new FileStream(Path.Combine(path, version + ".seen"), FileMode.CreateNew, FileAccess.Write);
            return true;
        }
        catch (IOException) { return false; } // Already shown or storage unavailable.
        catch (UnauthorizedAccessException) { return false; }
    }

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
            loaded.CometStyle = Math.Clamp(loaded.CometStyle, 0, 2);
            if (loaded.ActiveWeather is not ("Snow" or "Rain" or "Leaves" or "Sakura" or "Comet"))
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

            File.WriteAllBytes(tempPath, JsonSerializer.SerializeToUtf8Bytes(settings, SaveOptions));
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
