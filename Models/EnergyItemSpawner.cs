using CritterWars.World;
using System;
using System.Collections.Generic;
using CritterWars.Tools;

namespace CritterWars.Models
{
    public sealed class EnergyItemSpawner
    {
        private readonly Random _random;
        private double _timeSinceLastSpawn;

        public EnergyItemSpawner(int seed)
        {
            Seed = seed;
            _random = new Random(seed);
        }

        public int Seed { get; }
        public int MaximumItems { get; set; } = 6;
        public double SpawnInterval { get; set; } = 1.5;
        public double ItemRadius { get; set; } = 6.0;
        public double EnergyValue { get; set; } = 25.0;
        public int MaximumPlacementAttempts { get; set; } = 100;

        public bool Update(double deltaTime, Arena arena, IList<Item> items, IReadOnlyList<Creature> creatures)
        {
            if (deltaTime < 0) throw new ArgumentOutOfRangeException(nameof(deltaTime));
            _timeSinceLastSpawn += deltaTime;
            if (items.Count >= MaximumItems || _timeSinceLastSpawn < SpawnInterval) return false;
            _timeSinceLastSpawn = 0;
            return TrySpawn(arena, items, creatures);
        }

        public bool TrySpawn(Arena arena, IList<Item> items, IReadOnlyList<Creature> creatures)
        {
            for (int attempt = 0; attempt < MaximumPlacementAttempts; attempt++)
            {
                int column = _random.Next(1, arena.Columns - 1);
                int row = _random.Next(1, arena.Rows - 1);
                if (!arena.IsWalkable(column, row)) continue;

                Point position = CreatePositionInsideTile(arena, column, row);
                if (!HasEnoughSpace(position, items, creatures)) continue;

                items.Add(new Item(position, ItemRadius, Item.Types.Energy) { Value = EnergyValue });
                return true;
            }

            return false;
        }

        private Point CreatePositionInsideTile(Arena arena, int column, int row)
        {
            double centerX = (column + 0.5) * arena.TileSize;
            double centerY = (row + 0.5) * arena.TileSize;
            double maximumOffset = System.Math.Max(0, arena.TileSize * 0.5 - ItemRadius - 2.0);
            double offsetX = (_random.NextDouble() * 2.0 - 1.0) * maximumOffset;
            double offsetY = (_random.NextDouble() * 2.0 - 1.0) * maximumOffset;
            return new Point(centerX + offsetX, centerY + offsetY);
        }

        private bool HasEnoughSpace(Point position, IList<Item> items, IReadOnlyList<Creature> creatures)
        {
            foreach (Item item in items)
                if (position.Distance(item.Position) < ItemRadius + item.Radius + 4.0) return false;

            foreach (Creature creature in creatures)
                if (position.Distance(creature.Position) < ItemRadius + creature.CollisionRadius + 8.0) return false;

            return true;
        }
    }
}
