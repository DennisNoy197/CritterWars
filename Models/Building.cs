using System;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;

namespace CritterWars.Models;

public record Anchor(string Id, Box3 Box);
public record Placement(bool Valid, string Reason, Box3 Box, int Rotation, string Anchor, string Slot, double Cost);
public sealed partial class Simulation
{
    public static readonly string[] Slots = ["base", "east", "west", "north", "south", "top"];
    private readonly Dictionary<(int, string), (long Tick, long Revision, Anchor Value)> anchors = [];
    public Anchor AnchorFor(Scorpion a, string template = "brick")
    {
        if (anchors.TryGetValue((a.Id, template), out var cached) && cached.Tick == Tick && cached.Revision == Structure.Revision)
            return cached.Value;
        Anchor Save(Anchor value) { anchors[(a.Id, template)] = (Tick, Structure.Revision, value); return value; }
        var near = Structure.Nearby(a.Position.X, a.Position.Y, a.Height, a.Reach)
            .Where(b => !b.Loose && b.Box.Distance(a.Position.X, a.Position.Y, a.Height) <= a.Reach)
            .OrderBy(b => Vector3.DistanceSquared(b.Box.Center, new(a.Position, (float)a.Height))).ThenBy(b => b.Id);
        string recipe = Config.Recipes.Keys.First();
        foreach (var b in near)
        {
            var candidate = new Anchor("b" + b.Id, b.Box);
            if (Slots.Skip(1).Any(slot => AtAnchor(a, new(Template: template, Recipe: recipe, Slot: slot, Anchor: candidate.Id), candidate).Valid))
                return Save(candidate);
        }
        var point = a.Position + a.Facing * (float)(a.Radius + 1.1);
        var box = new Box3(new(Math.Clamp((int)point.X, 0, Arena.Columns - 1), Math.Clamp((int)point.Y, 0, Arena.Rows - 1), 0), 1, 1, 1);
        var initial = new Anchor($"g{box.At.X},{box.At.Y}", box);
        if (template != "brick" || AtAnchor(a, new(Template: template, Recipe: recipe, Anchor: initial.Id), initial).Valid) return Save(initial);
        // If the forward cell is obstructed, search only the local reach disk.
        int radius = (int)Math.Ceiling(a.Reach);
        IEnumerable<int> Span(int center, int count)
        {
            int first = Math.Max(0, center - radius), last = Math.Min(count - 1, center + radius);
            return Enumerable.Range(first, last - first + 1);
        }
        var alternatives = from x in Span(box.At.X, Arena.Columns)
                           from y in Span(box.At.Y, Arena.Rows)
                           where Arena.IsInside(x, y)
                           orderby Vector2.DistanceSquared(point, new(x + .5f, y + .5f)), x, y
                           select new Anchor($"g{x},{y}", new(new(x, y, 0), 1, 1, 1));
        return Save(alternatives.FirstOrDefault(b => AtAnchor(a, new(Template: template, Recipe: recipe, Anchor: b.Id), b).Valid) ?? initial);
    }
    public Placement Preview(Scorpion a, Command c)
    {
        return AtAnchor(a, c, AnchorFor(a, c.Template));
    }
    private Placement AtAnchor(Scorpion a, Command c, Anchor anchor)
    {
        var b = anchor.Box;
        Placement No(string reason) => new(false, reason, b, 0, anchor.Id, c.Slot, 0);
        if (c.Anchor != anchor.Id) return No("stale_anchor");
        if (!Config.Templates.ContainsKey(c.Template) || !Config.Recipes.ContainsKey(c.Recipe)) return No("unknown_recipe");
        bool ground = anchor.Id.StartsWith('g');
        if (!Slots.Contains(c.Slot) || ground != (c.Slot == "base")) return No("invalid_slot");
        var p = Config.Product(c.Template, c.Recipe);
        var candidates = new List<(Placement Place, double Score)>();
        string failure = "occupied";
        for (int rot = 0; rot < 2; rot++)
        {
            int w = rot == 0 ? p.Shape.X : p.Shape.Y, d = rot == 0 ? p.Shape.Y : p.Shape.X;
            // Each slot has a centered and two flush alignments, yielding half-laps for a two-cell brick.
            for (int align = 0; align < 3; align++)
            {
                int Align(int length, int other) => align == 0 ? (length - other) / 2 : align == 1 ? 0 : length - other;
                int x = b.At.X + Align(b.W, w), y = b.At.Y + Align(b.D, d), z = b.At.Z;
                switch (c.Slot)
                {
                    case "base": x = b.At.X; y = b.At.Y; break;
                    case "east": x = b.At.X + b.W; break;
                    case "west": x = b.At.X - w; break;
                    case "south": y = b.At.Y + b.D; break;
                    case "north": y = b.At.Y - d; break;
                    case "top": z = b.Top; break;
                }
                var box = new Box3(new(x, y, z), w, d, p.Shape.Z);
                if (!Structure.Fits(box)) continue;
                if (box.Distance(a.Position.X, a.Position.Y, a.Height) > a.Reach ||
                    Vector3.Distance(box.Center, new(a.Position, (float)(a.Height + a.Profile.Size))) > a.Reach + .01)
                { failure = "out_of_reach"; continue; }
                if (Animals.Any(s => TouchesBody(s, box))) { failure = "body_in_slot"; continue; }
                var faces = Structure.Faces(box);
                var supports = faces.Where(f => f.Axis == 2 && f.Center.Z == z).ToArray();
                if (z > 0 && faces.Count == 0 || c.Template == "roof" && (z == 0 || supports.Length == 0))
                { failure = "missing_support"; continue; }
                if (c.Template == "door")
                {
                    bool jambs = faces.Any(l => l.Axis != 2 && faces.Any(r => r.Axis == l.Axis &&
                        l.Center[l.Axis] < box.Center[l.Axis] && r.Center[r.Axis] > box.Center[r.Axis]));
                    if (!jambs || z != 0) { failure = "door_needs_jambs"; continue; }
                }
                double score = supports.Length * 10 + supports.Sum(f => f.Area) * 3 + faces.Sum(f => f.Area)
                    - supports.Sum(f => Vector3.Distance(f.Center, box.Center)) * .05;
                candidates.Add((new(true, "", box, rot * 90, anchor.Id, c.Slot, BuildCost(p)), score));
            }
        }
        return candidates.Count == 0 ? No(failure) : candidates.OrderByDescending(v => v.Score).First().Place;
    }
    private double BuildCost(Product p) => 1 + p.Mass * Config.Physics.Gravity * .35;
    internal static bool TouchesBody(Scorpion a, Box3 box) => box.At.Z < a.Height + a.Profile.Size && box.Top > a.Height &&
        box.Distance(a.Position.X, a.Position.Y, Math.Max(a.Height, box.At.Z)) < a.Radius;
}
