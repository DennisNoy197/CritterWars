using System.Numerics;
using BepuPhysics;
using BepuPhysics.Constraints;

namespace CritterWars.World;

// Position is measured from the two solved body frames, never from a motor target.
internal sealed class MuscleJoint
{
    private readonly RigidMechanics mechanics;
    private readonly BodyHandle parent, child;
    private readonly Vector3 axis, anchorA, anchorB, zeroA, zeroB;
    private readonly bool linear;
    private readonly ConstraintHandle[] motors = new ConstraintHandle[2];
    private readonly float limit, speed, capacity, softness;
    internal readonly float[] Force = new float[2], Length = new float[2];
    internal float Position, Velocity;
    internal AxisReading Reading => new(Position, Velocity, Force[0], Force[1], Length[0], Length[1], capacity, linear);
    private readonly double[] tendonEnergy = new double[2];
    internal MuscleJoint(RigidMechanics m, BodyHandle a, BodyHandle b, Vector3 pivot, Vector3 direction,
        bool translation, float range, float rate, float maxForce, float compliance)
    {
        mechanics = m; parent = a; child = b; linear = translation; limit = range; speed = rate; capacity = maxForce; softness = compliance;
        var engine = m.Engine;
        var pa = engine.Bodies[a].Pose; var pb = engine.Bodies[b].Pose;
        var ia = Quaternion.Conjugate(pa.Orientation); var ib = Quaternion.Conjugate(pb.Orientation);
        anchorA = Vector3.Transform(pivot - pa.Position, ia); anchorB = Vector3.Transform(pivot - pb.Position, ib);
        axis = Vector3.Transform(direction, ia);
        var perp = Vector3.Normalize(Vector3.Cross(direction, Math.Abs(direction.Z) > .8f ? Vector3.UnitX : Vector3.UnitZ));
        zeroA = Vector3.Transform(perp, ia); zeroB = Vector3.Transform(perp, ib);
        var spring = new SpringSettings(48, 1);
        if (linear)
            engine.Solver.Add(a, b, new LinearAxisLimit
            {
                LocalOffsetA = anchorA,
                LocalOffsetB = anchorB,
                LocalAxis = axis,
                MinimumOffset = -range,
                MaximumOffset = range,
                SpringSettings = spring
            });
        else
        {
            m.Adjacent(a, b);
            engine.Solver.Add(a, b, new Hinge
            {
                LocalOffsetA = anchorA,
                LocalOffsetB = anchorB,
                LocalHingeAxisA = axis,
                LocalHingeAxisB = Vector3.Transform(direction, ib),
                SpringSettings = spring
            });
            var worldBasis = Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateWorld(Vector3.Zero, -direction, Vector3.Cross(direction, perp)));
            engine.Solver.Add(a, b, new TwistLimit
            {
                LocalBasisA = Quaternion.Normalize(ia * worldBasis),
                LocalBasisB = Quaternion.Normalize(ib * worldBasis),
                MinimumAngle = -range,
                MaximumAngle = range,
                SpringSettings = spring
            });
        }
        for (int i = 0; i < 2; i++)
            motors[i] = linear ? engine.Solver.Add(a, b, Linear(0, 0)) : engine.Solver.Add(a, b, Angular(0, 0));
        Array.Fill(Length, .5f);
    }
    private LinearAxisMotor Linear(float velocity, float force) => new()
    {
        LocalOffsetA = anchorA,
        LocalOffsetB = anchorB,
        LocalAxis = axis,
        TargetVelocity = velocity,
        Settings = new(force, softness * .008f)
    };
    private AngularAxisMotor Angular(float velocity, float force) => new() { LocalAxisA = axis, TargetVelocity = -velocity, Settings = new(force, softness * .008f) };
    internal void Drive(float positive, float negative, float budget)
    {
        var solver = mechanics.Engine.Solver;
        for (int i = 0; i < 2; i++)
        {
            float activation = i == 0 ? positive : negative;
            float force = capacity * activation * budget, v = (i == 0 ? speed : -speed) * activation;
            if (linear) solver.ApplyDescription(motors[i], Linear(v, force));
            else solver.ApplyDescription(motors[i], Angular(v, force));
        }
    }
    internal float Correction(Vector3 point, Vector3 translation, Vector3 rotation)
    {
        var pose = mechanics.Engine.Bodies[parent].Pose;
        var direction = Vector3.Transform(axis, pose.Orientation);
        if (linear) return Vector3.Dot(direction, translation);
        var pivot = pose.Position + Vector3.Transform(anchorA, pose.Orientation);
        var tangent = Vector3.Cross(direction, point - pivot);
        return (Vector3.Dot(tangent, translation) + Vector3.Dot(direction, rotation)) / (1 + tangent.LengthSquared());
    }
    internal double Read(float dt, float holdCost)
    {
        var e = mechanics.Engine;
        var a = e.Bodies[parent]; var b = e.Bodies[child];
        var n = Vector3.Transform(axis, a.Pose.Orientation);
        if (linear)
        {
            var ra = Vector3.Transform(anchorA, a.Pose.Orientation); var rb = Vector3.Transform(anchorB, b.Pose.Orientation);
            Position = Vector3.Dot(b.Pose.Position + rb - a.Pose.Position - ra, n);
            Velocity = Vector3.Dot(b.Velocity.Linear + Vector3.Cross(b.Velocity.Angular, rb) - a.Velocity.Linear - Vector3.Cross(a.Velocity.Angular, ra), n);
            Velocity += Vector3.Dot(b.Pose.Position + rb - a.Pose.Position - ra, Vector3.Cross(a.Velocity.Angular, n));
        }
        else
        {
            var x = Vector3.Transform(zeroA, a.Pose.Orientation); var y = Vector3.Transform(zeroB, b.Pose.Orientation);
            Position = MathF.Atan2(Vector3.Dot(Vector3.Cross(x, y), n), Vector3.Dot(x, y));
            Velocity = Vector3.Dot(b.Velocity.Angular - a.Velocity.Angular, n);
        }
        double work = 0;
        for (int i = 0; i < 2; i++)
        {
            float impulse = e.Solver.GetAccumulatedImpulseMagnitude(motors[i]);
            Force[i] = Math.Clamp(impulse / (dt * capacity), 0, 1);
            // Contractile length includes the small extension in the compliant tendon.
            Length[i] = Math.Clamp(.5f + (i == 0 ? -1 : 1) * Position / (2 * limit) - softness * Force[i], 0, 1);
            double elasticEnergy = .5 * capacity * Force[i] * Force[i] * (2 * limit * softness);
            work += impulse * (Math.Abs(Velocity) + holdCost) + Math.Max(0, elasticEnergy - tendonEnergy[i]);
            tendonEnergy[i] = elasticEnergy;
        }
        return work;
    }
}
