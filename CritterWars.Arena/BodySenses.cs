using System.Collections.Immutable;
using System.Numerics;
using BepuPhysics;

namespace CritterWars.World;

public static class BodyChannels
{
    internal static readonly string[] Hands = ["left", "right"];
    public static readonly ImmutableArray<string> Axes = [
        "tripod.a.left", "tripod.a.right", "tripod.b.left", "tripod.b.right",
        .. Hands.SelectMany(h => new[] { "shoulder.yaw", "shoulder.pitch", "elbow", "wrist.roll", "wrist.pitch", "wrist.yaw", "jaw" }.Select(j => $"{h}.{j}")),
        "tail.yaw", "tail.pitch", "tail.bend"];
    public static readonly ImmutableArray<string> Zones = ["trunk",
        .. Hands.SelectMany(h => new[] { "upper", "elbow", "forearm", "palm", "jaw.0", "jaw.1" }.Select(p => $"{h}.{p}")),
        .. new[] { "a", "b" }.SelectMany(g => new[] { "rear", "middle", "front" }.SelectMany(j =>
            new[] { $"tripod.{g}.{j}.foot", $"tripod.{g}.{j}.shaft" })),
        "tail.base", "tail.distal", "tail.tip"];
    public static readonly ImmutableArray<string> TouchFields = ["contact", "fx", "fy", "fz", "normal"];
    private static readonly string[] Scents = ["sugar","fiber","oil","water","stone","ceramic","rubber","metal"];
    public static readonly ImmutableArray<string> Muscles = [..Axes.SelectMany(a=>new[] {a+".positive",a+".negative"})];
    public static readonly ImmutableArray<string> Signals = [
        ..Enumerable.Range(0,4).SelectMany(i=>Scents.Select(s=>$"store.{i}.scent.{s}").Append($"store.{i}.fill")),
        ..Hands.SelectMany(h=>Scents.Select(s=>$"{h}.scent.{s}")),
        ..Muscles.SelectMany(m=>new[]{m+".load",m+".length"}),
        ..Axes.SelectMany(a=>new[]{a+".position",a+".velocity"})];
    public static float Normalize(float value, float reference) => value / (Math.Abs(value) + reference);
}

public readonly record struct SkinReading(bool Contact, Vector3 Force, float Normal)
{
    internal void Write(Span<float> values, float reference)
    {
        values[0] = Contact ? 1 : 0;
        values[1] = BodyChannels.Normalize(Force.X, reference);
        values[2] = BodyChannels.Normalize(Force.Y, reference);
        values[3] = BodyChannels.Normalize(Force.Z, reference);
        values[4] = BodyChannels.Normalize(Normal, reference);
    }
}

public readonly record struct AxisReading(float Position, float Velocity, float PositiveLoad, float NegativeLoad,
    float PositiveLength, float NegativeLength, float Capacity, bool Linear);

// Each collision surface is assigned once per animal side of a contact.
// All contributions to a zone are expressed in the same registered reference frame.
internal sealed class BodySkin(RigidMechanics mechanics)
{
    private sealed record Surface(BodyHandle Body, Func<Vector3, int> Zone);
    private readonly List<Surface> surfaces = [];
    private readonly BodyHandle[] frames = new BodyHandle[BodyChannels.Zones.Length];
    internal readonly SkinReading[] Values = new SkinReading[BodyChannels.Zones.Length];
    internal readonly Vector3[] Moments = new Vector3[BodyChannels.Zones.Length];
    internal readonly Vector3[] Centers = new Vector3[BodyChannels.Zones.Length];
    internal readonly bool[] Supporting = new bool[BodyChannels.Zones.Length];
    private readonly int[] samples = new int[BodyChannels.Zones.Length];
    internal void Frame(int zone, BodyHandle frame) => frames[zone] = frame;
    internal void Register(BodyHandle part, int zone)
    {
        Frame(zone, part);
        Register(part, _ => zone);
    }
    internal void Register(BodyHandle part, Func<Vector3,int> zone)
    {
        if (surfaces.Count == 0) mechanics.BodyRemoved += removed =>
        {
            surfaces.RemoveAll(s=>s.Body==removed);
            Read();
        };
        surfaces.Add(new(part, zone)); mechanics.SkinStepTimes.TryAdd(part.Value, mechanics.LastDt);
    }

    internal void Read()
    {
        Array.Clear(Values); Array.Clear(Moments); Array.Clear(Centers); Array.Clear(samples); Array.Clear(Supporting);
        foreach (var surface in surfaces)
        {
            if (!mechanics.Engine.Bodies.BodyExists(surface.Body)) continue;
            var body = mechanics.Engine.Bodies[surface.Body];
            var constraints = body.Constraints;
            var extractor = new ContactLoad(mechanics, surface.Body, body.Pose.Position, null, null)
                { Skin = this, Zone = surface.Zone, InverseDt = 1 / mechanics.SkinStepTimes[surface.Body.Value] };
            for (int i = 0; i < constraints.Count; i++)
                mechanics.Engine.NarrowPhase.TryExtractSolverContactData(constraints[i].ConnectingConstraintHandle, ref extractor);
        }
        for (int i = 0; i < Values.Length; i++)
        {
            if (samples[i] == 0) continue;
            var inverse = Quaternion.Conjugate(mechanics.Engine.Bodies[frames[i]].Pose.Orientation);
            var v = Values[i];
            Values[i] = new(true, Vector3.Transform(v.Force, inverse), v.Normal);
            Centers[i] /= samples[i];
        }
    }

    internal void Add(int zone, Vector3 point, Vector3 force, float pressure, Vector3 twist, bool support)
    {
        var origin = mechanics.Engine.Bodies[frames[zone]].Pose.Position;
        Moments[zone] += Vector3.Cross(point - origin, force) + twist;
        var v = Values[zone];
        Values[zone] = new(true, v.Force + force, v.Normal + pressure);
        Supporting[zone] |= support;
        Centers[zone] += point; samples[zone]++;
    }
    internal (Vector3 Force, Vector3 Moment) JawWrench(int hand, BodyHandle palm)
    {
        var pose = mechanics.Engine.Bodies[palm].Pose;
        Vector3 force = default, moment = default;
        for (int i = 5 + hand * 6; i <= 6 + hand * 6; i++)
        {
            var jaw = mechanics.Engine.Bodies[frames[i]].Pose;
            var f = Vector3.Transform(Values[i].Force, jaw.Orientation);
            force += f; moment += Moments[i] + Vector3.Cross(jaw.Position - pose.Position, f);
        }
        var inv = Quaternion.Conjugate(pose.Orientation);
        return (Vector3.Transform(force, inv), Vector3.Transform(moment, inv));
    }
}
