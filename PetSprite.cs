using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Color = System.Windows.Media.Color;

namespace DesktopSeasons;

// Pixel maps in the original pets' palettes. Each part is built once, then shared
// by the moving joints. Each layer has a normalized local coordinate system.
internal sealed class PetSprite
{
    internal static readonly Lazy<PetSprite> Cat = new(() => new PetSprite(PetSpecies.Cat));
    internal static readonly Lazy<PetSprite> Dog = new(() => new PetSprite(PetSpecies.Dog));
    internal static readonly Lazy<PetSprite> Rat = new(() => new PetSprite(PetSpecies.Rat));

    private readonly Dictionary<char, uint> palette;
    internal readonly Drawing HindBody, Chest, Head, Ear, Paw, FarPaw, Muzzle, Eye, Nose, Collar, Haunch;
    internal readonly Drawing Ink, Fur, Shade, Far, Cream, Rose, Tail, TailShade;

    private PetSprite(PetSpecies species)
    {
        // Outline, coat, highlights, midtone, far legs, toes, bib, ear, tail, tail shadow.
        uint[] colors = species switch
        {
            PetSpecies.Cat => [0x231922, 0xFFAB52, 0xFFCC78, 0xF47E20, 0xBB5526, 0xFFF0CE, 0xFFF5DC, 0xF47E77, 0xFFAC51, 0xE56B19],
            PetSpecies.Dog => [0x71221D, 0xFF9612, 0xFFBD54, 0xF06A19, 0xBA441C, 0xFFCF84, 0xFFE0A7, 0xEF7961, 0xFFA01D, 0xE9621E],
            _ => [0x252835, 0x56606A, 0x78838D, 0x414754, 0x383845, 0xEDB0A3, 0xABB1B6, 0xD18B89, 0xD39B92, 0xA5706D]
        };
        palette = new Dictionary<char, uint>
        {
            ['.'] = 0, ['x'] = 0xFF191721, ['w'] = 0xFFFFFFFF, ['r'] = 0xFFAC1940,
            ['R'] = 0xFFEE4057, ['g'] = 0xFFFFCF57
        };
        const string keys = "#fhsvpcatd";
        for (int i = 0; i < keys.Length; i++) palette[keys[i]] = 0xFF000000 | colors[i];
        Ink = Block('#');
        Fur = Block('f');
        Shade = Block('s');
        Far = Block('v');
        Cream = Block('c');
        Rose = Block('a');
        Tail = Block('t');
        TailShade = Block('d');
        Eye = Pixels("xxxx", "xwxx", "xxxx", "xxxx", ".xx.");
        Nose = Pixels(".xxx.", "xxxxx", ".xxx.", "..x..");
        FarPaw = species == PetSpecies.Rat
            ? Pixels("vvdd..", "ddddaa", ".ddada")
            : Pixels(".vvvv.", "#vvvv#", "#svvs#", "#svsv#", ".####.");
        Haunch = Pixels("..fff..", ".fffff.", "fffffff", "fffffff", "sffffff", ".sffff.", "..ssf..");
        Collar = Pixels("rrrrrrrrrrrrr", "RRRRRRRRRRRRr", "rrrrrrrrrrrrr", ".....#gg#....", ".....#hg#....", "......##.....");

        switch (species)
        {
            case PetSpecies.Cat:
                (HindBody, Chest) = SplitBody(
                    "....##################....",
                    "..##hffffssfffsfffffff##..",
                    ".#hhfffffssfffsfffffffff#.",
                    "#hffffsffssfffsffffffffff#",
                    "#fffffsfffsffffffffffffff#",
                    "#fffffsffffffffffffffffff#",
                    "#fffffffffffffffffffffffh#",
                    "#ffffffffffffffffffhhhhhh#",
                    ".#sfffffffffffffhhhhhhhs#.",
                    "..##ssfffffffhhhhhhsss##..",
                    "....##################....");
                Head = Pixels(
                    ".....##########.....",
                    "...##hhfssssfhh##...",
                    "..#hhfffssssfffhh#..",
                    "..#hfffffssfffffh#..",
                    ".#ffffffffffffffff#.",
                    ".#sffffffffffffffs#.",
                    "#fssffffffffffffssf#",
                    "#ffffffffffffffffff#",
                    "#ffffffffffffffffff#",
                    "#ffffffffffffffffff#",
                    ".#shffffffffffffhs#.",
                    ".#sshhffffffffhhss#.",
                    "..##sshhffffhhss##..",
                    "....############....");
                Ear = Pixels(
                    ".##.....",
                    ".#h#....",
                    ".#fh#...",
                    ".#fah#..",
                    ".#faaf#.",
                    "#hfaaff#",
                    "#hfffff#",
                    "#fffffff");
                Paw = Pixels(".ssff.", "#ffff#", "#hhhp#", "#ppsp#", ".####.");
                Muzzle = Pixels(".cc...cc.", "ccccccccc", "ccccxcccc", "ccxcxcxcc", ".ccxcxcc.", "..ccccc..");
                break;
            case PetSpecies.Dog:
                (HindBody, Chest) = SplitBody(
                    "...################...",
                    "..#hfffffffffffffff#..",
                    ".#hfffffffffffffffhh#.",
                    "#hfffffffffffffffffff#",
                    "#fffffffffffffffffffh#",
                    "#ffffffffffffffffffhh#",
                    "#sffffffffffffffffhhc#",
                    "#sfffffffffffffffhhcc#",
                    "#ssfffffffffffffhhccc#",
                    ".#ssfffffffhhhhhhccc#.",
                    "..###sssshhhhssss###..",
                    ".....############.....");
                Head = Pixels(
                    ".....#######.....",
                    "...##hfffffh##...",
                    "..#hhfffffffhh#..",
                    ".#hfffffffffffh#.",
                    ".#fffffffffffff#.",
                    "#sfffffffffffffs#",
                    "#fffffffffffffff#",
                    "#fffffffffffffff#",
                    "#fhccfffffffcchf#",
                    "#hccccfffffcccch#",
                    "#hccccchhhccccch#",
                    ".#ccccccccccccc#.",
                    "..##ccccccccc##..",
                    "....#########....");
                Ear = Pixels(
                    "..###...",
                    ".#hs#...",
                    ".#hfs#..",
                    "#hfas#..",
                    "#hfaas#.",
                    "#fsaas#.",
                    "#fsffs#.",
                    "#fffffff");
                Paw = Pixels(".sfff..", "#fffff#", "#ffhhp#", "#hppsp#", ".#####.");
                Muzzle = Pixels("..ccccc..", ".ccccccc.", "ccccccccc", "cxccxccxc", ".cxxxxxc.", "..ccccc..");
                break;
            default:
                (HindBody, Chest) = SplitBody(
                    "......#########.........",
                    "....##hhhhhhhhh###......",
                    "...#hhfffffffffhhh##....",
                    "..#hffffffffffffffhh#...",
                    ".#hfffffffffffffffffh#..",
                    ".#fffffffffffffffffffh#.",
                    "#hffffffffffffffffffff#.",
                    "#ffffffffffffffffffffff#",
                    "#sfffffffffffffffffffff#",
                    "#ssffffffffffffffffffff#",
                    ".#ssffffffffffffffffffs#",
                    ".#ssfffffhhhhhhhhhhhhh#.",
                    "..##ssshhccccccchhss##..",
                    "....################....");
                Head = Pixels(
                    "....#######....",
                    "..##hhffffh##..",
                    ".#hhffffffffh#.",
                    ".#fffffffffff#.",
                    "#fffffffffffff#",
                    "#fffffffffffff#",
                    "#fffffffffffff#",
                    "#sffffffffffhh#",
                    ".#ssffffhhccc#.",
                    "..##hhhhccc##..",
                    "....#######....");
                Ear = Pixels("..####..", ".#hhhh#.", "#haaaah#", "#haappa#", "#haappa#", ".#haaah#", "..#hhhf#", "...ffff.");
                Paw = Pixels("ssaaa..", "appppp.", ".ppapap", "..ddddd");
                Muzzle = Pixels("####......", "ffhh###...", "ffffffh##.", "fffffffff#", "hhffffffh#", "ccccchhh#.", "########..");
                Nose = Pixels(".aa.", "appa", "aaaa", ".dd.");
                break;
        }
    }

    private (Drawing Hind, Drawing Chest) SplitBody(params string[] rows)
    {
        var rear = new string[rows.Length];
        var front = new string[rows.Length];
        for (int i = 0; i < rows.Length; i++)
        {
            int middle = rows[i].Length / 2;
            rear[i] = rows[i][..middle];
            front[i] = rows[i][middle..];
        }
        return (Pixels(rear), Pixels(front));
    }

    private GeometryDrawing Block(char code)
    {
        uint rgb = palette[code];
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        var drawing = new GeometryDrawing(brush, null, new RectangleGeometry(new Rect(-.5, -.5, 1, 1)));
        drawing.Freeze();
        return drawing;
    }

    private ImageDrawing Pixels(params string[] rows)
    {
        // Supersample each logical pixel to retain crisp steps during small rotations.
        const int scale = 4;
        int width = rows[0].Length * scale;
        int height = rows.Length * scale;
        var pixels = new uint[width * height];
        for (int y = 0; y < height; y++)
        {
            string row = rows[y / scale];
            if (row.Length * scale != width) throw new InvalidOperationException($"Invalid pixel row: {row}");
            for (int x = 0; x < width; x++) pixels[y * width + x] = palette[row[x / scale]];
        }
        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, width * 4);
        bitmap.Freeze();
        var drawing = new ImageDrawing(bitmap, new Rect(-.5, -.5, 1, 1));
        drawing.Freeze();
        return drawing;
    }
}
