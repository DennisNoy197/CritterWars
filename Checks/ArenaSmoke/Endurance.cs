using CritterWars.World;

internal static class Endurance
{
    internal static void Run(Definitions cfg)
    {
        using var w = new Simulation(cfg);
        int[] requested = [0, 0]; long[] changed = [0, 0];
        // Give each animal exactly one meal, then run the ordinary time-releasing digestive path.
        foreach(var a in w.Animals)
        {
            string food=a.Id==0?"beere":"kern"; a.Add(food,1); a.Energy=20;
            w.Submit(new(w.Episode,w.Tick,a.Id,new("eat",Store:0,Amount:1)));
        }
        w.Step();
        int ticks = 180 * cfg.Physics.Hz;
        for (int tick = 0; tick < ticks; tick++)
        {
            foreach (var a in w.Animals)
            {
                float[] muscles = new float[42];
                int second = tick / cfg.Physics.Hz % 8;
                if (second < 4)
                {
                    if (a.Stand == requested[a.Id] && w.Tick - changed[a.Id] >= cfg.Physics.Hz / 2)
                        requested[a.Id] = 1 - a.Stand;
                    if (a.Stand != requested[a.Id]) changed[a.Id] = w.Tick;
                    for (int group = 0; group < 2; group++) for (int lane = 0; lane < 2; lane++)
                        muscles[group * 4 + lane * 2 + (group == a.Stand ? 1 : 0)] = .5f;
                }
                for (int axis = 4; axis < 21; axis++) if (axis != 10 && axis != 17)
                {
                    float target = (axis == 5 || axis == 12) && second is 4 or 5 ? -.6f : 0;
                    var j = a.Body!.Axes[axis]; float drive = Math.Clamp((target - j.Position) * 3 - j.Velocity * .18f, -1, 1);
                    muscles[2 * axis] = Math.Max(0, drive); muscles[2 * axis + 1] = Math.Max(0, -drive);
                }
                w.Submit(new(w.Episode, w.Tick, a.Id, new(Muscles: muscles, Stand: requested[a.Id])));
            }
            w.Step();
        }
        foreach (var a in w.Animals)
        {
            Console.WriteLine($"180 s ohne Mahlzeit, {cfg.Players[a.Id]}: Verbrauch {a.Spent:F0} J, Rest {a.Energy:F0} J, Gesundheit {a.Health:F1}");
            if (a.Energy <= 0 || a.Health < 100) throw new Exception("Energievorrat reicht im Arbeitszyklus nicht für drei Minuten");
        }
    }
}
