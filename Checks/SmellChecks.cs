using System.Linq;
using System.Numerics;
using CritterWars.Models;

namespace CritterWars.Checks;

internal static partial class Scenarios
{
    private static void SmellRecognition()
    {
        var standard = Config;
        var config = standard with { Physics = standard.Physics with { SmellRange = 1.5 } };
        var world = new Simulation(config);
        var a = world.Animals[0];
        var home = a.Position;
        var otherSite = home + new Vector2(10, 0);
        var offset = new Vector2(.5f, -.5f);
        world.Sources.Clear();
        world.Sources.Add(new(101, "lehm", home + offset) { Quantity = 5 });
        world.Sources.Add(new(202, "lehm", otherSite + offset) { Quantity = 40 });
        world.Step();
        var first = a.Smell.Readings.Single();
        Assert(first.Encounters == 1 && first.KnownResource == null && first.Left > first.Right, "unbekannter Duft links");
        Do(world, 0, new("collect", Target: 101, Amount: 1));
        Assert(a.Smell.Readings.Single().KnownResource == "lehm", "Duft durch eigene Probe zugeordnet");
        a.Position = (home + otherSite) / 2;
        world.Depots[0].Stock["lehm"] = 100;
        world.Step();
        Assert(a.Smell.Readings.Count == 0, "Geruchspause trotz mitgeführter Probe");
        a.Position = otherSite;
        world.Step();
        var again = a.Smell.Readings.Single();
        Assert(again.Pattern == first.Pattern && again.Encounters == 2 && again.KnownResource == "lehm",
            "gleiches Muster an fremder Quellen-ID wiedererkannt");
        Close(first.Left, again.Left, "gleicher linker Messwert bei gleicher Geometrie");
        Close(first.Right, again.Right, "gleicher rechter Messwert trotz anderer Restmenge");
        world.Sources.Add(new(203, "beere", otherSite + new Vector2(.5f, .5f)) { Quantity = 2 });
        world.Step();
        var berry = a.Smell.Readings.Single(s => s.Pattern != first.Pattern);
        Assert(berry.Right > berry.Left && berry.KnownResource == null && berry.Encounters == 1, "zweiter Duft rechts");
        Assert(a.Smell.Readings.Single(s => s.Pattern == first.Pattern).Encounters == 2, "andauerndes Signal");
        var b = world.Animals[1];
        a.Position = home;
        b.Position = otherSite;
        world.Step();
        var independent = b.Smell.Readings.Single(s => s.Pattern == first.Pattern);
        Assert(independent.Encounters == 1 && independent.KnownResource == null, "eigenes Geruchsgedächtnis");
        world.Sources[1].Quantity = 0;
        world.Step();
        Assert(b.Smell.Readings.All(s => s.Pattern != first.Pattern), "erschöpfte Quelle verstummt");
    }
}
