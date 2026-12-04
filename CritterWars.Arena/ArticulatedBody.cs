using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.Constraints;

namespace CritterWars.World;

public readonly record struct BodySegment(string Name, SolidPose Pose);

internal sealed class ArticulatedBody
{
    internal readonly MuscleJoint[] Axes = new MuscleJoint[21];
    internal readonly PhysicalClaw[] Claws = new PhysicalClaw[2];
    internal readonly PlacementAssist[] Assist;
    internal readonly BodyHandle Chest, Tip;
    internal readonly BodySkin Skin;
    private readonly TripodGeometry[] legs = new TripodGeometry[2];
    private readonly BodyHandle[] tripods = new BodyHandle[2];
    private readonly ConstraintHandle[] lifts = new ConstraintHandle[2], suspension = new ConstraintHandle[2];
    private readonly Vector3[][] feet = [new Vector3[3], new Vector3[3]];
    private readonly List<(string Name, BodyHandle Body, Vector3 Size)> links = [];
    private readonly RigidMechanics m;
    private readonly Scorpion actor;
    private readonly float scale, force;
    private readonly float[] supportHeights = new float[2];
    private float clearance, transferExtension;
    private readonly Vector3 chestSize;
    private float previousCargo = -1;
    internal readonly double DryMass;
    internal readonly float[] Input = new float[42];
    internal ArticulatedBody(RigidMechanics mechanics, Scorpion animal, ContactSettings settings)
    {
        m = mechanics; Skin = new(mechanics); actor = animal; scale = (float)animal.Profile.Size; force = (float)animal.Force;
        Assist = [new(settings), new(settings)];
        var root = new Vector3(animal.Position, 0);
        var facing = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, (float)animal.Heading);
        Vector3 World(Vector3 v) => root + Vector3.Transform(v * scale, facing);
        Vector3 Dir(Vector3 v) => Vector3.Transform(v, facing);
        BodyHandle Box(string name, Vector3 center, Vector3 size, float mass) =>
            Link(name, new(World(center), facing, size * scale), mass);
        BodyHandle Link(string name, SolidPose pose, float mass)
        {
            var h = m.Body(pose, mass * scale * scale * scale, .72f);
            if (name == "joint")
            {
                // Reflected inertia of the geared rotor prevents massless intermediate gimbals.
                var bearing = m.Engine.Bodies[h];
                var inertia = bearing.LocalInertia;
                var rotor = new Sphere(.43f * scale).ComputeInertia(.38f * scale * scale * scale);
                inertia.InverseInertiaTensor = rotor.InverseInertiaTensor; bearing.SetLocalInertia(inertia);
            }
            links.Add((name, h, pose.Size)); return h;
        }
        BodyHandle Rod(string name, Vector3 a, Vector3 b, float width, float mass)
        {
            var x = Vector3.Normalize(b - a);
            var y = Vector3.Normalize(Vector3.Cross(Math.Abs(x.Z) > .98f ? Vector3.UnitY : Vector3.UnitZ, x));
            var rotation = Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateWorld(Vector3.Zero, -Vector3.Cross(x, y), y));
            return Link(name, new(World((a + b) / 2), Quaternion.Normalize(facing * rotation),
                new Vector3(Vector3.Distance(a, b) * .88f, width, width) * scale), mass);
        }
        void Hinge(int i, BodyHandle a, BodyHandle b, Vector3 at, Vector3 axis, float range, float torque) =>
            Axes[i] = new(m, a, b, World(at), Dir(axis), false, range, (float)animal.Omega, force * scale * torque, settings.Compliance);
        chestSize = new Vector3(1.13f, .54f, .30f) * scale;
        Chest = Box("chest", new(-.05f, 0, .49f), new(1.13f, .54f, .30f), 1.8f);
        m.Chassis.Add(Chest);
        Skin.Register(Chest, 0);
        for (int group = 0; group < 2; group++)
        {
            float height = group == 0 ? .05f : .20f;
            Vector3 center = new(.18f, 0, height);
            for (int j = 0; j < 3; j++)
            {
                int side = ((j == 1) == (group == 0)) ? 1 : -1;
                feet[group][j] = new Vector3((j - 1) * .85f, side * (float)animal.Profile.StanceHalfWidth, 0) * scale;
            }
            var geometry = legs[group] = new(feet[group], scale);
            var h = tripods[group] = m.Tripod(new(World(center), facing), geometry, .25f * scale * scale * scale);
            m.Adjacent(Chest, h);
            int first = 13 + group * 6;
            for (int j = 0; j < 6; j++) Skin.Frame(first+j, h);
            Skin.Register(h, local =>
            {
                int part = geometry.PartAt(local);
                return first + (part < 3 ? 2 * part : 2 * (part < 9 ? (part-3)/2 : part-9) + 1);
            });
            suspension[group] = m.Engine.Solver.Add(Chest, h, Suspension(h, group == 0));
            m.Engine.Solver.Add(Chest, h, new LinearAxisServo { LocalPlaneNormal = Vector3.UnitY, ServoSettings = new(2, 0, force), SpringSettings = new(24, 1) });
            lifts[group] = m.Engine.Solver.Add(Chest, h, Lift(height - .49f, 1));
            for (int j = 0; j < 2; j++)
            {
                var pivot = World(center + new Vector3(0, j == 0 ? -.48f : .48f, 0));
                Axes[2 * group + j] = new(m, Chest, h, pivot, Dir(Vector3.UnitX), true, .25f * scale, 1.4f * scale, force * .5f, settings.Compliance);
            }
        }
        for (int hand = 0; hand < 2; hand++)
        {
            int side = hand == 0 ? -1 : 1, k = 4 + hand * 7;
            Vector3 shoulder = new(.28f, .32f * side, .49f), elbow = new(.89f, .74f * side, .67f), wrist = new(1.48f, .78f * side, .44f);
            var swivel = Box("joint", shoulder, new(.065f), .055f);
            foreach(var carriage in tripods) m.SocketGuides.Add((carriage.Value,swivel.Value));
            var upper = Rod("upper", shoulder, elbow, .15f, .23f);
            var lower = Rod("lower", elbow, wrist, .14f, .18f);
            Hinge(k, Chest, swivel, shoulder, Vector3.UnitZ, 1.40f, .35f);
            Hinge(k + 1, swivel, upper, shoulder, Vector3.UnitY, 1.30f, .35f);
            m.Adjacent(Chest, upper);
            Hinge(k + 2, upper, lower, elbow, Vector3.UnitY, 1.70f, .25f);
            var roll = Box("joint", wrist, new(.055f), .05f);
            var pitch = Box("joint", wrist, new(.045f), .05f);
            var palm = Box("palm", wrist + new Vector3(.1f, 0, 0), new(.16f, .72f, .14f), .18f);
            Hinge(k + 3, lower, roll, wrist, Vector3.UnitX, 2.95f, .16f);
            Hinge(k + 4, roll, pitch, wrist, Vector3.UnitY, 1.40f, .16f);
            Hinge(k + 5, pitch, palm, wrist, Vector3.UnitZ, 2.40f, .16f);
            m.Adjacent(lower, pitch); m.Adjacent(roll, palm);
            Claws[hand] = new(m, palm, scale, settings.GripForce * scale * scale, settings.Compliance);
            Axes[k + 6] = Claws[hand].Rails[0];
            int zone = 1 + hand * 6;
            Skin.Frame(zone, upper); Skin.Frame(zone + 1, upper); Skin.Frame(zone + 2, lower);
            Skin.Register(swivel, _ => zone);
            float upperEnd = m.Sizes[upper.Value].X * .5f - .14f * scale;
            float lowerStart = -m.Sizes[lower.Value].X * .5f + .14f * scale;
            Skin.Register(upper, p => p.X >= upperEnd ? zone + 1 : zone);
            Skin.Register(lower, p => p.X <= lowerStart ? zone + 1 : zone + 2);
            Skin.Register(palm, zone + 3);
            Skin.Register(roll, _ => zone + 3); Skin.Register(pitch, _ => zone + 3);
            for (int j = 0; j < 2; j++) Skin.Register(Claws[hand].Jaws[j], zone + 4 + j);
            foreach (var jaw in Claws[hand].Jaws) links.Add(("jaw", jaw, new Vector3(.46f, .09f, .20f) * scale));
        }
        Vector3 baseAt = new(-.64f, 0, .52f), bend = new(-1.04f, 0, 1.02f), sting = new(-.78f, 0, 1.52f);
        var tailBase = Box("joint", baseAt, new(.065f), .06f);
        var tail = Rod("tail", baseAt, bend, .19f, .17f);
        Tip = Rod("tip", bend, sting, .12f, .10f);
        Hinge(18, Chest, tailBase, baseAt, Vector3.UnitZ, 1.55f, .25f);
        Hinge(19, tailBase, tail, baseAt, Vector3.UnitY, 1.5f, .30f);
        Hinge(20, tail, Tip, bend, Vector3.UnitY, 1.85f, .20f);
        m.Adjacent(Chest, tail);
        // The proximal sliding struts share the internal chassis guides with the
        // second carriage and the three fixed-position gimbal bearings.
        for (int g=0;g<2;g++)
        {
            var h=tripods[g].Value;
            m.SocketGuides.Add((h,tripods[1-g].Value));
            m.SocketGuides.Add((h,tailBase.Value));

        }
        Skin.Register(tail, 25); Skin.Register(tailBase, _ => 25);
        Skin.Frame(26, Tip); Skin.Frame(27, Tip);
        var point = Vector3.UnitX * links[^1].Size.X * .5f;
        Skin.Register(Tip, p => Vector3.DistanceSquared(p, point) <= .01f * scale * scale ? 27 : 26);
        DryMass = links.Sum(l => 1d / m.Engine.Bodies[l.Body].LocalInertia.InverseMass) + tripods.Sum(t => 1d / m.Engine.Bodies[t].LocalInertia.InverseMass);
    }
    private AngularServo Suspension(BodyHandle tripod, bool supporting)
    {
        var relative = Quaternion.Conjugate(m.Engine.Bodies[Chest].Pose.Orientation) * m.Engine.Bodies[tripod].Pose.Orientation;
        var forward = Vector3.Transform(Vector3.UnitX, relative);
        float yaw = MathF.Atan2(forward.Y, forward.X);
        return new()
        {
            TargetRelativeRotationLocalA = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, yaw),
            SpringSettings = new(12, 1),
            ServoSettings = new(3, 0, force * scale * (supporting ? (Input.AsSpan(0, 8).ContainsAnyExcept(0f) ? .23f : .90f) : .035f))
        };
    }
    private LinearAxisServo Lift(float height, float budget) => new()
    {
        LocalOffsetA = Vector3.UnitX * .23f * scale,
        LocalPlaneNormal = Vector3.UnitZ,
        TargetOffset = height * scale,
        SpringSettings = new(12, 1),
        ServoSettings = new(2 * scale, 0, force * 1.6f * budget)
    };
    internal void Drive(int requested, float budget, float terrain, float dt)
    {
        clearance += Math.Clamp(terrain - clearance, -dt * .65f * scale, dt * .65f * scale);
        if (requested != actor.Stand && Enumerable.Range(0, 3).All(i => m.Planted.Contains((tripods[requested].Value, i))))
            actor.Stand = requested;
        transferExtension = requested == actor.Stand ? 0 : Math.Min(.45f, transferExtension + dt*.55f);
        for (int g = 0; g < 2; g++)
        {
            m.Engine.Solver.ApplyDescription(suspension[g], Suspension(tripods[g], g == actor.Stand));
            float lift = g == requested && requested != actor.Stand ? -.54f - transferExtension : g == actor.Stand ? -.44f : -.25f;
            if (g == actor.Stand || g == requested)
            {
                // A planted shoe can extend its suspension against the support below it.
                var shoe = Foot(g, 0);
                if (shoe.Contact) supportHeights[g] = Math.Max(0, shoe.Z);
                lift -= Math.Clamp((clearance - supportHeights[g]) / scale, 0, .68f);
            }
            m.Engine.Solver.ApplyDescription(lifts[g], Lift(lift, budget));
        }
        for (int i = 0; i < Axes.Length; i++)
            if (i == 10 || i == 17) Claws[i == 10 ? 0 : 1].Drive(Input[2 * i], Input[2 * i + 1], budget);
            else Axes[i].Drive(Input[2 * i], Input[2 * i + 1], budget);
        float cargo = (float)(actor.Stores?.Mass ?? 0) + (float)actor.GutMass;
        if (cargo != previousCargo)
        {
            var chest = m.Engine.Bodies[Chest];
            chest.SetLocalInertia(new Box(chestSize.X, chestSize.Y, chestSize.Z).ComputeInertia(1.8f * scale * scale * scale + cargo));
            previousCargo = cargo;
        }
    }
    internal double Read(float dt, float holdCost)
    {
        double work = 0;
        foreach (var axis in Axes) work += axis.Read(dt, holdCost);
        foreach (var c in Claws) work += c.Rails[1].Read(dt, holdCost);
        var b = m.Engine.Bodies[Chest]; var p = b.Pose;
        var up = Vector3.Transform(Vector3.UnitZ, p.Orientation);
        for (int g = 0; g < 2; g++)
        {
            var relative = m.Engine.Bodies[tripods[g]].Velocity.Linear - b.Velocity.Linear;
            work += m.Engine.Solver.GetAccumulatedImpulseMagnitude(lifts[g]) * (Math.Abs(Vector3.Dot(relative, up)) + holdCost);
        }
        var forward = Vector3.Transform(Vector3.UnitX, p.Orientation);
        actor.Heading = Math.Atan2(forward.Y, forward.X);
        var origin = p.Position + Vector3.Transform(new Vector3(.05f, 0, -.49f) * scale, p.Orientation);
        actor.Position = new(origin.X, origin.Y); actor.Height = Math.Max(0, origin.Z);
        actor.Speed = Vector3.Dot(b.Velocity.Linear, forward); actor.TurnSpeed = b.Velocity.Angular.Z;
        actor.Grounded = m.Planted.Any(p => p.Body == tripods[actor.Stand].Value && p.Child < 3);
        return work;
    }
    internal bool Owns(int handle) => links.Any(p => p.Body.Value == handle) || tripods.Any(h => h.Value == handle);
    internal FootPose Foot(int group, int leg, bool snapshot = false)
    {
        var p = m.Engine.Bodies[tripods[group]].Pose;
        var v = p.Position + Vector3.Transform(feet[group][leg + 1] - new Vector3(0, 0, .05f * scale), p.Orientation);
        bool support = snapshot ? Skin.Supporting[13 + 6*group + 2*(leg+1)] : m.Planted.Contains((tripods[group].Value, leg + 1));
        return new(leg, ((leg == 0) == (group == 0)) ? 1 : -1, group, v.X, v.Y, v.Z, support);
    }
    internal AxisReading Axis(int i)
    {
        var a = Axes[i].Reading;
        if (i is not (10 or 17)) return a;
        var b = Claws[i == 10 ? 0 : 1].Rails[1].Reading;
        return new((a.Position+b.Position)/2, (a.Velocity+b.Velocity)/2,
            (a.PositiveLoad+b.PositiveLoad)/2, (a.NegativeLoad+b.NegativeLoad)/2,
            (a.PositiveLength+b.PositiveLength)/2, (a.NegativeLength+b.NegativeLength)/2, a.Capacity+b.Capacity, true);
    }
    internal BodySegment[] Segments() => links.Select(l =>
    {
        var p = m.Engine.Bodies[l.Body].Pose; return new BodySegment(l.Name, new(p.Position, p.Orientation, l.Size));
    }).Concat(tripods.SelectMany((h,g) =>
    {
        var pose = m.Engine.Bodies[h].Pose;
        return legs[g].Parts.Skip(3).Select(p => new BodySegment("shaft", new(
            pose.Position + Vector3.Transform(p.Center, pose.Orientation), pose.Orientation * p.Rotation, p.Size)));
    })).ToArray();
    internal Vector3 Tool(int i) => i < 2 ? Claws[i].Center : m.Engine.Bodies[Tip].Pose.Position +
        Vector3.Transform(Vector3.UnitX * links[^1].Size.X * .5f, m.Engine.Bodies[Tip].Pose.Orientation);
}
