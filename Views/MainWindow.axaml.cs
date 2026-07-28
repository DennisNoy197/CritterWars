using System;
using Avalonia.Controls;
using Avalonia.Threading;
using CritterWars.ViewModels;

namespace CritterWars.Views;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };

    public MainWindow()
    {
        InitializeComponent();
        _timer.Tick += OnTimerTick;
        Opened += OnOpened;
        Closed += (_, _) => _timer.Stop();
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel) return;
        viewModel.Simulation.CreateInitialItems(3);
        _timer.Start();
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (DataContext is not MainWindowViewModel viewModel) return;
        viewModel.Simulation.Update(1.0 / 60.0);
        ArenaControl.RequestRedraw();
    }
}