using System.Numerics;
using BepuPhysics;
using BepuPhysics.Constraints;

namespace CritterWars.World;

// The jaws share one activation pair. Each slides on a mirrored rail in the palm.
internal sealed class PhysicalClaw
{
    private readonly RigidMechanics mechanics;
    internal readonly BodyHandle Palm;
    internal readonly BodyHandle[] Jaws = new BodyHandle[2];
    internal readonly MuscleJoint[] Rails = new MuscleJoint[2];
    private readonly float scale, capacity;
    private readonly ConstraintHandle[] guides = new ConstraintHandle[2];
    private readonly Vector3[] bases = new Vector3[2];
    private readonly ConstraintHandle[] gripConstraints = new ConstraintHandle[2];
    private Vector3 gripOffset, stoneOffset;
    private int separated;
    private float closing;
    internal BodyHandle? Held { get; private set; }
    internal bool Slipping { get; private set; }
    internal readonly bool[] Contacts = new bool[2];
    internal Vector3 Center => (mechanics.Engine.Bodies[Jaws[0]].Pose.Position + mechanics.Engine.Bodies[Jaws[1]].Pose.Position) * .5f +
        Vector3.Transform(new Vector3(.03f * scale, 0, 0), mechanics.Engine.Bodies[Palm].Pose.Orientation);

    internal PhysicalClaw(RigidMechanics m, BodyHandle palm, float size, float force, float compliance)
    {
        mechanics = m; Palm = palm; scale = size; capacity = force;
        var engine = m.Engine;
        var pose = engine.Bodies[palm].Pose;
        for (int i = 0; i < 2; i++)
        {
            float sign = i == 0 ? 1 : -1;
            var offset = new Vector3(.26f, sign * .40f, 0) * size;
            bases[i] = offset;
            var center = pose.Position + Vector3.Transform(offset, pose.Orientation);
            var jaw = Jaws[i] = m.Body(new(center, pose.Orientation, new Vector3(.46f, .09f, .20f) * size), .08f * size * size * size, .9f);
            m.JawBodies.Add(jaw.Value);
            var inward = new Vector3(0, -sign, 0);
            m.Adjacent(palm, jaw);
            engine.Solver.Add(palm, jaw, new PointOnLineServo
            {
                LocalOffsetA = offset,
                LocalDirection = inward,
                ServoSettings = ServoSettings.Default,
                SpringSettings = new(48, 1)
            });
            engine.Solver.Add(palm, jaw, new AngularServo
            {
                TargetRelativeRotationLocalA = Quaternion.Identity,
                ServoSettings = ServoSettings.Default,
                SpringSettings = new(48, 1)
            });
            guides[i] = engine.Solver.Add(palm, jaw, Guide(i, 0));
            Rails[i] = new(m, palm, jaw, center, Vector3.Transform(inward, pose.Orientation), true, .32f * size, .65f * size, force * .5f, compliance);
        }
    }

    private LinearAxisServo Guide(int i, float opening) => new()
    {
        LocalOffsetA = bases[i],
        LocalPlaneNormal = i == 0 ? -Vector3.UnitY : Vector3.UnitY,
        TargetOffset = opening,
        SpringSettings = new(12, 1),
        ServoSettings = new(1, 0, capacity * .4f)
    };
    internal void Drive(float close, float open, float budget)
    {
        closing = close * budget;
        if (open > close || closing <= 0) Release();
        // Differential linkage equalizes travel about the palm. Both halves share the same opening.
        float center = (Rails[0].Position + Rails[1].Position) * .5f;
        for (int i = 0; i < 2; i++)
        {
            mechanics.Engine.Solver.ApplyDescription(guides[i], Guide(i, center));
            Rails[i].Drive(close, open, budget);
        }
        if (Held.HasValue) UpdateLimits();
    }
    private void UpdateLimits()
    {
        var solver = mechanics.Engine.Solver;
        solver.ApplyDescription(gripConstraints[0], new BallSocketServo
        {
            LocalOffsetA = gripOffset,
            LocalOffsetB = stoneOffset,
            SpringSettings = new(18, 1),
            ServoSettings = new(2, 0, capacity * closing)
        });
        solver.ApplyDescription(gripConstraints[1], new AngularServo
        {
            TargetRelativeRotationLocalA = gripRotation,
            SpringSettings = new(18, 1),
            ServoSettings = new(3, 0, capacity * scale * .14f * closing)
        });
    }
    private Quaternion gripRotation;
    internal void Sense(Func<int, bool> isObject, HashSet<int> claimed)
    {
        var pairs = mechanics.Contacts;
        for (int i = 0; i < 2; i++) Contacts[i] = pairs.Any(p => p.Item1 == Jaws[i].Value || p.Item2 == Jaws[i].Value);
        Slipping = false;
        if (Held is { } held)
        {
            var palm = mechanics.Engine.Bodies[Palm].Pose;
            var anchor = palm.Position + Vector3.Transform(gripOffset, palm.Orientation);
            var stone = mechanics.Engine.Bodies[held].Pose;
            var stoneAnchor = stone.Position + Vector3.Transform(stoneOffset, stone.Orientation);
            float error = Vector3.Distance(anchor, stoneAnchor);
            Slipping = error > mechanics.Settings.SlipDistance * scale;
            separated = (!pairs.Contains(RigidMechanics.Pair(Jaws[0].Value, held.Value)) &&
                !pairs.Contains(RigidMechanics.Pair(Jaws[1].Value, held.Value))) ? separated + 1 : 0;
            if (error > mechanics.Settings.BreakDistance * scale || separated >= 3) { Release(); claimed.Remove(held.Value); }
            return;
        }
        if (closing <= 0 || !Contacts[0] || !Contacts[1]) return;
        foreach (var p in pairs.OrderBy(p => p.Item1).ThenBy(p => p.Item2))
        {
            int id = p.Item1 == Jaws[0].Value ? p.Item2 : p.Item2 == Jaws[0].Value ? p.Item1 : -1;
            if (!isObject(id) || !pairs.Contains(RigidMechanics.Pair(Jaws[1].Value, id))) continue;
            var across = Vector3.Normalize(mechanics.Engine.Bodies[Jaws[0]].Pose.Position - mechanics.Engine.Bodies[Jaws[1]].Pose.Position);
            if (Vector3.Dot(mechanics.JawNormals.GetValueOrDefault((Jaws[0].Value, id)), across) < .25f ||
                Vector3.Dot(mechanics.JawNormals.GetValueOrDefault((Jaws[1].Value, id)), across) > -.25f || !claimed.Add(id)) continue;
            var e = mechanics.Engine;
            Held = new BodyHandle(id);
            var a = e.Bodies[Palm].Pose; var b = e.Bodies[Held.Value].Pose;
            var inv = Quaternion.Conjugate(a.Orientation);
            separated = 0;
            gripOffset = Vector3.Transform(Center - a.Position, inv);
            stoneOffset = Vector3.Transform(Center - b.Position, Quaternion.Conjugate(b.Orientation));
            gripRotation = Quaternion.Normalize(inv * b.Orientation);
            gripConstraints[0] = e.Solver.Add(Palm, Held.Value, new BallSocketServo
            {
                LocalOffsetA = gripOffset,
                LocalOffsetB = stoneOffset,
                SpringSettings = new(18, 1),
                ServoSettings = new(2, 0, capacity * closing)
            });
            gripConstraints[1] = e.Solver.Add(Palm, Held.Value, new AngularServo
            {
                TargetRelativeRotationLocalA = gripRotation,
                SpringSettings = new(18, 1),
                ServoSettings = new(3, 0, capacity * scale * .14f * closing)
            });
            break;
        }
    }
    internal void Release()
    {
        if (!Held.HasValue) return;
        foreach (var handle in gripConstraints) mechanics.Engine.Solver.Remove(handle);
        Held = null;
    }
}
