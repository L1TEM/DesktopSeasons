using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Canvas = System.Windows.Controls.Canvas;
using Image = System.Windows.Controls.Image;

namespace DesktopSeasons;

internal sealed class PetLegs
{
    private readonly MatrixTransform[] joints = new MatrixTransform[4];
    private readonly double length, reach, rise;
    internal Canvas Visual { get; }

    internal PetLegs(Image sprite, BitmapSource source, PetSpecies species)
    {
        Visual = new Canvas { Width = sprite.Width, Height = sprite.Height };
        RenderOptions.SetBitmapScalingMode(Visual, BitmapScalingMode.NearestNeighbor);
        double sx = sprite.Width / source.PixelWidth;
        double sy = sprite.Height / source.PixelHeight;
        if (sprite.Stretch == Stretch.Uniform) sx = sy = Math.Min(sx, sy);
        double left = (sprite.Width - source.PixelWidth * sx) / 2;
        double top = (sprite.Height - source.PixelHeight * sy) / 2;
        // Boundaries in source pixels, ordered from left to right.
        var (hip, bottom, edges) = species switch
        {
            PetSpecies.Cat => (110, 130, new[] {20, 50, 80, 100, 130}),
            PetSpecies.Dog => (394, 440, new[] {72, 142, 222, 315, 419}),
            _ => (43, 55, new[] {76, 91, 112, 136, 146})
        };
        length = (bottom - hip) * sy;
        reach = species == PetSpecies.Rat ? 2.7 : 4.1;
        rise = species == PetSpecies.Cat ? 3.8 : 2.8;
        double jointY = top + hip * sy;
        var body = new RectangleGeometry(new Rect(0, 0, sprite.Width, sprite.Height));
        var feet = new RectangleGeometry(new Rect(left + edges[0] * sx, jointY,
            (edges[4] - edges[0]) * sx, sprite.Height - jointY));
        sprite.Clip = new CombinedGeometry(GeometryCombineMode.Exclude, body, feet);
        sprite.Clip.Freeze();
        Visual.Children.Add(sprite);
        for (int i = 0; i < joints.Length; i++)
        {
            int x = edges[i];
            FrameworkElement leg;
            if (species == PetSpecies.Cat)
            {
                // Extend the orange coat into four short, dark-edged paws.
                var paw = new Canvas { Width = 20 * sx, Height = length, Background = System.Windows.Media.Brushes.Black };
                var fur = new System.Windows.Shapes.Rectangle
                {
                    Fill = new SolidColorBrush(System.Windows.Media.Color.FromRgb(253, 173, 86)),
                    Width = 14 * sx, Height = 14 * sy
                };
                Canvas.SetLeft(fur, 3 * sx);
                paw.Children.Add(fur);
                leg = paw;
                if (i == 1) x += 3;
                if (i == 3) x += 10;
            }
            else
            {
                int width = edges[i + 1] - x;
                var crop = new CroppedBitmap(source, new Int32Rect(x, hip, width, bottom - hip));
                crop.Freeze();
                leg = new Image { Source = crop, Width = width * sx, Height = length, Stretch = Stretch.Fill };
            }
            Canvas.SetLeft(leg, left + x * sx);
            Canvas.SetTop(leg, jointY);
            leg.RenderTransform = joints[i] = new MatrixTransform();
            Visual.Children.Add(leg);
        }
    }

    internal void Pose(double phase, double amount, double direction, double tuck, double lag)
    {
        for (int i = 0; i < joints.Length; i++)
        {
            // Diagonal pairs alternate. The top of each leg stays attached.
            double t = phase + (i is 1 or 2 ? Math.PI : 0) + (i >= 2 ? lag : 0);
            double swing = Math.Max(0, Math.Cos(t));
            double dx = direction * reach * amount * Math.Sin(t) + (i < 2 ? 1 : -1) * tuck * 2;
            double up = rise * amount * swing * swing + length * .35 * tuck;
            joints[i].Matrix = new Matrix(1, 0, dx / length, 1 - up / length, 0, 0);
        }
    }
}
