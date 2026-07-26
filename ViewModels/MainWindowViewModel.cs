using System.Collections.ObjectModel;
using System.Collections.Generic;
using CritterWars.Models;
using CritterWars.Tools;

namespace CritterWars.ViewModels
{
    public partial class MainWindowViewModel : ViewModelBase
    {
        public MainWindowViewModel()
        {
            Arena = Arena.CreateTestArena();            

            Creature A = new(new Point(Arena.TileSize * 3.5, Arena.TileSize * 4.5), 0, 10);
            Creature B = new(new Point(Arena.TileSize * 15.5, Arena.TileSize * 7.5), 1, 30);
            B.Rotation = (float)Math.PI;
            Creatures.Add(A);
            Creatures.Add(B);

            Simulation = new (Arena, Creatures, Seed);
        }

        public int Seed { get; } = 0;
        public Arena Arena { get; }
        public ObservableCollection<Creature> Creatures { get; } = [];
        public Simulation Simulation { get; }
        public IList<Item> Items => Simulation.Items;
    }
}