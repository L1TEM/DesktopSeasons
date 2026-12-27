using System.Windows;
using System.Windows.Media;
using Point = System.Windows.Point;

namespace DesktopSeasons;

internal sealed class PetHead
{
    private readonly PetSpecies species;
    private readonly Joint neck, leftEar, rightEar, leftEye, rightEye, muzzle, nose, tongue;
    private readonly MatrixTransform poseTransform = new();
    private readonly Joint[] whiskers;
    private readonly double width, height;

    internal PetHead(DrawingGroup scene, PetSprite art, PetSpecies species)
    {
        this.species = species;
        (width, height) = species switch
        {
            PetSpecies.Cat => (57, 39),
            PetSpecies.Dog => (45, 37),
            _ => (32, 23)
        };

        neck = new Joint(scene, art.Fur);
        var face = new DrawingGroup { Transform = poseTransform };
        scene.Children.Add(face);
        leftEar = new Joint(face, art.Ear);
        rightEar = new Joint(face, art.Ear);
        var skull = new Joint(face, art.Head);
        skull.Place(0, 0, width, height);
        muzzle = new Joint(face, art.Muzzle);
        leftEye = new Joint(face, art.Eye);
        rightEye = new Joint(face, art.Eye);
        tongue = new Joint(face, art.Rose);
        nose = new Joint(face, art.Nose);
        whiskers = new Joint[species == PetSpecies.Dog ? 0 : 4];
        for (int i = 0; i < whiskers.Length; i++)
            whiskers[i] = new Joint(face, species == PetSpecies.Rat ? art.Cream : art.Ink);
    }

    internal void Update(Point shoulder, in PetPose pose, double counter)
    {
        bool rat = species == PetSpecies.Rat;
        bool dog = species == PetSpecies.Dog;
        double facing = pose.Facing;
        double sniff = pose.Sniff;
        double groom = pose.Groom;
        double bob = Math.Sin(pose.Time * (rat ? 21 : 13));
        double nod = pose.Stretch * 4 + sniff * (rat ? 2.2 : 12.5) + groom * 3.5 + pose.Rest * (rat ? 0 : 4.5);
        double x = shoulder.X + facing * ((rat ? 9 : dog ? 2 : 1) + sniff * 6 + pose.Stretch * 4)
            + pose.Shake * 2.8;
        double y = shoulder.Y - (rat ? -1 : dog ? 18 : 20) + nod +
            counter * .5 + bob * (sniff * .88 + groom * .7);
        if (rat) y -= 3 * pose.Crouch + 3.5 * pose.Stretch;
        double angle = facing * ((rat ? .15 : .24) * sniff + .14 * pose.Stretch + .21 * groom +
            .018 * counter - pose.Jump * .12) + .18 * pose.Shake;
        x += pose.Gaze * 2.4;
        y -= pose.Attention * (rat ? 2.5 : 3.4) + pose.Joy * (2 + 1.3 * bob);
        angle += pose.Gaze * (dog ? .23 : .12) - facing * pose.Joy * .12;
        var (s, c) = Math.SinCos(angle);
        // Keep the muzzle and whiskers clear of the taskbar at the lowest nod.
        double reach = rat ? 29 : width * .5;
        y = Math.Min(y, -height * .5 - reach * Math.Abs(s) - .8);
        poseTransform.Matrix = new Matrix(c, s, -s, c, x, y);
        neck.Link(shoulder, new Point(x, y), width * .43, 2);

        double earSize = rat ? 13 : dog ? 16 : 20;
        double spread = width * (rat ? .28 : dog ? .24 : .31);
        double earY = -height * (rat ? .4 : .51);
        double flop = pose.Twitch * .43 + .045 * counter + .29 * pose.Jump;
        double sway = pose.Shake * .3;
        leftEar.Place(-spread, earY + pose.Twitch * 2, earSize, earSize, -.06 - flop + sway);
        rightEar.Place(spread, earY, -earSize, earSize, .06 + .4 * flop + sway);

        double gaze = facing * width * (rat ? .34 : .105) + pose.Gaze * (rat ? 1 : 2);
        double gap = width * (rat ? .20 : .195);
        double open = (1 - pose.Joy * (dog ? .48 : .95)) * (1 - pose.Blink) * (1 - Math.Min(1, pose.Rest * 1.55)) * (1 - groom * .7);
        double eyeW = rat ? 4.1 : dog ? 6.7 : 5.3;
        double eyeH = 1.5 + open * (rat ? 2.7 : dog ? 2.1 : 4);
        double eyeY = rat ? 1 : dog ? -1 : 1;
        double left = rat ? Math.Clamp(1 + facing * 1.5, 0, 1) : 1;
        double right = rat ? Math.Clamp(1 - facing * 1.5, 0, 1) : 1;
        leftEye.Place(gaze - gap, eyeY, eyeW * left, eyeH, -.05);
        rightEye.Place(gaze + gap, eyeY, eyeW * right, eyeH, .05);

        double noseX = facing * (rat ? 20 : dog ? 11 : 7);
        double noseY = (rat ? 6 : dog ? 6.5 : 8) + sniff * bob * .65;
        if (rat)
            muzzle.Place(facing * 12.5, 6, 18 * facing, 11);
        else
            muzzle.Place(noseX * .84, noseY + 3.2, dog ? 25 : 19, dog ? 15 : 12);
        double tongueLength = dog
            ? (1 - pose.Rest) * (2 + 3.5 * pose.Run + 3 * pose.Joy + Math.Sin(pose.Time * 7))
            : rat ? 0 : groom * (2 + 2 * Math.Sin(pose.Time * 12));
        tongue.Place(noseX * .84, noseY + 7 + tongueLength / 2, 4.5, tongueLength);
        nose.Place(noseX, noseY, rat ? 5 : dog ? 8.5 : 4.7, rat ? 4 : dog ? 6 : 3.6);

        for (int i = 0; i < whiskers.Length; i++)
        {
            double side = i < 2 ? -1 : 1;
            double row = i % 2 == 0 ? -1 : 1;
            double length = rat ? 8 : 9;
            double flick = .05 * Math.Sin(pose.Time * 4 + row) + .07 * sniff * bob;
            whiskers[i].Place(noseX + side * (rat ? 4 : 14), noseY + 2.6 + row * 2.2,
                length, rat ? .85 : 1.1, side * (row * .20 + flick));
        }
    }
}
