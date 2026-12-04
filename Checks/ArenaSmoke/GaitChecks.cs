using System.Numerics;
using CritterWars.World;

internal static class GaitChecks
{
    internal static void Run(Definitions config)
    {
        using var w = new Simulation(config); var a = w.Animals[0]; var start = a.Position;
        var brick = config.Product("brick", "Basalt");
        for (int i = -2; i <= 2; i++)
            w.Structure.Add(brick, new(new(start.X + 2.5f, start.Y + i * 1.2f, 0), .6f, 1.2f, .6f), 0);
        float highest = 0; int transitions = 0, requested = 0; long last = 0;
        for (int tick = 0; tick < 1500 && a.Position.X < start.X + 4.4f; tick++)
        {
            if (requested == a.Stand && tick - last >= 30) { requested = 1 - a.Stand; last = tick; }
            var inputs = new float[42];
            for (int g = 0; g < 2; g++) for (int lane = 0; lane < 2; lane++) inputs[g * 4 + lane * 2 + (g == a.Stand ? 1 : 0)] = .8f;
            for (int j = 4; j < 21; j++) if (j != 10 && j != 17)
            {
                var joint = a.Body!.Axes[j];
                float target = j == 5 || j == 12 ? -.32f : 0;
                float drive = Math.Clamp((target - joint.Position) * 4 - joint.Velocity * .32f, -1, 1);
                inputs[j * 2] = Math.Max(0, drive); inputs[j * 2 + 1] = Math.Max(0, -drive);
            }
            int before = a.Stand;
            w.Submit(new(w.Episode, w.Tick, 0, new(Stand: requested, Muscles: inputs))); w.Step();
            if (before != a.Stand) { transitions++; last = tick; }
            highest = Math.Max(highest, (float)a.Height);
        }
        Console.WriteLine($"Gang: {a.Position - start}, Höhe {highest:F2}, {transitions} Stützwechsel, Restenergie {a.Energy:F1}");
        if (a.Position.X < start.X + 4.4f || highest < .28f || transitions < 2) throw new Exception("Einreihige Ziegelreihe körperlich übersteigen");
    }
}
