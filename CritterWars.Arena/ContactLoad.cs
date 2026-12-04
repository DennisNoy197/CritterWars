using System.Numerics;
using BepuPhysics;
using BepuPhysics.CollisionDetection;
using BepuPhysics.Constraints.Contact;
using BepuUtilities;

namespace CritterWars.World;

internal struct ContactLoad(RigidMechanics mechanics, BodyHandle measured, Vector3 origin, Vector3? tip, int? target) : ISolverContactDataExtractor
{
    internal Vector3 Impulse, AngularImpulse;
    internal BodySkin? Skin;
    internal Func<Vector3, int>? Zone;
    internal float InverseDt;
    internal float TipRadius;
    private void SkinPoint(BodyHandle a, Vector3 offset, Vector3 impulse, float pressure, Vector3 twist, float normalZ)
    {
        var point = mechanics.Engine.Bodies[a].Pose.Position + offset;
        if (Skin == null)
        {
            if (tip is {} end && Vector3.DistanceSquared(point,end)<=TipRadius*TipRadius)
            {
                var applied = a == measured ? impulse : -impulse;
                Impulse += applied; AngularImpulse += Vector3.Cross(point-origin,applied);
            }
            return;
        }
        var pose = mechanics.Engine.Bodies[measured].Pose;
        var local = Vector3.Transform(point - pose.Position, Quaternion.Conjugate(pose.Orientation));
        float sign = a == measured ? 1 : -1;
        Skin!.Add(Zone!(local), point, impulse * (sign * InverseDt), pressure * InverseDt,
            twist * (sign * InverseDt), normalZ * sign > .5f);
    }
    private float peakImpulse;
    private void Add(BodyHandle a, Vector3 offset, Vector3 impulse)
    {
        if (a != measured) impulse = -impulse;
        Impulse += impulse;
        AngularImpulse += Vector3.Cross(mechanics.Engine.Bodies[a].Pose.Position + offset - origin, impulse);
    }
    private static Vector3 First(Vector3Wide v) { Vector3Wide.ReadFirst(v, out var result); return result; }
    private static Vector3 Tangent(Vector3Wide normal, Vector2Wide impulses)
    {
        BepuPhysics.Helpers.BuildOrthonormalBasis(normal, out var x, out var y);
        return First(x) * impulses.X[0] + First(y) * impulses.Y[0];
    }
    private void Convex<P, I>(BodyHandle a, ref P p, ref I impulses)
        where P : struct, IConvexContactPrestep<P> where I : struct, IConvexContactAccumulatedImpulses<I>
    {
        var n = p.GetNormal(ref p); Vector3 center = default; float pressureImpulse=0;
        if (Skin != null || tip.HasValue)
        {
            int count = 0;
            float sum = 0;
            for (int i = 0; i < p.ContactCount; i++)
                if (p.GetContact(ref p, i).Depth[0] >= -mechanics.Settings.TouchTolerance)
                {
                    count++; sum += Math.Max(0, impulses.GetPenetrationImpulseForContact(ref impulses, i)[0]);
                }
            if (count == 0) return;
            var tangent = Tangent(n, impulses.GetTangentFriction(ref impulses));
            var twist = First(n) * impulses.GetTwistFriction(ref impulses)[0];
            for (int i = 0; i < p.ContactCount; i++)
            {
                ref var contact = ref p.GetContact(ref p, i);
                if (contact.Depth[0] < -mechanics.Settings.TouchTolerance) continue;
                float pressure = Math.Max(0, impulses.GetPenetrationImpulseForContact(ref impulses, i)[0]);
                float weight = sum > 0 ? pressure / sum : 1f / count;
                SkinPoint(a, First(contact.OffsetA), First(n) * pressure + tangent * weight, pressure, twist * weight,n.Z[0]);
            }
            return;
        }
        for (int i = 0; i < p.ContactCount; i++)
        {
            var at = First(p.GetContact(ref p, i).OffsetA);
            float normalImpulse=impulses.GetPenetrationImpulseForContact(ref impulses,i)[0];
            pressureImpulse+=normalImpulse; Add(a,at,First(n)*normalImpulse); center+=at;
        }
        peakImpulse=Math.Max(peakImpulse,pressureImpulse);
        Add(a, center / p.ContactCount, Tangent(n, impulses.GetTangentFriction(ref impulses)));
        if (tip == null) AngularImpulse += (a == measured ? 1 : -1) * First(n) * impulses.GetTwistFriction(ref impulses)[0];
    }
    private void Nonconvex<P, I>(BodyHandle a, ref P p, ref I impulses)
        where P : struct, INonconvexContactPrestep<P> where I : struct, INonconvexContactAccumulatedImpulses<I>
    {
        for (int i = 0; i < p.ContactCount; i++)
        {
            ref var c = ref p.GetContact(ref p, i); ref var j = ref impulses.GetImpulsesForContact(ref impulses, i);
            if (Skin != null || tip.HasValue)
            {
                if (c.Depth[0] >= -mechanics.Settings.TouchTolerance)
                {
                    float pressure = Math.Max(0, j.Penetration[0]);
                    SkinPoint(a, First(c.Offset), First(c.Normal) * pressure + Tangent(c.Normal, j.Tangent), pressure, default,c.Normal.Z[0]);
                }
                continue;
            }
            peakImpulse=Math.Max(peakImpulse,j.Penetration[0]);
            Add(a, First(c.Offset), First(c.Normal) * j.Penetration[0] + Tangent(c.Normal, j.Tangent));
        }
    }
    public void ConvexOneBody<P, I>(BodyHandle a, ref P p, ref I impulses)
        where P : struct, IConvexContactPrestep<P> where I : struct, IConvexContactAccumulatedImpulses<I>
    { if (target == null) Convex(a, ref p, ref impulses); }
    public void ConvexTwoBody<P, I>(BodyHandle a, BodyHandle b, ref P p, ref I impulses)
        where P : struct, ITwoBodyConvexContactPrestep<P> where I : struct, IConvexContactAccumulatedImpulses<I>
    { if (target == null || target == (a == measured ? b.Value : a.Value)) Convex(a, ref p, ref impulses); }
    public void NonconvexOneBody<P, I>(BodyHandle a, ref P p, ref I impulses)
        where P : struct, INonconvexContactPrestep<P> where I : struct, INonconvexContactAccumulatedImpulses<I>
    { if (target == null) Nonconvex(a, ref p, ref impulses); }
    public void NonconvexTwoBody<P, I>(BodyHandle a, BodyHandle b, ref P p, ref I impulses)
        where P : struct, ITwoBodyNonconvexContactPrestep<P> where I : struct, INonconvexContactAccumulatedImpulses<I>
    { if (target == null || target == (a == measured ? b.Value : a.Value)) Nonconvex(a, ref p, ref impulses); }

    internal static float PeakForce(RigidMechanics m, BodyHandle h,float dt)
    {
        var b=m.Engine.Bodies[h]; var load=new ContactLoad(m,h,b.Pose.Position,null,null);
        var constraints=b.Constraints;
        for(int i=0;i<constraints.Count;i++) m.Engine.NarrowPhase.TryExtractSolverContactData(constraints[i].ConnectingConstraintHandle,ref load);
        return load.peakImpulse/dt;
    }
    internal static (Vector3 Force, Vector3 Moment) Measure(RigidMechanics m, BodyHandle[] parts, BodyHandle frame, float dt, Vector3? tip = null, int? target = null, float tipRadius = .10f)
    {
        var pose = m.Engine.Bodies[frame].Pose; Vector3 f = default, t = default;
        foreach (var part in parts)
        {
            var extractor = new ContactLoad(m, part, pose.Position, tip, target) { TipRadius=tipRadius };
            var constraints = m.Engine.Bodies[part].Constraints;
            for (int i = 0; i < constraints.Count; i++) m.Engine.NarrowPhase.TryExtractSolverContactData(constraints[i].ConnectingConstraintHandle, ref extractor);
            f += extractor.Impulse; t += extractor.AngularImpulse;
        }
        var inv = Quaternion.Conjugate(pose.Orientation);
        return (Vector3.Transform(f / dt, inv), Vector3.Transform(t / dt, inv));
    }
}
