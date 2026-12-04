using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using CritterWars.Rendering3D;
using CritterWars.World;

namespace CritterWars.Checks;

internal static partial class Scenarios
{
    private static Definitions ShippedMap(string name) =>
        ConfigurationFile.Load(Path.Combine(AppContext.BaseDirectory, "Config", name + ".json"));

    // These archived scenarios replay version 1 commands against the old mechanics.
    private static Definitions MapDefinition(string name)
    {
        var config=ShippedMap(name);
        return config.Version==3 ? ShippedMap("standard-v2") with { Map=config.Map } : config;
    }

    internal static Definitions DesktopMap(bool classic = false) => MapDefinition(classic ? "classic" : "default");

    private static void LargeWorlds()
    {
        foreach (var (name, width) in new[] { ("default", 128), ("large", 256) })
        {
            var cfg = MapDefinition(name);
            foreach (int seed in new[] { 1, 17, 42 })
            {
                var world = new Simulation(cfg, seed);
                Assert(world.Arena.Columns == width && world.Arena.Rows == width, "Kartenausdehnung");
                int pairs = width * width / 1024;
                Assert(world.Sources.Count == 2 * pairs * (cfg.Materials.Count + cfg.Foods.Count), "Quellendichte");
                var replay = new Simulation(cfg, seed);
                Assert(world.Sources.Select(s => s.Position).SequenceEqual(replay.Sources.Select(s => s.Position)), "Seedfolge");
                for (int i = 0; i < world.Sources.Count; i += 2)
                {
                    var p = world.Sources[i].Position; var q = world.Sources[i + 1].Position;
                    Assert(Math.Abs(p.X + q.X - width) < .0001 && p.Y == q.Y, "Spiegelung");
                }
                foreach (var animal in world.Animals)
                {
                    var pos = animal.Position;
                    // Walk away from and back into the starting patch with the real energy/leg model.
                    Travel(world, animal.Id, pos.X + 2, pos.Y);
                    Travel(world, animal.Id, pos.X, pos.Y);
                    Do(world, animal.Id, new("collect", Resource: "beere")); Do(world, animal.Id, new("eat", Resource: "beere"));
                    Do(world, animal.Id, new("collect", Resource: "lehm", Amount: 2)); Do(world, animal.Id, new("craft"));
                    Assert(animal.Health == 100 && animal.Energy > 0, "Startversorgung");
                }
            }
        }
        var c = MapDefinition("default");
        var explicitCount = c with { Map = c.Map with { Width = 48, Height = 96, PairsPerKind = 3 } };
        Assert(new Simulation(explicitCount).Sources.Count == 6 * (c.Materials.Count + c.Foods.Count), "explizite Paare, rechteckige Karte");
        foreach (var map in new[] { c.Map with { Width = 0 }, c.Map with { Height = 257 }, c.Map with { AreaPerPair = 0 } })
        {
            try { _ = new Simulation(c with { Map = map }); throw new Exception("Ungültige Karte angenommen"); }
            catch (InvalidDataException) { }
        }
        string legacy = JsonSerializer.SerializeToElement(new Simulation(Config).Observe(0), Definitions.Json).GetRawText();
        var example = File.ReadLines(Path.Combine(AppContext.BaseDirectory, "examples", "handshake.ndjson"))
            .First(s => s.Contains("\"type\":\"observation\""));
        Assert(JsonNode.DeepEquals(JsonNode.Parse(legacy), JsonNode.Parse(example)), "dokumentierte Seed-1-Beobachtung");
    }
    private static void ClawConstruction()
    {
        var world = new Simulation(MapDefinition("default"));
        var a = world.Animals[0];
        var reader = new SceneReader();
        var brick = world.Config.Product("brick", "Lehm");
        a.Add("lehm", 2);
        Input(world, 0, new("craft"));
        var held = a.Held!;
        var display = reader.Capture(world, 0, null, false).Animals[0].Held;
        Assert(a.Job != null && display?.Id.Id == held.Id && display?.Center == a.CarryBox().Center,
            "Werkstück im ersten Fertigungstick sichtbar");
        Close(a.Load, 2 * world.Config.UnitMass("lehm"), "Werkstück zählt während der Fertigung einmal");
        while (a.Job != null) world.Step();
        double remaining = a.Inventory["lehm"];
        Input(world, 0, new("craft"));
        Assert(a.Status.Reason == "grip_occupied" && a.Held == held && a.Inventory["lehm"] == remaining,
            "belegte Klaue sperrt weitere Fertigung");
        var initial = a.CarryBox();
        foreach (var (cmd, orientation) in new[] {
            ("rotateX", new PartOrientation(1,3,-2)), ("rotateY", new PartOrientation(-3,2,1)),
            ("rotateZ", new PartOrientation(2,-1,3)) })
        {
            Do(world, 0, new(cmd)); Assert(held.Orientation == orientation, "rechtwinklige Drehung " + cmd);
            for (int i = 1; i < 4; i++) Do(world, 0, new(cmd));
            Assert(a.CarryBox() == initial && held.Orientation == PartOrientation.Identity, "volle Umdrehung " + cmd);
        }
        var obstruction = world.Structure.Add(brick, initial, 1);
        Input(world, 0, new("drop")); Assert(a.Status.Reason == "occupied" && a.Held == held, "kein Ausweichplatz beim Ablegen");
        Input(world, 0, new("build")); Assert(a.Status.Reason == "occupied" && a.Held == held, "kein Ausweichplatz beim Verbauen");
        world.Structure.Remove(obstruction);
        Do(world, 0, new("rotateZ"));
        var placed = a.CarryBox();
        Do(world, 0, new("drop"));
        Assert(held.Box == placed && held.Loose && a.Held == null, "lose Ablage in sichtbarer Pose");
        Do(world, 0, new("grip", Target: held.Id));
        Input(world, 0, new("build")); Input(world, 0, new("cancel"));
        Assert(a.Held == held && world.Structure.Blocks.Count == 0, "Einbauabbruch behält Werkstück");
        Do(world, 0, new("build"));
        Assert(world.Structure.Blocks[held.Id] == held && held.Box == placed && !held.Loose &&
            held.Orientation == new PartOrientation(2,-1,3), "gleicher Stein fest verbaut");
    }

    private static void CrossBrickRow()
    {
        foreach (int id in new[] { 0, 1 })
        foreach (bool lengthwise in new[] { false, true })
        foreach (float runUp in new[] { .7f, 1.3f, 2.4f })
        {
            var world = new Simulation(MapDefinition("default"));
            var a = world.Animals[id];
            a.Position = new(20 - runUp, 20.3f); a.Heading = 0;
            var brick = world.Config.Product("brick", "Lehm");
            for (int i = 0; i < 5; i++)
            {
                var box = lengthwise
                    ? new Box3(new(20 + i * 1.2f, 20, 0), 1.2f, .6f, .6f)
                    : new Box3(new(20, 18 + i * 1.2f, 0), .6f, 1.2f, .6f);
                world.Structure.Add(brick, box, 0);
            }
            double peak = 0;
            for (int tick = 0; tick < 420; tick++)
            {
                Input(world, id, new(Forward: .8));
                peak = Math.Max(peak, a.Height);
            }
            float end = lengthwise ? 26 : 20.6f;
            Assert(a.Position.X > end + a.Radius && Math.Abs(peak - .6) < .001 && a.Grounded && a.Height == 0 &&
                world.Structure.Blocks.Count == 5,
                $"Ziegelreihe längs={lengthwise}, Anlauf={runUp}, x={a.Position.X}, z={a.Height}, Maximum={peak}, Standweg={a.StanceTravel}");
        }
    }

    private static void FeetAndBricks()
    {
        var world = new Simulation(MapDefinition("default"));
        var a = world.Animals[0];
        var reader = new SceneReader();
        var initial = world.Feet(a).ToArray();
        Assert(initial.Length == 6 && initial.All(f => f.Contact && f.Z == 0), "sechs Sohlen am Boden");
        bool sawA = false, sawB = false;
        for (int i = 0; i < 80; i++)
        {
            int before = a.Stand;
            var previous = world.Feet(a).ToArray();
            Input(world, 0, new(Forward: .8, Turn: .25));
            var feet = world.Feet(a).ToArray();
            var view = reader.Capture(world, 0, null, true);
            Assert(view.Animals[0].Feet.SequenceEqual(feet), "identische Trainings- und Renderpositionen");
            if (a.Swing is <= 0 or >= 1) continue;
            var stance = feet.Where(f => f.Group == a.Stand).ToArray();
            Assert(stance.Length == 3 && stance.All(f => f.Contact && f.Z == 0) &&
                feet.Where(f => f.Group != a.Stand).All(f => !f.Contact && f.Z > 0), "Stand und Schwung");
            if (before == a.Stand)
                foreach (var f in stance) Assert(previous.Contains(f), "Standfuß bleibt beim Laufen und Drehen ortsfest");
            if (a.Stand == 0) sawA = true; else sawB = true;
        }
        Assert(sawA && sawB, "beide Dreibeingruppen im Wechsel");

        world = new Simulation(MapDefinition("default"));
        a = world.Animals[0];
        var brick = world.Config.Product("brick", "Lehm");
        Close(brick.Shape.Volume, .432, "Ziegelvolumen");
        a.Add("lehm", brick.Shape.Volume);
        Do(world, 0, new("craft"));
        Do(world, 0, new("drop"));
        var loose = world.Structure.Blocks.Values.Single();
        Vector3 size = new(1.2f, .6f, .6f);
        Assert(reader.Capture(world, 0, null, false).Blocks.Single().Size == size, "lose Ziegelmaße");
        Do(world, 0, new("grip", Target: loose.Id));
        Assert(reader.Capture(world, 0, null, false).Animals[0].Held?.Size == size, "Ziegelmaße im Greifer");
        Do(world, 0, new("drop"));
        Assert(world.Structure.Blocks[loose.Id].Box.H == size.Z, "Absetzen behält die Maße");

        var p = new WorldPoint(10, 10, 0);
        var lower = world.Structure.Add(brick, new(p, size.X, size.Y, size.Z), 0);
        var upper = world.Structure.Add(brick, new(p + new WorldPoint(0, 0, .6f), size.X, size.Y, size.Z), 0);
        Close(world.Structure.Bonds.Single(f => f.A == upper.Id && f.B == lower.Id).Area, .72, "reale Auflagefläche");
        Assert(world.Structure.Covered(lower) && world.Structure.At(new(10.2f, 10.8f, .2f)) == null, "Freiraum in derselben Rasterzelle");
        world.Structure.Remove(lower);
        for (int i = 0; i < 100; i++) world.Structure.Step(world.Dt);
        Close(upper.Box.At.Z, 0, "kleiner Ziegel fällt bis auf den Boden");
        a.Position = new(10.6f, 10.3f); a.Height = .6f; a.SupportId = upper.Id;
        Assert(world.Feet(a).All(f => f.Contact && f.Z == 0), "überstehende Sohlen erreichen den Boden neben dem Ziegel");
        a.Height = 1.2; a.SupportId = world.Structure.Add(brick,
            new(p + new WorldPoint(0, 0, .6f), size.X, size.Y, size.Z), 0).Id;
        Assert(world.Feet(a).All(f => !f.Contact), "tiefer Boden außerhalb der Beinreichweite");
    }

    private static void SpatialView()
    {
        var world = new Simulation(MapDefinition("default")); var other = new Simulation(MapDefinition("default"));
        var renderer = new ArenaRenderer(); var reader = new SceneReader(); var camera = renderer.Camera;
        SceneSnapshot Read() => reader.Capture(world, 0, null, false);
        var a = world.Animals[0]; camera.Resize(640, 400); camera.Center(new(a.Position, 0));
        for (int i = 0; i < 30; i++)
        {
            var cmd = new Command(Forward: .3, Turn: .14);
            Input(world, 0, cmd); Input(other, 0, cmd);
            var view = Read();
            if (i % 3 == 0) renderer.Overview(view); else camera.Center(view.Animals[0].Base);
            camera.Zoom(new(200, 150), 1); camera.Pan(new(212, 154), new(187, 121));
            renderer.Render(view, new(true, i % 2 == 0));
        }
        Assert(JsonSerializer.Serialize(world.Observe(0), Definitions.Json) == JsonSerializer.Serialize(other.Observe(0), Definitions.Json),
            "Kamera beeinflusst Zustand");
        var p = new Cell(50, 50, 0);
        var brick = world.Config.Product("brick", "Lehm");
        var block = world.Structure.Add(brick, new(p, brick.Shape.X, brick.Shape.Y, brick.Shape.Z), 0);
        var roof = world.Structure.Add(world.Config.Product("roof", "Basalt"), new(new(p.X, p.Y, block.Box.Top), 3, 1, 1), 0);
        var snapshot = Read(); camera.Center(block.Box.Center);
        Vector2 Pixel(Vector3 point) { var q = camera.Project(point); return new(q.X, q.Y); }
        var pixel = Pixel(new(50.80f, 50.30f, block.Box.Top));
        var hits = renderer.Pick(snapshot, pixel, false);
        Assert(hits[0].Object == new ObjectId(ObjectKind.Block, roof.Id) && hits.Any(h => h.Object == new ObjectId(ObjectKind.Block, block.Id)), "Tiefenfolge");
        var behind = renderer.Pick(snapshot, pixel, true)[0];
        Assert(behind.Object.Id == block.Id && behind.Normal.Z > .99f && Math.Abs(behind.Point.Z - block.Box.Top) < .001f, "Dachschnitt und Trefferfläche");
        int Color(bool hide) => renderer.Render(snapshot, new(false, hide)).Pixels[(int)pixel.Y * camera.Width + (int)pixel.X];
        Assert(Color(true) != Color(false), "Verdeckung im Farbpuffer");
        var fixedPoint = camera.Ground(pixel, snapshot.Extent)!.Value;
        camera.Zoom(pixel, 2); Assert(Vector3.Distance(camera.Ground(pixel, snapshot.Extent)!.Value, fixedPoint) < .001f, "Mausradanker");
        camera.Pan(pixel, pixel + new Vector2(29, 31)); camera.Resize(401, 299);
        Assert(Vector3.Distance(camera.Ground(Pixel(fixedPoint), snapshot.Extent)!.Value, fixedPoint) < .001f, "Ebene nach Pan und Resize");
        renderer.Overview(snapshot);
        foreach (var corner in new[] { Vector3.Zero, new Vector3(128, 0, 0), new Vector3(0, 128, 0), new Vector3(128, 128, 0) })
            Assert(camera.Ground(Pixel(corner), snapshot.Extent) != null, "Bodenrand");
        Assert(camera.Ground(Pixel(new(-1, -1, 0)), snapshot.Extent) == null, "außerhalb der Arena");
        world.Structure.Remove(roof);
        Assert(snapshot.Blocks.Length == 2 && Read().Blocks.Length == 1, "Snapshot-Lebensdauer");
        world = new Simulation(world.Config, 2, 2);
        Assert(Read().Episode == 2 && Read().Blocks.IsEmpty, "Episodenwechsel");
        camera.Resize(0, 0);
        Assert(renderer.Pick(Read(), default, false).Count == 0 && renderer.Render(Read(), new()).Pixels.Length == 0, "leerer Viewport");
    }
}
