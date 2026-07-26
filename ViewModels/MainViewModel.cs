using System.Collections.ObjectModel;
using CritterWars.Models;
using CritterWars.Tools;


namespace CritterWars.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    public MainViewModel()
    {
        Arena = Arena.CreateTestArena();
        Creature A = new( new Point( Arena.TileSize * 3.5,Arena.TileSize * 4.5),0,0);
        Creature B = new( new Point( Arena.TileSize * 15.5,Arena.TileSize * 7.5),1,(float)Math.PI);
        Creatures.Add(A);
        Creatures.Add(B);
    }

    public Arena Arena { get; }

    public ObservableCollection<Creature> Creatures { get; } = [];
}