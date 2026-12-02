using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;

namespace CritterWars.Models;

public sealed partial class Simulation
{
    public Definitions Config { get; }
    public Arena Arena { get; }
    public Structure Structure { get; }
    public Scorpion[] Animals { get; }
    public List<Source> Sources { get; } = [];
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
        Config = config; Seed = seed; Episode = episode;
        Arena = new(config.Map.Width, config.Map.Height, 1);
        Structure = new(config);
        Structure.Fractured = b => AccountLoss(b.Product, 1);
        var start = new Vector2(4.5f, config.Map.Height / 2 + .5f);
        Animals = [new(0,config.Profiles[config.Players[0]],config,start),
            new(1,config.Profiles[config.Players[1]],config,new(config.Map.Width-start.X,start.Y))];
        if (Animals.Any(a => a.Position.X < a.Radius || a.Position.X + a.Radius > Arena.Columns ||
            a.Position.Y < a.Radius || a.Position.Y + a.Radius > Arena.Rows) ||
            Vector2.Distance(Animals[0].Position, Animals[1].Position) < Animals[0].Radius + Animals[1].Radius)
            throw new ArgumentException("Körperprofile passen nicht kollisionsfrei auf die Startplätze.");
        Depots = Animals.Select(a => new Depot(a.Id, new(new((int)a.Position.X - 1, (int)a.Position.Y + 2, 0), 3, 2, 1))).ToArray();
        GenerateSources();
        UpdateMemory();
    }
    private void GenerateSources()
    {
        var map = Config.Map; var rng = new Random(Seed);
        var types = Config.Materials.Keys.Concat(Config.Foods.Keys).ToArray();
        bool Free(Vector2 pos) => Sources.All(s => Vector2.Distance(s.Position, pos) >= map.Spacing) &&
            Animals.All(a => Vector2.Distance(a.Position, pos) > a.Radius + .22);
        for (int j = 0; j < map.PairsPerKind; j++)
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
                    var right = map.Mirrored ? new Vector2(map.Width - left.X, left.Y) : Draw();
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
        static bool Channel(double v) => double.IsFinite(v) && Math.Abs(v) <= 1;
        if (c == null || !Channel(c.Forward) || !Channel(c.Turn) || c.Stand is < 0 or > 1 ||
            c.Axes != null && (c.Axes.Length != 13 || !c.Axes.All(Channel) || c.Forward != 0 || c.Turn != 0) ||
            !double.IsFinite(c.Amount) || c.Amount < 1e-6 || c.Amount > 64 || c.Kind == null || c.Template == null ||
            c.Recipe == null || c.Slot == null || c.Anchor == null || c.Resource == null) return "invalid_action";
        if (!Kinds.Contains(c.Kind)) return "unknown_action";
        pending[packet.Animal] = packet; return "accepted";
    }
    public void ClearInput(int animal) => pending[animal] = null;
    public void Step()
    {
        long start = Stopwatch.GetTimestamp();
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
        if (desired != a.Stand && a.Swing >= 1 && CanPlant(a, desired)) { a.Stand = desired; a.Swing = 0; a.StanceTravel = 0; }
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
                if (a.Held != null && i / 3 == a.Grip && i % 3 != 2) continue;
                double before = a.Joints[i], after = Math.Clamp(before + a.Axes[i + 4] * a.Omega * Dt, -1, 1);
                double portion = a.Pay(Math.Abs(after - before) * a.Force * a.Profile.Size * .025 * a.Profile.EnergyFactor / Config.Physics.Efficiency);
                a.Joints[i] = before + (after - before) * portion;
                if (i % 3 == 2 && before < .55 && a.Joints[i] >= .55)
                {
                    if (i == 8) Strike(a, 2, 0);
                    else if (a.Held == null && !TryGrip(a, i / 3, 0)) Strike(a, i / 3, 0);
                }
                if (i % 3 == 2 && a.Held != null && a.Grip == i / 3 && a.Joints[i] < -.45) Release(a);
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
        var old = a.Position; MoveOverTerrain(a, next, mass);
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
    internal bool CanPlant(Scorpion a, int group)
    {
        if (!a.Grounded) return false;
        var side = new Vector2(-a.Facing.Y, a.Facing.X); int contacts = 0;
        for (int leg = -1; leg <= 1; leg++)
        {
            int sign = ((leg == 0) == (group == 0)) ? 1 : -1;
            var point = a.Position + (a.Facing * (float)(leg * .32 + a.FootReach[group]) + side * (float)(sign * .48 + a.FootTurn[group] * leg)) * (float)a.Profile.Size;
            int x = (int)Math.Floor(point.X), y = (int)Math.Floor(point.Y);
            if (!Arena.IsInside(x, y)) continue;
            int z = (int)Math.Round(a.Height);
            if (z == 0 || Structure.At(new(x, y, z - 1)) is { Open: false }) contacts++;
        }
        return contacts >= 2;
    }
    private void MoveOverTerrain(Scorpion a, Vector2 next, double mass)
    {
        double top = 0; int support = 0; bool door = false;
        for (int y = (int)Math.Floor(next.Y - a.Radius); y <= (int)(next.Y + a.Radius); y++)
            for (int x = (int)Math.Floor(next.X - a.Radius); x <= (int)(next.X + a.Radius); x++)
            {
                double dx = next.X - Math.Clamp(next.X, x, x + 1), dy = next.Y - Math.Clamp(next.Y, y, y + 1);
                if (dx * dx + dy * dy >= a.Radius * a.Radius) continue;
                int k = 0, columnTop = 0;
                while (k < 128)
                {
                    var b = Structure.At(new(x, y, k));
                    if (b == null) { if (k >= a.Height + a.Profile.Size) break; k++; continue; }
                    if (b.Box.At.Z >= a.Height + a.Profile.Size && b.Box.At.Z > columnTop) break;
                    if (b.Product.Template == "door" && a.Height < b.Box.Top)
                    {
                        if (!b.Open) door = true;
                        if (b.Open) { k = b.Box.Top; continue; }
                    }
                    columnTop = b.Box.Top;
                    if (columnTop > top) { top = columnTop; support = b.Id; }
                    k = b.Box.Top;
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
