using System;
using System.Collections.Generic;
using CritterWars.Tools;

namespace CritterWars.Models
{
    public class Collision
    {
        private const double Epsilon = 1e-9;

        public Collision()
        {
            Creatures = [];
            Walls = [];
            Items = [];
            Collisions = [];
            Contacts = [];
        }

        public IList<Creature> Creatures { get; set; }
        public IList<Obstacle> Walls { get; set; }
        public IList<Item> Items { get; set; }
        public List<(Body One, Body Two)> Collisions { get; }
        public List<Contact> Contacts { get; }
        public double Restitution { get; set; } = 0.0;
        public double PositionCorrection { get; set; } = 1.0;

        public bool TryFindCollision()
        {
            Collisions.Clear();
            Contacts.Clear();

            bool collision = false;
            collision |= FindWallContacts();
            collision |= FindCreatureContacts();
            collision |= FindItemContacts();
            return collision;
        }

        public bool ResolveCollisions()
        {
            bool resolved = false;

            foreach (Contact contact in Contacts)
            {
                if (contact.IsTrigger) continue;

                if (contact.One is Creature creature && contact.Two is Obstacle)
                    resolved |= ResolveCreatureObstacle(creature, contact);
                else if (contact.One is Creature first && contact.Two is Creature second)
                    resolved |= ResolveCreatureCreature(first, second, contact);
            }

            return resolved;
        }

        public bool FindAndResolveCollisions(int iterations = 4)
        {
            if (iterations < 1) throw new ArgumentOutOfRangeException(nameof(iterations));

            bool collisionFound = false;

            for (int i = 0; i < iterations; i++)
            {
                bool foundThisIteration = TryFindCollision();
                collisionFound |= foundThisIteration;

                if (!foundThisIteration || !ResolveCollisions()) break;
            }

            TryFindCollision();
            return collisionFound;
        }

        private bool FindWallContacts()
        {
            bool collision = false;

            foreach (Creature creature in Creatures)
            {
                foreach (Obstacle wall in Walls)
                {
                    if (!TryCreateWallContact(creature, wall, out Vector normal, out double penetration)) continue;
                    AddContact(creature, wall, normal, penetration, false);
                    collision = true;
                }
            }

            return collision;
        }

        private bool FindCreatureContacts()
        {
            bool collision = false;

            for (int i = 0; i < Creatures.Count; i++)
            {
                for (int j = i + 1; j < Creatures.Count; j++)
                {
                    Creature first = Creatures[i];
                    Creature second = Creatures[j];
                    double minimumDistance = first.CollisionRadius + second.CollisionRadius;
                    Vector difference = new(second.Position, first.Position);
                    double distanceSquared = difference.LengthSquared;

                    if (distanceSquared > minimumDistance * minimumDistance) continue;

                    double distance = System.Math.Sqrt(distanceSquared);
                    Vector normal = distance > Epsilon ? difference / distance : GetFallbackNormal(first, second);
                    AddContact(first, second, normal, minimumDistance - distance, false);
                    collision = true;
                }
            }

            return collision;
        }

        private bool FindItemContacts()
        {
            bool collision = false;

            foreach (Creature creature in Creatures)
            {
                foreach (Item item in Items)
                {
                    double minimumDistance = creature.CollisionRadius + item.Radius;
                    Vector difference = new(item.Position, creature.Position);
                    double distanceSquared = difference.LengthSquared;

                    if (distanceSquared > minimumDistance * minimumDistance) continue;

                    double distance = System.Math.Sqrt(distanceSquared);
                    Vector normal = distance > Epsilon ? difference / distance : new Vector(1, 0);
                    AddContact(creature, item, normal, minimumDistance - distance, true);
                    collision = true;
                }
            }

            return collision;
        }

        private static bool TryCreateWallContact(Creature creature, Obstacle wall, out Vector normal, out double penetration)
        {
            double left = wall.Position.X;
            double top = wall.Position.Y;
            double right = left + wall.SideLength;
            double bottom = top + wall.SideLength;
            double nearestX = System.Math.Clamp(creature.Position.X, left, right);
            double nearestY = System.Math.Clamp(creature.Position.Y, top, bottom);
            double dx = creature.Position.X - nearestX;
            double dy = creature.Position.Y - nearestY;
            double distanceSquared = dx * dx + dy * dy;
            double radiusSquared = creature.CollisionRadius * creature.CollisionRadius;

            if (distanceSquared > radiusSquared)
            {
                normal = Vector.Zero;
                penetration = 0;
                return false;
            }

            if (distanceSquared > Epsilon)
            {
                double distance = System.Math.Sqrt(distanceSquared);
                normal = new Vector(dx / distance, dy / distance);
                penetration = creature.CollisionRadius - distance;
                return true;
            }

            double distanceLeft = creature.Position.X - left;
            double distanceRight = right - creature.Position.X;
            double distanceTop = creature.Position.Y - top;
            double distanceBottom = bottom - creature.Position.Y;

            if (distanceLeft <= distanceRight && distanceLeft <= distanceTop && distanceLeft <= distanceBottom)
            {
                normal = new Vector(-1, 0);
                penetration = creature.CollisionRadius + distanceLeft;
            }
            else if (distanceRight <= distanceTop && distanceRight <= distanceBottom)
            {
                normal = new Vector(1, 0);
                penetration = creature.CollisionRadius + distanceRight;
            }
            else if (distanceTop <= distanceBottom)
            {
                normal = new Vector(0, -1);
                penetration = creature.CollisionRadius + distanceTop;
            }
            else
            {
                normal = new Vector(0, 1);
                penetration = creature.CollisionRadius + distanceBottom;
            }

            return true;
        }

        private bool ResolveCreatureObstacle(Creature creature, Contact contact)
        {
            bool resolved = false;
            double correctionFactor = System.Math.Clamp(PositionCorrection, 0.0, 1.0);

            if (contact.Penetration > Epsilon && correctionFactor > 0)
            {
                Move(creature, contact.Normal * (contact.Penetration * correctionFactor));
                resolved = true;
            }

            double velocityIntoObstacle = Vector.Dot(creature.Velocity, contact.Normal);

            if (velocityIntoObstacle < 0)
            {
                double restitution = System.Math.Clamp(Restitution, 0.0, 1.0);
                creature.Velocity -= contact.Normal * ((1.0 + restitution) * velocityIntoObstacle);
                resolved = true;
            }

            return resolved;
        }

        private bool ResolveCreatureCreature(Creature first, Creature second, Contact contact)
        {
            double firstInverseMass = GetInverseMass(first.Mass);
            double secondInverseMass = GetInverseMass(second.Mass);
            double totalInverseMass = firstInverseMass + secondInverseMass;

            if (totalInverseMass <= Epsilon) return false;

            bool resolved = false;
            double correctionFactor = System.Math.Clamp(PositionCorrection, 0.0, 1.0);

            if (contact.Penetration > Epsilon && correctionFactor > 0)
            {
                double correction = contact.Penetration * correctionFactor / totalInverseMass;
                Move(first, contact.Normal * (correction * firstInverseMass));
                Move(second, contact.Normal * (-correction * secondInverseMass));
                resolved = true;
            }

            Vector relativeVelocity = first.Velocity - second.Velocity;
            double velocityAlongNormal = Vector.Dot(relativeVelocity, contact.Normal);

            if (velocityAlongNormal < 0)
            {
                double restitution = System.Math.Clamp(Restitution, 0.0, 1.0);
                double impulseMagnitude = -(1.0 + restitution) * velocityAlongNormal / totalInverseMass;
                Vector impulse = contact.Normal * impulseMagnitude;
                first.Velocity += impulse * firstInverseMass;
                second.Velocity -= impulse * secondInverseMass;
                resolved = true;
            }

            return resolved;
        }

        private void AddContact(Body one, Body two, Vector normal, double penetration, bool isTrigger)
        {
            Collisions.Add((one, two));
            Contacts.Add(new Contact(one, two, normal, System.Math.Max(0, penetration), isTrigger));
        }

        private static Vector GetFallbackNormal(Creature first, Creature second)
        {
            Vector relativeVelocity = first.Velocity - second.Velocity;
            return relativeVelocity.LengthSquared > Epsilon ? relativeVelocity / relativeVelocity.Length : new Vector(1, 0);
        }

        private static double GetInverseMass(double mass)
        {
            return mass > Epsilon ? 1.0 / mass : 0.0;
        }

        private static void Move(Body body, Vector displacement)
        {
            body.Position.X += displacement.X;
            body.Position.Y += displacement.Y;
        }

        public sealed record Contact(Body One, Body Two, Vector Normal, double Penetration, bool IsTrigger);

        public class Body
        {
            public Body()
            {
                Position = new();
                Size = 1;
                Mass = 0;
                CollisionRadius = 1;
                IsCircle = true;
            }

            public Point Position { get; set; }
            public double Mass { get; set; }
            public double CollisionRadius { get; set; }
            internal bool IsCircle { get; set; }
            internal double Size { get; set; }
        }
    }
}
