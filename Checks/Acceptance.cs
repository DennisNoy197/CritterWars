using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using CritterWars.Bridge;
using CritterWars.Models;

namespace CritterWars.Checks;

internal static partial class Scenarios
{
    private static Definitions Config => Definitions.Load();
    private static void Assert(bool value, string label)
    { if (!value) throw new InvalidOperationException("Prüfung fehlgeschlagen: " + label); }
    private static void Close(double a, double b, string label, double eps = 1e-6) => Assert(Math.Abs(a - b) < eps, $"{label} ({a} / {b})");
    private static Action<int, Command>? uiAction;
    private static Action? uiStep;
    private static void Input(Simulation w, int id, Command c)
    {
        if (uiAction != null) { uiAction(id, c); return; }
        Assert(w.Submit(new(w.Episode, w.Tick, id, c)) == "accepted", "Aktion " + c); w.Step();
    }
    private static void Do(Simulation w, int id, Command c)
    {
        Input(w, id, c); var a = w.Animals[id];
        int i = 0; while (a.Job != null && i++ < 3000) { if (uiStep != null) uiStep(); else w.Step(); }
        Assert(a.Status.State == "succeeded", $"{id} {c.Kind} {c.Slot} {a.Status} @ {a.Position}");
    }
    private static void Travel(Simulation w, int id, float x, float y)
    {
        var a = w.Animals[id]; var goal = new Vector2(x, y);
        for (int i = 0; i < 4000; i++)
        {
            var diff = goal - a.Position;
            if (diff.Length() < .12 && Math.Abs(a.Speed) < .12) return;
            double error = Math.IEEERemainder(Math.Atan2(diff.Y, diff.X) - a.Heading, 2 * Math.PI);
            double brakeDistance = a.Speed * a.Speed * (a.Mass + a.Load) / (2 * a.Force);
            double forward = Math.Abs(error) < .22 && diff.Length() > brakeDistance + .06 ? 1 : 0;
            Input(w, id, new(Forward: forward, Turn: Steer(a, error)));
        }
        throw new Exception($"Wegziel {goal} von {a.Position} nicht erreicht");
    }
    private static int Steer(Scorpion a, double error)
    {
        double stopping = a.TurnSpeed * a.TurnSpeed * (a.Mass + a.Load) * a.Profile.Size / (2 * a.Force);
        return Math.Abs(error) > stopping + .008 ? Math.Sign(error) : 0;
    }
    private static void Face(Simulation w, int id, double heading)
    {
        var a = w.Animals[id];
        for (int i = 0; i < 400; i++)
        {
            var diff = Math.IEEERemainder(heading - a.Heading, Math.PI * 2);
            if (Math.Abs(diff) < .012 && Math.Abs(a.TurnSpeed) < .065) break;
            Input(w, id, new(Turn: Steer(a, diff)));
        }
    }
    private static Block Build(Simulation w, string slot, string template = "brick", string recipe = "Lehm")
    {
        Do(w, 0, new("craft", Template: template, Recipe: recipe));
        var c = new Command("build", Template: template, Recipe: recipe, Slot: slot, Anchor: w.AnchorFor(w.Animals[0], template).Id);
        Do(w, 0, c); return w.Structure.Blocks.Values.Last();
    }
    private static void Economy()
    {
        var cfg = Config; var m = cfg.Product("brick", "Verbund"); Close(m.Mass, 2.7, "Mischmasse");
        Close(m.Strength, 64.5, "Mischfestigkeit"); Close(m.Hardness, 8.5, "Härte"); Close(m.Work, 11, "Arbeit");
        Assert(ReferenceEquals(m, cfg.Product("brick", "Verbund")), "Profilcache");
        var w = new Simulation(cfg); var a = w.Animals[0];
        Input(w, 0, new("craft")); Assert(a.Status.Reason == "missing_material", "unvollständige Füllung");
        Do(w, 0, new("collect", Resource: "lehm", Amount: 2)); Do(w, 0, new("collect", Resource: "basalt", Amount: 1));
        double before = a.Energy; Input(w, 0, new("craft", Recipe: "Verbund"));
        Assert(a.Job != null && a.Job.Reserved.Count == 2, "reservierte Zutaten");
        Input(w, 0, new("craft", Recipe: "Verbund")); Input(w, 0, new("cancel"));
        Close(a.Inventory["lehm"], 2, "Abbruchrefund"); Assert(a.Energy < before && a.Pieces.Count == 0, "Arbeitskosten");
        var b = Build(w, "base", recipe: "Verbund"); Assert(b.Product == m, "verbautes Profil");
        Do(w, 0, new("dismantle", Target: b.Id));
        Close(a.Inventory["lehm"] + w.Lost["lehm"], 2, "Lehmbilanz");
        Close(a.Inventory["basalt"] + w.Lost["basalt"], 1, "Basaltbilanz");
        Assert(a.Energy < before && w.Lost.Values.All(v => v > 0), "Verlust");
        var a2 = w.Animals[1]; Assert(a2.Force > a.Force && a2.Mass > a.Mass && a2.Reach > a.Reach && a2.Omega < a.Omega, "Körperprofil");
        var empty = new Simulation(cfg); var loaded = new Simulation(cfg); loaded.Animals[0].Add("basalt", 4);
        for (int i = 0; i < 5; i++) { Input(empty, 0, new(Forward: 1)); Input(loaded, 0, new(Forward: 1)); }
        Assert(loaded.Animals[0].Speed < empty.Animals[0].Speed, "Last begrenzt Beschleunigung");
        var gripWorld = new Simulation(cfg); var gripper = gripWorld.Animals[0]; gripper.Pieces.Add(cfg.Product("brick", "Lehm"));
        Do(gripWorld, 0, new("drop")); Do(gripWorld, 0, new("grip")); double heldEnergy = gripper.Energy;
        gripWorld.Step(); Assert(heldEnergy - gripper.Energy > cfg.Physics.BasePower * gripWorld.Dt, "Halten kostet Energie");
        gripper.Energy = 0; gripWorld.Step(); Assert(gripper.Held == null && gripWorld.Structure.Blocks.Count == 1, "erschöpfter Griff löst sich");
        a.Energy = 0; var pos = a.Position;
        for (int i = 0; i < 40; i++) Input(w, 0, new(Forward: 1)); Assert(a.Position == pos, "Energiegrenze");
        for (int i = 0; i < 40; i++) new Simulation(cfg, i);
        Assert(new Simulation(cfg, 42).Sources.Select(s => s.Position).SequenceEqual(new Simulation(cfg, 42).Sources.Select(s => s.Position)), "Seed");
        var invalid = cfg with { Recipes = new() { ["fehlend"] = new() { ["unbekannt"] = 1 } } };
        try { invalid.Validate(); throw new Exception("Ungültiges Rezept akzeptiert"); } catch (InvalidDataException) { }
    }
    private static void Terrain()
    {
        for (int height = 1; height <= 4; height++)
        {
            var w = new Simulation(Config); var a = w.Animals[0];
            var p = w.Config.Product("brick", "Basalt");
            for (int z = 0; z < height; z++) w.Structure.Add(p, new(new(6, 11, z), 2, 1, 1), 1);
            double max = 0; int entered = 0;
            for (int i = 0; i < 260; i++) { Input(w, 0, new(Forward: .75)); max = Math.Max(max, a.Height); if (entered == 0 && a.Height >= height) entered = i; }
            Assert(height == 4 ? max == 0 : max >= height, "Referenzhöhe " + height);
            if (height == 3) Assert(entered > 100, "Kletterdauer");
        }
        var stairs = new Simulation(Config); var stone = stairs.Config.Product("brick", "Basalt");
        for (int x = 6; x < 10; x += 2) for (int z = 0; z < (x == 6 ? 2 : 4); z++) stairs.Structure.Add(stone, new(new(x, 11, z), 2, 1, 1), 0);
        double peak = 0; for (int i = 0; i < 500; i++) { Input(stairs, 0, new(Forward: .65)); peak = Math.Max(peak, stairs.Animals[0].Height); }
        Assert(peak == 4, $"Zwischenstufe, Höhe {peak} Position {stairs.Animals[0].Position} Energie {stairs.Animals[0].Energy}");
        foreach (int group in new[] { 0, 1 })
            foreach (int sign in new[] { -1, 1 })
            {
                var w = new Simulation(Config); var a = w.Animals[0]; double start = a.Position.X;
                var axes = new double[13]; axes[group * 2] = sign; axes[group * 2 + 1] = sign * .2;
                for (int i = 0; i < 40; i++) Input(w, 0, new(Axes: axes, Stand: group));
                Assert((a.Position.X - start) * sign > .1 && a.Heading * sign > 0 && a.Stand == group, "direkte Dreiergruppe");
            }
    }
    private static void NutritionAndVisibility()
    {
        double Digestion(string kind)
        {
            var w = new Simulation(Config); var a = w.Animals[0];
            Do(w, 0, new("collect", Resource: kind)); Do(w, 0, new("eat", Resource: kind));
            double e = a.Energy, g = a.PendingEnergy, spent = a.Spent;
            for (int i = 0; i < 60; i++) w.Step();
            Close(a.Energy + a.PendingEnergy + a.Spent, e + g + spent, "Energiebilanz"); return g - a.PendingEnergy;
        }
        Assert(Digestion("beere") > Digestion("kern") * 3, "Verdauungsrate");
        var w = new Simulation(Config); var d = w.Depots[0]; var a = w.Animals[0];
        d.Stock["kern"] = 5;
        JsonElement Depot() => JsonSerializer.SerializeToElement(w.Observe(0), Definitions.Json).GetProperty("depots")[0];
        Assert(Depot().GetProperty("visible").GetBoolean(), "Lager zuerst sichtbar"); long seenTick = w.Tick;
        var roof = w.Config.Product("roof", "Basalt");
        for (int row = 0; row < 2; row++) w.Structure.Add(roof, new(d.Area.At + new Cell(0, row, 2), 3, 1, 1), 0);
        // Keep the roof supported while the observer moves away.
        foreach (int x in new[] { 0, 2 }) foreach (int y in new[] { 0, 1 }) w.Structure.Add(w.Config.Product("door", "Basalt"), new(d.Area.At + new Cell(x, y, 0), 1, 1, 2), 0);
        d.Stock["kern"] = 7; w.Step(); Assert(w.Coverage(d) == 1, "Flächenunion");
        var hidden = Depot(); Assert(!hidden.GetProperty("visible").GetBoolean() &&
            hidden.GetProperty("lastSeen").GetProperty("tick").GetInt64() == seenTick &&
            hidden.GetProperty("lastSeen").GetProperty("inventory").GetProperty("kern").GetDouble() == 5, "alte Sichtung, keine aktuelle Menge");
        w.Structure.Remove(w.Structure.Blocks[2]); Close(w.Coverage(d), .5, "Teilabdeckung");
        Assert(Depot().GetProperty("visible").GetBoolean(), "Teilabdeckung nah");
        a.Position += new Vector2(10, 0); Assert(!Depot().GetProperty("visible").GetBoolean(), "Teilabdeckung fern");
    }
    private static void Strength()
    {
        var cfg = Config; var p = cfg.Product("brick", "Lehm"); var strong = cfg.Product("brick", "Basalt");
        var s = new Structure(cfg); var floor = s.Add(p, new(new(3, 3, 0), 2, 1, 1), 0);
        var cap = s.Add(strong, new(new(4, 3, 1), 2, 1, 1), 0); s.Step(1d / 60);
        Assert(s.Bonds.Count() == 1 && s.Blocks.Count == 2, "kleiner Überhang");
        s.SetLoad(cap.Id, 250); s.Step(1d / 60); Assert(!s.Blocks.ContainsKey(floor.Id), "Druckbruch bei Gegenkräften");
        for (int i = 0; i < 100; i++) s.Step(1d / 60); Assert(cap.Box.At.Z == 0 && cap.Loose, "Einsturz");
        (double Damage, int X) Push(bool loaded, double area)
        {
            var t = new Structure(cfg); var b = t.Add(strong, new(new(5, 5, 0), 2, 1, 1), 0);
            t.SetLoad(b.Id, loaded ? 60 : 0);
            for (int i = 0; i < 160 && t.Blocks.ContainsKey(b.Id); i++) { t.Hit(b, Vector2.UnitX, 12, area, .005); t.Step(1d / 60); }
            return (b.Damage, b.Box.At.X);
        }
        Assert(Push(false, 1).X > Push(true, 1).X, "Auflast begrenzt Gleiten");
        Assert(Push(true, .05).Damage > Push(true, .5).Damage, "Kontaktfläche");
        // A cap spanning a removed column keeps a partial bearing on the surviving foot.
        int Fall(bool stagger)
        {
            var t = new Structure(cfg); var left = t.Add(strong, new(new(3, 3, 0), 2, 1, 1), 0);
            t.Add(strong, new(new(5, 3, 0), 2, 1, 1), 0);
            var bridge = t.Add(strong, new(new(stagger ? 4 : 3, 3, 1), 2, 1, 1), 0);
            t.Remove(left); for (int i = 0; i < 120; i++) t.Step(1d / 60); return bridge.Box.At.Z;
        }
        Assert(Fall(true) > Fall(false), "überbrückte Stoßfuge");
    }
    private static void EndToEnd() => EndToEnd(new Simulation(Config));
    internal static void DesktopScenario(Simulation w, Action<int, Command> input, Action step)
    {
        uiAction = input; uiStep = step;
        try { EndToEnd(w); } finally { uiAction = null; uiStep = null; }
    }
    private static void EndToEnd(Simulation w)
    {
        var a = w.Animals[0];
        Do(w, 0, new("collect", Resource: "beere")); Do(w, 0, new("eat", Resource: "beere"));
        Do(w, 0, new("collect", Resource: "lehm", Amount: 14));
        var first = Build(w, "base"); var middle = Build(w, "north");
        Travel(w, 0, 4.35f, 10.48f);
        var third = Build(w, "north");
        Do(w, 0, new("dismantle", Target: middle.Id));
        var door = Build(w, w.AnchorFor(a).Id == "b" + first.Id ? "north" : "south", "door");
        Do(w, 0, new("door", Target: door.Id)); Assert(door.Open, "Tür geöffnet");
        Do(w, 0, new("door", Target: door.Id)); Assert(!door.Open, "Tür geschlossen");
        var roof = Build(w, "top", "roof");
        var underneath = roof.Box.Cells().Select(cell => w.Structure.At(cell + new Cell(0, 0, -1))).First(b => b != null && b.Id != roof.Id)!;
        Input(w, 0, new("dismantle", Target: underneath.Id)); Assert(a.Status.Reason == "covered", "Rückbauregel");
        if (uiAction == null) { Input(w, 0, new("build", Slot: "top", Anchor: "b999")); Assert(a.Status.Reason == "stale_anchor", "Ankerreferenz"); }
        Do(w, 0, new("craft")); Do(w, 0, new("drop")); Do(w, 0, new("grip")); Assert(a.Held != null, "Greifer trägt");
        Do(w, 0, new("drop"));
        Travel(w, 0, 3.8f, 13.4f); Do(w, 0, new("deposit", Resource: "lehm", Amount: 1));
        Travel(w, 0, 2.1f, 16.3f);
        Do(w, 1, new("collect", Resource: "beere", Amount: 2)); Do(w, 1, new("eat", Resource: "beere")); Travel(w, 1, 29.3f, 15.4f); Travel(w, 1, 4.4f, 15.4f);
        Travel(w, 1, 4.4f, 14.4f); Do(w, 1, new("eat", Resource: "beere")); Do(w, 1, new("take", Resource: "lehm")); Close(w.Animals[1].Inventory["lehm"], 1, "Diebstahl");
        Travel(w, 1, 4.2f, 11.8f); Face(w, 1, 0);
        // Aim the sting at the nearest reachable point of the wall.
        var victim = w.Structure.Blocks.Values.Where(b => b.Owner == 0 && !b.Loose)
            .OrderBy(b => b.Box.Distance(w.Animals[1].ToolPoint(2).X, w.Animals[1].ToolPoint(2).Y, .8)).First();
        Do(w, 1, new("sting", Target: victim.Id)); Assert(victim.Damage > 0 || !w.Structure.Blocks.ContainsKey(victim.Id), "fremder Bau getroffen");
        var salvage = w.Structure.Blocks.Values.First(b => !w.Structure.Covered(b) && b.Box.Distance(w.Animals[1].Position.X, w.Animals[1].Position.Y, 1) < w.Animals[1].Reach);
        double stock = w.Animals[1].Inventory["lehm"]; Do(w, 1, new("dismantle", Target: salvage.Id));
        Assert(w.Animals[1].Inventory["lehm"] - stock < salvage.Product.Shape.Volume, "fremder Rückbau");
        Console.WriteLine($"E2E: {w.Tick} Ticks, Wand #{first.Id}/#{third.Id}, Tür #{door.Id}, Dach #{roof.Id}, Diebstahl und Angriff.");
    }
    private static void TimingAndReplay()
    {
        var w = new Simulation(Config); var s = new Session(w, true);
        var one = new object(); var two = new object();
        for (int i = 0; i < 2; i++) s.Assign(i, Controller.External);
        Assert(s.Claim(0, one) == "ok" && s.Claim(0, two) == "already_claimed" && s.Claim(1, two) == "ok", "exklusive Anmeldung");
        var p = new Packet(1, 0, 0, new(Forward: 1)); Assert(s.Input(p, one) == "accepted" && s.Input(p, one) == "duplicate" && !s.Advance(), "Barriere");
        Assert(s.Input(p with { Animal = 1 }, two) == "accepted" && s.Advance(), "beide Aktionen");
        Assert(s.Input(p, one) == "wrong_tick", "veralteter Tick"); s.Reset(Config, 42);
        Assert(s.Input(p, one) == "wrong_episode", "Reset"); s.Release(0, one);
        Assert(s.Input(new(2, 0, 0, new()), one) == "not_controller" && !s.Advance(), "Abbruch");
        var a = w.Animals[0]; double before = a.Speed;
        w.Step(); Assert(a.Speed <= before, "neutrale Vorgabe");
        var left = new Simulation(Config, 43); var right = new Simulation(Config, 43);
        for (int i = 0; i < 100; i++) { var c = new Command(Forward: .8, Turn: i * .005); Input(left, 0, c); Input(right, 0, c); }
        Assert(JsonSerializer.Serialize(left.Observe(0), Definitions.Json) == JsonSerializer.Serialize(right.Observe(0), Definitions.Json), "Wiederholung");
    }
    public static int Run()
    {
        int failures = 0; foreach (var test in new Action[] { Economy, Terrain, NutritionAndVisibility, SmellRecognition, Strength, DoorsAndTipping, TimingAndReplay, Network, EndToEnd })
        { try { test(); Console.WriteLine("OK " + test.Method.Name); } catch (Exception e) { failures++; Console.Error.WriteLine(e); } }
        return failures == 0 ? 0 : 1;
    }
    public static int Benchmark()
    {
        var w = new Simulation(Config); var p = w.Config.Product("brick", "Basalt");
        for (int z = 0; z < 2; z++) for (int y = 0; y < 19; y++) for (int x = 0; x < 26; x += 2)
            w.Structure.Add(p, new(new(x, y, z), 2, 1, 1), 0);
        w.Animals[0].Position = new(28.6f, 3.5f);
        void Measure(string name, int ticks, Action<int>? action = null)
        {
            var times = new double[ticks]; long rebuilds = w.Structure.Rebuilds;
            int active = 0, contacts = 0, evaluated = 0, iterations = 0;
            for (int i = 0; i < ticks; i++)
            {
                var start = Stopwatch.GetTimestamp(); action?.Invoke(i); w.Step(); times[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
                active = Math.Max(active, w.Structure.Active); contacts = Math.Max(contacts, w.Structure.Contacts);
                evaluated = Math.Max(evaluated, w.Structure.EvaluatedContacts); iterations = Math.Max(iterations, w.Structure.TickIterations);
            }
            Array.Sort(times); Console.WriteLine($"{name}: n={ticks} Mittel {times.Average():F4} ms, p95 {times[(int)(ticks * .95)]:F4}, max {times[^1]:F4}; Kontakte {contacts}, geprüft {evaluated}, Fallkörper {active}, Iterationen {iterations}, Neuberechnungen {w.Structure.Rebuilds - rebuilds}");
        }
        for (int i = 0; i < 180; i++) w.Step();
        Measure("Ruhe", 600);
        var a = w.Animals[0]; a.Position = new(28.6f, 3.5f); a.Height = 0; a.Heading = Math.PI;
        a.Pieces.AddRange(Enumerable.Repeat(p, 6));
        Measure("Bau", 300, i =>
        {
            if (i % 50 != 0) return; var anchor = w.AnchorFor(a);
            var c = new Command("build", Template: "brick", Recipe: "Basalt", Slot: anchor.Id.StartsWith('g') ? "base" : "top", Anchor: anchor.Id);
            var preview = w.Preview(a, c);
            if (!preview.Valid) c = c with { Slot = "east" };
            w.Submit(new(w.Episode, w.Tick, 0, c));
        });
        Assert(a.Pieces.Count < 6, "Benchmark hat tatsächlich gebaut");
        Console.WriteLine($"Fertig platzierte Bauteile: {6 - a.Pieces.Count}");
        var pier = w.Structure.Add(p, new(new(29, 18, 0), 2, 1, 1), 0);
        for (int z = 1; z <= 5; z++) w.Structure.Add(p, new(new(29, 18, z), 2, 1, 1), 0);
        w.Step();
        Measure("Einsturz", 180, i => { if (i == 0) w.Structure.Hit(pier, Vector2.UnitX, 5000, .1, 1); });
        Console.WriteLine($"{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, {Environment.OSVersion}, {Environment.ProcessorCount} logische CPUs, dt={w.Dt:F6}s, {w.Structure.Blocks.Count} Bauteile");
        return 0;
    }
}
