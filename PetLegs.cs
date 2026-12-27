using System.Windows;
using System.Windows.Media;
using Point = System.Windows.Point;

namespace DesktopSeasons;

internal sealed class PetLeg
{
    private readonly Joint upper, lower, wrist, paw, elbow, shin, ankle, thigh;
    private readonly Joint? haunch;
    private double lastFootX, correction;
    private bool planted;
    private readonly PetSpecies species;
    private readonly bool front, near;
    private readonly double thickness, footWidth, footHeight, clearance;

    internal PetLeg(DrawingGroup scene, PetSprite art, PetSpecies species, bool front, bool near,
        DrawingGroup? forepaw = null)
    {
        this.species = species;
        this.front = front;
        this.near = near;
        (thickness, footWidth, footHeight, clearance) = species switch
        {
            PetSpecies.Cat => (9.5, 12.5, 6.5, 5.3),
            PetSpecies.Dog => (8.8, 11.0, 6.8, 5.4),
            _ => (4.8, 8.5, 3.2, 3.2)
        };
        upper = new Joint(scene, art.Ink);
        lower = new Joint(scene, art.Ink);
        wrist = new Joint(forepaw ?? scene, art.Ink);
        thigh = new Joint(scene, near ? art.Fur : art.Far);
        elbow = new Joint(scene, near ? art.Fur : art.Far);
        shin = new Joint(scene, near ? art.Shade : art.Far);
        if (near) haunch = new Joint(scene, art.Haunch);
        ankle = new Joint(forepaw ?? scene, species == PetSpecies.Rat ? art.Tail : near ? art.Fur : art.Far);
        paw = new Joint(forepaw ?? scene, near ? art.Paw : art.FarPaw);
    }

    internal void Update(Point root, double halfSpan, in PetPose pose)
    {
        double lead = species switch
        {
            PetSpecies.Cat => .21,
            PetSpecies.Dog => .14 * (1 - pose.Run),
            _ => .19
        };
        // Walk: four separate contacts. Trot: opposite diagonal pairs land together.
        double phase = pose.Phase + (front == near ? 0 : .5) + (front ? lead : 0);
        phase -= Math.Floor(phase);
        double stance = .58 - .12 * pose.Run;
        double travel = stance * .5 - phase;
        double lift = 0, toeRoll = 0;
        if (phase > stance)
        {
            double swing = (phase - stance) / (1 - stance);
            var (sin, cos) = Math.SinCos(Math.Tau * swing);
            travel += swing - sin / Math.Tau;
            lift = (1 - cos) * .5;
            toeRoll = sin * lift * .45;
        }

        double facing = pose.Facing;
        double side = near ? -1 : 1;
        double offset = front ? halfSpan : -halfSpan;
        double stanceWidth = species == PetSpecies.Rat ? 3.8 : 4.8;
        double reach = front ? 9 * pose.Stretch + 4 * pose.Rest : -2 * pose.Stretch + 4 * pose.Rest;
        double tuck = (front ? -1 : 1) * pose.Tuck;
        double wash = front && (near || species == PetSpecies.Rat) ? pose.Groom : 0;
        double swingX = pose.Gait * pose.Stride * travel;
        double footX = facing * (offset + reach + swingX + 6 * tuck + (species == PetSpecies.Cat ? 10 : 22) * wash)
            + side * (stanceWidth + 4 * pose.Turn);
        // Hold the contact in screen space while the cadence changes. Carry
        // the residual into the next swing and release it before touchdown.
        bool walking = pose.Gait > .01 && pose.Tuck == 0 && pose.Turn == 0;
        bool contact = walking && phase <= stance;
        if (contact && planted)
            correction = Math.Clamp(lastFootX - pose.Travel - footX, -2.5, 2.5);
        else if (!walking || contact)
            correction = 0;
        double release = Math.Max(0, (phase - stance) / (1 - stance));
        footX += correction * pose.Gait * (1 - release * release * (3 - 2 * release));
        planted = contact;
        lastFootX = footX;

        double footLift = pose.Gait * lift * clearance * (1 + .35 * pose.Run) +
            8 * pose.Tuck + wash * (species == PetSpecies.Cat ? 22 : 11) +
            pose.Turn * (1 + 1.5 * (near ? 1 : -1) * facing);
        double footAngle = facing * (toeRoll * pose.Gait - .64 * wash + .42 * pose.Tuck);
        double toeClearance = Math.Abs(Math.Sin(footAngle)) * footWidth * .5;
        double footY = -footHeight * .5 - Math.Max(toeClearance, footLift);

        root.X += side * (stanceWidth * .66 + pose.Turn * 3);
        root.Y += front ? 2 : 0;
        var heel = new Point(footX - facing * footWidth * .21, footY - footHeight * .23);
        var hock = new Point(heel.X + facing * (front ? .8 : -2.4) - swingX * facing * .15,
            heel.Y - Math.Clamp((heel.Y - root.Y) * .29, 1, 5.3));

        // Solve the upper two links about their midpoint. Front elbows bend
        // backwards, hind knees forwards. Limit reach before the knee straightens.
        Vector axis = hock - root;
        double distance = Math.Max(.001, axis.Length);
        double bone = front ? 8.2 : 9.7;
        double bend = Math.Sqrt(Math.Max(1, bone * bone - distance * distance * .25));
        double fold = Math.Min(bend, distance * .48 + 1) * facing * (front ? -1 : 1);
        Point joint = root + axis * .5 + new Vector(axis.Y, -axis.X) * (fold / distance);
        double thick = thickness * (near ? 1 : .9);
        joint.Y = Math.Min(joint.Y, heel.Y - thick * .58);
        if (wash > 0)
        {
            // The elbow stays low while the wrist folds toward the muzzle.
            Point folded = new(root.X - facing * 3, root.Y + 7);
            joint += (folded - joint) * wash;
            hock += (heel - hock + new Vector(-facing * 3, 3)) * wash;
        }
        double muscle = thick * (front ? 1 : 1.34);
        var upperBone = new Segment(root, joint);
        var lowerBone = new Segment(joint, hock);
        var pawBone = new Segment(hock, heel);
        upper.Link(upperBone, muscle + 1.4, thick * .58);
        lower.Link(lowerBone, thick + 1, thick * .59);
        wrist.Link(pawBone, thick * .85 + 1, thick * .58);
        thigh.Link(upperBone, muscle - .9, thick * .82);
        elbow.Place(joint.X, joint.Y, thick * .9, thick * .96);
        shin.Link(lowerBone, thick - 1.1, thick * .32);
        haunch?.Place(root.X, root.Y + 1, muscle * 1.38, muscle * 1.21);
        ankle.Link(pawBone, thick * .66, thick * .45);
        paw.Place(footX, footY, footWidth, footHeight, footAngle);
    }
}

internal sealed class PetTail
{
    private readonly Joint[] outline, fill;
    private readonly PetSpecies species;

    internal PetTail(DrawingGroup scene, PetSprite art, PetSpecies species)
    {
        this.species = species;
        int count = species switch { PetSpecies.Rat => 15, PetSpecies.Cat => 10, _ => 8 };
        outline = new Joint[count];
        fill = new Joint[count];
        for (int i = 0; i < count; i++) outline[i] = new Joint(scene, art.Ink);
        for (int i = 0; i < count; i++)
        {
            var color = species switch
            {
                PetSpecies.Cat when i is 2 or 5 or 8 => art.TailShade,
                PetSpecies.Dog when i >= count - 2 => art.Cream,
                PetSpecies.Rat when i % 4 == 0 => art.TailShade,
                _ => art.Tail
            };
            fill[i] = new Joint(scene, color);
        }
    }

    internal void Update(Point hip, in PetPose pose)
    {
        double facing = pose.Facing;
        double phase = pose.TailPhase;
        Point start = new(hip.X - facing * 7, hip.Y - 1);
        Point prev = start;
        double edge = species == PetSpecies.Rat ? .9 : 2.5;
        double curl = species == PetSpecies.Cat ? .24 * Math.Sin(phase * .46) : 0;
        for (int i = 0; i < fill.Length; i++)
        {
            double t = (i + 1.0) / fill.Length;
            double width;
            Point next;
            switch (species)
            {
                case PetSpecies.Cat:
                    // The curl propagates from the base to the tip.
                    double angle = .18 + 1.56 * t + .68 * Math.Sin(phase - 2.6 * t) - pose.Rest * 1.12 -
                                   pose.Jump * .86 + curl * t;
                    width = 8.7 - 2.1 * t;
                    var (s, c) = Math.SinCos(angle);
                    next = new Point(prev.X - facing * 3.85 * c, Math.Min(-6, prev.Y - 3.85 * s));
                    break;
                case PetSpecies.Dog:
                    double wag = (.56 + .18 * pose.Gait) * Math.Sin(phase - 2.6 * t);
                    double pitch = .42 + t * 1.18 + wag - pose.Rest * .75;
                    width = 7.4 + 4.5 * Math.Sin(t * Math.PI) - 2.6 * t;
                    var (sinPitch, cosPitch) = Math.SinCos(pitch);
                    next = new Point(prev.X - facing * 3.4 * cosPitch, prev.Y - 3.4 * sinPitch);
                    break;
                default:
                    // Heavy base and a trailing tip that skims the floor.
                    width = 4.6 - t * 3.1;
                    double ground = -3.4 - width * .5 - pose.Jump * 4;
                    double settle = Math.Min(1, t * 2.35);
                    settle = 1 - (1 - settle) * (1 - settle);
                    double curve = Math.Sin(phase - t * 4.4) * t;
                    double trail = Math.Clamp(facing + pose.Turn * t * .45 * pose.TurnFrom, -1, 1);
                    next = new Point(start.X - trail * (66 * t - 3 * curve),
                        start.Y + (ground - start.Y) * settle + 2.3 * curve - pose.Turn * t * 10);
                    break;
            }
            var segment = new Segment(prev, next);
            outline[i].Link(segment, width + edge, width * .6 + edge);
            fill[i].Link(segment, width, width * .62);
            prev = next;
        }
    }
}
