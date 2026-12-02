using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace CritterWars.Models;

public readonly record struct Cell(int X, int Y, int Z)
{
    public static Cell operator +(Cell a, Cell b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
}
public readonly record struct Box3(Cell At, int W, int D, int H)
{
    public int Top => At.Z + H;
    [System.Text.Json.Serialization.JsonIgnore]
    public Vector3 Center => new(At.X + W / 2f, At.Y + D / 2f, At.Z + H / 2f);
    public IEnumerable<Cell> Cells()
    {
        for (int z = At.Z; z < Top; z++)
            for (int y = At.Y; y < At.Y + D; y++)
                for (int x = At.X; x < At.X + W; x++) yield return new(x, y, z);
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
    public bool Open, Loose;
    public double Damage, Load, Stress, FallSpeed, FallDistance;
}
public record Face(int A, int B, int Axis, double Area, Vector3 Center, Vector3 Span)
{
    public double Capacity(Structure s) => Area * Math.Min(s.Blocks[A].Product.Strength, s.Blocks[B].Product.Strength);
}
public sealed class Structure(Definitions config)
{
    private static readonly Cell[] Directions = [new(1, 0, 0), new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0), new(0, 0, 1), new(0, 0, -1)];
    private readonly Dictionary<Cell, int> grid = [];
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
    // Open doors retain their lintel and structural connections.
    public Block? At(Cell c) => grid.TryGetValue(c, out int id) ? Blocks[id] : null;
    public bool Fits(Box3 box) => box.At.X >= 0 && box.At.Y >= 0 && box.At.Z >= 0 && box.Top <= 128 &&
        box.At.X + box.W <= config.Map.Width && box.At.Y + box.D <= config.Map.Height && box.Cells().All(c => !grid.ContainsKey(c));
    public IEnumerable<Block> Nearby(double x, double y, double z, double radius)
    {
        var ids = new SortedSet<int>();
        for (int k = Math.Max(0, (int)Math.Floor(z - radius)); k <= Math.Min(127, (int)(z + radius)); k++)
            for (int j = Math.Max(0, (int)Math.Floor(y - radius)); j <= Math.Min(config.Map.Height - 1, (int)(y + radius)); j++)
                for (int i = Math.Max(0, (int)Math.Floor(x - radius)); i <= Math.Min(config.Map.Width - 1, (int)(x + radius)); i++)
                    if (grid.TryGetValue(new(i, j, k), out int id)) ids.Add(id);
        return ids.Select(id => Blocks[id]);
    }
    public List<Face> Faces(Box3 box, int id = 0)
    {
        var others = new SortedSet<int>();
        foreach (var cell in box.Cells())
            foreach (var delta in Directions)
                if (grid.TryGetValue(cell + delta, out var n) && n != id) others.Add(n);
        var faces = new List<Face>();
        foreach (int n in others)
        {
            var b = Blocks[n].Box;
            var lo = Vector3.Max(new(box.At.X, box.At.Y, box.At.Z), new(b.At.X, b.At.Y, b.At.Z));
            var hi = Vector3.Min(new(box.At.X + box.W, box.At.Y + box.D, box.Top), new(b.At.X + b.W, b.At.Y + b.D, b.Top));
            var d = hi - lo;
            int axis = d.X == 0 ? 0 : d.Y == 0 ? 1 : 2;
            double area = axis == 0 ? d.Y * d.Z : axis == 1 ? d.X * d.Z : d.X * d.Y;
            if (area > 0) faces.Add(new(id, n, axis, area, (lo + hi) / 2, d));
        }
        return faces;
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
        Insert(b, built);
        return b;
    }
    public void PutDown(Block b, Box3 box)
    {
        if (!Fits(box)) throw new InvalidOperationException("occupied");
        b.Box = box; b.Loose = true; b.FallDistance = b.FallSpeed = 0;
        Insert(b, false);
    }
    private void Insert(Block b, bool built)
    {
        Blocks.Add(b.Id, b);
        Revision++;
        IndexFaces(b, built);
        foreach (var c in b.Box.Cells()) grid.Add(c, b.Id);
        Dirty = true;
    }
    public bool Covered(Block b) => b.Box.Cells().Any(c => c.Z == b.Box.Top - 1 && At(c + new Cell(0, 0, 1)) != null);
    private void Unlink(int id)
    {
        foreach (var n in geometry[id].Keys) bonds.Remove(Key(id, n));
    }
    public void Remove(Block b)
    {
        ForgetFaces(b); contactCounts.Remove(b.Id); changed.Remove(b.Id);
        Revision++;
        foreach (var c in b.Box.Cells()) grid.Remove(c);
        Blocks.Remove(b.Id); falling.Remove(b.Id); pushes.Remove(b.Id); payload.Remove(b.Id); travel.Remove(b.Id);
        Dirty = true;
    }
    private void Break(Block b, string why)
    {
        LastFailure = $"{b.Id} · {why}";
        Remove(b); Fractured?.Invoke(b);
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
        pushes[b.Id] = pushes.GetValueOrDefault(b.Id) + new Vector3(direction * (float)force, 0);
        changed.Add(b.Id); Dirty = true;
    }

    private record Edge(int Other, Face Face, bool Bonded);
    public void Step(double dt)
    {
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
        if (travel[b.Id] < 1) return false;
        travel[b.Id] = 0;
        return Shift(b, f.X + moment.Y, f.Y - moment.X);
    }
    private bool Shift(Block b, double x, double y)
    {
        var offset = Math.Abs(x) > Math.Abs(y) ? new Cell(Math.Sign(x), 0, 0) : new Cell(0, Math.Sign(y), 0);
        if (offset == default) return false;
        return MoveLoose(b, offset);
    }
    private bool MoveLoose(Block b, Cell offset)
    {
        return MoveLoose(b, b.Box with { At = b.Box.At + offset });
    }
    private bool Tip(Block b, double x, double y)
    {
        var box = b.Box;
        if (x == 0 && y == 0) return false;
        bool alongX = Math.Abs(x) > Math.Abs(y);
        var next = alongX ? new Box3(box.At + new Cell(x > 0 ? box.W : -box.H, 0, 0), box.H, box.D, box.W) :
            new Box3(box.At + new Cell(0, y > 0 ? box.D : -box.H, 0), box.W, box.H, box.D);
        if (!MoveLoose(b, next)) return false;
        LastFailure = $"{b.Id} · gekippt"; return true;
    }
    private bool MoveLoose(Block b, Box3 next)
    {
        var before = b.Box;
        foreach (var c in before.Cells()) grid.Remove(c);
        bool ok = Fits(next);
        if (ok) { ForgetFaces(b); b.Box = next; b.Loose = true; IndexFaces(b, false); pushes.Remove(b.Id); Revision++; Dirty = true; LastFailure = $"{b.Id} · verlagert"; }
        foreach (var c in b.Box.Cells()) grid.Add(c, b.Id);
        return ok;
    }
    private void IntegrateFalls(double dt)
    {
        foreach (var id in falling.OrderBy(i => Blocks[i].Box.At.Z).ThenBy(i => i).ToArray())
        {
            var b = Blocks[id]; b.FallSpeed += config.Physics.Gravity * dt; b.FallDistance += b.FallSpeed * dt;
            while (b.FallDistance >= 1)
            {
                if (!MoveLoose(b, new Cell(0, 0, -1))) { b.FallDistance = b.FallSpeed = 0; falling.Remove(id); changed.Add(id); Dirty = true; break; }
                b.FallDistance--;
                if (b.Box.At.Z == 0) { b.FallSpeed = b.FallDistance = 0; falling.Remove(id); break; }
            }
        }
    }
}
