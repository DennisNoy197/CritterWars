using System.Numerics;
using CritterWars.World;

internal static class StackChecks
{
    internal static void Run(Definitions cfg, int hand)
    {
        using var w = new Simulation(cfg); var a = w.Animals[0]; var body = a.Body!; int k = 4 + hand * 7;
        var product = cfg.Product("brick", "Lehm"); double v = product.Shape.Volume; a.Add("lehm", v);
        float[] input = new float[42]; float shoulder = -.36f;
        void Step(Command? action = null)
        {
            for (int j = 4; j < 21; j++) if (j != 10 && j != 17)
            {
                float target = j == k + 1 ? shoulder : j == k + 4 ? -.24f - shoulder * .35f : 0;
                var axis = body.Axes[j]; float effort = Math.Clamp((target - axis.Position) * 5 - axis.Velocity * .045f, -1, 1);
                input[2 * j] = Math.Max(0, effort); input[2 * j + 1] = Math.Max(0, -effort);
            }
            if (a.Job == null && a.Held == null && a.Status.Kind != "drop")
            {
                var j = body.Axes[k + 6]; float effort = Math.Clamp((-.065f - j.Position) * 6 - j.Velocity * .25f, -1, 1);
                input[(k + 6) * 2] = Math.Max(0, effort); input[(k + 6) * 2 + 1] = Math.Max(0, -effort);
            }
            if (a.Status.Reason == "close_jaws" || a.Held != null) { input[(k + 6) * 2] = 1; input[(k + 6) * 2 + 1] = 0; }
            var c = (action ?? new Command()) with { Muscles = input, Stand = hand };
            if (w.Submit(new(w.Episode, w.Tick, 0, c)) != "accepted") throw new Exception("Stapelbefehl");
            w.Step();
        }
        for (int i = 0; i < 100; i++) Step();
        Step(new("craft", Hand: hand, Portions: [v, 0, 0, 0]));
        for (int i = 0; i < 100 && a.Job != null; i++) Step();
        var upper = a.Held ?? throw new Exception($"Stapel: Ausgabe Klaue {hand}, {a.Status}, {body.Tool(hand)}, {body.Claws[hand].Rails[0].Position:F3}");
        float initial = upper.PhysicalPose!.Value.Center.Z;
        for (int i = 0; i < 200; i++)
        {
            shoulder = Math.Max(-1.25f, shoulder - .003f); Step();
            if (i >= 30 && upper.PhysicalPose!.Value.Center.Z > Math.Max(.99f, initial + .20f)) break;
        }
        var at = upper.PhysicalPose!.Value;
        if (a.Held != upper || at.Center.Z < initial + .12f || at.Center.Z < .97f) throw new Exception($"Heben Klaue {hand}: {initial:F3} -> {at.Center.Z:F3}, Rumpf {w.Mechanics!.Pose(body.Chest)} Füße {string.Join(",", w.Feet(a).Select(x => x.Z.ToString("F2")))}, geklemmt {a.Held == upper}, Werkzeug {body.Tool(hand)}, Achsen {string.Join(" ", body.Axes.Skip(k).Take(7).Select(j => $"{j.Position:F2}/{j.Force.Max():F2}"))}");
        // Place a loose support under the elevated tool. From here on only the gripper can move the upper brick.
        var lower = w.Structure.Add(product, new(new(at.Center.X - .6f, at.Center.Y - .3f, 0), 1.2f, .6f, .6f), 0);
        int supported = 0;
        for (int i = 0; i < 200; i++)
        {
            if (supported == 0) shoulder = Math.Min(-.15f, shoulder + .0015f);
            Step();
            supported = w.Mechanics!.Contacts.Contains(RigidMechanics.Pair(upper.Handle.Value, lower.Handle.Value)) ? supported + 1 : 0;
            if (supported >= 8) break;
        }
        if (supported < 8 || a.Held != upper) throw new Exception("Stapel vor Freigabe nicht getragen");
        Step(new("drop", Hand: hand)); input[(k + 6) * 2] = 0; input[(k + 6) * 2 + 1] = 1;
        for (int i = 0; i < 180; i++) { shoulder = Math.Max(-1.25f, shoulder - .0015f); Step(); }
        var top = upper.PhysicalPose!.Value; var bottom = lower.PhysicalPose!.Value;
        if (top.Center.Z < .85f || !w.Mechanics!.Contacts.Contains(RigidMechanics.Pair(upper.Handle.Value, lower.Handle.Value)) &&
            w.Mechanics.Engine.Bodies[upper.Handle].Awake && Vector3.Distance(top.Center, bottom.Center) > .75f)
            throw new Exception($"Freier Stapel Klaue {hand}: {top.Center} / {bottom.Center}");
        Console.WriteLine($"Klaue {hand}: Ziegel von {initial:F2} auf {at.Center.Z:F2} m gehoben, nach Loslassen {top.Center.Z:F2} m.");
    }
}
