using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.Constraints;
using BepuUtilities;
using BepuUtilities.Memory;
using PhysicsWorld = BepuPhysics.Simulation;

namespace CritterWars.World;

public readonly record struct SolidPose(Vector3 Center, Quaternion Rotation, Vector3 Size);

internal sealed class RigidMechanics : IDisposable
{
    internal readonly PhysicsWorld Engine;
    internal readonly ContactSettings Settings;
    private readonly BufferPool pool = new();
    private readonly Dictionary<Vector3, TypedIndex> boxes = [];
    private readonly HashSet<(int, int)> adjacent = [];
    internal readonly HashSet<(int Tripod,int Relative)> SocketGuides = [];
    internal readonly Dictionary<int, Block> Blocks = [];
    internal readonly Dictionary<int, Vector3> Sizes = [];
    internal SolidPose Pose(BodyHandle h)
    {
        var p = Engine.Bodies[h].Pose; return new(p.Position, p.Orientation, Sizes[h.Value]);
    }
    private readonly Dictionary<int, float> friction = [];
    internal readonly HashSet<int> JawBodies = [];
    internal readonly List<BodyHandle> Chassis = [];
    internal readonly Dictionary<(int Jaw, int Body), Vector3> JawNormals = [];
    internal readonly HashSet<(int, int)> Contacts = [];
    internal static (int, int) Pair(int a, int b) => a < b ? (a, b) : (b, a);
    internal void Adjacent(BodyHandle a, BodyHandle b) => adjacent.Add(Pair(a.Value, b.Value));
    internal const int Floor = -1;
    internal RigidMechanics(Definitions config)
    {
        Settings = config.Body?.Contacts ?? new();
        Engine = PhysicsWorld.Create(pool, new ContactPolicy(this), new Gravity((float)config.Physics.Gravity), new SolveDescription(Math.Clamp(config.Physics.Iterations, 12, 32), 1));
        Engine.Deterministic = true;
        var map = config.Map;
        AddStatic(new(map.Width / 2f, map.Height / 2f, -.5f), new(map.Width, map.Height, 1));
        AddStatic(new(-.5f, map.Height / 2f, 64), new(1, map.Height, 128));
        AddStatic(new(map.Width + .5f, map.Height / 2f, 64), new(1, map.Height, 128));
        AddStatic(new(map.Width / 2f, -.5f, 64), new(map.Width, 1, 128));
        AddStatic(new(map.Width / 2f, map.Height + .5f, 64), new(map.Width, 1, 128));
    }
    private TypedIndex Shape(Vector3 size)
    {
        if (!boxes.TryGetValue(size, out var index))
            boxes[size] = index = Engine.Shapes.Add(new Box(size.X, size.Y, size.Z));
        return index;
    }
    private readonly Dictionary<Vector3, TypedIndex> doorFrames = [];
    internal void DoorShape(Block b, bool open)
    {
        var size = Sizes[b.Handle.Value];
        if (open && !doorFrames.ContainsKey(size))
        {
            using var parts = new CompoundBuilder(pool, Engine.Shapes, 3);
            float rim = Math.Min(.12f, size.Z * .1f), jamb = Math.Min(.10f, size.X * .1f);
            parts.Add(new Box(size.X, size.Y, rim), new RigidPose(Vector3.UnitZ * (size.Z - rim) * .5f), 1);
            for (int side = -1; side <= 1; side += 2)
                parts.Add(new Box(jamb, size.Y, size.Z - rim), new RigidPose(new Vector3(side * (size.X - jamb) * .5f, 0, -rim * .5f)), 1);
            parts.BuildDynamicCompound(out var children, out _); doorFrames[size] = Engine.Shapes.Add(new Compound(children));
        }
        var body = Engine.Bodies[b.Handle]; body.SetShape(open ? doorFrames[size] : Shape(size)); body.Awake = true;
    }
    internal void AddStatic(Vector3 at, Vector3 size) =>
        Engine.Statics.Add(new StaticDescription(at, Quaternion.Identity, Shape(size)));
    internal BodyHandle Body(SolidPose pose, float mass, float mu)
    {
        var shape = new Box(pose.Size.X, pose.Size.Y, pose.Size.Z);
        var collidable = new CollidableDescription(Shape(pose.Size), Settings.ContactMargin, ContinuousDetection.Continuous(.0001f, .0001f));
        var h = Engine.Bodies.Add(BodyDescription.CreateDynamic(new RigidPose(pose.Center, pose.Rotation),
            shape.ComputeInertia(mass), collidable, new BodyActivityDescription(.002f)));
        Sizes[h.Value] = pose.Size;
        friction[h.Value] = mu;
        return h;
    }
    internal BodyHandle Tripod(RigidPose pose, TripodGeometry geometry, float mass)
    {
        using var builder = new CompoundBuilder(pool, Engine.Shapes, geometry.Parts.Length);
        for (int i = 0; i < geometry.Parts.Length; i++)
        {
            var p = geometry.Parts[i];
            builder.Add(new Box(p.Size.X,p.Size.Y,p.Size.Z), new RigidPose(p.Center,p.Rotation),
                mass * (i < 3 ? .94f / 3 : i < 9 ? .06f / 6 : .00001f));
        }
        builder.BuildDynamicCompound(out var children, out var inertia);
        var h = Engine.Bodies.Add(BodyDescription.CreateDynamic(pose, inertia,
            new CollidableDescription(Engine.Shapes.Add(new Compound(children)), Settings.ContactMargin, ContinuousDetection.Continuous()),
            new BodyActivityDescription(.002f)));
        friction[h.Value] = 1.2f;
        return h;
    }
    internal readonly HashSet<(int Body, int Child)> Planted = [];
    internal event Action<BodyHandle>? BodyRemoved;
    internal readonly Dictionary<int,float> SkinStepTimes = [];
    internal void Remove(BodyHandle h)
    {
        adjacent.RemoveWhere(p => p.Item1 == h.Value || p.Item2 == h.Value);
        friction.Remove(h.Value); Sizes.Remove(h.Value); Blocks.Remove(h.Value);
        Engine.Bodies.Remove(h);
        SkinStepTimes.Remove(h.Value);
        Contacts.RemoveWhere(p => p.Item1 == h.Value || p.Item2 == h.Value);
        BodyRemoved?.Invoke(h);
    }
    private struct ShapeHit(bool blocksOnly, Dictionary<int, Block> blocks, int ignored, int jawA = -1, int jawB = -1) : ISweepHitHandler
    {
        public bool Hit;
        public bool AllowTest(CollidableReference c) => c.Mobility == CollidableMobility.Static ||
            c.BodyHandle.Value != ignored && c.BodyHandle.Value != jawA && c.BodyHandle.Value != jawB && (!blocksOnly || blocks.ContainsKey(c.BodyHandle.Value));
        public bool AllowTest(CollidableReference c, int child) => AllowTest(c);
        public void OnHit(ref float max, float t, in Vector3 position, in Vector3 normal, CollidableReference c) { Hit = true; max = t; }
        public void OnHitAtZeroT(ref float max, CollidableReference c) { Hit = true; max = 0; }
    }
    internal bool Fits(SolidPose p, int ignore = -1, int jawA = -1, int jawB = -1)
    {
        var query = new ShapeHit(false, Blocks, ignore, jawA, jawB);
        var s = Vector3.Max(p.Size - new Vector3(.001f), new Vector3(.001f));
        Engine.Sweep(new Box(s.X, s.Y, s.Z), new RigidPose(p.Center, p.Rotation), new BodyVelocity(Vector3.UnitZ * .0001f), .01f, pool, ref query);
        return !query.Hit;
    }
    internal bool ClearPath(Vector3 from, Vector3 to, int ignore = -1)
    {
        var q = new ShapeHit(true, Blocks, ignore); Vector3 delta = to - from;
        if (delta.LengthSquared() < 1e-10f) return true;
        Engine.Sweep(new Sphere(.005f), new RigidPose(from), new BodyVelocity(delta), 1, pool, ref q);
        return !q.Hit;
    }
    internal float LastDt { get; private set; }=1f/240;
    internal int Divisions(float interval)
    {
        float maximumRatio=1;
        ref var active=ref Engine.Bodies.ActiveSet;
        for(int i=0;i<active.Count;i++)
        {
            var h=active.IndexToHandle[i]; var b=Engine.Bodies[h];
            float radius=Sizes.TryGetValue(h.Value,out var size)?size.Length()*.5f:1.4f;
            float angular=b.Velocity.Angular.Length();
            maximumRatio=Math.Max(maximumRatio,angular*interval/.15f);
            maximumRatio=Math.Max(maximumRatio,(b.Velocity.Linear.Length()+angular*radius)*interval/.035f);
        }
        return checked((int)MathF.Ceiling(maximumRatio));
    }
    internal void Substep(float dt)
    {
        LastDt=dt; Contacts.Clear(); JawNormals.Clear(); Planted.Clear(); Engine.Timestep(dt);
        RememberSkinStepTimes(dt);
    }
    internal void RememberSkinStepTimes(float dt)
    {
        foreach (int id in SkinStepTimes.Keys)
            if (Engine.Bodies[new BodyHandle(id)].Awake) SkinStepTimes[id] = dt;
    }
    public void Dispose() { Engine.Dispose(); pool.Clear(); }

    private struct Gravity(float acceleration) : IPoseIntegratorCallbacks
    {
        public readonly AngularIntegrationMode AngularIntegrationMode => AngularIntegrationMode.ConserveMomentum;
        public readonly bool AllowSubstepsForUnconstrainedBodies => false;
        public readonly bool IntegrateVelocityForKinematics => false;
        public void Initialize(PhysicsWorld simulation) { }
        public void PrepareForIntegration(float dt) { }
        public void IntegrateVelocity(Vector<int> indices, Vector3Wide positions, QuaternionWide rotations,
            BodyInertiaWide inertias, Vector<int> mask, int worker, Vector<float> dt, ref BodyVelocityWide velocity)
        {
            velocity.Linear.Z -= dt * new Vector<float>(acceleration);
        }
    }
    private struct ContactPolicy(RigidMechanics owner) : INarrowPhaseCallbacks
    {
        private static int Key(CollidableReference c) => c.Mobility == CollidableMobility.Static ? -1 - c.StaticHandle.Value : c.BodyHandle.Value;
        public void Initialize(PhysicsWorld simulation) { }
        public void Dispose() { }
        public bool AllowContactGeneration(int worker, CollidableReference a, CollidableReference b, ref float margin) =>
            !owner.adjacent.Contains(Pair(Key(a), Key(b)));
        public bool AllowContactGeneration(int worker, CollidablePair pair, int a, int b) =>
            !(a >= 9 && owner.SocketGuides.Contains((Key(pair.A),Key(pair.B))) ||
              b >= 9 && owner.SocketGuides.Contains((Key(pair.B),Key(pair.A))));
        public bool ConfigureContactManifold(int worker, CollidablePair pair, int a, int b, ref ConvexContactManifold manifold)
        {
            if (manifold.Count > 0 && Math.Abs(manifold.Normal.Z) > .5f)
            {
                for (int i = 0; i < manifold.Count; i++) if (manifold.GetDepth(ref manifold, i) >= -owner.Settings.TouchTolerance)
                {
                    if (manifold.Normal.Z > .5f) owner.Planted.Add((Key(pair.A), a));
                    else owner.Planted.Add((Key(pair.B), b));
                    break;
                }
            }
            return true;
        }
        public bool ConfigureContactManifold<T>(int worker, CollidablePair pair, ref T manifold, out PairMaterialProperties material)
            where T : unmanaged, IContactManifold<T>
        {
            var key = Pair(Key(pair.A), Key(pair.B));
            material = new PairMaterialProperties(Math.Min(owner.friction.GetValueOrDefault(key.Item1, .65f),
                owner.friction.GetValueOrDefault(key.Item2, .65f)), 1.5f, new SpringSettings(owner.Settings.ContactFrequency, 1));
            for (int i = 0; i < manifold.Count; i++)
                if (manifold.GetDepth(ref manifold, i) >= -owner.Settings.TouchTolerance)
                {
                    owner.Contacts.Add(key);
                    int a = Key(pair.A), b = Key(pair.B);
                    if (owner.JawBodies.Contains(a) || owner.JawBodies.Contains(b))
                    {
                        manifold.GetContact(i, out _, out var n, out _, out _);
                        if (owner.JawBodies.Contains(a)) owner.JawNormals[(a, b)] = n;
                        if (owner.JawBodies.Contains(b)) owner.JawNormals[(b, a)] = -n;
                    }
                    break;
                }
            return true;
        }
    }
}
