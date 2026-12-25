using Color = System.Windows.Media.Color;

namespace DesktopSeasons;

public sealed class SakuraWindow : FoliageWindow
{
    private static readonly Palette Artwork = new([
        Color.FromRgb(255, 190, 211),
        Color.FromRgb(255, 218, 229),
        Color.FromRgb(238, 153, 187),
        Color.FromRgb(255, 174, 197),
        Color.FromRgb(250, 230, 237)
    ], WeatherArtwork.Petal);

    public SakuraWindow() : base(Artwork, leaves: false) { }
    public int SakuraStyle { get => WeatherStyle; set => WeatherStyle = value; }
}
