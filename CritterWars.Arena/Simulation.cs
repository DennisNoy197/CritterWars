using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;

namespace CritterWars.World;

public sealed partial class Simulation : IDisposable
{
    public Definitions Config { get; }
    public ArenaFloor Arena { get; }
    public Structure Structure { get; }
    public Scorpion[] Animals { get; }
    public SourceIndex Sources { get; } = new();
    public Depot[] Depots { get; }
    public Dictionary<string, double> Lost { get; } = [];
    public int Seed { get; }
    public int Episode { get; }
    public long Tick { get; private set; }
    public double Dt => 1d / Config.Physics.Hz;
    public double TickMs { get; private set; }
    public event Action<Packet>? Applied;
    private readonly Packet?[] pending = new Packet?[2];
    private readonly Dictionary<int, double> previousLoads = [];
    public Simulation(Definitions config, int seed = 1, int episode = 1)
    {
        config.ValidateFields();
        Config = config; Seed = seed; Episode = episode;
        Arena = new(config.Map.Width, config.Map.Height, 1);
        Structure = new(config);
        Structure.Fractured = b => AccountLoss(b.Product, 1);
        float spawnX = config.Version == 1 ? 4.5f : Math.Max(4, config.Map.Width / 4) + .5f;
        var start = new Vector2(spawnX, config.Map.Height / 2 + .5f);
        Animals = [new(0,config.Profiles[config.Players[0]],config,start),
            new(1,config.Profiles[config.Players[1]],config,new(config.Map.Width-start.X,start.Y))];
        if (Animals.Any(a => a.Position.X < a.Radius || a.Position.X + a.Radius > Arena.Columns ||
            a.Position.Y < a.Radius || a.Position.Y + a.Radius > Arena.Rows) ||
            Vector2.Distance(Animals[0].Position, Animals[1].Position) < Animals[0].Radius + Animals[1].Radius)
            throw new ArgumentException("Körperprofile passen nicht kollisionsfrei auf die Startplätze.");
        Depots = Animals.Select(a => new Depot(a.Id, new(new((int)a.Position.X - 1, (int)a.Position.Y + 2, 0), 3, 2, 1))).ToArray();
        if(config.Version==3)
        {
            Mechanics=new(config); Structure.Mechanics=Mechanics; Structure.Removing=ForgetPhysical;
            foreach(var a in Animals) a.Body=new(Mechanics,a,config.Body!.Contacts);
        }
        try { GenerateSources(); if(Mechanics==null) UpdateMemory(); }
        catch { Dispose(); throw; }
    }
    private void GenerateSources()
    {
        var map = Config.Map; var rng = new Random(Seed);
        var types = Config.Materials.Keys.Concat(Config.Foods.Keys).ToArray();
        bool Free(Vector2 pos) => Sources.Near(pos, map.Spacing).All(s => Vector2.Distance(s.Position, pos) >= map.Spacing) &&
            Animals.All(a => Vector2.Distance(a.Position, pos) > a.Radius + .22);
        int pairs = map.PairsPerKind ?? (int)Math.Ceiling((double)map.Width * map.Height / map.AreaPerPair!.Value);
        for (int j = 0; j < pairs; j++)
            for (int i = 0; i < types.Length; i++)
            {
                bool placed = false;
                for (int attempt = 0; attempt < 4000 && !placed; attempt++)
                {
                    Vector2 Draw() => new((float)(.6 + rng.NextDouble() * (map.Width - 1.2)), (float)(.6 + rng.NextDouble() * (map.Height - 1.2)));
                    var left = Draw();
                    if (j == 0 && attempt < 32)
                    {
                        double angle = 2 * Math.PI * i / types.Length + (rng.NextDouble() - .5) * .24;
                        left = Animals[0].Position + new Vector2((float)Math.Cos(angle), (float)Math.Sin(angle)) * 2.35f;
                    }
                    if(Config.Version==3 && j==0 && i==0 && attempt==0) left=Animals[0].ToolPoint(0);
                    var right = Config.Version >= 2 && !map.Mirrored && j == 0 && attempt < 32
                        ? Animals[1].Position - (left - Animals[0].Position)
                        : map.Mirrored ? new Vector2(map.Width - left.X, left.Y) : Draw();
                    if (!Free(left) || !Free(right) || Vector2.Distance(left, right) < map.Spacing) continue;
                    foreach (var pos in new[] { left, right }) Sources.Add(new(Sources.Count + 1, types[i], pos) { Quantity = map.Quantity });
                    placed = true;
                }
                if (!placed) throw new ArgumentException("Quellen passen nicht auf die Karte. Anzahl oder Mindestabstand reduzieren.");
            }
    }
    public string Submit(Packet packet)
    {
        if (packet.Animal is < 0 or > 1) return "unknown_animal";
        if (packet.Episode != Episode) return "wrong_episode";
        if (packet.Tick != Tick) return "wrong_tick";
        if (pending[packet.Animal] != null) return "duplicate";
        var c = packet.Action;
        if (Mechanics!=null)
        {
            if(c==null || !ValidPhysical(c)) return "invalid_action";
            pending[packet.Animal]=packet with { Action=c with { Muscles=c.Muscles?.ToArray(), Portions=c.Portions?.ToArray() } };
            return "accepted";
        }
        if(c?.Muscles!=null || c?.Portions!=null || c?.Store!=null || c?.Hand!=null) return "invalid_action";
        static bool Channel(double v) => double.IsFinite(v) && Math.Abs(v) <= 1;
        if (c == null || !Channel(c.Forward) || !Channel(c.Turn) || c.Stand is < 0 or > 1 ||
            c.Axes != null && (c.Axes.Length != 13 || !c.Axes.All(Channel) || c.Forward != 0 || c.Turn != 0) ||
            !double.IsFinite(c.Amount) || c.Amount < 1e-6 || c.Amount > 64 || c.Kind == null || c.Template == null ||
            c.Recipe == null || c.Resource == null) return "invalid_action";
        if (!string.IsNullOrEmpty(c.Anchor) || c.Slot is not (null or "base") || c.GroundCell != null) return "invalid_action";
        if (!Kinds.Contains(c.Kind)) return "unknown_action";
        pending[packet.Animal] = packet; return "accepted";
    }
    public void ClearInput(int animal) => pending[animal] = null;
    public void Step()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        long start = Stopwatch.GetTimestamp();
        if(Mechanics!=null) { StepPhysical(); Tick++; TickMs=Stopwatch.GetElapsedTime(start).TotalMilliseconds; return; }
        foreach (var a in Animals)
        {
            var packet = pending[a.Id];
            if (packet != null) Applied?.Invoke(packet);
            var c = packet?.Action ?? new Command();
            pending[a.Id] = null;
            a.Metabolize(Dt);
            if (a.Health <= 0) { Cancel(a); ForceRelease(a); a.Speed = a.TurnSpeed = 0; continue; }
            if (c.Kind == "cancel") Cancel(a);
            else if (c.Kind != "idle") Begin(a, c);
            Actuate(a, c);
            WorkTick(a);
            if (a.Held != null)
            {
                double force = a.Held.Product.Mass * Config.Physics.Gravity;
                if (force > a.Force || a.Pay(force * a.Reach * .55 * Config.Physics.HoldCost * a.Profile.EnergyFactor * Dt) < 1) ForceRelease(a);
            }
        }
        var loads = new Dictionary<int, double>();
        foreach (var a in Animals.Where(a => a.SupportId != 0))
            loads[a.SupportId] = loads.GetValueOrDefault(a.SupportId) + (a.Mass + a.Load) * Config.Physics.Gravity;
        foreach (var id in previousLoads.Keys.Concat(loads.Keys).Distinct()) Structure.SetLoad(id, loads.GetValueOrDefault(id));
        previousLoads.Clear(); foreach (var pair in loads) previousLoads.Add(pair.Key, pair.Value);
        Structure.Step(Dt);
        Tick++;
        UpdateMemory();
        TickMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    }

    private void Actuate(Scorpion a, Command c)
    {
        bool direct = c.Axes != null;
        if (direct) Array.Copy(c.Axes!, a.Axes, 13);
        else
        {
            Array.Clear(a.Axes); a.Axes[0] = a.Axes[2] = c.Forward; a.Axes[1] = a.Axes[3] = c.Turn;
        }
        int desired = direct ? c.Stand : ((c.Forward != 0 || c.Turn != 0) ? (int)(Tick / Math.Max(1, Config.Physics.Hz / 4) % 2) : a.Stand);
        a.Swing = Math.Min(1, a.Swing + Dt * a.Profile.Speed * 5);
        if (desired != a.Stand && a.Swing >= 1 && CanPlant(a, desired))
        {
            a.Stand = desired; a.Swing = 0; a.StanceTravel = 0;
            for (int legIndex = -1; legIndex <= 1; legIndex++)
                a.Footprints[desired, legIndex + 1] = FootTarget(a, desired, legIndex);
        }
        else if (a.Grounded)
        {
            for (int legIndex = -1; legIndex <= 1; legIndex++)
                a.Footprints[a.Stand, legIndex + 1] ??= FootTarget(a, a.Stand, legIndex);
        }
        int free = 1 - a.Stand;
        double stride = Math.Clamp(a.FootReach[free] + a.Axes[free * 2] * Dt * a.Profile.Speed, -.35, .35);
        double yaw = Math.Clamp(a.FootTurn[free] + a.Axes[free * 2 + 1] * Dt * a.Profile.Speed, -.3, .3);
        double legWork = (Math.Abs(stride - a.FootReach[free]) + Math.Abs(yaw - a.FootTurn[free])) * a.Force * a.Profile.Size * .025;
        double legEffort = a.Pay(legWork * a.Profile.EnergyFactor / Config.Physics.Efficiency);
        a.FootReach[free] += (stride - a.FootReach[free]) * legEffort;
        a.FootTurn[free] += (yaw - a.FootTurn[free]) * legEffort;
        if (a.Job == null)
        {
            for (int i = 0; i < 9; i++)
            {
                if (a.Held != null && i == a.Grip * 3 + 2)
                {
                    MoveGripHeight(a, a.Axes[i + 4]);
                    continue;
                }
                double before = a.Joints[i], after = Math.Clamp(before + a.Axes[i + 4] * a.Omega * Dt, -1, 1);
                double portion = a.Pay(Math.Abs(after - before) * a.Force * a.Profile.Size * .025 * a.Profile.EnergyFactor / Config.Physics.Efficiency);
                a.Joints[i] = before + (after - before) * portion;
                if (i % 3 == 2 && before < .55 && a.Joints[i] >= .55)
                {
                    if (i == 8) Strike(a, 2, 0);
                    else if (a.Held == null && !TryGrip(a, i / 3, 0)) Strike(a, i / 3, 0);
                }
            }
        }
        double mass = a.Mass + a.Load;
        int leg = a.Stand * 2;
        // Even extreme edited profiles must hit a one-cell obstacle before crossing it.
        double max = Math.Min(Config.Physics.Speed0 * a.Profile.Speed * a.Profile.Size, .25 / Dt);
        double drive = a.Job == null ? a.Axes[leg] : 0, turn = a.Job == null ? a.Axes[leg + 1] : 0;
        if (!a.Grounded || a.StanceTravel >= 1.15 * a.Profile.Size) drive = turn = 0;
        double Ramp(double from, double to, double by) => from + Math.Clamp(to - from, -by, by);
        double speed = Ramp(a.Speed, drive * max, a.Force / mass * Dt);
        double spin = Ramp(a.TurnSpeed, turn * a.Omega, a.Force / mass / Math.Max(.25, a.Profile.Size) * Dt);
        double force = mass * Math.Abs(speed - a.Speed) / Dt + mass * .18 * Math.Abs(speed);
        double spinTorque = mass * a.Radius * a.Radius * (Math.Abs(spin - a.TurnSpeed) / Dt + .18 * Math.Abs(spin));
        double power = (drive == 0 ? 0 : force * (Math.Abs(speed) + Config.Physics.HoldCost)) +
            (turn == 0 ? 0 : spinTorque * (Math.Abs(spin) + Config.Physics.HoldCost));
        double demand = power * Dt * a.Profile.EnergyFactor / Config.Physics.Efficiency;
        double effort = a.Pay(demand);
        if (effort < 1)
        {
            double coast = Ramp(a.Speed, 0, a.Force / mass * Dt), coastSpin = Ramp(a.TurnSpeed, 0, a.Force / mass / a.Profile.Size * Dt);
            speed = coast + (speed - coast) * effort; spin = coastSpin + (spin - coastSpin) * effort;
        }
        a.Speed = speed; a.TurnSpeed = spin; a.Heading = Math.IEEERemainder(a.Heading + spin * Dt, 2 * Math.PI);
        var next = a.Position + a.Facing * (float)(speed * Dt);
        if (a.ClimbTarget != null && Vector2.Dot(a.Approach - a.Position, a.Facing) * drive > 0)
            next = a.Approach;
        var other = Animals[1 - a.Id];
        if (next.X < a.Radius || next.Y < a.Radius || next.X > Arena.Columns - a.Radius || next.Y > Arena.Rows - a.Radius ||
            Math.Abs(a.Height - other.Height) < a.Profile.Size && Vector2.Distance(next, other.Position) < a.Radius + other.Radius)
        { a.Speed = 0; next = a.Position; }
        var old = a.Position; int oldSupport = a.SupportId;
        MoveOverTerrain(a, next, mass);
        if (!a.Grounded || oldSupport != a.SupportId) Array.Clear(a.Footprints);
        double distance = Vector2.Distance(old, a.Position);
        a.StanceTravel += distance + Math.Abs(spin) * Dt * a.Radius;
        a.FootReach[a.Stand] = Math.Clamp(a.FootReach[a.Stand] - distance * Math.Sign(speed) / a.Profile.Size, -.35, .35);
        if (a.Position == old && drive != 0)
        {
            // A stalled leg pays its isometric load. Only refund untranslated work.
            double refund = Math.Min(demand * effort, force * Math.Abs(speed) * Dt * a.Profile.EnergyFactor / Config.Physics.Efficiency * effort);
            a.Energy += refund; a.Spent -= refund;
        }
    }
    private static int FootSide(int group, int leg) => ((leg == 0) == (group == 0)) ? 1 : -1;
    private static Vector2 FootTarget(Scorpion a, int group, int leg)
    {
        var side = new Vector2(-a.Facing.Y, a.Facing.X);
        return a.Position + (a.Facing * (float)(leg * .32 + a.FootReach[group]) +
            side * (float)(FootSide(group, leg) * a.Profile.StanceHalfWidth + a.FootTurn[group] * leg)) * (float)a.Profile.Size;
    }
    public FootPose Foot(Scorpion a, int group, int leg)
    {
        if(a.Body!=null) return a.Body.Foot(group,leg,true);
        var point = FootTarget(a, group, leg);
        if (a.Footprints[group, leg + 1] is { } planted)
        {
            float t = group == a.Stand ? 0 : (float)a.Swing;
            point = Vector2.Lerp(planted, point, t * t * (3 - 2 * t));
        }
        bool swinging = group != a.Stand && a.Swing is > 0 and < 1;
        float lift = swinging ? (float)(.25 * a.Profile.Size * Math.Sin(Math.PI * a.Swing)) : 0;
        float z = (float)a.Height;
        float? surface = a.Grounded && Arena.IsInside((int)MathF.Floor(point.X), (int)MathF.Floor(point.Y))
            ? Structure.FootSurface(point, z, .7f * (float)a.Profile.Size) : null;
        return new(leg, FootSide(group, leg), group, point.X, point.Y, (surface ?? z) + lift, !swinging && surface.HasValue);
    }
    public IEnumerable<FootPose> Feet(Scorpion a)
    {
        for (int group = 0; group < 2; group++)
            for (int leg = -1; leg <= 1; leg++) yield return Foot(a, group, leg);
    }
    internal bool CanPlant(Scorpion a, int group)
    {
        int count = 0;
        for (int leg = -1; leg <= 1; leg++)
            if (Foot(a, group, leg).Contact) count++;
        return count >= 2;
    }
    private void MoveOverTerrain(Scorpion a, Vector2 next, double mass)
    {
        double top = 0; int support = 0; bool door = false;
        float r = (float)a.Radius;
        var nearby = Structure.Candidates(new(next.X-r, next.Y-r, 0), new(next.X+r, next.Y+r, 128))
            .Where(b => b.Box.Distance(next.X, next.Y, b.Box.At.Z) < a.Radius)
            .OrderBy(b => b.Box.At.Z).ThenBy(b => b.Id).ToArray();
        if (nearby.Length > 0)
        {
            // Split the footprint at actual box edges so a small brick supports only the area it occupies.
            var xs = nearby.SelectMany(b => new[] { b.Box.At.X, b.Box.Max.X }).Distinct().Order().ToArray();
            var ys = nearby.SelectMany(b => new[] { b.Box.At.Y, b.Box.Max.Y }).Distinct().Order().ToArray();
            for (int i = 1; i < xs.Length; i++)
                for (int j = 1; j < ys.Length; j++)
                {
                    float dx = next.X - Math.Clamp(next.X, xs[i-1], xs[i]);
                    float dy = next.Y - Math.Clamp(next.Y, ys[j-1], ys[j]);
                    if (dx * dx + dy * dy >= r * r) continue;
                    float columnTop = 0;
                    foreach (var b in nearby)
                    {
                        if (b.Box.At.X >= xs[i] || b.Box.Max.X <= xs[i-1] || b.Box.At.Y >= ys[j] || b.Box.Max.Y <= ys[j-1]) continue;
                        if (b.Box.At.Z >= a.Height + a.Profile.Size && b.Box.At.Z > columnTop) break;
                        if (b.Product.Template == "door" && a.Height < b.Box.Top)
                        {
                            if (b.Open) continue;
                            door = true;
                        }
                        columnTop = b.Box.Top;
                        if (columnTop > top) { top = columnTop; support = b.Id; }
                    }
                }
        }
        double rise = top - a.Height;
        if (door || rise > Config.Physics.Climb0 * a.Profile.Size) { a.Speed = 0; a.Climbed = 0; return; }
        if (rise > 1e-8)
        {
            var dest = Structure.Blocks[support].Box.At;
            if (a.ClimbTarget != dest) { a.ClimbTarget = dest; a.Approach = next; a.Climbed = 0; }
            double rate = Config.Physics.WorkRate * a.Profile.Muscle * (rise > Config.Physics.Step0 * a.Profile.Size ?
                Config.Physics.ClimbWorkFactor : Config.Physics.StepWorkFactor) / rise;
            a.Climbed += a.Work(Math.Min(rate * Dt, Math.Max(0, mass * Config.Physics.Gravity * rise - a.Climbed)));
            if (a.Climbed + 1e-7 < mass * Config.Physics.Gravity * rise) { a.Speed = rise > Config.Physics.Step0 * a.Profile.Size ? 0 : a.Speed * .65; return; }
        }
        a.ClimbTarget = null; a.Climbed = 0; a.Position = next;
        a.Height = rise < 0 ? Math.Max(top, a.Height - Config.Physics.Gravity * Dt * 2) : top;
        a.SupportId = Math.Abs(a.Height - top) < 1e-6 ? support : 0;
        a.Grounded = Math.Abs(a.Height - top) < 1e-6;
    }
}
