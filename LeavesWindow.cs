using Color = System.Windows.Media.Color;

namespace DesktopSeasons;

public sealed class LeavesWindow : FoliageWindow
{
    private static readonly Palette Artwork = new([
        Color.FromRgb(218, 150, 48),
        Color.FromRgb(238, 100, 43),
        Color.FromRgb(177, 70, 42),
        Color.FromRgb(202, 177, 62),
        Color.FromRgb(139, 91, 47)
    ], WeatherArtwork.Leaf);

    public LeavesWindow() : base(Artwork, leaves: true) { }
    public int LeavesStyle { get => WeatherStyle; set => WeatherStyle = value; }
}
