using CritterWars.Bridge;
using CritterWars.World;

namespace CritterWars.ViewModels;

public partial class MainWindowViewModel : ViewModelBase
{
    public Session Session { get; } = new(new Simulation(ConfigurationFile.Load(Program.ConfigPath ?? (Program.UiCheck ? System.IO.Path.Combine(System.AppContext.BaseDirectory, "Config", "classic.json") : null)), Program.Seed), recording: Program.Recording);
}
