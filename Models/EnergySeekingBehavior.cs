using System;
using System.Collections.Generic;
using CritterWars.Tools;

namespace CritterWars.Models
{
    public static class EnergySeekingBehavior
    {
        private const double Epsilon = 1e-9;

        public static void Update(Creature creature, IReadOnlyList<Item> items, double deltaTime)
        {
            Item? target = FindNearestEnergyItem(creature, items);
            if (target is null)
            {
                creature.Velocity *= System.Math.Max(0, 1.0 - creature.Braking * deltaTime);
                return;
            }

            Vector toTarget = new(creature.Position, target.Position);
            if (toTarget.Length <= Epsilon)
            {
                creature.Velocity = Vector.Zero;
                return;
            }

            Vector desiredVelocity = toTarget / toTarget.Length * creature.MaximumSpeed;
            Vector velocityChange = desiredVelocity - creature.Velocity;
            double maximumChange = creature.Acceleration * deltaTime;
            if (velocityChange.Length > maximumChange) velocityChange = velocityChange / velocityChange.Length * maximumChange;

            creature.Velocity += velocityChange;
            if (creature.Velocity.LengthSquared > Epsilon) creature.Rotation = (float)System.Math.Atan2(creature.Velocity.Y, creature.Velocity.X);
        }

        private static Item? FindNearestEnergyItem(Creature creature, IReadOnlyList<Item> items)
        {
            Item? nearest = null;
            double nearestDistanceSquared = double.MaxValue;

            foreach (Item item in items)
            {
                if (item.Type != Item.Types.Energy) continue;
                double dx = item.Position.X - creature.Position.X;
                double dy = item.Position.Y - creature.Position.Y;
                double distanceSquared = dx * dx + dy * dy;
                if (distanceSquared >= nearestDistanceSquared) continue;
                nearest = item;
                nearestDistanceSquared = distanceSquared;
            }

            return nearest;
        }
    }
}
