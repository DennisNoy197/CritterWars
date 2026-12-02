using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace CritterWars.Models;

public enum Controller { Human, External, Neutral }
public record Command(string Kind = "idle", double Forward = 0, double Turn = 0, double[]? Axes = null, int Stand = 0,
    int Target = 0, string Template = "brick", string Recipe = "Lehm", string Slot = "base", string Anchor = "", string Resource = "", double Amount = 1);
public record Receipt(string State, string Reason, string Kind, long Tick);
public record Packet(int Episode, long Tick, int Animal, Command Action);
public sealed class Job(Command command, double work)
{
    public readonly Command Command = command;
    public readonly double Total = work;
    public double Remaining = work;
    public double RationCost;
    public Dictionary<string, double> Reserved = [];
    public Placement? Placement;
    public Product? Piece;
}
public sealed class Scorpion(int id, AnimalProfile profile, Definitions config, Vector2 position)
{
    private Physics P => config.Physics;
    public int Id { get; } = id;
    public AnimalProfile Profile { get; } = profile;
    public Vector2 Position = position;
    public double Heading = id == 0 ? 0 : Math.PI, Speed, TurnSpeed, Height, Climbed;
    public Cell? ClimbTarget;
    public Vector2 Approach;
    public double Mass => P.Mass0 * Math.Pow(Profile.Size, 3) * (P.BaseShare + P.MuscleShare * Profile.Muscle + P.ArmorShare * Profile.Armor);
    public double Force => P.Force0 * Profile.Size * Profile.Size * Profile.Muscle;
    public double Reach => P.Reach0 * Profile.Size;
    public double Radius => P.Radius0 * Profile.Size;
    public double Omega => P.Omega0 * Profile.Speed;
    public double Strength => P.Strength0 * Profile.Armor;
    public double Energy = config.Physics.EnergyMax * config.Physics.StartEnergyFraction, Health = 100, Spent;
    public Dictionary<string, double> Inventory = [];
    public List<(string Kind, double Energy)> Gut = [];
    public List<Product> Pieces = [];
    public Block? Held;
    public int Grip;
    public double Load => Inventory.Sum(i => i.Value * config.UnitMass(i.Key)) + Pieces.Sum(i => i.Mass) + (Held?.Product.Mass ?? 0)
        + (Job?.Reserved.Sum(i => i.Value * config.UnitMass(i.Key)) ?? 0) + (Job?.Piece?.Mass ?? 0)
        + Gut.Sum(i => i.Energy / config.Foods[i.Kind].Energy * config.Foods[i.Kind].Mass);
    public double Volume => Inventory.Sum(i => i.Value * config.UnitVolume(i.Key)) + Pieces.Sum(i => i.Shape.Volume)
        + (Job?.Reserved.Sum(i => i.Value * config.UnitVolume(i.Key)) ?? 0) + (Job?.Piece?.Shape.Volume ?? 0);
    public double Capacity => P.Capacity * Math.Pow(Profile.Size, 3);
    public double PendingEnergy => Gut.Sum(g => g.Energy);
    public double[] Joints = new double[9];
    public double[] Axes = new double[13];
    public int Stand, SupportId;
    public bool Grounded = true;
    public double StanceTravel;
    public double[] FootReach = new double[2], FootTurn = new double[2];
    public double Swing = 1, Cooldown;
    public Job? Job;
    public Receipt Status = new("idle", "", "idle", 0);
    public Controller Controller = id == 0 ? Controller.Human : Controller.Neutral;
    public Dictionary<int, StockMemory> Memory = [];
    public SmellSense Smell { get; } = new(config);
    public Vector2 Facing => new((float)Math.Cos(Heading), (float)Math.Sin(Heading));
    public Vector2 ToolPoint(int tool)
    {
        int i = tool * 3;
        double angle = Heading + (tool == 2 ? 0 : (tool == 0 ? -1 : 1) * .33) + Joints[i] * .85;
        double length = Reach * (.55 + .25 * Joints[i + 1] + (tool == 2 ? .20 * Math.Max(0, Joints[i + 2]) : 0));
        return Position + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * (float)length;
    }
    public double Pay(double desired)
    {
        if (desired <= 0) return 1;
        double amount = Math.Min(desired, Energy); Energy -= amount; Spent += amount; return amount / desired;
    }
    public double Work(double desired)
    {
        if (Health <= 0) return 0;
        return desired * Pay(desired * Profile.EnergyFactor / P.Efficiency);
    }
    public void Metabolize(double dt)
    {
        if (Health <= 0) return;
        if (Gut.Count > 0)
        {
            var g = Gut[0]; double release = Math.Min(g.Energy, Math.Min(config.Foods[g.Kind].Release * dt, P.EnergyMax - Energy));
            Energy += release;
            if (g.Energy - release <= 1e-10) Gut.RemoveAt(0); else Gut[0] = (g.Kind, g.Energy - release);
        }
        Pay(P.BasePower * Mass / P.Mass0 * Profile.EnergyFactor * dt);
        if (Energy == 0) Health = Math.Max(0, Health - dt * P.Starvation);
        Cooldown = Math.Max(0, Cooldown - dt);
    }
    public void Add(string kind, double amount)
    {
        double n = Inventory.GetValueOrDefault(kind) + amount;
        if (n < -1e-7) throw new InvalidOperationException("Negativer Vorrat: " + kind);
        if (n <= 0) Inventory.Remove(kind); else Inventory[kind] = n;
    }
}

public record Source(int Id, string Kind, Vector2 Position) { public double Quantity; }
public record StockMemory(long Tick, Dictionary<string, double> Inventory);
public sealed record Depot(int Id, Box3 Area) { public Dictionary<string, double> Stock = []; }
