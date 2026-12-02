using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace CritterWars.Models;

public sealed partial class Simulation
{
    internal static readonly string[] Kinds = ["idle","collect","eat","craft","build","dismantle","deposit","take",
        "door","grip","drop","sting","claw","cancel"];
    private void Report(Scorpion a, string state, string reason, string kind) => a.Status = new(state, reason, kind, Tick);
    private void AccountLoss(Product p, double fraction)
    {
        foreach (var i in p.Ingredients) Lost[i.Key] = Lost.GetValueOrDefault(i.Key) + i.Value * fraction;
    }
    private double Distance(Scorpion a, Vector2 pos) => Math.Sqrt(Vector2.DistanceSquared(a.Position, pos) + a.Height * a.Height);
    private double Distance(Scorpion a, Box3 box) => box.Distance(a.Position.X, a.Position.Y, a.Height + .4 * a.Profile.Size);
    public IEnumerable<(Source Source, double Distance)> SourcesInReach(Scorpion a) =>
        Sources.Where(s => s.Quantity > 0).Select(s => (Source: s, Distance: Distance(a, s.Position)))
            .Where(s => s.Distance <= a.Reach);
    private Source? SourceFor(Scorpion a, Command c) => SourcesInReach(a)
        .Where(s => (c.Target == 0 || s.Source.Id == c.Target) && (c.Resource == "" || c.Resource == s.Source.Kind))
        .OrderBy(s => s.Distance).ThenBy(s => s.Source.Id).Select(s => s.Source).FirstOrDefault();
    private Block? BlockFor(Scorpion a, Command c) => Structure.Nearby(a.Position.X, a.Position.Y, a.Height, a.Reach + 1)
        .Where(b => (c.Target == 0 || b.Id == c.Target) && Distance(a, b.Box) <= a.Reach)
        .OrderBy(b => Distance(a, b.Box)).ThenByDescending(b => b.Box.Top).ThenBy(b => b.Id).FirstOrDefault();
    private Depot? DepotFor(Scorpion a, Command c) => Depots.Where(d => (c.Target == 0 || d.Id + 1 == c.Target) &&
        a.Position.X >= d.Area.At.X && a.Position.X < d.Area.At.X + d.Area.W &&
        a.Position.Y >= d.Area.At.Y && a.Position.Y < d.Area.At.Y + d.Area.D && a.Height < .01 &&
        Structure.At(new((int)a.Position.X, (int)a.Position.Y, 0)) is null or { Open: true })
        .OrderBy(d => Distance(a, d.Area)).ThenBy(d => d.Id).FirstOrDefault();
    public Depot? AccessibleDepot(Scorpion a) => DepotFor(a, new Command());

    private string Plan(Scorpion a, Command c, out Job job)
    {
        job = new(c, 1);
        if (a.Health <= 0) return "dead";
        if (a.Job != null) return "busy";
        if (a.Energy <= 0 && c.Kind != "eat") return "no_energy";
        if (a.Held != null && c.Kind != "drop" && c.Kind != "eat") return "grip_occupied";
        bool Space(string kind, double amount) => a.Volume + Config.UnitVolume(kind) * amount <= a.Capacity + 1e-8;
        switch (c.Kind)
        {
            case "collect":
                var source = SourceFor(a, c);
                if (source == null) return "no_source_in_reach";
                if (source.Quantity < c.Amount) return "source_empty";
                if (!Space(source.Kind, c.Amount)) return "inventory_full";
                double work = Config.Materials.TryGetValue(source.Kind, out var mat) ? mat.Harvest : Config.Foods[source.Kind].Harvest;
                job = new(c with { Target = source.Id, Resource = source.Kind }, work * c.Amount); return "";
            case "eat":
                string? food = c.Resource != "" ? c.Resource : a.Inventory.Keys.FirstOrDefault(Config.Foods.ContainsKey);
                if (food == null || !Config.Foods.TryGetValue(food, out var f) || a.Inventory.GetValueOrDefault(food) < c.Amount) return "missing_food";
                if (a.PendingEnergy + f.Energy * c.Amount > Config.Physics.GutMax + 1e-8) return "gut_full";
                job = new(c with { Resource = food }, .25 * c.Amount); return "";
            case "craft":
            case "build":
                if (!Config.Templates.ContainsKey(c.Template) || !Config.Recipes.ContainsKey(c.Recipe)) return "unknown_recipe";
                var p = Config.Product(c.Template, c.Recipe);
                if (c.Kind == "craft")
                {
                    if (p.Ingredients.Any(i => a.Inventory.GetValueOrDefault(i.Key) < i.Value)) return "missing_material";
                    job = new(c, p.Work) { Reserved = new(p.Ingredients) }; return "";
                }
                var place = Preview(a, c);
                if (!place.Valid) return place.Reason;
                if (p.Mass * Config.Physics.Gravity > a.Force) return "too_heavy";
                if (!a.Pieces.Contains(p)) return "missing_piece";
                job = new(c, place.Cost) { Piece = p, Placement = place }; return "";
            case "dismantle":
                var b = BlockFor(a, c);
                if (b == null) return "out_of_reach";
                if (Structure.Covered(b)) return "covered";
                if (a.Volume + b.Product.Shape.Volume * Config.Physics.Recovery > a.Capacity + 1e-8) return "inventory_full";
                job = new(c with { Target = b.Id }, b.Product.Work * (b.Loose ? .22 : .65) + b.Product.Hardness * .05 + 1); return "";
            case "deposit":
            case "take":
                var d = DepotFor(a, c);
                if (d == null) return "no_depot_access";
                if (!Config.Materials.ContainsKey(c.Resource) && !Config.Foods.ContainsKey(c.Resource)) return "unknown_resource";
                if ((c.Kind == "deposit" ? a.Inventory : d.Stock).GetValueOrDefault(c.Resource) < c.Amount) return "missing_stock";
                if (c.Kind == "take" && !Space(c.Resource, c.Amount)) return "inventory_full";
                job = new(c with { Target = d.Id + 1 }, c.Amount); return "";
            case "door":
                var door = BlockFor(a, c);
                if (door == null || door.Product.Template != "door" || door.Owner != a.Id) return "no_owned_door";
                if (door.Open && Animals.Any(s => TouchesBody(s, door.Box))) return "body_in_slot";
                job = new(c with { Target = door.Id }, 1); return "";
            case "grip": return GripTarget(a, 0, c.Target) != null || GripTarget(a, 1, c.Target) != null ? "" : "no_contact";
            case "drop": return a.Held != null || a.Pieces.Count > 0 ? "" : "empty_grip";
            case "claw":
            case "sting":
                var hits = StrikeTarget(a, c.Kind == "sting" ? 2 : 0, c.Target);
                return a.Cooldown == 0 && (hits.Animal || hits.Block != null) ? "" : "no_contact";
            default: return "unknown_action";
        }
    }
    private void Begin(Scorpion a, Command c)
    {
        string error = Plan(a, c, out var job);
        if (error != "") { Report(a, "rejected", error, c.Kind); return; }
        if (c.Kind is "grip" or "drop" or "claw" or "sting")
        {
            bool ok = c.Kind switch
            {
                "grip" => TryGrip(a, 0, c.Target) || TryGrip(a, 1, c.Target),
                "drop" => Release(a),
                "claw" => Strike(a, 0, c.Target),
                _ => Strike(a, 2, c.Target)
            };
            Report(a, ok ? "succeeded" : "rejected", ok ? "" : "no_contact", c.Kind); return;
        }
        foreach (var i in job.Reserved) a.Add(i.Key, -i.Value);
        if (job.Piece != null) a.Pieces.Remove(job.Piece);
        a.Job = job; Report(a, "started", "", c.Kind);
    }
    private void Cancel(Scorpion a, string reason = "cancelled")
    {
        if (a.Job is not { } j) return;
        if (j.RationCost > 0)
        {
            a.Add(j.Command.Resource, -j.RationCost / Config.Foods[j.Command.Resource].Energy);
            a.Spent += j.RationCost;
        }
        foreach (var i in j.Reserved) a.Add(i.Key, i.Value);
        if (j.Piece != null) a.Pieces.Add(j.Piece);
        a.Job = null; Report(a, "interrupted", reason, j.Command.Kind);
    }
    private void WorkTick(Scorpion a)
    {
        if (a.Job is not { } j) return;
        var c = j.Command;
        string? failure = null;
        bool reachable = c.Kind switch
        {
            "collect" => SourceFor(a, c) != null,
            "deposit" or "take" => DepotFor(a, c) != null,
            "door" or "dismantle" => BlockFor(a, c) != null,
            _ => true
        };
        if (!reachable) failure = "target_lost";
        if (c.Kind == "build")
        {
            var preview = Preview(a, c);
            if (!preview.Valid || preview.Box != j.Placement!.Box) failure = "placement_changed";
        }
        if (failure != null) { Cancel(a, failure); return; }
        // Ingesting a carried ration can bootstrap an exhausted animal.
        double budget = Math.Min(j.Remaining, Math.Min(Config.Physics.WorkRate * a.Profile.Speed * a.Profile.Muscle, a.Force * a.Profile.Speed) * Dt);
        double paid = a.Work(budget);
        if (c.Kind == "eat" && paid < budget)
        {
            // Debit the unpaid ingestion work from this ration on completion.
            double available = Config.Foods[c.Resource].Energy * c.Amount - j.RationCost;
            double debit = Math.Min(available, (budget - paid) * a.Profile.EnergyFactor / Config.Physics.Efficiency);
            j.RationCost += debit; paid += debit * Config.Physics.Efficiency / a.Profile.EnergyFactor;
        }
        j.Remaining -= paid;
        if (j.Remaining > 1e-8)
        {
            if (paid == 0) { Cancel(a, "no_energy"); return; }
            if (a.Status.Tick < Tick) Report(a, "running", "", c.Kind); return;
        }
        switch (c.Kind)
        {
            case "collect":
                var s = SourceFor(a, c)!;
                if (s.Quantity < c.Amount) { failure = "source_empty"; break; }
                s.Quantity = Math.Max(0, s.Quantity - c.Amount);
                a.Add(s.Kind, c.Amount);
                a.Smell.IdentifySample(s.Kind);
                break;
            case "eat":
                a.Add(c.Resource, -c.Amount); a.Spent += j.RationCost;
                a.Gut.Add((c.Resource, Config.Foods[c.Resource].Energy * c.Amount - j.RationCost)); break;
            case "craft": a.Pieces.Add(Config.Product(c.Template, c.Recipe)); break;
            case "build": Structure.Add(j.Piece!, j.Placement!.Box, a.Id); break;
            case "door":
                var door = Structure.Blocks[c.Target];
                if (door.Open && Animals.Any(s => TouchesBody(s, door.Box))) failure = "body_in_slot"; else door.Open = !door.Open;
                break;
            case "dismantle":
                var b = Structure.Blocks[c.Target];
                if (Structure.Covered(b)) { failure = "covered"; break; }
                double eta = Config.Physics.Recovery * (1 - b.Damage);
                foreach (var i in b.Product.Ingredients) a.Add(i.Key, i.Value * eta);
                AccountLoss(b.Product, 1 - eta); Structure.Remove(b); break;
            case "deposit":
            case "take":
                var depot = Depots[c.Target - 1]; double sign = c.Kind == "deposit" ? 1 : -1;
                if (sign < 0 && depot.Stock.GetValueOrDefault(c.Resource) < c.Amount) { failure = "missing_stock"; break; }
                a.Add(c.Resource, -sign * c.Amount); depot.Stock[c.Resource] = Math.Max(0, depot.Stock.GetValueOrDefault(c.Resource) + sign * c.Amount); break;
        }
        if (failure != null) { Cancel(a, failure); return; }
        a.Job = null; Report(a, "succeeded", "", c.Kind);
    }
    private Block? GripTarget(Scorpion a, int tool, int target)
    {
        var tip = a.ToolPoint(tool); double contact = a.Profile.Size * .65;
        return Structure.Nearby(tip.X, tip.Y, a.Height, contact + 1).Where(b => b.Loose && (target == 0 || target == b.Id) && b.Product.Mass * Config.Physics.Gravity <= a.Force &&
            b.Box.Distance(tip.X, tip.Y, a.Height + .4) <= contact && !Structure.Covered(b)).FirstOrDefault();
    }
    private bool TryGrip(Scorpion a, int tool, int target)
    {
        var b = GripTarget(a, tool, target);
        if (b == null) return false;
        double work = .2 + b.Product.Mass * Config.Physics.Gravity * .25 * a.Profile.Size;
        if (a.Work(work) + 1e-8 < work) return false;
        Structure.Remove(b); a.Held = b; a.Grip = tool; a.Joints[tool * 3 + 2] = .7; return true;
    }
    private bool Release(Scorpion a)
    {
        var held = a.Held;
        Product? packaged = null;
        if (held == null)
        {
            packaged = a.Pieces.FirstOrDefault();
            if (packaged == null) return false;
            held = new Block(0, packaged, new(default, packaged.Shape.X, packaged.Shape.Y, packaged.Shape.Z), a.Id);
        }
        var tip = a.ToolPoint(a.Grip);
        int x = Math.Clamp((int)tip.X, 0, Arena.Columns - held.Box.W), y = Math.Clamp((int)tip.Y, 0, Arena.Rows - held.Box.D);
        var offsets = new Cell[] { default, new(0, 0, 1), new(-1, 0, 0), new(1, 0, 0), new(0, -1, 0), new(0, 1, 0) };
        foreach (var offset in offsets)
        {
            var box = held.Box with { At = new Cell(x, y, (int)a.Height) + offset };
            if (!Structure.Fits(box) || Distance(a, box) > a.Reach || Animals.Any(s => TouchesBody(s, box))) continue;
            if (packaged != null) { Structure.Add(packaged, box, a.Id, false); a.Pieces.Remove(packaged); }
            else Structure.PutDown(held, box);
            a.Held = null; return true;
        }
        return false;
    }
    private void ForceRelease(Scorpion a)
    {
        if (a.Held is not { } held || Release(a)) return;
        // A trapped load with no free landing cell becomes unusable rubble.
        AccountLoss(held.Product, 1); a.Held = null; Report(a, "interrupted", "crushed_load", "grip");
    }
    private (Block? Block, bool Animal) StrikeTarget(Scorpion a, int tool, int target)
    {
        var tip = a.ToolPoint(tool);
        double radius = a.Profile.Size * (tool == 2 ? .55 : .75);
        var b = Structure.Nearby(tip.X, tip.Y, a.Height + 1, radius + 1).Where(b => (target == 0 || target == b.Id) &&
            b.Box.Distance(tip.X, tip.Y, a.Height + .7 * a.Profile.Size) <= radius)
            .OrderBy(b => b.Box.Distance(tip.X, tip.Y, a.Height + .7)).ThenBy(b => b.Id).FirstOrDefault();
        var other = Animals[1 - a.Id];
        bool hitsAnimal = target == 0 && Vector2.Distance(other.Position, tip) <= radius + other.Radius &&
            Math.Abs(a.Height - other.Height) < a.Profile.Size;
        return (b, hitsAnimal);
    }
    private bool Strike(Scorpion a, int tool, int target)
    {
        if (a.Cooldown > 0 || a.Job != null || a.Held != null) return false;
        var (b, hitsAnimal) = StrikeTarget(a, tool, target);
        var other = Animals[1 - a.Id];
        if (!hitsAnimal && b == null) return false;
        double force = a.Force * (tool == 2 ? .88 : 1);
        double factor = a.Pay(force * .15 * a.Profile.EnergyFactor / Config.Physics.Efficiency);
        force *= factor;
        if (force <= 0) return false;
        double area = (tool == 2 ? Config.Physics.StingArea : Config.Physics.ClawArea) * a.Profile.Size * a.Profile.Size;
        if (hitsAnimal) other.Health = Math.Max(0, other.Health - Math.Max(0, force / area / other.Strength - 1) * 4);
        else Structure.Hit(b!, a.Facing, force, area, Config.Physics.ContactTime);
        a.Cooldown = Config.Physics.AttackInterval / a.Profile.Speed; return true;
    }
}
