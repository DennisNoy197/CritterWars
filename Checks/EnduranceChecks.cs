using System;
using System.Collections.Generic;
using System.Linq;
using CritterWars.World;

namespace CritterWars.Checks;

internal static partial class Scenarios
{
    private static void WorkingEndurance()
    {
        foreach (var map in new[] { "default", "large" })
        {
            var config = MapDefinition(map);
            for (int id = 0; id < config.Players.Length; id++)
            {
                var world = new Simulation(config, seed: 1);
                var animal = world.Animals[id];
                var home = animal.Position;
                string food = id == 0 ? "beere" : "kern";
                double startReserve = animal.Energy;
                Do(world, id, new("collect", Resource: food));
                // Isolate the meal: a large starting reserve must not mask a weak ration.
                animal.Energy = 1;
                Do(world, id, new("eat", Resource: food));
                long start = world.Tick;
                double spentBefore = animal.Spent;
                int bricks = 0;
                while (world.Tick - start < 180 * config.Physics.Hz)
                {
                    if (bricks % 5 == 0)
                    {
                        Travel(world, id, home.X + 2, home.Y);
                        Travel(world, id, home.X, home.Y);
                    }
                    double needed = 2 - animal.Inventory.GetValueOrDefault("basalt");
                    Do(world, id, new("collect", Resource: "basalt", Amount: needed));
                    Do(world, id, new("craft", Recipe: "Basalt"));
                    Do(world, id, new("build", Recipe: "Basalt"));
                    Do(world, id, new("dismantle", Target: world.Structure.Blocks.Keys.Single()));
                    bricks++;
                }
                double spent = animal.Spent - spentBefore;
                Assert(animal.Health == 100 && animal.Energy > 0 && spent < startReserve,
                    $"Drei Arbeitsminuten mit einer Portion und mit Startreserve ({map}, {config.Players[id]})");
                Console.WriteLine($"{map}, {config.Players[id]}: {(world.Tick - start) * world.Dt:F0} s, " +
                    $"{bricks} Basaltziegel gesetzt und rückgebaut, {spent:F0} J verbraucht.");
            }
        }
    }
}
