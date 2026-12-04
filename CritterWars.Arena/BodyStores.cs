namespace CritterWars.World;

public sealed record Nutrients(double Energy, double Release, double Digestible);
public sealed record BodyConfig(double[] Volumes, Dictionary<string, double[]> Scents, ContactSettings Contacts,
    double DigestibleFraction = .85, double ExcretionRate = .15, Dictionary<string, Nutrients>? Nutrition = null);
public sealed class BodyStores(Definitions config, double scale)
{
    internal readonly string?[] Types = new string?[4];
    internal readonly double[] Amounts = new double[4], Reserved = new double[4];
    public string? Kind(int slot) => Types[slot];
    public double Amount(int slot) => Amounts[slot];
    public double Volume(int i) => Types[i] is { } t ? Amounts[i] * config.UnitVolume(t) : 0;
    public double Capacity(int i) => config.Body!.Volumes[i] * scale;
    public double Mass => Enumerable.Range(0, 4).Sum(i => Types[i] is { } t ? Amounts[i] * config.UnitMass(t) : 0);
    public double TotalVolume => Enumerable.Range(0, 4).Sum(Volume);
    internal int Index(string kind) => Array.IndexOf(Types, kind);
    public int Preferred(string kind)
    {
        int assigned = Index(kind);
        return assigned >= 0 ? assigned : Array.IndexOf(Types, null);
    }
    internal double Room(int i, string kind)
    {
        if (Types[i] != null && Types[i] != kind || Index(kind) is >= 0 and var found && found != i) return 0;
        return Math.Max(0, Math.Min(Capacity(i) - Volume(i), config.Physics.Capacity * scale - TotalVolume) / config.UnitVolume(kind));
    }
    internal double Put(int i, string kind, double amount)
    {
        double transferred = Math.Min(amount, Room(i, kind));
        if (transferred > 0) { Types[i] = kind; Amounts[i] += transferred; }
        return transferred;
    }
    internal bool Take(int i, double amount)
    {
        if (amount <= 0 || amount > Amounts[i] - Reserved[i]) return false;
        Amounts[i] -= amount; if (Amounts[i] == 0) Types[i] = null;
        return true;
    }
    internal bool Reserve(double[] amounts)
    {
        if (amounts.Length != 4 || Reserved.Any(a => a != 0) || Enumerable.Range(0, 4).Any(i => !double.IsFinite(amounts[i]) ||
            amounts[i] < 0 || amounts[i] > Amounts[i])) return false;
        amounts.CopyTo(Reserved, 0); return true;
    }
    internal void Commit()
    {
        for (int i = 0; i < 4; i++) { double n = Reserved[i]; Reserved[i] = 0; if (n > 0 && !Take(i, n)) throw new InvalidOperationException("Reservierung"); }
    }
    public double[] Signals()
    {
        double[] result = new double[36];
        for (int i = 0; i < 4; i++) if (Types[i] is { } t)
        { config.Body!.Scents[t].CopyTo(result, 9 * i); result[9 * i + 8] = Math.Clamp(Volume(i) / Capacity(i), 0, 1); }
        return result;
    }
    internal bool PlanRecovery(Product product, double fraction, int preferred, out List<(int Slot, string Kind, double Amount)> parts)
    {
        parts = []; var slots = Types.ToArray(); double addedVolume = 0;
        foreach (var (kind, quantity) in product.Ingredients.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            int i = Array.IndexOf(slots, kind);
            if (i < 0) i = slots[preferred] == null ? preferred : Array.IndexOf(slots, null);
            if (i < 0) return false;
            double n = quantity * fraction, v = n * config.UnitVolume(kind);
            if (v > Capacity(i) - Volume(i)) return false;
            slots[i] = kind; addedVolume += v; parts.Add((i, kind, n));
        }
        return TotalVolume + addedVolume <= config.Physics.Capacity * scale;
    }
    internal Product? Mixture(string template, double[] amounts)
    {
        var shape = config.Templates[template];
        if (amounts.Length != 4 || amounts.Any(a => !double.IsFinite(a) || a < 0)) return null;
        var ingredients = new Dictionary<string, double>();
        double volume = 0, mass = 0, hard = 0, strength = 0, friction = 0, work = 0;
        for (int i = 0; i < 4; i++) if (amounts[i] > 0)
        {
            if (Types[i] is not { } kind || amounts[i] > Amounts[i] - Reserved[i]) return null;
            ingredients.Add(kind, amounts[i]);
            double v = amounts[i] * config.UnitVolume(kind); volume += v; mass += amounts[i] * config.UnitMass(kind);
            var material = config.Materials.GetValueOrDefault(kind);
            hard += v * (material?.Hardness ?? .5); strength += v * (material?.Strength ?? 1);
            friction += v * (material?.Friction ?? .45); work += v * (material?.Process ?? 1);
        }
        if (Math.Abs(volume - shape.Volume) > 1e-8 * shape.Volume) return null;
        return new(template, "Gemisch", shape, ingredients, mass, hard / volume, strength / volume, friction / volume, work);
    }
}
