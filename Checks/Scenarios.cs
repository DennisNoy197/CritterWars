using System;
using System.IO;
using System.Text.Json;
using CritterWars.Models;

namespace CritterWars.Checks;

internal static partial class Scenarios
{
    private static Simulation ReadReplay(string path)
    {
        Simulation? world = null;
        foreach (string line in File.ReadLines(path))
        {
            using var doc = JsonDocument.Parse(line); var r = doc.RootElement;
            switch (r.GetProperty("type").GetString())
            {
                case "reset": world = new(Definitions.Parse(r.GetProperty("config").GetRawText()), r.GetProperty("seed").GetInt32(), r.GetProperty("episode").GetInt32()); break;
                case "action":
                    if (world?.Submit(r.GetProperty("packet").Deserialize<Packet>(Definitions.Json)!) != "accepted") throw new InvalidDataException("Ungültige Replay-Aktion");
                    break;
                case "step":
                    world!.Step(); if (world.Tick != r.GetProperty("tick").GetInt64() || world.Episode != r.GetProperty("episode").GetInt32()) throw new InvalidDataException("Tickfolge ungültig"); break;
                default: throw new InvalidDataException("Unbekannter Replay-Eintrag");
            }
        }
        return world ?? throw new InvalidDataException("Leere Aufzeichnung");
    }
    public static int Replay(string path)
    {
        Console.WriteLine(JsonSerializer.Serialize(ReadReplay(path).Observe(0), Definitions.Json)); return 0;
    }
}
