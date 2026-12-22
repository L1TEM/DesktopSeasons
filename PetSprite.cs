using System.IO;
using System.Windows.Media.Imaging;

namespace DesktopSeasons;

internal static class PetSprite
{
    internal static BitmapImage? Load(string file)
    {
        try
        {
            var uri = new Uri($"pack://application:,,,/Wseasons;component/Assets/{file}");
            using var stream = System.Windows.Application.GetResourceStream(uri)?.Stream;
            if (stream != null) return Decode(stream);
        }
        catch (Exception ex) when (ex is IOException or NotSupportedException or FormatException or ArgumentException)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }

        foreach (var root in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
        foreach (var path in new[] { Path.Combine(root, "Assets", file), Path.Combine(root, file) })
        {
            if (!File.Exists(path)) continue;
            try
            {
                using var stream = File.OpenRead(path);
                return Decode(stream);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or FormatException or ArgumentException)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
        }
        return null;
    }

    private static BitmapImage Decode(Stream stream)
    {
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        bitmap.Freeze();
        return bitmap;
    }
}
