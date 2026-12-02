using CritterWars.Bridge;
using CritterWars.Models;

namespace CritterWars.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    public Session Session { get; } = new(new Simulation(Definitions.Load(Program.ConfigPath), Program.Seed), recording: Program.Recording);
}
