using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace CritterWars.World;

public readonly record struct ScentPattern(byte A, byte B, byte C, byte D)
{
    public static ScentPattern FromKind(string kind)
    {
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(kind));
        return new(digest[0], digest[1], digest[2], digest[3]);
    }

    public override string ToString() => $"{A:X2}·{B:X2}·{C:X2}·{D:X2}";
}

public readonly record struct ScentReading(ScentPattern Pattern, double Left, double Right, long Encounters, string? KnownResource);

public sealed class SmellSense
{
    private sealed class Trace(string kind)
    {
        public readonly ScentPattern Pattern = ScentPattern.FromKind(kind);
        public double Left, Right;
        public long LastTick = -2, Encounters;
        public string? KnownResource;
    }

    private readonly Dictionary<string, Trace> traces;
    private readonly List<ScentReading> readings = [];
    public IReadOnlyList<ScentReading> Readings => readings;

    public SmellSense(Definitions config)
    {
        traces = config.Materials.Keys.Concat(config.Foods.Keys).Order(StringComparer.Ordinal)
            .ToDictionary(kind => kind, kind => new Trace(kind), StringComparer.Ordinal);
    }

    internal void IdentifySample(string kind) => traces[kind].KnownResource = kind;

    internal void Sample(Scorpion animal, IEnumerable<Source> sources, double range, long tick)
    {
        readings.Clear();
        if (animal.Health <= 0) return;
        foreach (var trace in traces.Values) trace.Left = trace.Right = 0;

        var forward = animal.Facing;
        var right = new Vector2(-forward.Y, forward.X);
        var nose = animal.Position + forward * (float)animal.Radius;
        var offset = right * (float)(animal.Radius * .65);
        var leftSensor = nose - offset;
        var rightSensor = nose + offset;
        double heightSquared = animal.Height * animal.Height;
        double rangeSquared = range * range;
        double Strength(Vector2 sensor, Vector2 emitter)
        {
            double distanceSquared = Vector2.DistanceSquared(sensor, emitter) + heightSquared;
            return distanceSquared >= rangeSquared ? 0 : 1 - Math.Sqrt(distanceSquared) / range;
        }

        foreach (var source in sources)
        {
            if (source.Quantity <= 0) continue;
            var trace = traces[source.Kind];
            trace.Left = Math.Max(trace.Left, Strength(leftSensor, source.Position));
            trace.Right = Math.Max(trace.Right, Strength(rightSensor, source.Position));
        }

        foreach (var trace in traces.Values)
        {
            if (trace.Left == 0 && trace.Right == 0) continue;
            if (trace.LastTick < tick - 1) trace.Encounters++;
            trace.LastTick = tick;
            readings.Add(new(trace.Pattern, trace.Left, trace.Right, trace.Encounters, trace.KnownResource));
        }
    }
}
