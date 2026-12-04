using System.Numerics;
using BepuPhysics;

namespace CritterWars.World;

public sealed partial class Simulation
{
    internal RigidMechanics? Mechanics { get; }
    private readonly HashSet<int> claimed = [];
    private readonly int[] requestedStand = new int[2];
    private readonly int?[] assisting = new int?[2];
    private readonly float[][] drives = [new float[42], new float[42]];
    private readonly Block?[] outputs = new Block?[2];
    private readonly double[] outputWait = new double[2];
    private readonly Product?[] orders = new Product?[2];
    public int ProtocolVersion => Config.Version >= 3 ? 3 : 1;
    private bool disposed;
    public void Dispose()
    {
        if(disposed) return;
        disposed=true; Mechanics?.Dispose();
    }
    private bool ValidPhysical(Command c)
    {
        if (c.Forward != 0 || c.Turn != 0 || c.Axes != null || c.Target != 0 || c.Anchor != null || c.GroundCell != null ||
           c.Slot != null || c.Resource != "" || c.Stand is < 0 or > 1 || c.Hand is < 0 or > 1 || c.Store is < 0 or > 3 ||
           c.Muscles is { } v && (v.Length != 42 || v.Any(n => !float.IsFinite(n) || n < 0 || n > 1)) ||
           !double.IsFinite(c.Amount) || c.Amount <= 0 || c.Amount > 64 || c.Template == null ||
           c.Portions != null && c.Kind != "craft") return false;
        return c.Kind switch
        {
            "idle" or "cancel" => true,
            "collect" => c.Hand.HasValue && c.Store.HasValue,
            "eat" or "deposit" or "take" => c.Store.HasValue,
            "craft" => c.Hand.HasValue && Config.Templates.ContainsKey(c.Template) && c.Portions is { Length: 4 } &&
                c.Portions.All(n => double.IsFinite(n) && n >= 0),
            "assist" or "drop" or "door" or "dismantle" => c.Hand.HasValue,
            _ => false
        };
    }
    private void StepPhysical()
    {
        var m = Mechanics!;
        var commands = new Command?[2];
        foreach (var a in Animals)
        {
            var packet = pending[a.Id]; pending[a.Id] = null;
            var c = commands[a.Id] = packet?.Action;
            if (packet != null) Applied?.Invoke(packet);
            a.Metabolize(Dt);
            var input = drives[a.Id]; Array.Clear(input);
            if (a.Health <= 0) { CancelOrder(a); assisting[a.Id] = null; continue; }
            if (c == null) { requestedStand[a.Id] = a.Stand; assisting[a.Id] = null; continue; }
            c.Muscles?.CopyTo(input, 0); requestedStand[a.Id] = c.Stand;
            if (c.Kind == "cancel") { CancelOrder(a); assisting[a.Id] = null; Report(a, "cancelled", "", "cancel"); }
            if (c.Kind == "drop")
            {
                int h = c.Hand!.Value;
                if (a.Body!.Assist[h].State == "aligned" && a.Body.Claws[h].Held is { } handle && m.Blocks.TryGetValue(handle.Value, out var aligned))
                    aligned.Loose = false;
                a.Body.Claws[h].Release(); input[(h == 0 ? 10 : 17) * 2] = 0; input[(h == 0 ? 10 : 17) * 2 + 1] = 1; assisting[a.Id] = null;
            }
            if (c.Kind == "assist") assisting[a.Id] = c.Hand;
        }
        var terrain = new float[2];
        foreach (var a in Animals)
        {
            var input = drives[a.Id];
            if (input.AsSpan(0, 8).ContainsAnyExcept(0f))
            {
                float direction = Math.Sign(input[a.Stand * 4 + 1] + input[a.Stand * 4 + 3] - input[a.Stand * 4] - input[a.Stand * 4 + 2]);
                float size = (float)a.Profile.Size;
                var origin = new Vector3(a.Position, (float)a.Height);
                var ahead = origin + new Vector3(a.Facing, 0) * direction * 2.15f * size;
                var margin = new Vector3(size * 1.25f, size * 1.25f, .7f * size);
                foreach (var b in Structure.Candidates(Vector3.Min(origin, ahead) - margin, Vector3.Max(origin, ahead) + margin))
                    if (b.Box.Top <= origin.Z + .7f * size && !Animals.Any(owner => owner.Held == b))
                        terrain[a.Id] = Math.Max(terrain[a.Id], b.Box.Top);
            }
        }
        int count = Math.Max(Config.Body!.Contacts.MinimumSubsteps, (int)Math.Ceiling(Dt * 240));
        float interval = (float)(Dt / count);
        for (int baseStep = 0; baseStep < count; baseStep++)
        {
        int divisions=m.Divisions(interval); float dt=interval/divisions;
        for (int sub = 0; sub < divisions; sub++)
        {
            foreach (var a in Animals)
            {
                var body = a.Body!; drives[a.Id].CopyTo(body.Input, 0);
                if (assisting[a.Id] is { } h)
                {
                    if (body.Claws[h].Held is { } handle && m.Blocks.TryGetValue(handle.Value, out var stone))
                    {
                        var signals = body.Input.AsSpan(8 + h * 14, 12);
                        if (signals.ContainsAnyExcept(0f) || body.Input.AsSpan(0, 8).ContainsAnyExcept(0f)) assisting[a.Id] = null;
                        else
                        {
                            var at = m.Pose(handle);
                            body.Assist[h].Update(at, SnapTarget(stone, at, out float relativeSpeed), relativeSpeed,
                                body.Axes[(4 + h * 7)..(10 + h * 7)], signals, dt);
                        }
                    }
                    else assisting[a.Id] = null;
                }
                for (int hand = 0; hand < 2; hand++) if (assisting[a.Id] != hand) body.Assist[hand].Clear();
                float budget = (float)Math.Clamp(a.Energy / (dt * (a.Force * 50 + 1)), 0, 1);
                body.Drive(requestedStand[a.Id], a.Health > 0 ? budget : 0, terrain[a.Id], dt);
            }
            m.Substep(dt);
            ResolvePressure(dt);
            claimed.Clear();
            foreach (var a in Animals) foreach (var claw in a.Body!.Claws) if (claw.Held is { } held) claimed.Add(held.Value);
            foreach (var a in Animals)
            {
                var body = a.Body!;
                double work = body.Read(dt, (float)Config.Physics.HoldCost);
                if (a.Cooldown == 0 && body.Input.AsSpan(36, 6).ContainsAnyExcept(0f))
                {
                    var other = Animals[1 - a.Id];
                    foreach (var pair in m.Contacts)
                    {
                        int id = pair.Item1 == body.Tip.Value ? pair.Item2 : pair.Item2 == body.Tip.Value ? pair.Item1 : -1;
                        if (id < 0 || (!m.Blocks.ContainsKey(id) && !other.Body!.Owns(id))) continue;
                        var load = ContactLoad.Measure(m, [body.Tip], body.Tip, dt, body.Tool(2), id, .10f*(float)a.Profile.Size);
                        double force = load.Force.Length();
                        if (force <= 0) continue;
                        if (m.Blocks.TryGetValue(id, out var target))
                        {
                            if (!claimed.Contains(id) && !outputs.Contains(target))
                                Structure.Hit(target, Vector2.Zero, force, Config.Physics.StingArea, dt);
                        }
                        else other.Health = Math.Max(0, other.Health - Math.Max(0, force / Config.Physics.StingArea - other.Strength) * dt);
                        a.Cooldown = Config.Physics.AttackInterval; break;
                    }
                }
                a.Pay(work * a.Profile.EnergyFactor / Config.Physics.Efficiency);
                a.Held = null;
                for (int h = 0; h < 2; h++)
                {
                    var claw = body.Claws[h]; claw.Sense(id => m.Blocks.TryGetValue(id, out var b) && !outputs.Any(output => output == b && (b.Owner != a.Id || a.Job?.Command.Hand != h)), claimed);
                    if (claw.Held is { } handle) { a.Held = m.Blocks[handle.Value]; a.Grip = h; }
                }
            }
        }
        }
        Structure.ReadPhysical();
        foreach (var a in Animals)
        {
            if (a.Health <= 0) continue;
            if (commands[a.Id] is { } c && c.Kind is not ("idle" or "cancel")) PhysicalAction(a, c);
            if (a.Job is { } job)
            {
                job.Remaining -= a.Work(Math.Min(job.Remaining, Dt * Config.Physics.WorkRate));
                if (job.Remaining <= 1e-8) FinishOrder(a, job);
            }
        }
        foreach (var a in Animals) a.Body!.Skin.Read();
    }
    private readonly List<Block> fractures=[];
    private void ResolvePressure(float dt)
    {
        var m=Mechanics!;
        ref var active=ref m.Engine.Bodies.ActiveSet;
        for(int i=0;i<active.Count;i++)
        {
            var h=active.IndexToHandle[i]; if(!m.Blocks.TryGetValue(h.Value,out var b) || outputs.Contains(b)) continue;
            var size=m.Sizes[h.Value];
            b.Load=ContactLoad.PeakForce(m,h,dt);
            double area=Math.Max(size.X*size.Y,Math.Max(size.Y*size.Z,size.Z*size.X));
            b.Stress=b.Load/area;
            b.Damage+=dt*Math.Max(0,b.Stress/b.Product.Strength-1)*Math.Min(1,b.Stress/b.Product.Hardness);
            if(b.Damage>=1) fractures.Add(b);
        }
        foreach(var b in fractures)
        {
            foreach(var a in Animals) foreach(var jaw in a.Body!.Claws) if(jaw.Held==b.Handle) jaw.Release();
            Structure.Remove(b); AccountLoss(b.Product,1);
        }
        fractures.Clear();
    }
    private SolidPose? SnapTarget(Block held, SolidPose at, out float relativeSpeed)
    {
        var engine = Mechanics!.Engine;
        var motion = engine.Bodies[held.Handle].Velocity;
        relativeSpeed = motion.Linear.Length() + motion.Angular.Length() * at.Size.Length() * .5f;
        var claw = Animals.SelectMany(a => a.Body!.Claws).FirstOrDefault(c => c.Held == held.Handle);
        SolidPose? best = null; float score = float.PositiveInfinity;
        float range = Math.Min(at.Size.X, Math.Min(at.Size.Y, at.Size.Z)) * Config.Body!.Contacts.PositionFraction;
        var region = new Vector3(at.Size.Length() * .5f + range + .1f);
        BodyVelocity chosenVelocity=default;
        static float nearestTenth(float n) => MathF.Round(n * 10) / 10;
        void Consider(Vector3 surface, Quaternion basis, BodyVelocity velocity)
        {
            var up=Vector3.Transform(Vector3.UnitZ,basis);
            if(up.Z<.7f) return;
            foreach(var r in SquareRotations)
            {
                var orientation=Quaternion.Normalize(basis*r);
                var extent=Math.Abs(Vector3.Transform(Vector3.UnitX,r).Z)*at.Size.X+
                    Math.Abs(Vector3.Transform(Vector3.UnitY,r).Z)*at.Size.Y+
                    Math.Abs(Vector3.Transform(Vector3.UnitZ,r).Z)*at.Size.Z;
                var candidate=at with { Center=surface+up*(extent*.5f), Rotation=orientation };
                var error=SnapError.Between(at,candidate);
                if(error.Translation.Length()>range || error.Rotation.Length()>Config.Body.Contacts.AngleDegrees*MathF.PI/180) continue;
                float metric=error.Translation.Length()+.1f*error.Rotation.Length();
                if(metric>=score || !Mechanics.Fits(candidate,held.Handle.Value,claw?.Jaws[0].Value??-1,claw?.Jaws[1].Value??-1)) continue;
                best=candidate; score=metric; chosenVelocity=velocity;
            }
        }
        if(at.Center.Z<=region.Z)
            Consider(new(nearestTenth(at.Center.X),nearestTenth(at.Center.Y),0),Quaternion.Identity,default);
        foreach(var b in Structure.Candidates(at.Center-region,at.Center+region))
        {
            if(b==held || b.PhysicalPose is not {} p || b.Open) continue;
            Consider(p.Center+Vector3.Transform(Vector3.UnitZ*(p.Size.Z*.5f),p.Rotation),p.Rotation,engine.Bodies[b.Handle].Velocity);
        }
        if(best.HasValue) relativeSpeed=(motion.Linear-chosenVelocity.Linear).Length()+
            (motion.Angular-chosenVelocity.Angular).Length()*at.Size.Length()*.5f;
        return best;
    }
    private static readonly Quaternion[] SquareRotations = (
        from x in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ }
        from y in new[] { Vector3.UnitX, -Vector3.UnitX, Vector3.UnitY, -Vector3.UnitY, Vector3.UnitZ, -Vector3.UnitZ }
        where Vector3.Dot(x, y) == 0
        select Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateWorld(Vector3.Zero, -Vector3.Cross(x, y), y))).ToArray();
    private void ForgetPhysical(Block piece)
    {
        foreach(var a in Animals)
        {
            foreach(var jaw in a.Body!.Claws) if(jaw.Held==piece.Handle) jaw.Release();
            if(a.Held==piece) a.Held=null;
            if(outputs[a.Id]!=piece) continue;
            outputs[a.Id]=null; CancelOrder(a); Report(a,"failed","target_lost","craft");
        }
    }
    private void CancelOrder(Scorpion a)
    {
        if (outputs[a.Id] is { } piece)
        {
            foreach (var animal in Animals) foreach (var jaw in animal.Body!.Claws)
                if (jaw.Held == piece.Handle) jaw.Release();
            outputs[a.Id]=null; Structure.Remove(piece);
        }
        outputWait[a.Id] = 0; Array.Clear(a.Stores!.Reserved); orders[a.Id] = null; a.Job = null;
    }
    private Source? TouchedSource(Scorpion a, int hand)
    {
        var p = a.Body!.Tool(hand);
        return Sources.Near(new(p.X, p.Y), .55).Where(s => s.Quantity > 0)
            .Select(s => (s, at: new Vector3(s.Position, Config.Materials.ContainsKey(s.Kind) ? .18f : .22f)))
            .Where(item => Vector3.Distance(p, item.at) <= .32f * a.Profile.Size && Mechanics!.ClearPath(p, item.at))
            .OrderBy(item => Vector3.DistanceSquared(p, item.at)).ThenBy(item => item.s.Id).Select(item => item.s).FirstOrDefault();
    }
    public int ContactHand(Scorpion a, Source s) => Enumerable.Range(0, 2).FirstOrDefault(h => TouchedSource(a, h) == s, -1);
    private void PhysicalAction(Scorpion a, Command c)
    {
        var m = Mechanics!; var stores = a.Stores!; int h = c.Hand ?? 0, i = c.Store ?? 0; var claw = a.Body!.Claws[h];
        string? reason = null;
        if (a.Job != null) { Report(a, "failed", "busy", c.Kind); return; }
        switch (c.Kind)
        {
            case "collect":
                var source = TouchedSource(a, h);
                if (source == null || claw.Held.HasValue) { reason = "no_claw_contact"; break; }
                if (stores.Kind(i) is { } bound && bound != source.Kind || stores.Preferred(source.Kind) is >= 0 and var existing && stores.Kind(existing) == source.Kind && existing != i) { reason = "wrong_store_type"; break; }
                double n = Math.Min(c.Amount, Math.Min(source.Quantity, stores.Room(i, source.Kind)));
                if (n <= 0) { reason = "store_full"; break; }
                double cost = Config.Materials.GetValueOrDefault(source.Kind)?.Harvest ?? Config.Foods[source.Kind].Harvest;
                n = Math.Min(n, a.Work(n * cost) / cost);
                if (n <= 0) { reason = "no_energy"; break; }
                double moved = stores.Put(i, source.Kind, n); source.Quantity -= moved;
                Report(a, "succeeded", moved < c.Amount ? "partial" : "", c.Kind); return;
            case "eat":
                if (stores.Kind(i) is not { } food || stores.Amount(i) - stores.Reserved[i] < c.Amount) { reason = "missing_material"; break; }
                var nutrition = Config.NutritionFor(food);
                double fraction = nutrition.Energy > 0 ? nutrition.Digestible : 0;
                double nutrient = nutrition.Energy * c.Amount * fraction;
                if (nutrient + a.PendingEnergy > Config.Physics.GutMax || a.GutMass + c.Amount * Config.UnitMass(food) > a.Capacity)
                { reason = "gut_full"; break; }
                stores.Take(i, c.Amount); if (nutrient > 0) a.Gut.Add((food, nutrient));
                a.Residue += Config.UnitMass(food) * c.Amount * (1 - fraction); break;
            case "craft":
                if (a.Body.Claws.Any(j => j.Held.HasValue)) { reason = "grip_occupied"; break; }
                var product = stores.Mixture(c.Template, c.Portions!);
                if (product == null || !stores.Reserve(c.Portions!)) { reason = "missing_material"; break; }
                orders[a.Id] = product; a.Job = new(c, product.Work); Report(a, "working", "", c.Kind); return;
            case "assist": if (!claw.Held.HasValue) reason = "empty_grip"; break;
            case "drop": break;
            case "dismantle":
            case "door":
                var touched = m.Blocks.Values.Where(b => claw.Jaws.Any(j => m.Contacts.Contains(RigidMechanics.Pair(j.Value, b.Handle.Value))))
                    .OrderBy(b => b.Id).FirstOrDefault();
                if (touched == null || outputs.Contains(touched) || claimed.Contains(touched.Handle.Value)) { reason = "no_claw_contact"; break; }
                if (c.Kind == "door")
                {
                    if(touched.Owner!=a.Id) { reason="no_owned_door"; break; }
                    if (touched.Product.Template != "door") { reason = "no_door"; break; }
                    if (!TogglePhysicalDoor(touched)) reason = "occupied";
                    break;
                }
                if(Structure.Covered(touched)) { reason="covered"; break; }
                if (!stores.PlanRecovery(touched.Product, Config.Physics.Recovery, i, out var recovered))
                { reason = "store_full"; break; }
                if (a.Work(touched.Product.Work) < touched.Product.Work - 1e-8) { reason = "no_energy"; break; }
                foreach (var part in recovered) stores.Put(part.Slot, part.Kind, part.Amount);
                AccountLoss(touched.Product, 1 - Config.Physics.Recovery); Structure.Remove(touched); break;
            case "deposit":
            case "take":
                var depot = AccessibleDepot(a);
                if (depot == null) { reason = "no_depot_access"; break; }
                if (c.Kind == "deposit")
                {
                    if (stores.Kind(i) is not { } kind || !stores.Take(i, c.Amount)) { reason = "missing_stock"; break; }
                    depot.Stock[kind] = depot.Stock.GetValueOrDefault(kind) + c.Amount;
                }
                else
                {
                    string? kind = stores.Kind(i) ?? depot.Stock.Where(p => p.Value > 0 && stores.Room(i, p.Key) > 0).OrderBy(p => p.Key, StringComparer.Ordinal).FirstOrDefault().Key;
                    if (kind == null || !depot.Stock.TryGetValue(kind, out double stock)) { reason = "missing_stock"; break; }
                    double transfer = stores.Put(i, kind, Math.Min(stock, c.Amount));
                    if (transfer <= 0) { reason = "store_unavailable"; break; }
                    depot.Stock[kind] -= transfer;
                }
                break;
        }
        Report(a, reason == null ? "succeeded" : "failed", reason ?? "", c.Kind);
    }
    private void FinishOrder(Scorpion a, Job job)
    {
        var m = Mechanics!; var p = orders[a.Id]!; int h = job.Command.Hand!.Value;
        var claw = a.Body!.Claws[h]; var palm = m.Engine.Bodies[claw.Palm].Pose;
        if (outputs[a.Id] is { } pendingPiece)
        {
            if (claw.Held == pendingPiece.Handle)
            {
                outputs[a.Id] = null; a.Stores!.Commit(); CancelOrder(a); Report(a, "succeeded", "", "craft");
            }
            else if ((outputWait[a.Id] += Dt) > 1) { CancelOrder(a); Report(a, "failed", "output_grip_lost", "craft"); }
            return;
        }
        var size = new Vector3(p.Shape.X, p.Shape.Y, p.Shape.Z);
        var at = new SolidPose(claw.Center + Vector3.Transform(Vector3.UnitX * (size.X * .5f - .20f * (float)a.Profile.Size), palm.Orientation),
            palm.Orientation, size);
        if (a.Body.Claws.Any(j => j.Held.HasValue) || !m.Fits(at))
        { CancelOrder(a); Report(a, "failed", "output_blocked", "craft"); return; }
        var piece = Structure.NewWorkpiece(p, a.Id); Structure.Spawn(piece, at);
        outputs[a.Id] = piece; Report(a, "working", "close_jaws", "craft");
    }
    private bool TogglePhysicalDoor(Block b)
    {
        var m = Mechanics!;
        if (b.Open && !m.Fits(m.Pose(b.Handle), b.Handle.Value)) return false;
        m.DoorShape(b, !b.Open); Structure.ToggleDoor(b); return true;
    }
}
