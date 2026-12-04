using System.Numerics;
using CritterWars.World;

internal static class SensorChecks
{
    internal static void Run(Definitions cfg)
    {
        static void Check(bool ok, string name) { if (!ok) throw new Exception(name); }
        using var w = new Simulation(cfg); var a = w.Animals[0]; var m = w.Mechanics!;
        w.Sources.Clear();
        var p = a.Body!.Tool(0); var source = new Source(1, "lehm", new(p.X, p.Y)) { Quantity = cfg.Map.Quantity * .2 };
        w.Sources.Add(source);
        var left = w.ClawScents(a, 0); var right = w.ClawScents(a, 1);
        Check(left[4] > right[4] && left[4] < .3, "Abstand zwischen Geruchsorganen");
        w.Sources.Add(new(2, "lehm", source.Position) { Quantity = source.Quantity });
        Check(Math.Abs(w.ClawScents(a, 0)[4] - 2 * left[4]) < 1e-8, "Kanalsumme");
        var mid = (p + new Vector3(source.Position, .18f)) * .5f;
        m.AddStatic(mid, new(.45f, .45f, .03f));
        Check(w.ClawScents(a, 0)[4] < left[4] && w.ContactHand(a, source) < 0, "Hindernis im Greifweg");
        w.Sources.Clear();
        a.Add("beere", .4); a.Add("kern", .2); a.Add("lehm", .1); a.Add("basalt", .042);
        var stores = a.Stores!;
        var portions = new double[] { .4, .2, .1, .042 };
        var product = stores.Mixture("brick", portions) ?? throw new Exception("Frei gewählte Mischung");
        var scent = w.MixtureScent(product);
        Check(scent.Count(x => x > 0) == 4 && Math.Abs(product.Mass - (.4 * .25 + .2 * .35 + .1 * .7 + .042 * 2)) < 1e-8, "Mischungsmasse und vier Düfte");
        Check(w.ClawScents(a, 0).All(x => x == 0), "Abgeschirmte Lager");
        Check(stores.Reserve(portions) && !stores.Take(0, .01), "Reservierter Inhalt");
        Array.Clear(stores.Reserved);
        w.Submit(new(w.Episode, w.Tick, 0, new("eat", Store: 0, Amount: .4))); w.Step();
        double digestive = .4 * cfg.Foods["beere"].Energy * cfg.Body!.DigestibleFraction;
        Check(Math.Abs(a.PendingEnergy - digestive) < 1e-7 && stores.Kind(0) == null, "Nährwert und vollständige Entleerung");
        double initialMass = a.GutMass;
        for (int i = 0; i < 30; i++) w.Step();
        Check(Math.Abs(a.GutMass + a.MetabolizedMass + a.ExcretedMass - initialMass) < 1e-7, "Verdauungsbilanz");
        Check(stores.Put(0, "korund", 100) == stores.Capacity(0), "Typwechsel und Kapazitätsgrenze");
        var doses = new[] { 0d, .2, .1, .042 };
        Check(stores.Mixture("brick", doses) == null && w.Structure.Blocks.Count == 0, "Fehlvolumen");
        Console.WriteLine("Sensorik: räumliche Klauendüfte, Überlagerung, Abschirmung, blockierter Greifweg, freie Mischung und Verdauungsbilanz bestanden.");
    }
}
