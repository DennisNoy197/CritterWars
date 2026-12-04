using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CritterWars.World;

public record MapConfig(int Width, int Height, 
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? PairsPerKind,
    double Quantity, double Spacing, bool Mirrored,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? AreaPerPair = null);
public record Physics(int Hz, double Gravity, double Recovery, int Iterations, int Cascade, double Friction, double WorkRate,
    double BasePower, double HoldCost, double Efficiency, double Mass0, double BaseShare, double MuscleShare, double ArmorShare,
    double Force0, double Speed0, double Omega0, double Strength0, double Reach0, double Radius0, double Step0, double Climb0,
    double EnergyMax, double GutMax, double Capacity, double Sight, double VisibilityScale, double Epsilon, double Threshold,
    double StingArea, double ClawArea, double AttackInterval = .32, double ContactTime = .24,
    double Starvation = .3, double StepWorkFactor = 2.4, double ClimbWorkFactor = 2, double StartEnergyFraction = .85,
    double SmellRange = 7);
public record Material(string Name, string Color, double Density, double Hardness, double Strength, double Friction, double Harvest, double Process);
public record Food(string Name, string Color, double Energy, double Release, double Mass, double Volume, double Harvest);
public record AnimalProfile(double Size, double Muscle, double Armor, double Speed, double EnergyFactor,
    double InitialRetraction = 0, double StanceHalfWidth = .48);
public record Shape(float X, float Y, float Z)
{
    public double Volume => Math.Round((double)X * Y * Z, 3);
    internal bool HasFraction => X != MathF.Truncate(X) || Y != MathF.Truncate(Y) || Z != MathF.Truncate(Z);
}
public record Product(string Template, string Recipe, Shape Shape, Dictionary<string, double> Ingredients,
    double Mass, double Hardness, double Strength, double Friction, double Work);
public record Definitions(int Version, MapConfig Map, Physics Physics, Dictionary<string, Material> Materials,
    Dictionary<string, Food> Foods, Dictionary<string, AnimalProfile> Profiles, string[] Players,
    Dictionary<string, Shape> Templates, Dictionary<string, Dictionary<string, double>> Recipes,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] BodyConfig? Body=null)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        NumberHandling = JsonNumberHandling.Strict
    };
    public static Definitions Parse(string json)
    {
        var config = JsonSerializer.Deserialize<Definitions>(json, Json) ?? throw new InvalidDataException("Leere Konfiguration");
        config.Validate();
        return config;
    }

    // Each definition instance (including a record copy) owns its material profile identities.
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Definitions, Dictionary<(string,string), Product>> Products = new();
    private Dictionary<(string,string), Product> Cache => Products.GetOrCreateValue(this);
    public void Validate()
    {
        ValidateFields();
        var cache = Cache;
        lock (cache) cache.Clear();
    }

    internal void ValidateFields()
    {
        static void Require(bool ok, string field) { if (!ok) throw new InvalidDataException("Ungültige Konfiguration: " + field); }
        static void Positive(object obj, string name, params string[] zeroAllowed)
        {
            foreach (var prop in obj.GetType().GetProperties().Where(p => p.PropertyType == typeof(double)))
            {
                double v = (double)prop.GetValue(obj)!;
                Require(double.IsFinite(v) && v <= 1e6 && (v >= 1e-8 || zeroAllowed.Contains(prop.Name) && v == 0), name + "." + prop.Name);
            }
        }
        Require(Version is 1 or 2 or 3 && Map != null && Physics != null, "version/map/physics");
        Require(Materials is { Count: >= 1 and <= 32 } && Foods is { Count: >= 1 and <= 32 } && Profiles is { Count: > 0 } &&
            Players is { Length: 2 } && Templates != null && Recipes is { Count: > 0 and <= 128 }, "Kataloge und Spieler");
        if (Version==3)
        {
            Require(Body?.Volumes is { Length:4 } && Body.Volumes.All(v=>double.IsFinite(v)&&v>0&&v<=1e4), "body.volumes");
            Require(Body!.Scents!=null && Body.Scents.Keys.ToHashSet().SetEquals(Materials!.Keys.Concat(Foods!.Keys)) &&
                Body.Scents.Values.All(v=>v is {Length:8} && v.All(n=>double.IsFinite(n)&&n>=0&&n<=1) &&
                v.Count(n=>n>0) is >=2 and <=4), "body.scents");
            Require(Body.Contacts is { MinimumSubsteps:>=1 and <=32, PositionFraction:>0 and <=.15f, AngleDegrees:>0 and <=10,
                TouchTolerance:>0 and <=.01f, ContactMargin:>0 and <=.05f, ContactFrequency:>=10 and <=120,
                SlipDistance:>0 and <=.05f, BreakDistance:>0 and <=.2f, RelativeSpeed:>0 and <=4, Compliance:>0 and <=.15f, GripForce:>0 and <=500 } &&
                float.IsFinite(Body.Contacts.TouchReferenceForce) && Body.Contacts.TouchReferenceForce > 0 &&
                Body.Contacts.SlipDistance<Body.Contacts.BreakDistance && Body.Contacts.TouchTolerance<Body.Contacts.ContactMargin &&
                Body.DigestibleFraction is >0 and <=1 && Body.ExcretionRate is >0 and <=100,"body.contacts/digestion");
        }
        if(Body?.Nutrition is {} nutrients)
            Require(nutrients.All(p=>(Materials!.ContainsKey(p.Key)||Foods!.ContainsKey(p.Key)) && p.Value is
                { Energy:>=0 and <=1e6,Release:>=0 and <=1e6,Digestible:>=0 and <=1 } &&
                (p.Value.Energy==0 || p.Value.Release>0 && p.Value.Digestible>0)), "body.nutrition");
        Positive(Map!, "map");
        Require(Map!.Width is >= 18 and <= 256 && Map.Height is >= 12 and <= 256 &&
            (Map.PairsPerKind is >= 1 and <= 64 || Map.PairsPerKind == null && Version >= 2 && Map.AreaPerPair is >= 256 and <= 65536) &&
            (Map.AreaPerPair == null || Version >= 2 && Map.AreaPerPair is >= 256 and <= 65536), "Kartengröße/Quellen");
        Positive(Physics!, "physics", nameof(Physics.Recovery), nameof(Physics.Friction), nameof(Physics.HoldCost));
        var p = Physics!;
        Require(p.Hz is >= 10 and <= 240 && p.Iterations is >= 1 and <= 256 && p.Cascade is >= 1 and <= 128 &&
            p.Recovery < 1 && p.Efficiency <= 1 && p.StartEnergyFraction <= 1 && p.Threshold <= 1 && p.Step0 < p.Climb0 &&
            Math.Abs(p.BaseShare + p.MuscleShare + p.ArmorShare - 1) < 1e-8, "Physikgrenzen/Massenanteile");
        Require(!Materials!.Keys.Intersect(Foods!.Keys).Any(), "doppelte Ressourcen-ID");
        Require(Materials.Keys.Concat(Foods.Keys).Concat(Profiles!.Keys).Concat(Templates!.Keys).Concat(Recipes!.Keys)
            .All(id => !string.IsNullOrWhiteSpace(id) && id.Length <= 64), "Katalog-ID");
        foreach (var (id, v) in Materials) { Require(v != null, id); Positive(v!, id, nameof(Material.Friction)); CheckColor(v!.Color, id); }
        foreach (var (id, v) in Foods) { Require(v != null, id); Positive(v!, id); CheckColor(v!.Color, id); }
        foreach (var (id, v) in Profiles!) { Require(v != null, id); Positive(v!, id, nameof(AnimalProfile.InitialRetraction)); Require(v!.Size is >= .25 and <= 3 && v.InitialRetraction <= 1 && v.StanceHalfWidth <= 2, id + ".body"); }
        Require(Players!.All(id => id != null && Profiles.ContainsKey(id)), "players");
        foreach (var id in new[] { "brick", "door", "roof" }) Require(Templates!.ContainsKey(id), id);
        foreach (var (id, s) in Templates!) Require(s is { X: >= .1f and <= 12, Y: >= .1f and <= 12, Z: >= .1f and <= 12 } &&
            new[] { s.X, s.Y, s.Z }.All(v => v == WorldPoint.Snap(v)), id);
        foreach (var (id, mix) in Recipes!) Require(mix != null && mix.All(i => Materials.ContainsKey(i.Key) &&
            double.IsFinite(i.Value) && i.Value > 0) && Math.Abs(mix.Values.Sum() - 1) < 1e-9, "Rezept " + id + " (Summe muss 1 sein)");
    }
    private static void CheckColor(string color, string id)
    {
        if (color == null || !System.Text.RegularExpressions.Regex.IsMatch(color, "^#[a-fA-F0-9]{6}$"))
            throw new InvalidDataException("Farbe " + id + " erwartet #RRGGBB");
    }
    public Product Product(string template, string recipe)
    {
        var cache = Cache;
        lock (cache) return GetProduct(cache, template, recipe);
    }

    private Product GetProduct(Dictionary<(string,string),Product> cache, string template, string recipe)
    {
        if (cache.TryGetValue((template, recipe), out var value)) return value;
        var shape = Templates[template];
        var mix = Recipes[recipe];
        foreach (var entry in cache.Values)
            if (entry.Template == template && entry.Ingredients.Count == mix.Count &&
                mix.All(i => entry.Ingredients.TryGetValue(i.Key, out double amount) && amount == i.Value * shape.Volume))
                return cache[(template, recipe)] = entry;
        double Avg(Func<Material, double> f) => mix.Sum(i => i.Value * f(Materials[i.Key]));
        return cache[(template, recipe)] = new(template, recipe, shape, mix.ToDictionary(i => i.Key, i => i.Value * shape.Volume),
            shape.Volume * Avg(m => m.Density), Avg(m => m.Hardness), Avg(m => m.Strength), Avg(m => m.Friction), shape.Volume * Avg(m => m.Process));
    }
    public Nutrients NutritionFor(string id)=>Body?.Nutrition?.GetValueOrDefault(id) ??
        (Foods.TryGetValue(id,out var f)?new(f.Energy,f.Release,Body?.DigestibleFraction??1):new(0,0,0));
    public double UnitMass(string id) => Materials.TryGetValue(id, out var m) ? m.Density : Foods[id].Mass;
    public double UnitVolume(string id) => Foods.TryGetValue(id, out var f) ? f.Volume : 1;
}
