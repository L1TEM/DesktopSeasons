using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Canvas = System.Windows.Controls.Canvas;
using Image = System.Windows.Controls.Image;

namespace DesktopSeasons;

internal sealed class PetLegs
{
    private readonly MatrixTransform[] joints = new MatrixTransform[4];
    private readonly MatrixTransform tail = new();
    private readonly PetSpecies species;
    private readonly double scaleX, scaleY, length, rise;
    internal Canvas Visual { get; }
    internal double Ground { get; }

    internal PetLegs(Image sprite, BitmapSource source, PetSpecies species)
    {
        this.species = species;
        int width = source.PixelWidth, height = source.PixelHeight;
        scaleX = sprite.Width / width;
        scaleY = sprite.Height / height;
        if (sprite.Stretch == Stretch.Uniform)
            scaleX = scaleY = Math.Min(scaleX, scaleY);

        Visual = new Canvas { Width = sprite.Width, Height = sprite.Height, UseLayoutRounding = false };
        var model = new Canvas
        {
            Width = width, Height = height,
            RenderTransform = new ScaleTransform(scaleX, scaleY)
        };
        Canvas.SetLeft(model, (sprite.Width - width * scaleX) / 2);
        Canvas.SetTop(model, (sprite.Height - height * scaleY) / 2);
        Visual.Children.Add(model);
        RenderOptions.SetBitmapScalingMode(model, BitmapScalingMode.Linear);

        // All cuts use original pixel coordinates. The tail hinges along its attached edge.
        var (hip, bottom, edges, tailRect) = species switch
        {
            PetSpecies.Cat => (110, 130, new[] {20, 51, 82, 110}, new Int32Rect(120, 40, 40, 50)),
            PetSpecies.Dog => (394, 440, new[] {72, 142, 222, 315, 419}, new Int32Rect(300, 100, 175, 87)),
            _ => (43, 55, new[] {76, 91, 112, 136, 146}, new Int32Rect(0, 40, 65, 18))
        };
        Ground = Canvas.GetTop(model) + bottom * scaleY;
        length = bottom - hip;
        rise = species switch { PetSpecies.Cat => 4.1, PetSpecies.Dog => 3.2, _ => 2.6 };

        // Use disjoint source regions so fractional movement cannot expose the old
        // silhouette along an antialiased clip. Keep the cat's belly behind the legs.
        int bodyBottom = species == PetSpecies.Cat ? 120 : hip;
        if (species == PetSpecies.Rat)
        {
            AddPart(new Int32Rect(65, 0, width - 65, hip), Transform.Identity);
        }
        else
        {
            int hinge = tailRect.Y + tailRect.Height;
            AddPart(new Int32Rect(0, 0, tailRect.X, hinge), Transform.Identity);
            AddPart(new Int32Rect(0, hinge, width, bodyBottom - hinge), Transform.Identity);
        }
        AddPart(tailRect, tail);
        for (int i = 0; i < joints.Length; i++)
        {
            joints[i] = new MatrixTransform();
            if (species == PetSpecies.Cat)
            {
                // Use the intact central paw as the template for both pairs.

                AddPart(new Int32Rect(60, hip, 20, bottom - hip), joints[i], edges[i]);
            }
            else
            {
                AddPart(new Int32Rect(edges[i], hip, edges[i + 1] - edges[i], bottom - hip), joints[i]);
            }
        }

        void AddPart(Int32Rect area, Transform transform, int? left = null)
        {
            var crop = new CroppedBitmap(source, area);
            crop.Freeze();
            var part = new Image
            {
                Source = crop, Width = area.Width, Height = area.Height,
                Stretch = Stretch.Fill, RenderTransform = transform
            };
            Canvas.SetLeft(part, left ?? area.X);
            Canvas.SetTop(part, area.Y);
            model.Children.Add(part);
        }
    }

    internal void Pose(double phase, double amount, double strideLength, double tuck,
                       double lag, double tailPhase, double groom)
    {
        double direction = species == PetSpecies.Rat ? 1 : -1;
        for (int i = 0; i < joints.Length; i++)
        {
            // A planted foot travels backwards at ground speed. During the swing
            // the sinusoidal correction brings it forward with continuous velocity.
            double cycle = phase + (i is 1 or 2 ? .5 : 0) + (i >= 2 ? lag : 0);
            cycle -= Math.Floor(cycle);
            double forward = .25 - cycle;
            double lift = 0;
            if (cycle > .5)
            {
                double swing = (cycle - .5) * 2;
                var (sin, cos) = Math.SinCos(Math.Tau * swing);
                forward += swing - sin / Math.Tau;
                lift = (1 - cos) * .5;
            }
            double dx = direction * strideLength * amount * forward + (i < 2 ? 2 : -2) * tuck;
            double up = rise * amount * lift + length * scaleY * .38 * tuck;
            if (i == (species == PetSpecies.Rat ? 3 : 0))
            {
                up += groom * length * scaleY * .48;
                dx += direction * groom * 2;
            }
            joints[i].Matrix = new Matrix(1, 0, dx / (length * scaleX),
                1 - up / (length * scaleY), 0, 0);
        }

        double wave = Math.Sin(tailPhase) * (.55 + .45 * amount);
        tail.Matrix = species switch
        {
            PetSpecies.Cat => new Matrix(1, 0, .17 * wave, 1, -8.5 * wave, 0),
            PetSpecies.Dog => new Matrix(1, 0, .32 * wave, 1, -27.84 * wave, 0),
            _ => new Matrix(1, .055 * (1 + wave), 0, 1, 0, -3.575 * (1 + wave))
        };
    }
}
