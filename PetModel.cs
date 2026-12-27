using System.Windows;
using System.Windows.Media;
using Point = System.Windows.Point;

namespace DesktopSeasons;

// The root sits at the floor under the middle of the spine. Coordinates are DIPs.
internal readonly record struct PetPose(
    double Time, double Facing, double Phase, double Stride, double Gait, double Run, double Travel,
    double TailPhase, double Jump, double Tuck, double Crouch, double Rest, double Stretch,
    double Sniff, double Groom, double Shake, double Blink, double Twitch, double Turn, double TurnFrom,
    double Attention = 0, double Gaze = 0, double Joy = 0);

// A Joint instances a shared, immutable drawing in the retained WPF scene.
internal sealed class Joint
{
    private Matrix last = Matrix.Identity;
    private readonly MatrixTransform transform = new();

    internal Joint(DrawingGroup parent, Drawing drawing)
    {
        var group = new DrawingGroup { Transform = transform };
        group.Children.Add(drawing);
        parent.Children.Add(group);
    }

    private void SetMatrix(Matrix value)
    {
        // Avoid boxing and invalidating the visual when a part holds its pose.
        if (last == value) return;
        transform.Matrix = last = value;
    }

    internal void Place(double x, double y, double width, double height, double angle = 0)
    {
        var (s, c) = angle == 0 ? (0d, 1d) : Math.SinCos(angle);
        SetMatrix(new Matrix(width * c, width * s, -height * s, height * c, x, y));
    }

    internal void Link(Point a, Point b, double thickness, double overlap)
        => Link(new Segment(a, b), thickness, overlap);

    internal void Link(in Segment bone, double thickness, double overlap)
    {
        Vector span = bone.Line + overlap * bone.Axis;
        SetMatrix(new Matrix(span.X, span.Y, -bone.Axis.Y * thickness, bone.Axis.X * thickness,
            bone.Center.X, bone.Center.Y));
    }
}

// Outline and fill share the same endpoints and unit direction.
internal readonly struct Segment
{
    internal readonly Vector Line, Axis;
    internal readonly Point Center;

    internal Segment(Point a, Point b)
    {
        Line = b - a;
        double length = Line.Length;
        Axis = length > .001 ? Line / length : new Vector(1, 0);
        Center = new Point((a.X + b.X) * .5, (a.Y + b.Y) * .5);
    }
}

internal sealed class PetModel : FrameworkElement
{
    private readonly DrawingGroup scene = new();
    private readonly PetSpecies species;
    private readonly double halfSpan, backHeight, depth, widthAtRest;
    private readonly Joint hindBody, chest, bib;
    private readonly PetHead head;
    private readonly PetTail tail;
    private readonly PetLeg[] legs = new PetLeg[4];

    internal PetModel(PetSpecies species, double width, double height)
    {
        this.species = species;
        Width = width;
        Height = height;
        UseLayoutRounding = false;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear);
        scene.Transform = new TranslateTransform(width / 2, height);
        var art = species switch
        {
            PetSpecies.Cat => PetSprite.Cat.Value,
            PetSpecies.Dog => PetSprite.Dog.Value,
            _ => PetSprite.Rat.Value
        };
        (halfSpan, backHeight, depth, widthAtRest) = species switch
        {
            PetSpecies.Cat => (16.5, 23.0, 25.0, 62.0),
            PetSpecies.Dog => (13.5, 24.5, 28.0, 54.0),
            _ => (18.5, 23.0, 31.0, 62.0)
        };

        // Depth order is fixed. Back limbs are shaded, near limbs overlap the flank.
        tail = new PetTail(scene, art, species);
        legs[0] = new PetLeg(scene, art, species, false, false);
        legs[1] = new PetLeg(scene, art, species, true, false);
        hindBody = new Joint(scene, art.HindBody);
        chest = new Joint(scene, art.Chest);
        var forepaw = new DrawingGroup();
        legs[2] = new PetLeg(scene, art, species, false, true);
        legs[3] = new PetLeg(scene, art, species, true, true, forepaw);
        bib = new Joint(scene, species == PetSpecies.Cat ? art.Collar : art.Cream);
        head = new PetHead(scene, art, species);
        scene.Children.Add(forepaw);
    }

    protected override void OnRender(DrawingContext context) => context.DrawDrawing(scene);

    internal void Update(in PetPose pose)
    {
        double facing = pose.Facing;
        double phase = pose.Phase * Math.Tau;
        double strideBob = pose.Gait * (1 + pose.Run * .6);
        double breath = Math.Sin(pose.Time * (species == PetSpecies.Rat ? 5.2 : 2.8));
        double rest = pose.Rest;
        double reach = pose.Stretch;
        double bounce = Math.Cos(phase * 2) * strideBob;
        double counter = Math.Sin(phase) * strideBob;
        double baseY = -backHeight + pose.Crouch * 5 + pose.Turn * 2.1 + breath * (.35 + rest * .42);
        double pelvicY = baseY + 7 * rest - reach * 3 + bounce * .72 + counter * .66 + pose.Jump * 2;
        double shoulderY = baseY + 5.5 * rest + reach * 6.1 + pose.Sniff * 3.3 +
            bounce * .83 - counter * .68 - pose.Jump * 1.8;
        double spread = halfSpan + reach * 2.6 - rest * 2;
        var hip = new Point(-facing * spread, pelvicY);
        var shoulder = new Point(facing * spread, shoulderY);

        double gradient = (shoulderY - pelvicY) * facing / (2 * spread);
        double tilt = Math.Atan(gradient);
        double bodyWidth = widthAtRest - (1 - Math.Abs(facing)) * halfSpan * 1.25 + reach * 5;
        // The middle of the back can arch independently of the two girdles.
        double middleY = (shoulderY + pelvicY) * .5;
        double arch = -1.4 * reach - 1.6 * pose.Tuck - .8 * rest + .45 * bounce;
        double bodyHeight = depth - rest * 1.8 - reach * 1.6;
        bodyHeight = Math.Min(bodyHeight, -2 * (middleY + Math.Abs(gradient) * bodyWidth / 2 + 1));
        double slope = gradient * bodyWidth * .5;
        var spine = new Point(0, middleY + arch);
        double seam = 1.1 + Math.Abs(arch) * 1.25;
        hindBody.Link(new Point(-bodyWidth * .5, middleY - slope), spine, bodyHeight, seam);
        chest.Link(spine, new Point(bodyWidth * .5, middleY + slope), bodyHeight, seam);
        tail.Update(hip, pose);
        for (int i = 0; i < legs.Length; i++)
            legs[i].Update(i % 2 == 0 ? hip : shoulder, halfSpan, pose);

        if (species == PetSpecies.Cat)
            bib.Place(shoulder.X - facing * 3, shoulder.Y + 3.2, 33, 10, tilt);
        else if (species == PetSpecies.Dog)
            bib.Place(shoulder.X + facing * 3, shoulder.Y - 6, 13, 14, tilt);
        else
            bib.Place(shoulder.X + facing * 3, shoulder.Y + 4, 12, 6, tilt);

        head.Update(shoulder, pose, counter);
    }
}
