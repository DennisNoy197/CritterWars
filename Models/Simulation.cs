using System;
using System.Collections.Generic;

namespace CritterWars.Models
{
    public sealed class Simulation
    {
        private readonly EnergyItemSpawner _itemSpawner;
        private readonly Collision _collision;

        public Simulation(Arena arena, IList<Creature> creatures, int seed)
        {
            Arena = arena ?? throw new ArgumentNullException(nameof(arena));
            Creatures = creatures ?? throw new ArgumentNullException(nameof(creatures));
Items = [];
            _itemSpawner = new EnergyItemSpawner(seed);
            _collision = new Collision { Creatures = creatures, Walls = arena.CreateObstacles() };
        }

        // public Simulation(Arena arena, IList<Creature> creatures, IList<Item> items, int seed)
        // {
        //     Arena = arena ?? throw new ArgumentNullException(nameof(arena));
        //     Creatures = creatures ?? throw new ArgumentNullException(nameof(creatures));
        //     Items = items ?? throw new ArgumentNullException(nameof(items));
        //     _itemSpawner = new EnergyItemSpawner(seed);
        //     _collision = new Collision { Creatures = creatures, Items = items, Walls = arena.CreateObstacles() };
        // }        

        public Arena Arena { get; }
        public IList<Creature> Creatures { get; }
        public IList<Item> Items { get; }
        public EnergyItemSpawner ItemSpawner => _itemSpawner;
        public Collision Collision => _collision;

        public void CreateInitialItems(int count)
        {
            for (int i = 0; i < count; i++)
                if (!_itemSpawner.TrySpawn(Arena, Items, AsReadOnlyCreatures())) break;
        }

        public void Update(double deltaTime)
        {
            if (deltaTime <= 0) return;
            IReadOnlyList<Creature> creatures = AsReadOnlyCreatures();
            IReadOnlyList<Item> items = AsReadOnlyItems();

            _itemSpawner.Update(deltaTime, Arena, Items, creatures);
            foreach (Creature creature in Creatures) EnergySeekingBehavior.Update(creature, items, deltaTime);
            foreach (Creature creature in Creatures)
            {
                creature.Position.X += creature.Velocity.X * deltaTime;
                creature.Position.Y += creature.Velocity.Y * deltaTime;
            }

            _collision.FindAndResolveCollisions();
            CollectEnergyItems();
        }

        private void CollectEnergyItems()
        {
            HashSet<Item> collectedItems = [];

            foreach (Collision.Contact contact in _collision.Contacts)
            {
                if (!contact.IsTrigger || contact.One is not Creature creature || contact.Two is not Item item) continue;
                if (item.Type != Item.Types.Energy || collectedItems.Contains(item)) continue;
                creature.Energy += item.Value;
                creature.CollectedEnergyItems++;
                collectedItems.Add(item);
            }

            foreach (Item item in collectedItems) Items.Remove(item);
        }

        private IReadOnlyList<Creature> AsReadOnlyCreatures()
        {
            return Creatures as IReadOnlyList<Creature> ?? new List<Creature>(Creatures);
        }

        private IReadOnlyList<Item> AsReadOnlyItems()
        {
            return Items as IReadOnlyList<Item> ?? new List<Item>(Items);
        }
    }
}
