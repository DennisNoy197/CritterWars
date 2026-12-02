using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using CritterWars.Bridge;
using CritterWars.Models;

namespace CritterWars.Checks;

internal static partial class Scenarios
{
    private sealed class Wire : IDisposable
    {
        private readonly TcpClient client = new() { ReceiveTimeout = 3000, NoDelay = true };
        private readonly StreamWriter writer;
        private readonly StreamReader reader;
        public Wire(int port)
        {
            client.Connect("127.0.0.1", port); writer = new(client.GetStream(), new UTF8Encoding(false)) { AutoFlush = true };
            reader = new(client.GetStream());
        }
        public JsonElement Send(string json)
        {
            writer.WriteLine(json); using var doc = JsonDocument.Parse(reader.ReadLine() ?? throw new EndOfStreamException());
            return doc.RootElement.Clone();
        }
        public JsonElement Hello() => Send("""{"type":"hello","version":1,"animal":0}""");
        public void Dispose() => client.Dispose();
    }
    private static void Network()
    {
        var w = new Simulation(Config); var trace = new StringWriter();
        var session = new Session(w, true, trace); session.Assign(0, Controller.External);
        using var server = new Server(session, 0, TimeSpan.FromMilliseconds(500));
        using (var controller = new Wire(server.Port))
        {
            Assert(controller.Hello().GetProperty("type").GetString() == "welcome", "TCP hello");
            Assert(controller.Send("{").GetProperty("reason").GetString() == "invalid_message", "JSON-Fehler");
            var d = w.Depots[0]; var roof = w.Config.Product("roof", "Basalt");
            for (int y = 0; y < 2; y++) w.Structure.Add(roof, new(d.Area.At + new Cell(0, y, 2), 3, 1, 1), 0);
            d.Stock["kern"] = 8123.375;
            var observation = controller.Send("""{"type":"observe"}""");
            var scent = observation.GetProperty("smell")[0];
            Assert(scent.GetProperty("pattern").GetProperty("a").TryGetByte(out _) &&
                scent.GetProperty("knownResource").ValueKind == JsonValueKind.Null, "anonymer Riechsensor am Socket");
            var hidden = observation.GetRawText();
            Assert(!hidden.Contains("8123.375", StringComparison.Ordinal), "verdeckter Echtwert auf dem Draht");
            session.Reset(Config, 25);
            Assert(controller.Send("""{"type":"action","episode":1,"tick":0,"action":{}}""").GetProperty("reason").GetString() == "wrong_episode", "Reset am Socket");
            Assert(controller.Send("""{"type":"action","episode":2,"tick":0,"action":{"forward":2}}""").GetProperty("reason").GetString() == "invalid_action", "ungültige Stellgröße");
            var msg = """{"type":"action","episode":2,"tick":0,"action":{"forward":1}}""";
            Assert(controller.Send(msg).GetProperty("tick").GetInt64() == 1, "synchroner Folgetick");
            Assert(controller.Send(msg).GetProperty("reason").GetString() == "wrong_tick", "TCP-Duplikat");
        }
        bool Claimed()
        {
            using var next = new Wire(server.Port);
            return next.Hello().GetProperty("type").GetString() == "welcome";
        }
        Assert(SpinWait.SpinUntil(Claimed, 2500), "Anmeldung nach Abbruch");
        using var idle = new Wire(server.Port);
        Assert(SpinWait.SpinUntil(() => idle.Hello().GetProperty("type").GetString() == "welcome", 2500), "Timeout-Sitzung");
        Assert(SpinWait.SpinUntil(Claimed, 3500), "Zeitlimit gibt Tier frei");
        Assert(session.World.Tick == 1, "fehlender Controller hält synchronen Schritt an");
        var realtime = new Simulation(Config);
        for (int i = 0; i < 30; i++) Input(realtime, 0, new(Forward: 1));
        double speed = realtime.Animals[0].Speed; realtime.Step();
        Assert(realtime.Animals[0].Speed > 0 && realtime.Animals[0].Speed < speed, "Auslaufen ohne Anschlussbefehl");
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, trace.ToString());
            var replay = ReadReplay(path);
            Assert(JsonSerializer.Serialize(replay.Observe(0), Definitions.Json) == JsonSerializer.Serialize(session.World.Observe(0), Definitions.Json),
                "aufgezeichnete TCP-Aktion und Reset wiederholt");
        }
        finally { File.Delete(path); }
    }
    private static void DoorsAndTipping()
    {
        foreach (bool open in new[] { false, true })
        {
            var w = new Simulation(Config); var a = w.Animals[0];
            var door = w.Structure.Add(w.Config.Product("door", "Basalt"), new(new(6, 11, 0), 1, 1, 2), 1);
            w.Structure.Add(w.Config.Product("roof", "Basalt"), new(new(5, 11, 2), 3, 1, 1), 1); door.Open = open;
            Input(w, 0, new("door", Target: door.Id)); Assert(a.Status.Reason == "no_owned_door", "fremdes Schloss");
            for (int i = 0; i < 150; i++) Input(w, 0, new(Forward: .75));
            Assert(open ? a.Position.X > 8 && a.Height == 0 : a.Position.X < 6, "Durchgang mit Dach, offen=" + open);
        }
        var config = Config; var p = config.Product("door", "Basalt");
        int HeightAfter(Box3 box)
        {
            var s = new Structure(config); var b = s.Add(p, box, 0);
            s.Hit(b, System.Numerics.Vector2.UnitX, 8, 1, .02); s.Step(1d / 60); return b.Box.H;
        }
        Assert(HeightAfter(new(new(3, 3, 0), 1, 1, 2)) == 1, "schmaler Fuß kippt");
        Assert(HeightAfter(new(new(3, 3, 0), 2, 1, 1)) == 1, "breiter Fuß bleibt flach");
    }
}
