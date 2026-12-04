using System;
using System.Collections.Generic;
using System.Linq;

namespace CritterWars.World;

public sealed partial class Simulation
{
    private readonly Dictionary<int, (long Revision, double Fraction)> coverage = [];
    public double Coverage(Depot d)
    {
        if (coverage.TryGetValue(d.Id, out var cache) && cache.Revision == Structure.Revision) return cache.Fraction;
        var area = d.Area;
        var roofs = Structure.Candidates(area.Min, new(area.Max.X, area.Max.Y, 128))
            .Where(b => b.Product.Template == "roof" && b.Box.At.Z > 0)
            .Select(b => (Lo: System.Numerics.Vector3.Max(area.Min, b.Box.Min), Hi: System.Numerics.Vector3.Min(area.Max, b.Box.Max)))
            .Where(r => r.Lo.X < r.Hi.X && r.Lo.Y < r.Hi.Y).ToArray();
        // Sweep strips so overlapping storeys shade their shared footprint only once.
        var xs = roofs.SelectMany(r => new[] { r.Lo.X, r.Hi.X }).Distinct().Order().ToArray();
        double covered = 0;
        for (int i = 1; i < xs.Length; i++)
        {
            float end = area.At.Y;
            foreach (var r in roofs.Where(r => r.Lo.X < xs[i] && r.Hi.X > xs[i-1]).OrderBy(r => r.Lo.Y))
            {
                covered += (xs[i] - xs[i-1]) * Math.Max(0, r.Hi.Y - Math.Max(end, r.Lo.Y));
                end = Math.Max(end, r.Hi.Y);
            }
        }
        double result = covered / (area.W * area.D); coverage[d.Id] = (Structure.Revision, result); return result;
    }
    private bool VisibleStock(Scorpion a, Depot d, double dist, bool access)
    {
        if (dist > Config.Physics.Sight) return false;
        double signal = (1 - Coverage(d)) * Math.Pow(Config.Physics.VisibilityScale / (dist + Config.Physics.Epsilon), 2);
        return access || Math.Min(1, signal) >= Config.Physics.Threshold;
    }
    private void Remember(Scorpion a, Depot d)
    {
        var old = a.Memory.GetValueOrDefault(d.Id + 1);
        var stock = old?.Inventory;
        if (stock == null || stock.Count != d.Stock.Count || d.Stock.Any(i => !stock.TryGetValue(i.Key, out double v) || v != i.Value))
            stock = new(d.Stock);
        a.Memory[d.Id + 1] = new(Tick, stock);
    }
    private void UpdateMemory()
    {
        foreach (var a in Animals)
        {
            a.Smell.Sample(a, Sources.Near(a.Position, Config.Physics.SmellRange + 2 * a.Radius), Config.Physics.SmellRange, Tick);
            foreach (var d in Depots)
            {
                double dist = Distance(a, d.Area);
                if (VisibleStock(a, d, dist, dist < a.Radius + 1 && DepotFor(a, new(Target: d.Id + 1)) != null)) Remember(a, d);
            }
        }
    }
    public object Observe(int id, string template = "brick", string? recipe = null)
    {
        var a = Animals[id];
        if(Mechanics!=null) return PhysicalObservation(a);
        recipe ??= Config.Recipes.Keys.First();
        var selectors = new List<Command> { new("grip"), new("drop"), new("claw"), new("sting") };
        selectors.AddRange(SourcesInReach(a).Select(s => new Command("collect", Target: s.Source.Id, Resource: s.Source.Kind)));
        selectors.AddRange(a.Inventory.Keys.Where(Config.Foods.ContainsKey).Select(k => new Command("eat", Resource: k)));
        foreach (string t in Config.Templates.Keys)
            foreach (string r in Config.Recipes.Keys) selectors.Add(new("craft", Template: t, Recipe: r));
        selectors.Add(new("build"));
        selectors.AddRange(Turns.Select(kind => new Command(kind)));
        var nearbyBlocks = Structure.Nearby(a.Position.X, a.Position.Y, a.Height, Config.Physics.Sight)
            .Where(b => Distance(a, b.Box) <= Config.Physics.Sight).ToArray();
        foreach (var b in nearbyBlocks.Where(b => Distance(a, b.Box) <= a.Reach))
        {
            selectors.Add(new("dismantle", Target: b.Id)); if (b.Product.Template == "door") selectors.Add(new("door", Target: b.Id));
        }
        var storage = new List<object>();
        foreach (var d in Depots)
        {
            double dist = Distance(a, d.Area); if (dist > Config.Physics.Sight) continue;
            double cover = Coverage(d);
            bool access = DepotFor(a, new(Target: d.Id + 1)) != null;
            bool seen = VisibleStock(a, d, dist, access);
            if (seen) Remember(a, d);
            if (access)
            {
                foreach (var k in d.Stock.Keys) selectors.Add(new("take", Target: d.Id + 1, Resource: k));
                foreach (var k in a.Inventory.Keys) selectors.Add(new("deposit", Target: d.Id + 1, Resource: k));
            }
            storage.Add(new { id = d.Id + 1, area = d.Area, coverage = cover, visible = seen, access, lastSeen = a.Memory.GetValueOrDefault(d.Id + 1) });
        }
        var other = Animals[1 - id];
        bool otherVisible = System.Numerics.Vector2.Distance(a.Position, other.Position) <= Config.Physics.Sight;
        return new
        {
            type = "observation",
            version = 1,
            episode = Episode,
            tick = Tick,
            animal = id,
            smell = a.Smell.Readings.ToArray(),
            body = new
            {
                x = a.Position.X,
                y = a.Position.Y,
                z = a.Height,
                a.Heading,
                a.Speed,
                a.TurnSpeed,
                a.Mass,
                load = a.Load,
                a.Reach,
                a.Force,
                a.Strength,
                a.Omega,
                a.Energy,
                a.Health,
                digesting = a.PendingEnergy,
                volume = a.Volume,
                a.Capacity,
                a.Stand,
                contactA = a.Grounded && (a.Stand == 0 || a.Swing >= 1 && CanPlant(a, 0)),
                contactB = a.Grounded && (a.Stand == 1 || a.Swing >= 1 && CanPlant(a, 1)),
                feet = a.FootReach.ToArray(),
                footTurn = a.FootTurn.ToArray(),
                joints = a.Joints.ToArray(),
                axes = a.Axes.ToArray(),
                held = a.Held?.Product.Template,
                grip = a.Held == null ? (int?)null : a.Grip,
                carry = a.Held is { } held ? new { held.Id, held.Product.Recipe, box = a.CarryBox(), held.Orientation, height = a.GripHeight } : null
            },
            inventory = new Dictionary<string, double>(a.Inventory),
            job = a.Job is { } j ? new { kind = j.Command.Kind, progress = 1 - j.Remaining / j.Total } : null,
            status = a.Status,
            opponent = otherVisible ? new { id = other.Id, x = other.Position.X, y = other.Position.Y, z = other.Height } : null,
            sources = Sources.Near(a.Position, Config.Physics.Sight).OrderBy(s => s.Id).Where(s => s.Quantity > 0 && Distance(a, s.Position) <= Config.Physics.Sight)
                .Select(s => new { s.Id, s.Kind, x = s.Position.X, y = s.Position.Y, s.Quantity }).ToArray(),
            blocks = nearbyBlocks.Select(b => new { b.Id, b.Owner, b.Box, b.Orientation, b.Open, b.Loose, b.Product.Template, b.Product.Recipe, b.Damage }).ToArray(),
            depots = storage,
            memory = new Dictionary<int, StockMemory>(a.Memory),
            placement = a.Held == null ? null : Preview(a),
            actions = selectors.Where(c => Plan(a, c, out _) == "").ToArray(),
            cancel = a.Job != null
        };
    }
}
