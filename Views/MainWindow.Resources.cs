using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using CritterWars.World;

namespace CritterWars.Views;

public partial class MainWindow
{
    private sealed record SourceRow(Source Source, Grid Row, TextBlock Details);
    private readonly Dictionary<int, SourceRow> sourceRows = [];

    private string ResourceName(string kind) => World.Config.Materials.TryGetValue(kind, out var material)
        ? material.Name : World.Config.Foods[kind].Name;

    private double MealPortion(Scorpion animal, string kind)
    {
        if (!World.Config.Foods.TryGetValue(kind, out var food)) return animal.Stores!=null?Math.Min(1,animal.Inventory.GetValueOrDefault(kind)):0;
        double room = Math.Max(0, World.Config.Physics.GutMax - animal.PendingEnergy);
        return Math.Min(1, Math.Min(animal.Inventory.GetValueOrDefault(kind), room / food.Energy));
    }

    private void RefreshMeal(Scorpion animal)
    {
        if(animal.Stores!=null) return;
        string kind = StockSelect.SelectedItem as string ?? "";
        double portion = MealPortion(animal, kind);
        string reason = "";
        if (animal.Controller != Controller.Human) reason = "Zum Essen auf Mensch umstellen.";
        else if (animal.Health <= 0) reason = "Dieses Tier kann nicht mehr fressen.";
        else if (animal.Job != null) reason = animal.Job.Command.Kind == "eat" ? "Das Tier frisst." : "Ein anderer Auftrag läuft.";
        else if (animal.Stores==null && !World.Config.Foods.ContainsKey(kind)) reason = "Mitgeführte Nahrung auswählen.";
        else if (animal.Inventory.GetValueOrDefault(kind) <= 0) reason = "Diese Nahrung zuerst aus dem Lager entnehmen.";
        else if (portion < 1e-6) reason = "Kein Platz für eine weitere Portion.";
        EatButton.IsEnabled = reason.Length == 0;
        EatButton.Content = portion >= 1e-6 ? $"Essen ({portion:G3})" : "Essen";

        string hint = reason;
        if (animal.Gut.Count > 0)
        {
            var active = World.Config.Foods[animal.Gut[0].Kind];
            string digestion = $"Verdaut {active.Name} · noch {animal.PendingEnergy:0.0} J insgesamt · bis zu {active.Release:G} J/s";
            if (Math.Round(animal.Energy, 1) >= Math.Round(World.Config.Physics.EnergyMax, 1))
                digestion += "\nEnergiespeicher voll · Nahrung deckt den nächsten Verbrauch.";
            hint = hint.Length > 0 ? hint + "\n" + digestion : digestion;
        }
        else if (EatButton.IsEnabled)
            hint = $"{ResourceName(kind)} · {portion * (World.Config.Foods.GetValueOrDefault(kind)?.Energy??0) * (World.Config.Body?.DigestibleFraction??1):0.##} J für die Verdauung";
        MealLabel.Text = paused ? "Pause · Weiter mit Einzelschritt oder Fortsetzen.\n" + hint : hint;
    }

    private Border Symbol(string kind)
    {
        bool square = World.Config.Materials.TryGetValue(kind, out var material);
        string color = square ? material!.Color : World.Config.Foods[kind].Color;
        return new Border
        {
            Width = 12, Height = square ? 10 : 12, VerticalAlignment = VerticalAlignment.Center,
            CornerRadius = new CornerRadius(square ? 2 : 6), Background = new SolidColorBrush(Color.Parse(color))
        };
    }

    private void BuildSourceLegend()
    {
        SourceLegend.Children.Clear();
        void Group(string name, IEnumerable<string> kinds)
        {
            var group = new WrapPanel { Margin = new Thickness(0, 2, 8, 2) };
            group.Children.Add(new TextBlock { Text = name, FontWeight = FontWeight.SemiBold, Margin = new Thickness(0, 0, 8, 0) });
            foreach (var kind in kinds)
            {
                var entry = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(0, 0, 10, 0) };
                entry.Children.Add(Symbol(kind));
                entry.Children.Add(new TextBlock { Text = ResourceName(kind) });
                group.Children.Add(entry);
            }
            SourceLegend.Children.Add(group);
        }
        Group("Material", World.Config.Materials.Keys);
        Group("Nahrung", World.Config.Foods.Keys);
    }

    private SourceRow CreateSourceRow(Source source)
    {
        var row = new Grid { ColumnDefinitions = new("Auto,*,Auto"), ColumnSpacing = 8 };
        row.Children.Add(Symbol(source.Kind));
        var labels = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        labels.Children.Add(new TextBlock { Text = $"{ResourceName(source.Kind)}  #{source.Id}" });
        var details = new TextBlock { FontSize = 12 };
        labels.Children.Add(details);
        Grid.SetColumn(labels, 1);
        row.Children.Add(labels);
        var collect = new Button { Content = "Sammeln", Tag = source, VerticalAlignment = VerticalAlignment.Center };
        collect.Click += (_, _) => { Send("collect", source); ArenaControl.Focus(); };
        Grid.SetColumn(collect, 2);
        row.Children.Add(collect);
        return new(source, row, details);
    }

    private void RefreshResources(Scorpion animal)
    {
        var smells = animal.Smell.Readings;
        SmellLabel.Text = smells.Count == 0 ? "Kein Geruch wahrnehmbar." : string.Join("\n", smells.Select(s =>
        {
            string sample = s.KnownResource == null ? "" : ResourceName(s.KnownResource) + " ";
            string encounter = s.Encounters > 1 ? "wiedererkannt" : "Erstkontakt";
            return $"{sample}{s.Pattern} · {encounter} · L {s.Left:P0}  R {s.Right:P0}";
        }));
        var nearby = World.SourcesInReach(animal).OrderBy(s => s.Distance).ThenBy(s => s.Source.Id).ToArray();
        EmptyReachLabel.IsVisible = nearby.Length == 0;
        foreach (var old in sourceRows.Values.Where(row => !nearby.Any(n => ReferenceEquals(n.Source, row.Source))).ToArray())
        {
            ReachRows.Children.Remove(old.Row);
            sourceRows.Remove(old.Source.Id);
        }
        for (int i = 0; i < nearby.Length; i++)
        {
            var (source, distance) = nearby[i];
            if (!sourceRows.TryGetValue(source.Id, out var row))
            {
                row = CreateSourceRow(source);
                sourceRows.Add(source.Id, row);
                ReachRows.Children.Insert(i, row.Row);
            }
            else if (ReachRows.Children.IndexOf(row.Row) != i)
                ReachRows.Children.Move(ReachRows.Children.IndexOf(row.Row), i);
            if(animal.Stores!=null) row.Row.Children.OfType<Button>().Single().IsEnabled=World.ContactHand(animal,source)==HandSelect.SelectedIndex;
            row.Details.Text = $"{distance:0.0} m · Vorrat {source.Quantity:0.##}";
        }

        var depot = World.AccessibleDepot(animal);
        var kinds = animal.Inventory.Keys.Concat(depot?.Stock.Where(i => i.Value > 0).Select(i => i.Key) ?? [])
            .Distinct().Order(StringComparer.Ordinal).ToArray();
        if (StockSelect.ItemsSource is string[] current && current.SequenceEqual(kinds)) return;
        var previous = StockSelect.SelectedItem as string;
        StockSelect.ItemsSource = kinds;
        StockSelect.SelectedItem = previous != null && kinds.Contains(previous) ? previous : kinds.FirstOrDefault();
    }
}
