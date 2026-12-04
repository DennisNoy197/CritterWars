using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace CritterWars.World;

public readonly record struct Cell(int X, int Y, int Z)
{
    public static Cell operator +(Cell a, Cell b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
}
// Construction coordinates use tenths of a metre. Snap after sums to keep shared faces identical.
public readonly record struct WorldPoint(float X, float Y, float Z)
{
    internal static float Snap(float v) => MathF.Round(v * 10) / 10;
    internal WorldPoint Snapped() => new(Snap(X), Snap(Y), Snap(Z));
    public static implicit operator WorldPoint(Cell c) => new(c.X, c.Y, c.Z);
    public static WorldPoint operator +(WorldPoint a, WorldPoint b) => new(Snap(a.X + b.X), Snap(a.Y + b.Y), Snap(a.Z + b.Z));
}
public readonly record struct Box3(WorldPoint At, float W, float D, float H)
{
    private readonly WorldPoint at = At.Snapped();
    public WorldPoint At { get => at; init => at = value.Snapped(); }
    public float Top => WorldPoint.Snap(At.Z + H);
    [System.Text.Json.Serialization.JsonIgnore]
    public Vector3 Center => new(At.X + W / 2, At.Y + D / 2, At.Z + H / 2);
    internal Vector3 Min => new(At.X, At.Y, At.Z);
    internal Vector3 Max => new(WorldPoint.Snap(At.X + W), WorldPoint.Snap(At.Y + D), Top);
    public IEnumerable<Cell> Cells()
    {
        var max = Max;
        for (int z = (int)MathF.Floor(At.Z); z < max.Z; z++)
            for (int y = (int)MathF.Floor(At.Y); y < max.Y; y++)
                for (int x = (int)MathF.Floor(At.X); x < max.X; x++) yield return new(x, y, z);
    }
    public double Distance(double x, double y, double z)
    {
        double dx = x - Math.Clamp(x, At.X, At.X + W), dy = y - Math.Clamp(y, At.Y, At.Y + D), dz = z - Math.Clamp(z, At.Z, Top);
        return Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }
}
public sealed class Block(int id, Product product, Box3 box, int owner)
{
    public int Id { get; } = id;
    public Product Product { get; } = product;
    public Box3 Box = box;
    public int Owner = owner;
    public SolidPose? PhysicalPose { get; internal set; }
    internal BepuPhysics.BodyHandle Handle;
    public PartOrientation Orientation = PartOrientation.Identity;
    internal void Turn(int axis)
    {
        Box = axis switch
        {
            1 => Box with { D = Box.H, H = Box.D },
            2 => Box with { W = Box.H, H = Box.W },
            3 => Box with { W = Box.D, D = Box.W },
            _ => throw new ArgumentOutOfRangeException(nameof(axis))
        };
        Orientation = Orientation.Turn(axis);
    }
    public bool Open, Loose;
    public double Damage, Load, Stress, FallSpeed, FallDistance;
}
public record Face(int A, int B, int Axis, double Area, Vector3 Center, Vector3 Span)
{
    public double Capacity(Structure s) => Area * Math.Min(s.Blocks[A].Product.Strength, s.Blocks[B].Product.Strength);
}
public sealed class Structure(Definitions config)
{
    internal RigidMechanics? Mechanics;
    private readonly Dictionary<Cell, HashSet<int>> grid = [];
    private int highestBucket;
    private readonly float movementStep = config.Templates.Values.Any(shape => shape.HasFraction) ? .1f : 1f;
    private readonly Dictionary<(int, int), Face> bonds = [];
    private readonly Dictionary<int, SortedDictionary<int, Face>> geometry = [];
    private readonly SortedSet<int> changed = [];
    private readonly Dictionary<int, int> contactCounts = [];
    private readonly SortedSet<int> falling = [];
    private readonly Dictionary<int, Vector3> pushes = [];
    private readonly Dictionary<int, double> payload = [];
    private readonly Dictionary<int, double> travel = [];
    private int sequence = 1;
    public SortedDictionary<int, Block> Blocks { get; } = [];
    public IEnumerable<Face> Bonds => bonds.Values;
    public int Contacts { get; private set; }
    public int Iterations { get; private set; }
    public int TickIterations { get; private set; }
    public int EvaluatedContacts { get; private set; }
    public long Rebuilds { get; private set; }
    public bool Dirty { get; private set; } = true;
    public int Active => falling.Count;
    public long Revision { get; private set; }
    public string LastFailure { get; private set; } = "";
    public Action<Block>? Fractured;
    internal Action<Block>? Removing;
    // Open doors retain their lintel and structural connections.
    public Block? At(WorldPoint p)
    {
        Cell bucket = new((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y), (int)MathF.Floor(p.Z));
        if (!grid.TryGetValue(bucket, out var ids)) return null;
        foreach (int id in ids)
        {
            var b = Blocks[id]; var lo = b.Box.At; var hi = b.Box.Max;
            if (p.X >= lo.X && p.X < hi.X && p.Y >= lo.Y && p.Y < hi.Y && p.Z >= lo.Z && p.Z < hi.Z) return b;
        }
        return null;
    }
    internal float? FootSurface(Vector2 point, float height, float reach)
    {
        // Follow solid material upward from the leg's reference plane. A roof above an
        // open passage is not a landing surface for a foot walking underneath it.
        float z = height;
        while (At(new(point.X, point.Y, z + .001f)) is { Open: false } solid)
        {
            z = solid.Box.Top;
            if (z > height + reach) return null;
        }
        if (z > height || height == 0) return z;
        if (At(new(point.X, point.Y, height - .001f)) is { Open: false } support && support.Box.Top == height)
            return height;

        float? highest = height <= reach ? 0f : null;
        for (int k = Math.Max(0, (int)MathF.Floor(height - reach)); k <= (int)MathF.Floor(height); k++)
        {
            if (!grid.TryGetValue(new((int)MathF.Floor(point.X), (int)MathF.Floor(point.Y), k), out var ids)) continue;
            foreach (int id in ids)
            {
                var b = Blocks[id]; var box = b.Box;
                if (!b.Open && box.Top <= height && box.Top >= height - reach &&
                    point.X >= box.At.X && point.X < box.Max.X && point.Y >= box.At.Y && point.Y < box.Max.Y)
                    highest = Math.Max(highest ?? 0, box.Top);
            }
        }
        return highest;
    }

    internal IEnumerable<Block> Candidates(Vector3 lo, Vector3 hi)
    {
        if (grid.Count == 0) return [];
        var ids = new SortedSet<int>();
        for (int z = Math.Max(0, (int)MathF.Floor(lo.Z)); z <= Math.Min(highestBucket, (int)MathF.Floor(hi.Z)); z++)
            for (int y = Math.Max(0, (int)MathF.Floor(lo.Y)); y <= Math.Min(config.Map.Height - 1, (int)MathF.Floor(hi.Y)); y++)
                for (int x = Math.Max(0, (int)MathF.Floor(lo.X)); x <= Math.Min(config.Map.Width - 1, (int)MathF.Floor(hi.X)); x++)
                    if (grid.TryGetValue(new(x, y, z), out var bucket)) ids.UnionWith(bucket);
        return ids.Select(id => Blocks[id]);
    }
    public IEnumerable<Block> Nearby(double x, double y, double z, double radius)
    {
        Vector3 p = new((float)x, (float)y, (float)z), r = new((float)radius);
        return Candidates(p - r, p + r);
    }
    public bool Fits(Box3 box)
    {
        if (box.At.X < 0 || box.At.Y < 0 || box.At.Z < 0 || box.Top > 128 ||
            box.Max.X > config.Map.Width || box.Max.Y > config.Map.Height) return false;
        foreach (var b in Candidates(box.Min, box.Max))
        {
            var span = Vector3.Min(b.Box.Max, box.Max) - Vector3.Max(b.Box.Min, box.Min);
            if (span.X > 0 && span.Y > 0 && span.Z > 0) return false;
        }
        return true;
    }
    public List<Face> Faces(Box3 box, int id = 0)
    {
        var faces = new List<Face>();
        foreach (var b in Candidates(box.Min - new Vector3(.001f), box.Max))
        {
            if (b.Id == id) continue;
            var lo = Vector3.Max(box.Min, b.Box.Min);
            var hi = Vector3.Min(box.Max, b.Box.Max);
            var d = hi - lo;
            if (d.X < 0 || d.Y < 0 || d.Z < 0) continue;
            int axis = d.X == 0 ? 0 : d.Y == 0 ? 1 : d.Z == 0 ? 2 : -1;
            if (axis < 0) continue;
            double area = axis == 0 ? d.Y * d.Z : axis == 1 ? d.X * d.Z : d.X * d.Y;
            if (area > 0) faces.Add(new(id, b.Id, axis, area, (lo + hi) / 2, d));
        }
        return faces;
    }
    private void IndexBox(Block b, bool insert)
    {
        foreach (var cell in b.Box.Cells())
        {
            if (insert)
            {
                if (!grid.TryGetValue(cell, out var bucket)) grid[cell] = bucket = [];
                bucket.Add(b.Id);
                highestBucket = Math.Max(highestBucket, cell.Z);
            }
            else if (grid[cell].Remove(b.Id) && grid[cell].Count == 0) grid.Remove(cell);
        }
    }
    private static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);
    private void IndexFaces(Block b, bool built)
    {
        geometry[b.Id] = [];
        foreach (var f in Faces(b.Box, b.Id))
        {
            geometry[b.Id].Add(f.B, f); geometry[f.B].Add(b.Id, f);
            if (built && !Blocks[f.B].Loose) bonds.Add(Key(f.A, f.B), f);
        }
        changed.Add(b.Id);
    }
    private void ForgetFaces(Block b)
    {
        foreach (int n in geometry[b.Id].Keys)
        {
            geometry[n].Remove(b.Id); bonds.Remove(Key(b.Id, n)); changed.Add(n);
        }
        geometry.Remove(b.Id);
    }
    public Block Add(Product p, Box3 box, int owner, bool built = true)
    {
        if (!new[] { box.W, box.D, box.H }.Order().SequenceEqual(new[] { p.Shape.X, p.Shape.Y, p.Shape.Z }.Order()))
            throw new ArgumentException("Körpermaße passen nicht zur Bauteilvorlage.");
        if (!Fits(box)) throw new InvalidOperationException("occupied");
        var b = new Block(sequence++, p, box, owner) { Loose = !built };
        if(Mechanics!=null && !Mechanics.Fits(new(box.Center,Quaternion.Identity,new(box.W,box.D,box.H))))
            throw new InvalidOperationException("occupied");
        Insert(b, built);
        // Level, floor-supported scenery starts in equilibrium. Contact wakes it normally.
        if(Mechanics!=null && box.At.Z==0 && Mechanics.Chassis.All(h=>Vector3.DistanceSquared(Mechanics.Engine.Bodies[h].Pose.Position,box.Center)>25))
        { var solid=Mechanics.Engine.Bodies[b.Handle]; solid.Awake=false; }
        return b;
    }
    internal Block NewWorkpiece(Product p, int owner) => new(sequence++, p, new(default, p.Shape.X, p.Shape.Y, p.Shape.Z), owner);
    public void PutDown(Block b, Box3 box, bool built = false)
    {
        if (!Fits(box)) throw new InvalidOperationException("occupied");
        b.Box = box; b.Loose = !built; b.FallDistance = b.FallSpeed = 0;
        Insert(b, built);
    }
    private void Insert(Block b, bool built)
    {
        Blocks.Add(b.Id, b);
        Revision++;
        if(Mechanics!=null)
        {
            var pose=b.PhysicalPose??new SolidPose(b.Box.Center,Quaternion.Identity,new(b.Box.W,b.Box.D,b.Box.H));
            b.PhysicalPose=pose; b.Handle=Mechanics.Body(pose,(float)b.Product.Mass,(float)b.Product.Friction);
            Mechanics.Blocks.Add(b.Handle.Value,b); b.Loose=true;
        }
        else IndexFaces(b, built);
        IndexBox(b, true);
        Dirty = true;
    }
    internal void Spawn(Block b,SolidPose pose)
    {
        b.PhysicalPose=pose; b.Box=Bounds(pose); Insert(b,false);
    }
    internal static Box3 Bounds(SolidPose p)
    {
        var half=(Vector3.Abs(Vector3.Transform(Vector3.UnitX,p.Rotation))*p.Size.X+
            Vector3.Abs(Vector3.Transform(Vector3.UnitY,p.Rotation))*p.Size.Y+
            Vector3.Abs(Vector3.Transform(Vector3.UnitZ,p.Rotation))*p.Size.Z)*.5f;
        var lo=p.Center-half;
        return new(new(lo.X,lo.Y,lo.Z),half.X*2,half.Y*2,half.Z*2);
    }
    internal void ReadPhysical()
    {
        Dirty=false; Contacts=Mechanics!.Contacts.Count; EvaluatedContacts=Contacts;
        foreach(var b in Blocks.Values)
        {
            var pose=Mechanics!.Pose(b.Handle);
            if(b.PhysicalPose==pose) continue;
            var bounds=Bounds(pose);
            if(b.Box!=bounds) { IndexBox(b,false); b.Box=bounds; IndexBox(b,true); }
            b.PhysicalPose=pose; Revision++;
        }
    }
    public bool Covered(Block b) => Mechanics!=null ? Nearby(b.Box.Center.X,b.Box.Center.Y,b.Box.Top,.1).Any(n=>n!=b && n.Box.At.Z>=b.Box.Top-.05f) : geometry[b.Id].Values.Any(f => f.Axis == 2 && f.Center.Z == b.Box.Top);
    private void Unlink(int id)
    {
        foreach (var n in geometry[id].Keys) bonds.Remove(Key(id, n));
    }
    public void Remove(Block b)
    {
        Removing?.Invoke(b);
        if(Mechanics==null) ForgetFaces(b); else Mechanics.Remove(b.Handle);
        contactCounts.Remove(b.Id); changed.Remove(b.Id);
        Revision++;
        IndexBox(b, false);
        Blocks.Remove(b.Id); falling.Remove(b.Id); pushes.Remove(b.Id); payload.Remove(b.Id); travel.Remove(b.Id);
        Dirty = true;
    }
    private void Break(Block b, string why)
    {
        LastFailure = $"{b.Id} · {why}";
        Remove(b); Fractured?.Invoke(b);
    }
    internal void ToggleDoor(Block door)
    {
        door.Open = !door.Open;
        Revision++;
    }
    public void SetLoad(int id, double force)
    {
        if (!Blocks.ContainsKey(id) || Math.Abs(payload.GetValueOrDefault(id) - force) < 1e-8) return;
        payload[id] = force; changed.Add(id); Dirty = true;
    }
    public void Hit(Block b, Vector2 direction, double force, double area, double duration)
    {
        if (force <= 0 || !Blocks.ContainsKey(b.Id)) return;
        double pressure = force / area;
        b.Damage += Math.Max(0, pressure / b.Product.Strength - 1) * Math.Min(1, pressure / b.Product.Hardness) * duration;
        if (b.Damage >= 1) { Break(b, "lokaler Bruch"); return; }
        if(Mechanics!=null) return;
        pushes[b.Id] = pushes.GetValueOrDefault(b.Id) + new Vector3(direction * (float)force, 0);
        changed.Add(b.Id); Dirty = true;
    }

    private record Edge(int Other, Face Face, bool Bonded);
    public void Step(double dt)
    {
        if(Mechanics!=null) return;
        TickIterations = EvaluatedContacts = 0;
        IntegrateFalls(dt);
        if (!Dirty) return;
        // Recompute after each failed contact. Pending cascades continue next tick.
        for (int pass = 0; pass < config.Physics.Cascade && Dirty; pass++)
        {
            Dirty = false;
            var region = new SortedSet<int>(changed.Where(Blocks.ContainsKey)); changed.Clear();
            Queue<int> nodes = new(region);
            while (nodes.TryDequeue(out var id))
                foreach (var n in geometry[id].Keys)
                    if (region.Add(n)) nodes.Enqueue(n);
            Solve(region.Select(id => Blocks[id]).ToArray());
            if (Dirty) changed.UnionWith(region.Where(Blocks.ContainsKey));
            Contacts = contactCounts.Values.Sum();
        }
        if (!Dirty && pushes.Count != 0)
        {
            changed.UnionWith(pushes.Keys); pushes.Clear(); Dirty = true;
        }
    }

    private void Solve(Block[] region)
    {
        Rebuilds++;
        var edges = region.ToDictionary(b => b.Id, _ => new List<Edge>());
        foreach (var b in region) contactCounts[b.Id] = b.Box.At.Z == 0 ? 1 : 0;
        foreach (var b in region)
            foreach (var entry in geometry[b.Id])
            {
                if (entry.Key <= b.Id) continue;
                var f = entry.Value;
                bool bonded = bonds.ContainsKey(Key(f.A, f.B));
                if (!bonded && f.Axis != 2) continue;
                edges[f.A].Add(new(f.B, f, bonded)); edges[f.B].Add(new(f.A, f, bonded)); contactCounts[b.Id]++;
            }
        // Shortest compliance to ground; unilateral contacts only transmit downward.
        var depth = region.ToDictionary(b => b.Id, _ => double.PositiveInfinity);
        EvaluatedContacts += region.Sum(b => contactCounts[b.Id]);
        var queue = new PriorityQueue<int, (double, int)>();
        foreach (var b in region.Where(b => b.Box.At.Z == 0))
        {
            depth[b.Id] = 0; queue.Enqueue(b.Id, (0, b.Id));
        }
        while (queue.TryDequeue(out var id, out var priority))
        {
            if (priority.Item1 > depth[id]) continue;
            foreach (var e in edges[id])
            {
                if (!e.Bonded && Blocks[e.Other].Box.Center.Z < Blocks[id].Box.Center.Z) continue;
                double candidate = depth[id] + 1 / e.Face.Area;
                if (candidate >= depth[e.Other]) continue;
                depth[e.Other] = candidate; queue.Enqueue(e.Other, (candidate, e.Other));
            }
        }
        // Relax scalar support potentials to include parallel paths around openings.
        var potential = new Dictionary<int, double>(depth);
        Iterations = 0;
        for (int it = 0; it < config.Physics.Iterations; it++)
        {
            double change = 0;
            foreach (var b in region)
            {
                if (depth[b.Id] == 0 || !double.IsFinite(depth[b.Id])) continue;
                double sum = 1, weight = 0;
                foreach (var e in edges[b.Id])
                {
                    if (!e.Bonded && Blocks[e.Other].Box.Center.Z >= b.Box.Center.Z) continue;
                    sum += potential[e.Other] * e.Face.Area; weight += e.Face.Area;
                }
                double v = sum / Math.Max(weight, 1e-9);
                change = Math.Max(change, Math.Abs(potential[b.Id] - v)); potential[b.Id] = v;
            }
            Iterations++;
            if (change < 1e-5) break;
        }
        TickIterations += Iterations;
        // A tight iteration budget can leave a local potential minimum. The initial
        // shortest path field always has a descending admissible edge to ground.
        if (region.Any(b => b.Box.At.Z > 0 && double.IsFinite(depth[b.Id]) &&
            !edges[b.Id].Any(e => potential[e.Other] < potential[b.Id] &&
                (e.Bonded || Blocks[e.Other].Box.Center.Z < b.Box.Center.Z)))) potential = depth;
        var forces = region.ToDictionary(b => b.Id, b => pushes.GetValueOrDefault(b.Id) +
            new Vector3(0, 0, -(float)(b.Product.Mass * config.Physics.Gravity + payload.GetValueOrDefault(b.Id))));
        var moments = region.ToDictionary(b => b.Id, _ => Vector3.Zero);
        foreach (var b in region.OrderByDescending(b => potential[b.Id]).ThenBy(b => b.Id))
        {
            b.Stress = 0;
            if (!double.IsFinite(depth[b.Id]))
            {
                if (!b.Loose) { Unlink(b.Id); b.Loose = true; Revision++; Dirty = true; }
                falling.Add(b.Id); continue;
            }
            falling.Remove(b.Id);
            var f = forces[b.Id]; var moment = moments[b.Id]; b.Load = Math.Max(0, -f.Z);
            var supports = edges[b.Id].Where(e => potential[e.Other] < potential[b.Id] &&
                (e.Bonded || Blocks[e.Other].Box.Center.Z < b.Box.Center.Z)).ToList();
            double Weight(Edge e) => e.Face.Area * (potential[b.Id] - potential[e.Other]);
            if (b.Box.At.Z == 0 || supports.Count == 0)
            {
                continue;
            }
            double total = supports.Sum(Weight);
            var centroid = Vector3.Zero;
            foreach (var e in supports) centroid += e.Face.Center * (float)(Weight(e) / total);
            var residual = moment + Vector3.Cross(b.Box.Center - centroid, f);
            foreach (var e in supports)
            {
                var other = Blocks[e.Other]; float fraction = (float)(Weight(e) / total);
                var part = f * fraction; var torque = residual * fraction;
                // Parallel, spaced supports resist a couple through their combined footprint.
                double lever = Math.Max(0.5, Math.Max(e.Face.Span.X, Math.Max(e.Face.Span.Y, e.Face.Span.Z)) / 2 +
                    Vector3.Distance(e.Face.Center, centroid));
                double stress = (part.Length() + torque.Length() / lever) / e.Face.Area;
                b.Stress = Math.Max(b.Stress, stress);
                double limit = Math.Min(b.Product.Strength * (1 - b.Damage), other.Product.Strength * (1 - other.Damage));
                if (stress > limit)
                {
                    if (e.Face.Axis == 2 && other.Box.Center.Z < b.Box.Center.Z && -part.Z / e.Face.Area > limit)
                        Break(b.Product.Strength * (1 - b.Damage) <= other.Product.Strength * (1 - other.Damage) ? b : other, "Druckbruch");
                    else if (e.Bonded) { bonds.Remove(Key(b.Id, other.Id)); LastFailure = $"{b.Id}/{other.Id} · Biegung/Schub"; Dirty = true; }
                    else if (SlipContact(b, other, e.Face, part, torque)) return;
                    if (Dirty) return;
                }
                if (!e.Bonded && SlipContact(b, other, e.Face, part, torque)) return;
                forces[other.Id] += part;
                moments[other.Id] += torque + Vector3.Cross(e.Face.Center - other.Box.Center, part);
            }
        }
        var feet = region.Where(b => b.Box.At.Z == 0).ToArray();
        if (pushes.Count > 0 && feet.Length > 1 && !ShareHorizontalLoad(feet, edges, forces)) return;
        foreach (var b in feet)
            if (GroundResponse(b, forces[b.Id], moments[b.Id])) return;
    }
    // Equal ground stiffness per unit area. Connected feet transfer in-plane forces through
    // face springs. Evaluate each face before opposite reactions cancel at the ground.
    private bool ShareHorizontalLoad(Block[] feet, Dictionary<int, List<Edge>> edges, Dictionary<int, Vector3> forces)
    {
        var deflection = feet.ToDictionary(b => b.Id, _ => Vector2.Zero);
        for (int it = 0; it < config.Physics.Iterations; it++)
        {
            TickIterations++;
            double change = 0;
            foreach (var b in feet)
            {
                var rhs = new Vector2(forces[b.Id].X, forces[b.Id].Y);
                double stiffness = b.Box.W * b.Box.D;
                foreach (var e in edges[b.Id])
                {
                    if (!e.Bonded || !deflection.TryGetValue(e.Other, out var neighbour)) continue;
                    double k = e.Face.Area / Vector3.Distance(b.Box.Center, Blocks[e.Other].Box.Center);
                    rhs += neighbour * (float)k; stiffness += k;
                }
                var v = rhs / (float)stiffness; change = Math.Max(change, Vector2.Distance(v, deflection[b.Id])); deflection[b.Id] = v;
            }
            if (change < 1e-5) break;
        }
        foreach (var b in feet)
        {
            foreach (var e in edges[b.Id])
            {
                if (!e.Bonded || e.Other <= b.Id || !deflection.ContainsKey(e.Other)) continue;
                var other = Blocks[e.Other];
                var transfer = (deflection[b.Id] - deflection[e.Other]) * (float)(e.Face.Area / Vector3.Distance(b.Box.Center, other.Box.Center));
                var limit = e.Face.Capacity(this) * (1 - Math.Max(b.Damage, other.Damage));
                if (transfer.Length() <= limit) continue;
                var normal = Vector2.Normalize(new Vector2(other.Box.Center.X - b.Box.Center.X, other.Box.Center.Y - b.Box.Center.Y));
                if (Vector2.Dot(transfer, normal) > limit) Break(b.Product.Strength <= other.Product.Strength ? b : other, "seitlicher Druckbruch");
                else { bonds.Remove(Key(b.Id, other.Id)); Dirty = true; LastFailure = $"{b.Id}/{other.Id} · seitlicher Abriss"; }
                return false;
            }
            var reaction = deflection[b.Id] * (b.Box.W * b.Box.D); forces[b.Id] = new(reaction, forces[b.Id].Z);
        }
        return true;
    }
    private bool SlipContact(Block b, Block support, Face face, Vector3 f, Vector3 moment)
    {
        var mu = Math.Min(b.Product.Friction, support.Product.Friction);
        if (Math.Abs(f.X) + Math.Abs(f.Y) <= mu * Math.Abs(f.Z) &&
            Math.Abs(moment.X) <= Math.Abs(f.Z) * face.Span.Y / 2 && Math.Abs(moment.Y) <= Math.Abs(f.Z) * face.Span.X / 2) return false;
        return Shift(b, f.X + moment.Y, f.Y - moment.X);
    }
    private bool GroundResponse(Block b, Vector3 f, Vector3 moment)
    {
        double normal = Math.Abs(f.Z), area = b.Box.W * b.Box.D;
        b.Stress = normal / area;
        if (b.Stress > b.Product.Strength * (1 - b.Damage)) { Break(b, "Druck am Boden"); return true; }
        double side = Math.Sqrt(f.X * f.X + f.Y * f.Y);
        double resistance = normal * Math.Min(b.Product.Friction, config.Physics.Friction);
        bool tip = Math.Abs(moment.Y + f.X * b.Box.Center.Z) > normal * b.Box.W / 2 ||
            Math.Abs(moment.X - f.Y * b.Box.Center.Z) > normal * b.Box.D / 2;
        if (tip && Tip(b, f.X + moment.Y, f.Y - moment.X)) return true;
        if (side <= resistance) return false;
        // Accumulate sub-grid displacement over finite impulses.
        travel[b.Id] = travel.GetValueOrDefault(b.Id) + (tip ? 1 : Math.Max(0, side - resistance) / Math.Max(b.Product.Mass, .001) / config.Physics.Hz);
        if (travel[b.Id] < movementStep) return false;
        travel[b.Id] = 0;
        return Shift(b, f.X + moment.Y, f.Y - moment.X);
    }
    private bool Shift(Block b, double x, double y)
    {
        var offset = Math.Abs(x) > Math.Abs(y) ? new WorldPoint(Math.Sign(x) * movementStep, 0, 0) : new WorldPoint(0, Math.Sign(y) * movementStep, 0);
        if (offset == default) return false;
        return MoveLoose(b, offset);
    }
    private bool MoveLoose(Block b, WorldPoint offset)
    {
        return MoveLoose(b, b.Box with { At = b.Box.At + offset });
    }
    private bool Tip(Block b, double x, double y)
    {
        var box = b.Box;
        if (x == 0 && y == 0) return false;
        bool alongX = Math.Abs(x) > Math.Abs(y);
        var next = alongX ? new Box3(box.At + new WorldPoint(x > 0 ? box.W : -box.H, 0, 0), box.H, box.D, box.W) :
            new Box3(box.At + new WorldPoint(0, y > 0 ? box.D : -box.H, 0), box.W, box.H, box.D);
        if (!MoveLoose(b, next)) return false;
        int axis = alongX ? 2 : 1;
        int turns = (alongX ? x > 0 : y < 0) ? 1 : 3;
        for (int i = 0; i < turns; i++) b.Orientation = b.Orientation.Turn(axis);
        LastFailure = $"{b.Id} · gekippt"; return true;
    }
    private bool MoveLoose(Block b, Box3 next)
    {
        IndexBox(b, false);
        bool ok = Fits(next);
        if (ok) { ForgetFaces(b); b.Box = next; b.Loose = true; IndexFaces(b, false); pushes.Remove(b.Id); Revision++; Dirty = true; LastFailure = $"{b.Id} · verlagert"; }
        IndexBox(b, true);
        return ok;
    }
    private void IntegrateFalls(double dt)
    {
        foreach (var id in falling.OrderBy(i => Blocks[i].Box.At.Z).ThenBy(i => i).ToArray())
        {
            var b = Blocks[id]; b.FallSpeed += config.Physics.Gravity * dt; b.FallDistance += b.FallSpeed * dt;
            // A carried part may be released between whole-metre layers on any map.
            float fallStep = .1f;
            while (b.FallDistance >= fallStep)
            {
                if (!MoveLoose(b, new WorldPoint(0, 0, -fallStep))) { b.FallDistance = b.FallSpeed = 0; falling.Remove(id); changed.Add(id); Dirty = true; break; }
                b.FallDistance -= fallStep;
                if (b.Box.At.Z == 0) { b.FallSpeed = b.FallDistance = 0; falling.Remove(id); break; }
            }
        }
    }
}
