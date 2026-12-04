using System;
using System.Linq;
using System.Numerics;

namespace CritterWars.World;

public record Placement(bool Valid, string Reason, Box3 Box, double Cost);

// Signed world axes of the part's local X, Y and Z directions.
public readonly record struct PartOrientation(int X, int Y, int Z)
{
    public static readonly PartOrientation Identity = new(1, 2, 3);
    public PartOrientation Turn(int axis)
    {
        int Rotate(int v) => Math.Sign(v) * ((axis, Math.Abs(v)) switch
        {
            (1, 2) => 3, (1, 3) => -2, (2, 1) => -3, (2, 3) => 1,
            (3, 1) => 2, (3, 2) => -1, _ => Math.Abs(v)
        });
        return new(Rotate(X), Rotate(Y), Rotate(Z));
    }
    public Vector3 Transform(Vector3 p)
    {
        static Vector3 Unit(int v) => Math.Sign(v) * (Math.Abs(v) switch
            { 1 => Vector3.UnitX, 2 => Vector3.UnitY, _ => Vector3.UnitZ });
        return Unit(X) * p.X + Unit(Y) * p.Y + Unit(Z) * p.Z;
    }
}

public sealed partial class Simulation
{
    private void MoveGripHeight(Scorpion a, double input)
    {
        int direction = Math.Sign(input);
        if (direction == 0) { a.GripStopDirection = 0; return; }
        if (a.GripStopDirection == direction) return;
        a.GripStopDirection = 0;

        var held = a.Held!;
        var box = a.CarryBox();
        double from = a.GripHeight;
        double to = Math.Clamp(from + input * a.Profile.Size * Dt, 0, a.Reach);
        double offset = a.Height - box.H / 2;
        double low = Math.Min(from, to) + offset, high = Math.Max(from, to) + offset;
        bool landing = false;
        foreach (var b in Structure.Candidates(new(box.At.X, box.At.Y, (float)low - .001f),
                     new(box.Max.X, box.Max.Y, (float)high + .001f)))
        {
            var top = b.Box.Top;
            if (top < low - 1e-8 || top > high + 1e-8 || direction * (top - from - offset) <= 1e-8) continue;
            if (b.Box.At.X >= box.Max.X || b.Box.Max.X <= box.At.X ||
                b.Box.At.Y >= box.Max.Y || b.Box.Max.Y <= box.At.Y) continue;
            double target = top - offset;
            if (landing && direction * (target - to) >= 0) continue;
            if (!Structure.Fits(box with { At = box.At with { Z = top } })) continue;
            to = target; landing = true;
        }
        double effort = a.Pay(Math.Abs(to - from) * held.Product.Mass * Config.Physics.Gravity *
            a.Profile.EnergyFactor / Config.Physics.Efficiency);
        a.GripHeight += (to - from) * effort;
        if (landing && effort >= 1) a.GripStopDirection = direction;
    }

    public Placement Preview(Scorpion a, bool build = true)
    {
        if (a.Held is not { } held) return new(false, "empty_grip", default, 0);
        var box = a.CarryBox();
        if(Mechanics!=null)
        {
            bool local=SnapTarget(held,Mechanics.Pose(held.Handle),out float speed).HasValue && speed<=Config.Body!.Contacts.RelativeSpeed;
            return new(!build || local,build && !local?"outside_snap_range":"",box,0);
        }
        Placement No(string reason) => new(false, reason, box, 0);
        if (!Structure.Fits(box)) return No("occupied");
        if (Animals.Any(s => TouchesBody(s, box))) return No("body_in_slot");
        if (build)
        {
            var faces = Structure.Faces(box);
            if (box.At.Z > 0 && !faces.Any(f => !Structure.Blocks[f.B].Loose || f.Axis == 2 && f.Center.Z == box.At.Z))
                return No("missing_support");
            if (held.Product.Template == "roof" && (box.At.Z == 0 || !faces.Any(f => f.Axis == 2 && f.Center.Z == box.At.Z)))
                return No("missing_support");
            if (held.Product.Template == "door" && (box.At.Z != 0 || !faces.Any(l => l.Axis != 2 &&
                faces.Any(r => r.Axis == l.Axis && l.Center[l.Axis] < box.Center[l.Axis] && r.Center[r.Axis] > box.Center[r.Axis]))))
                return No("door_needs_jambs");
        }
        return new(true, "", box, build ? 1 + held.Product.Mass * Config.Physics.Gravity * .35 : 0);
    }
    internal static bool TouchesBody(Scorpion a, Box3 box) => box.At.Z < a.Height + a.Profile.Size && box.Top > a.Height &&
        box.Distance(a.Position.X, a.Position.Y, Math.Max(a.Height, box.At.Z)) < a.Radius;
}
