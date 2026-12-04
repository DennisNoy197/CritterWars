using System.Numerics;

namespace CritterWars.World;

public sealed partial class Simulation
{
    public double[] ClawScents(Scorpion a, int hand) => ScentAt(a.Body!.Tool(hand));
    internal double[] ScentAt(Vector3 point)
    {
        double[] values = new double[8]; double range = Config.Physics.SmellRange;
        void Emit(Vector3 at, double[] profile, double power, int ignore = -1)
        {
            double d = Vector3.Distance(at, point);
            if (d >= range) return;
            double amplitude = power * (1 - d / range) * (Mechanics!.ClearPath(point, at, ignore) ? 1 : .18);
            for (int i = 0; i < 8; i++) values[i] += profile[i] * amplitude;
        }
        foreach (var s in Sources.Near(new(point.X, point.Y), range))
            if (s.Quantity > 0) Emit(new(s.Position, Config.Materials.ContainsKey(s.Kind) ? .18f : .22f), Config.Body!.Scents[s.Kind],
                Math.Min(1, s.Quantity / Config.Map.Quantity));
        foreach (var b in Structure.Nearby(point.X, point.Y, point.Z, range))
            if (b.PhysicalPose is { } pose && Vector3.Distance(pose.Center, point) < range)
                Emit(pose.Center, MixtureScent(b.Product), .15, b.Handle.Value);
        for (int i = 0; i < 8; i++) values[i] = Math.Min(1, values[i]);
        return values;
    }
    internal double[] MixtureScent(Product p)
    {
        double[] values = new double[8];
        foreach (var (kind, n) in p.Ingredients)
        {
            double volume = n * Config.UnitVolume(kind) / p.Shape.Volume;
            for (int i = 0; i < 8; i++) values[i] += Config.Body!.Scents[kind][i] * volume;
        }
        foreach (int i in Enumerable.Range(0, 8).OrderByDescending(i => values[i]).ThenBy(i => i).Skip(4)) values[i] = 0;
        return values;
    }
    public object PhysicalObservation(Scorpion a, int version = 3)
    {
        var body = a.Body!; var m = Mechanics!;
        var signals = new double[178]; a.Stores!.Signals().CopyTo(signals, 0);
        int index = 36;
        foreach (var claw in body.Claws) { ScentAt(claw.Center).CopyTo(signals, index); index += 8; }
        var readings = Enumerable.Range(0,21).Select(i => version == 2 ? body.Axes[i].Reading : body.Axis(i)).ToArray();
        foreach (var axis in readings)
        {
            signals[index++] = axis.PositiveLoad; signals[index++] = axis.PositiveLength;
            signals[index++] = axis.NegativeLoad; signals[index++] = axis.NegativeLength;
        }
        foreach (var axis in readings) { signals[index++] = axis.Position; signals[index++] = axis.Velocity; }
        var touch = new float[BodyChannels.Zones.Length * 5];
        for (int i = 0; i < body.Skin.Values.Length; i++)
            body.Skin.Values[i].Write(touch.AsSpan(5*i), m.Settings.TouchReferenceForce);
        static float[] V(Vector3 v) => [v.X, v.Y, v.Z];
        var claws = body.Claws.Select((c, h) =>
        {
            var load = body.Skin.JawWrench(h, c.Palm); var assist = body.Assist[h];
            var left = m.Engine.Bodies[c.Jaws[0]]; var right = m.Engine.Bodies[c.Jaws[1]];
            var localError = assist.Error; string state = assist.State;
            if (state == "outside" && c.Held is { } held && m.Blocks.TryGetValue(held.Value, out var block))
            {
                var at = m.Pose(held); var target = SnapTarget(block, at, out float relativeSpeed);
                if (target.HasValue && relativeSpeed <= m.Settings.RelativeSpeed)
                { state = "candidate"; localError = SnapError.Between(at, target.Value); }
            }
            return new
            {
                opening = Vector3.Distance(left.Pose.Position, right.Pose.Position) - .09 * a.Profile.Size,
                openingVelocity = -c.Rails.Sum(r => r.Velocity),
                contacts = new[]{body.Skin.Values[5+h*6].Contact, body.Skin.Values[6+h*6].Contact},
                clamp = c.Held.HasValue,
                slip = c.Slipping,
                force = V(load.Force),
                moment = V(load.Moment),
                overload = load.Force.Length() > m.Settings.GripForce*a.Profile.Size*a.Profile.Size || load.Moment.Length()>m.Settings.GripForce*.14*Math.Pow(a.Profile.Size,3),
                assist = state,
                correction = V(Vector3.Transform(localError.Translation, Quaternion.Conjugate(m.Engine.Bodies[c.Palm].Pose.Orientation))),
                angularCorrection = V(Vector3.Transform(localError.Rotation, Quaternion.Conjugate(m.Engine.Bodies[c.Palm].Pose.Orientation)))
            };
        }).ToArray();
        var tip = body.Skin.Values[27];
        var observation = new
        {
            type = "observation",
            version, touch,
            episode = Episode,
            tick = Tick,
            animal = a.Id,
            signals,
            stand = a.Stand,
            waiting = requestedStand[a.Id] != a.Stand,
            feet = Feet(a).Select(f => f.Contact).ToArray(),
            claws,
            tipContact = tip.Contact,
            tipForce = V(tip.Force),
            energy = a.Energy,
            health = a.Health,
            saturated = readings.SelectMany(axis => new[]{axis.PositiveLoad >= .999f,axis.NegativeLoad >= .999f}).ToArray(),
            status = a.Status,
            working = a.Job != null
        };
        if (version == 3) return observation;
        var legacy = System.Text.Json.JsonSerializer.SerializeToNode(observation, Definitions.Json)!.AsObject();
        legacy.Remove("touch");
        return legacy;
    }
}
