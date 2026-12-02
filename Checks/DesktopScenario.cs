using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using CritterWars.Checks;
using CritterWars.Models;

namespace CritterWars.Views;

public partial class MainWindow
{
    // In-process test of the actual desktop controls. Advance only through the single-step button.
    private void RunDesktopCheck()
    {
        int result = 0;
        static void Click(Button b) => b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        void Step() => Click(StepButton);
        void KeyEvent(Key key, bool down) => ArenaControl.RaiseEvent(down
            ? new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = key }
            : new KeyEventArgs { RoutedEvent = KeyUpEvent, Key = key });
        void SetKey(Key key, bool down) { if (keys.Contains(key) != down) KeyEvent(key, down); }
        try
        {
            timer.Stop(); Click(PauseButton); Click(RestartButton);
            CheckEating(Click, Step);
            Click(RestartButton);
            CheckSourceRows(Click, Step);
            Click(RestartButton);
            Scenarios.DesktopScenario(World, (id, c) =>
            {
                AnimalSelect.SelectedIndex = id; ControlSelect.SelectedIndex = (int)Controller.Human;
                SetKey(Key.W, c.Forward > 0); SetKey(Key.S, c.Forward < 0); SetKey(Key.A, c.Turn < 0); SetKey(Key.D, c.Turn > 0);
                if (c.Kind != "idle")
                {
                    if (c.Kind != "collect" && c.Resource != "") StockSelect.SelectedItem = c.Resource;
                    TemplateSelect.SelectedItem = c.Template; RecipeSelect.SelectedItem = c.Recipe; SlotSelect.SelectedItem = c.Slot;
                    Quantity.Value = (decimal)c.Amount;
                    if (c.Target != 0)
                    {
                        var box = World.Structure.Blocks[c.Target].Box;
                        for (int i = 0; i < World.Structure.Blocks.Count && target != c.Target; i++)
                            PickTarget(new Point(box.Center.X, box.Center.Y));
                        if (target != c.Target) throw new Exception("Bauziel nicht auswählbar");
                    }
                    else PickTarget(new Point(-1, -1));
                    Refresh();
                    var button = c.Kind == "collect"
                        ? ReachRows.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<Button>())
                            .First(b => b.Tag is Source s && s.Kind == c.Resource && (c.Target == 0 || s.Id == c.Target))
                        : new[] { HarvestButtons, BuildButtons, ToolButtons }.SelectMany(p => p.Children.OfType<Button>())
                            .Single(b => Equals(b.Tag, c.Kind));
                    Click(button);
                }
                Step();
            }, Step);
            AxisSelect.SelectedIndex = 4; KeyEvent(Key.K, true); Step(); KeyEvent(Key.K, false);
            if (Animal.Joints[0] <= 0) throw new Exception("Manueller Greiferkanal");
            AxisSelect.SelectedIndex = 10; KeyEvent(Key.J, true); Step(); KeyEvent(Key.J, false);
            if (Animal.Joints[6] >= 0) throw new Exception("Manueller Stachelkanal");
            Console.WriteLine("OK Desktop: Aktionsschaltflächen, Auswahllisten, Ziele, WASD, Einzelschritt, Tierwechsel, manuelle Gelenke.");
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); result = 1; }
        ((IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!).Shutdown(result);
    }

    private void CheckEating(Action<Button> click, Action step)
    {
        var eat = HarvestButtons.Children.OfType<Button>().Single(b => Equals(b.Tag, "eat"));
        foreach (var kind in new[] { "beere", "kern" })
        {
            click(RestartButton);
            Quantity.Value = 2;
            var collect = ReachRows.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<Button>())
                .First(b => b.Tag is Source s && s.Kind == kind);
            click(collect);
            step();
            while (Animal.Job != null) step();
            StockSelect.SelectedItem = kind;
            click(eat);
            step();
            while (Animal.Job != null) step();
            var food = World.Config.Foods[kind];
            if (Animal.Inventory.GetValueOrDefault(kind) != 1 || Math.Abs(Animal.PendingEnergy - food.Energy) > 1e-6 ||
                MealLabel.Text?.Contains("Verdaut " + food.Name) != true)
                throw new Exception($"Essen nach Sammelmenge 2 ({kind}): {Animal.Status.Reason}, Verdauung {Animal.PendingEnergy} J");
            double energy = Animal.Energy;
            for (int i = 0; i < World.Config.Physics.Hz; i++) step();
            if (Animal.Energy <= energy || Math.Abs(food.Energy - Animal.PendingEnergy - food.Release) > 1e-6)
                throw new Exception($"Energieübertragung aus {kind} fehlgeschlagen.");
            if (kind == "kern")
            {
                double portion = (World.Config.Physics.GutMax - Animal.PendingEnergy) / food.Energy;
                click(eat);
                step();
                if (Math.Abs(Animal.Inventory[kind] - (1 - portion)) > 1e-6 ||
                    Animal.PendingEnergy > World.Config.Physics.GutMax || Animal.Status.State != "succeeded")
                    throw new Exception("Teilportion passt nicht zum freien Verdauungsplatz.");
                Animal.Energy = World.Config.Physics.EnergyMax;
                double pending = Animal.PendingEnergy;
                step();
                if (Math.Abs(Animal.PendingEnergy - pending) > 1e-6 || MealLabel.Text?.Contains("Energiespeicher voll") != true)
                    throw new Exception("Verdauung bei vollem Energiespeicher inkonsistent.");
            }
        }
    }

    private void CheckSourceRows(Action<Button> click, Action step)
    {
        var first = World.SourcesInReach(Animal).First(s => s.Source.Kind == "lehm").Source;
        var edge = Animal.Position + new System.Numerics.Vector2((float)(Animal.Reach - .05), 0);
        var second = new Source(World.Sources.Max(s => s.Id) + 1, first.Kind, edge) { Quantity = 1 };
        World.Sources.Add(second);
        Refresh();
        if (!sourceRows.ContainsKey(first.Id) || !sourceRows.TryGetValue(second.Id, out var row))
            throw new Exception("Gleichartige Quellen müssen einzeln erreichbar sein.");
        Quantity.Value = 1;
        double before = first.Quantity;
        click(row.Row.Children.OfType<Button>().Single());
        step();
        for (int i = 0; Animal.Job != null && i < 300; i++) step();
        if (second.Quantity != 0 || first.Quantity != before || sourceRows.ContainsKey(second.Id))
            throw new Exception("Sammeln hat die angezeigte Quelle verfehlt.");
        if (SmellLabel.Text?.Contains("Lehm " + ScentPattern.FromKind("lehm")) != true)
            throw new Exception("Im Geruchssinn fehlt die eigene Lehmprobe.");
        AnimalSelect.SelectedIndex = 1;
        if (SmellLabel.Text?.Contains("Lehm ") == true)
            throw new Exception("Duftzuordnung des falschen Tiers angezeigt.");
        if (sourceRows.ContainsKey(first.Id) || sourceRows.Count == 0)
            throw new Exception("Reichweitenliste nach Tierwechsel veraltet.");
        double height = Animal.Height;
        Animal.Height = Animal.Reach + 1;
        Refresh();
        if (ReachRows.Children.Count != 0 || !EmptyReachLabel.IsVisible)
            throw new Exception("Quellen am Boden außerhalb der Greifreichweite angezeigt.");
        Animal.Height = height;
        AnimalSelect.SelectedIndex = 0;
    }
}
