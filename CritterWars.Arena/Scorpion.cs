using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace CritterWars.World;

public readonly record struct FootPose(int Leg, int Side, int Group, float X, float Y, float Z, bool Contact);
public enum Controller { Human, External, Neutral }
public record Command(string Kind = "idle", double Forward = 0, double Turn = 0, double[]? Axes = null, int Stand = 0,
    int Target = 0, string Template = "brick", string Recipe = "Lehm", [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Slot = null,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? Anchor = null, string Resource = "", double Amount = 1,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    Cell? GroundCell = null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] float[]? Muscles=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int? Hand=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] int? Store=null,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] double[]? Portions=null);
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

}
public sealed class Scorpion(int id, AnimalProfile profile, Definitions config, Vector2 position)
{
    private Physics P => config.Physics;
    public int Id { get; } = id;
    public AnimalProfile Profile { get; } = profile;
    public Vector2 Position = position;
    public double Heading = id == 0 ? 0 : Math.PI, Speed, TurnSpeed, Height, Climbed;
    public WorldPoint? ClimbTarget;
    public Vector2 Approach;
    public double Mass => Body?.DryMass ?? P.Mass0 * Math.Pow(Profile.Size, 3) * (P.BaseShare + P.MuscleShare * Profile.Muscle + P.ArmorShare * Profile.Armor);
    public double Force => P.Force0 * Profile.Size * Profile.Size * Profile.Muscle;
    public double Reach => P.Reach0 * Profile.Size;
    public double Radius => P.Radius0 * Profile.Size;
    public double Omega => P.Omega0 * Profile.Speed;
    public double Strength => P.Strength0 * Profile.Armor;
    public double Energy = config.Physics.EnergyMax * config.Physics.StartEnergyFraction, Health = 100, Spent;
    private readonly Dictionary<string,double> legacyInventory=[];
    public Dictionary<string,double> Inventory => Stores==null ? legacyInventory :
        Enumerable.Range(0,4).Where(i=>Stores.Kind(i)!=null).ToDictionary(i=>Stores.Kind(i)!,i=>Stores.Amount(i));
    public BodyStores? Stores { get; }=config.Version==3?new(config,Math.Pow(profile.Size,3)):null;
    internal ArticulatedBody? Body;
    public float[] JointPositions()=>Body?.Axes.Select(j=>j.Position).ToArray()??[];
    public float[] JointSpeeds()=>Body?.Axes.Select(j=>j.Velocity).ToArray()??[];
    public BodySegment[] PhysicalSegments()=>Body?.Segments()??[];
    public AxisReading AxisReading(int index) => Body!.Axis(index);
    public ReadOnlySpan<SkinReading> Skin => Body!.Skin.Values;
    public Vector3[] ContactMarkers() => Body == null ? [] : Body.Skin.Centers.Where((_, i) => Body.Skin.Values[i].Contact).ToArray();
    internal double Residue;
    public double ExcretedMass { get; internal set; }
    public double MetabolizedMass { get; private set; }
    public double GutMass=>Gut.Sum(g=>g.Energy/config.NutritionFor(g.Kind).Energy*config.UnitMass(g.Kind))+Residue;
    public List<(string Kind, double Energy)> Gut = [];
    public double GripHeight;
    internal int GripStopDirection;
    public Block? Held;
    public int Grip;
    public double Load => Inventory.Sum(i => i.Value * config.UnitMass(i.Key)) + (Held?.Product.Mass ?? 0)
        + (Job?.Command.Kind == "craft" ? 0 : Job?.Reserved.Sum(i => i.Value * config.UnitMass(i.Key)) ?? 0)
        + GutMass;
    public double Volume => Inventory.Sum(i => i.Value * config.UnitVolume(i.Key))
        + (Job?.Reserved.Sum(i => i.Value * config.UnitVolume(i.Key)) ?? 0);
    public double Capacity => P.Capacity * Math.Pow(Profile.Size, 3);
    public double PendingEnergy => Gut.Sum(g => g.Energy);
    public double[] Joints = profile.InitialRetraction == 0 ? new double[9] :
        [0, -profile.InitialRetraction, 0, 0, -profile.InitialRetraction, 0, 0, -profile.InitialRetraction, 0];
    public double[] Axes = new double[13];
    public int Stand, SupportId;
    public bool Grounded = true;
    public double StanceTravel;
    public double[] FootReach = new double[2], FootTurn = new double[2];
    internal readonly Vector2?[,] Footprints = new Vector2?[2, 3];
    public double Swing = 1, Cooldown;
    public Job? Job;
    public Receipt Status = new("idle", "", "idle", 0);
    public Controller Controller = id == 0 ? Controller.Human : Controller.Neutral;
    public Dictionary<int, StockMemory> Memory = [];
    public SmellSense Smell { get; } = new(config);
    public Vector2 Facing => new((float)Math.Cos(Heading), (float)Math.Sin(Heading));
    public Vector2 ToolPoint(int tool)
    {
        if(Body!=null) { var at=Body.Tool(tool); return new(at.X,at.Y); }
        int i = tool * 3;
        double angle = Heading + (tool == 2 ? 0 : (tool == 0 ? -1 : 1) * .33) + Joints[i] * .85;
        double length = Reach * (.55 + .25 * Joints[i + 1] + (tool == 2 ? .20 * Math.Max(0, Joints[i + 2]) : 0));
        return Position + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * (float)length;
    }
    public Box3 CarryBox()
    {
        var box = Held!.Box;
        if (Body!=null) return box;
        var tip = ToolPoint(Grip);
        return box with { At = new(tip.X - box.W / 2, tip.Y - box.D / 2, (float)(Height + Math.Max(0, GripHeight - box.H / 2))) };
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
            var g = Gut[0]; var nutrition=config.NutritionFor(g.Kind); double release = Math.Min(g.Energy, Math.Min(nutrition.Release * dt, P.EnergyMax - Energy));
            Energy += release; MetabolizedMass+=release/nutrition.Energy*config.UnitMass(g.Kind);
            if (g.Energy - release <= 1e-10) Gut.RemoveAt(0); else Gut[0] = (g.Kind, g.Energy - release);
        }
        if(config.Version==3) { double expelled=Math.Min(Residue,config.Body!.ExcretionRate*dt); Residue-=expelled; ExcretedMass+=expelled; }
        Pay(P.BasePower * Mass / P.Mass0 * Profile.EnergyFactor * dt);
        if (Energy == 0) Health = Math.Max(0, Health - dt * P.Starvation);
        Cooldown = Math.Max(0, Cooldown - dt);
    }
    public void Add(string kind, double amount)
    {
        if(Stores!=null)
        {
            int slot=Stores.Preferred(kind);
            if(slot<0 || (amount>0 ? Stores.Room(slot,kind)<amount : -amount>Stores.Amount(slot)-Stores.Reserved[slot]))
                throw new InvalidOperationException("Lagergrenze");
            if(amount>0) Stores.Put(slot,kind,amount); else if(amount<0) Stores.Take(slot,-amount);
            return;
        }
        double n = Inventory.GetValueOrDefault(kind) + amount;
        if (n < -1e-7) throw new InvalidOperationException("Negativer Vorrat: " + kind);
        if (n <= 0) Inventory.Remove(kind); else Inventory[kind] = n;
    }
}

public record Source(int Id, string Kind, Vector2 Position)
{
    private double quantity;
    internal event Action? AvailabilityChanged;
    public double Quantity
    {
        get => quantity;
        set
        {
            bool changed = (quantity > 0) != (value > 0);
            quantity = value;
            if (changed) AvailabilityChanged?.Invoke();
        }
    }
}
public record StockMemory(long Tick, Dictionary<string, double> Inventory);
public sealed record Depot(int Id, Box3 Area) { public Dictionary<string, double> Stock = []; }
