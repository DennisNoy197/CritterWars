using System.Numerics;
using System.Text.Json;
using CritterWars.World;

internal static class BodyChecks
{
    internal static void Run(Definitions config)
    {
        using var w = new Simulation(config); var a = w.Animals[0]; var body = a.Body!; var stores = a.Stores!;
        void Test(bool ok, string name) { if (!ok) throw new InvalidOperationException(name); }
        void Step(Command command)
        {
            Test(w.Submit(new(w.Episode, w.Tick, 0, command)) == "accepted", "Befehl ungültig"); w.Step();
        }
        var hold = new float[42];
        // Co-contraction keeps the unloaded arm close to its initial pose.
        for (int i = 4; i < 21; i++) if (i != 10 && i != 17) hold[2 * i] = hold[2 * i + 1] = .20f;
        for (int i = 0; i < 45; i++) Step(new(Muscles: hold));
        Test(stores.Signals().All(n => n == 0), "Vier leere Lager");
        var claw = body.Claws[0]; var location = claw.Center;
        var source = new Source(100001, "lehm", new(location.X, location.Y)) { Quantity = 1.5 };
        w.Sources.Clear(); w.Sources.Add(source);
        Step(new("collect", Muscles: hold, Hand: 0, Store: 0, Amount: 2));
        Test(stores.Amount(0) == 1.5 && source.Quantity == 0, $"Teilaufnahme am Greifer {claw.Center}, {a.Status}");
        Test(stores.Put(1, "lehm", 1) == 0 && stores.Put(0, "basalt", 1) == 0, "Typbindung und Doppelbelegung");
        Test(stores.Signals()[8] == 1.5 / stores.Capacity(0), "Lagerfüllstand");
        Step(new("eat", Store: 0, Amount: .1, Muscles: hold)); Test(a.Residue > 0 && a.PendingEnergy == 0, "Stein schlucken");
        var before = stores.Amount(0);
        Step(new("craft", Hand: 0, Portions: [.32, .1, 0, 0], Muscles: hold));
        Test(stores.Amount(0) == before && a.Job == null && w.Structure.Blocks.Count == 0, "Fehlende Zutat");
        double volume = config.Templates["brick"].Volume;
        Step(new("craft", Hand: 0, Portions: [volume, 0, 0, 0], Muscles: hold));
        Test(stores.Reserved[0] == volume && stores.Amount(0) == before, "Reservierte Masse");
        Step(new("cancel", Muscles: hold));
        Test(stores.Reserved[0] == 0 && stores.Amount(0) == before, "Abbruch");
        // Lift the real shoulder before making a .6 m tall piece.
        void Raise()
        {
            foreach (var axis in new[] { 4, 5, 6, 7, 8, 9 })
            {
                float target = axis == 5 ? -.42f : 0;
                float drive = Math.Clamp((target - body.Axes[axis].Position) * 5 - body.Axes[axis].Velocity * .45f, -1, 1);
                hold[axis * 2] = Math.Max(0, drive); hold[axis * 2 + 1] = Math.Max(0, -drive);
            }
        }
        for (int i = 0; i < 120; i++) { Raise(); Step(new(Muscles: hold)); }
        Step(new("craft", Hand: 0, Portions: [volume, 0, 0, 0], Muscles: hold));
        for (int i = 0; i < 180 && a.Job != null; i++)
        {
            Raise(); if (a.Status.Reason == "close_jaws") hold[20] = 1;
            Step(new(Muscles: hold));
        }
        Test(a.Status.State == "succeeded" && a.Held != null && w.Structure.Blocks.Count == 1 && stores.Amount(0) == before - volume,
            $"Ausgabe in realer Klemmung {a.Status}, {claw.Center}, Backen {string.Join(",", claw.Rails.Select(r => r.Position))}");
        Step(new("drop", Hand: 0, Muscles: hold));
        Test(a.Held == null && w.Structure.Blocks.Count == 1, "Loslassen");
        var signals = JsonSerializer.SerializeToElement(w.Observe(0), Definitions.Json).GetProperty("signals");
        Test(signals.GetArrayLength() == 178 && signals.EnumerateArray().All(v => double.IsFinite(v.GetDouble())), "178 endliche Messwerte");
        Test(w.Submit(new(w.Episode, w.Tick, 0, new("collect", Target: source.Id, Hand: 0, Store: 0))) == "invalid_action", "Globale Quellen-ID");
        Console.WriteLine("Körper: Kontaktaufnahme, Lagergrenzen, Essen, Fertigungsabbruch, Ausgabe zwischen zwei Backen und Loslassen bestanden.");
    }
}
