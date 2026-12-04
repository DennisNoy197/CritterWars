using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Controls.Templates;
using Avalonia.Threading;
using CritterWars.Bridge;
using CritterWars.World;
using CritterWars.ViewModels;

namespace CritterWars.Views;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch clock = new();
    private readonly HashSet<Key> keys = [];
    private Session session = null!;
    private Server? server;
    private double accumulator;
    private bool paused, refreshing;
    private int selected, target, stand;
    private string? notice;
    private Placement? displayed;
    private long displayedTick;
    private Simulation World => session.World;
    private Scorpion Animal => World.Animals[selected];
    public MainWindow()
    {
        InitializeComponent();
        Opened += (_, _) => InitializeSession();
        Closed += (_, _) => { timer.Stop(); CloseEyes(); if(session!=null) lock(session.Gate) { server?.Dispose(); session.World.Dispose(); } };
        Deactivated += (_, _) => keys.Clear();
        AddHandler(KeyDownEvent, OnKeyDown, RoutingStrategies.Tunnel);
        AddHandler(KeyUpEvent, (_, e) => keys.Remove(e.Key), RoutingStrategies.Tunnel);
    }
    private void InitializeSession()
    {
        session = ((MainWindowViewModel)DataContext!).Session;
        try { server = new(session, Program.Port); } catch (System.Net.Sockets.SocketException ex) { notice = "Bridge: " + ex.Message; }
        AnimalSelect.ItemsSource = new[] { "Skorpion 1", "Skorpion 2" }; AnimalSelect.SelectedIndex = 0;
        ControlSelect.ItemsSource = new[] { "Mensch", "Extern", "Neutral" };
        AnimalSelect.SelectionChanged += (_, _) => SelectAnimal();
        ControlSelect.SelectionChanged += (_, _) => { if (!refreshing && ControlSelect.SelectedIndex >= 0) session.Assign(selected, (Controller)ControlSelect.SelectedIndex); };
        EatButton.Click += (_, _) => { Send("eat"); ArenaControl.Focus(); };
        StockSelect.SelectionChanged += (_, _) => { if (!refreshing) RefreshMeal(Animal); };
        PauseButton.Click += (_, _) => Pause(); StepButton.Click += (_, _) => { paused = true; Advance(); Refresh(); };
        RestartButton.Click += (_, _) => Reset(World.Seed); SeedButton.Click += (_, _) => Reset(Random.Shared.Next());
        SettingsButton.Click += async (_, _) => await EditConfig();
        FitButton.Click += (_, _) => ArenaControl.Overview();
        CenterButton.Click += (_, _) => ArenaControl.Center();
        ArenaControl.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(ArenaControl).Properties.IsLeftButtonPressed) return;
            var point = e.GetPosition(ArenaControl);
            PickTarget(point);
            ArenaControl.Focus(); Refresh();
        };
        ReloadSelectors(); SelectAnimal(); ArenaControl.Focus();
        foreach (var selector in new[] { TemplateSelect, RecipeSelect }) selector.SelectionChanged += (_, _) =>
        {
            if (refreshing) return;
            Refresh();
        };
        StartTimer();
    }
    private void PickTarget(Point p)
    {
        ArenaControl.Pick(p);
        target = ArenaControl.TargetBlock;
    }
    private void StartTimer()
    {
        timer.Tick += (_, _) =>
        {
            accumulator += paused ? 0 : clock.Elapsed.TotalSeconds; clock.Restart();
            int steps = 0;
            while (!paused && accumulator >= World.Dt && steps++ < 12) { accumulator -= World.Dt; Advance(); }
            Refresh();
        };
        clock.Start(); timer.Start();
        if (Program.UiCheck) Dispatcher.UIThread.Post(RunDesktopCheck, DispatcherPriority.Background);
    }
    private void ConfigureActions()
    {
        BuildButtons.Children.Clear(); TurnButtons.Children.Clear(); ToolButtons.Children.Clear();
        foreach(var b in HarvestButtons.Children.OfType<Button>().Where(b=>b!=EatButton).ToArray()) HarvestButtons.Children.Remove(b);
        BodySelectors.IsVisible=World.ProtocolVersion>=2;
        EyeOptions.IsVisible = EyeToggle.IsVisible = TouchPanel.IsVisible = BodySelectors.IsVisible;
        GripHint.Text="Q/E schwenken, R/F ausfahren, T/G heben. Umschalt für Feinschritte.";
        AxisSelect.ItemsSource = new[]{"A · Schritt","A · Drehung","B · Schritt","B · Drehung","Links · Achse 1","Links · Achse 2","Links · Klaue",
            "Rechts · Achse 1","Rechts · Achse 2","Rechts · Klaue","Stachel · Achse 1","Stachel · Achse 2","Stich"};
        if(World.ProtocolVersion>=2) SetupBodyControls();
        AxisSelect.SelectedIndex = 4;
        void Button(Panel panel, string title, string action)
        {
            var button = new Button { Content = title, Tag = action }; button.Click += (_, _) => { Send(action); ArenaControl.Focus(); }; panel.Children.Add(button);
        }
        Button(HarvestButtons, "Einlagern", "deposit"); Button(HarvestButtons, "Entnehmen", "take");
        Button(BuildButtons, "Fertigen", "craft"); if(World.ProtocolVersion>=2) Button(BuildButtons,"Fein ausrichten","assist"); else Button(BuildButtons, "Fest verbauen", "build"); Button(BuildButtons, "Rückbau", "dismantle");
        Button(BuildButtons, "Tür bedienen", "door"); Button(BuildButtons, "Abbrechen", "cancel");
        if(World.ProtocolVersion==1) { Button(TurnButtons, "X +90°", "rotateX"); Button(TurnButtons, "Y +90°", "rotateY"); Button(TurnButtons, "Z +90°", "rotateZ"); }
        Button(ToolButtons, "Greifen", "grip"); Button(ToolButtons, "Lose ablegen", "drop"); if(World.ProtocolVersion==1) { Button(ToolButtons, "Klaue", "claw"); Button(ToolButtons, "Stich", "sting"); }
    }
    private void ReloadSelectors()
    {
        refreshing = true;
        ConfigureActions(); Array.Clear(gripCommand); Array.Clear(holdTargets); Array.Clear(gaitChange); Array.Clear(gaitRequest);
        TemplateSelect.ItemsSource = World.Config.Templates.Keys.ToArray(); TemplateSelect.SelectedIndex = 0;
        BuildSourceLegend();
        StockSelect.ItemsSource = Array.Empty<string>();
        StockSelect.ItemTemplate = new FuncDataTemplate<string>((kind, _) => kind == null ? null : new TextBlock { Text = ResourceName(kind) });
        RecipeSelect.ItemsSource = World.Config.Recipes.Keys.ToArray(); RecipeSelect.SelectedIndex = 0;
        refreshing = false;
    }
    private void SelectAnimal()
    {
        selected = Math.Max(0, AnimalSelect.SelectedIndex); keys.Clear(); target = 0; refreshing = true;
        ControlSelect.SelectedIndex = (int)Animal.Controller; refreshing = false; Refresh();
    }
    private void Pause() { paused = !paused; clock.Restart(); Refresh(); }
    private void Reset(int seed)
    {
        session.Reset(World.Config, seed); Array.Clear(gripCommand); Array.Clear(holdTargets); accumulator = 0; clock.Restart(); target = 0; keys.Clear(); notice = null; Refresh();
    }
    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (session == null || TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is TextBox) return;
        if (e.Key is Key.W or Key.S or Key.A or Key.D or Key.Up or Key.Down or Key.Left or Key.Right or Key.J or Key.K or Key.L
            or Key.Q or Key.E or Key.R or Key.F or Key.T or Key.G or Key.LeftShift or Key.RightShift
            or Key.Tab or Key.Space or Key.Escape)
        {
            e.Handled = true; if (!keys.Add(e.Key)) return;
            switch (e.Key)
            {
                case Key.Tab: AnimalSelect.SelectedIndex = 1 - selected; break;
                case Key.Space: Pause(); break;
                case Key.Escape: Send("cancel"); break;
                case Key.L: stand = 1 - stand; break;
            }
        }
    }
    private Command Controls()
    {
        int Direction(Key plus, Key minus) => (keys.Contains(plus) ? 1 : 0) - (keys.Contains(minus) ? 1 : 0);
        if(World.ProtocolVersion>=2) return BodyControls();
        double rate = keys.Contains(Key.LeftShift) || keys.Contains(Key.RightShift) ? .1 : 1;
        if (Animal.Held != null && keys.Overlaps(new[] { Key.Q, Key.E, Key.R, Key.F, Key.T, Key.G }))
        {
            var axes = new double[13]; int start = 4 + Animal.Grip * 3;
            axes[start] = Direction(Key.E, Key.Q) * rate;
            axes[start + 1] = Direction(Key.R, Key.F) * rate;
            axes[start + 2] = Direction(Key.T, Key.G) * rate;
            return new(Axes: axes, Stand: stand);
        }
        if (keys.Contains(Key.J) || keys.Contains(Key.K))
        {
            var axes = new double[13]; axes[Math.Max(0, AxisSelect.SelectedIndex)] = Direction(Key.K, Key.J) * rate;
            return new(Axes: axes, Stand: stand);
        }
        return new(Forward: Math.Clamp(Direction(Key.W, Key.S) + Direction(Key.Up, Key.Down), -1, 1),
            Turn: Math.Clamp(Direction(Key.D, Key.A) + Direction(Key.Right, Key.Left), -1, 1));
    }
    private void Advance()
    {
        lock (session.Gate)
        {
            if (Animal.Controller == Controller.Human) session.Input(new(World.Episode, World.Tick, selected, Controls()));
            session.Advance();
        }
    }
    private Command Choice(string kind) => new(kind, Target: kind is "door" or "dismantle" or "grip" or "sting" or "claw" ? target : 0,
        Template: TemplateSelect.SelectedItem as string ?? "brick", Recipe: RecipeSelect.SelectedItem as string ?? World.Config.Recipes.Keys.First(),
        Resource: StockSelect.SelectedItem as string ?? "",
        Amount: (double)(Quantity.Value ?? 1));
    private void Send(string kind, Source? source = null)
    {
        if(World.ProtocolVersion>=2) { SendBody(kind,source); return; }
        var c = Choice(kind);
        if (kind == "eat")
        {
            double portion = MealPortion(Animal, c.Resource);
            if (portion < 1e-6) { Refresh(); return; }
            c = c with { Amount = portion };
        }
        if (source != null) c = c with { Resource = source.Kind, Target = source.Id };
        if (kind == "build" && (displayed == null || displayedTick != World.Tick || !displayed.Valid))
        { notice = Explain(displayed?.Reason ?? "empty_grip"); Refresh(); return; }
        string result = session.Input(new(World.Episode, World.Tick, selected, c)); notice = result == "accepted" ? null : Explain(result);
        Refresh();
    }
    private static string Explain(string reason) => reason switch
    {
        "" => "",
        "outside_arena" => "Bodenpunkt außerhalb der Arena",
        "covered" => "Oberseite belegt",
        "out_of_reach" or "target_lost" => "Ziel außer Reichweite",
        "occupied" => "Bauplatz belegt",
        "door_needs_jambs" => "Tür braucht zwei gegenüberliegende Wangen",
        "missing_support" => "Auflage fehlt",
        "body_in_slot" => "Tier im Bauplatz",
        "placement_changed" => "Klauenposition oder Bauplatz hat sich geändert",
        "missing_material" => "Zutaten fehlen",
        "missing_piece" => "Passendes Bauteil zuerst fertigen",
        "grip_occupied" => "Klaue belegt",
        "empty_grip" => "Klaue leer",
        "too_heavy" => "Zu schwer für die Klaue",
        "busy" => "Auftrag läuft",
        "no_depot_access" => "Zum markierten Lager gehen",
        "no_contact" => "Werkzeug ohne Kontakt",
        "not_controller" => "Controller auf Mensch stellen",
        "no_source_in_reach" => "Keine passende Quelle in Reichweite",
        "inventory_full" => "Inventar voll",
        "no_energy" => "Energie erschöpft",
        "missing_food" => "Nahrung oder Menge prüfen",
        "gut_full" => "Verdauungsvorrat voll",
        "missing_stock" => "Vorrat reicht nicht",
        "no_owned_door" => "Eigene Tür auswählen",
        "duplicate" => "Für diesen Tick liegt schon ein Befehl vor",
        _ => reason
    };
    private void Refresh()
    {
        lock (session.Gate) RefreshControls();
    }
    private void RefreshControls()
    {
        if (refreshing || TemplateSelect.SelectedItem == null) return;
        var a = Animal;
        var c = Choice("build");
        displayed = World.Preview(a); displayedTick = World.Tick;
        var p = World.Config.Product(c.Template, c.Recipe);
        foreach (var button in BuildButtons.Children.OfType<Button>())
        {
            if (Equals(button.Tag, "craft")) button.IsEnabled = a.Held == null && a.Job == null;
            if (Equals(button.Tag, "build")) button.IsEnabled = a.Job == null && displayed.Valid;
        }
        foreach (var button in TurnButtons.Children.OfType<Button>()) button.IsEnabled = a.Held != null && a.Job == null;
        foreach (var button in ToolButtons.Children.OfType<Button>().Where(b => Equals(b.Tag, "drop")))
            button.IsEnabled = a.Job == null && a.Held != null && World.Preview(a, build: false).Valid;
        ArenaControl.Update(World, selected, a.Held == null ? null : displayed, Overlay.IsChecked == true,
            ShowGrid.IsChecked == true, HideRoofs.IsChecked == true, EyeToggle.IsVisible ? CameraSettings() : null);
        UpdateEyes();
        target = ArenaControl.TargetBlock;
        ClockLabel.Text = $"Seed {World.Seed}   ·   {World.Tick * World.Dt:0.0} s   ·   {(paused ? "Pause" : "Freilauf")}";
        PauseButton.Content = paused ? "Fortsetzen" : "Pause";
        BodyLabel.Text = $"Energie {a.Energy:0.0} / {World.Config.Physics.EnergyMax} J   ·   Verdauung {a.PendingEnergy:0.0} / {World.Config.Physics.GutMax} J\nZustand {a.Health:0}%   ·   Körper {a.Mass:0.0} kg   ·   Last {a.Load:0.0} kg";
        EnergyBar.Maximum = World.Config.Physics.EnergyMax; EnergyBar.Value = a.Energy;
        BagLabel.Text = "Inventar  " + string.Join("  ", a.Inventory.Select(i => $"{i.Key} {i.Value:0.##}")) + (a.Held is { } item ? $"   ·   Klaue: {item.Product.Template} ({item.Product.Recipe})" : "   ·   Klaue frei");
        RefreshResources(a);
        RefreshMeal(a);
        var known = a.Memory.Where(m => m.Value.Inventory.Count > 0).OrderByDescending(m => m.Value.Tick).FirstOrDefault();
        SourceLabel.Text = known.Value == null ? "" : $"Lager {known.Key} · Tick {known.Value.Tick} · " +
            string.Join(", ", known.Value.Inventory.Select(i => $"{i.Key} {i.Value:0.##}"));
        RecipeLabel.Text = string.Join(" + ", p.Ingredients.Select(i => $"{i.Value:0.###} {i.Key}")) +
            $"   ·   {p.Mass:0.#} kg\nH {p.Hardness:0.#}   S {p.Strength:0.#}   µ {p.Friction:0.##}   ·   {p.Work:0.#} J";
        PlaceLabel.Text = a.Held == null ? "" : $"Klaue bei {displayed.Box.Center.X:0.##} / {displayed.Box.Center.Y:0.##} m · Unterkante {displayed.Box.At.Z:0.#} m · " +
            (displayed.Valid ? $"Verbauen möglich · {displayed.Cost:0.#} J" : Explain(displayed.Reason));
        WorkBar.Value = a.Job == null ? 0 : 1 - a.Job.Remaining / a.Job.Total;
        StatusLabel.Text = notice ?? (a.Job != null ? $"{a.Job.Command.Kind}   {WorkBar.Value:P0}" : $"{a.Status.Kind} · {a.Status.State}  {Explain(a.Status.Reason)}");
        JointLabel.Text = $"Standgruppe {(a.Stand == 0 ? "A" : "B")}   ·   {World.Feet(a).Count(f => f.Contact)}/6 Füße in Kontakt\n" +
            string.Join(" ", a.Joints.Select(j => j.ToString("0.0")));
        MetricsLabel.Text = $"{World.Structure.Contacts} Kontakte ({World.Structure.EvaluatedContacts} geprüft)   ·   {World.Structure.TickIterations} Iterationen   ·   {World.TickMs:0.000} ms/Tick\n" +
            $"{World.Structure.Rebuilds} Berechnungen   ·   TCP {server?.Port}   {World.Structure.LastFailure}";
        if(World.ProtocolVersion>=2) RefreshBody();
        else if (World.Structure.Dirty) MetricsLabel.Text += " · Kaskade läuft";
    }
    private async System.Threading.Tasks.Task EditConfig()
    {
        bool wasPaused = paused; paused = true; keys.Clear();
        string path = Program.ConfigPath ?? ConfigurationFile.DefaultPath;
        var editor = new TextBox
        {
            Text = System.Text.Json.JsonSerializer.Serialize(World.Config, new System.Text.Json.JsonSerializerOptions(Definitions.Json) { WriteIndented = true }),
            AcceptsReturn = true,
            TextWrapping = Avalonia.Media.TextWrapping.NoWrap,
            FontFamily = new("Consolas")
        };
        var msg = new TextBlock { Text = "Profile unter players wählen. Speichern startet eine neue Episode." };
        editor.TextChanged += (_, _) =>
        {
            try
            {
                var draft = Definitions.Parse(editor.Text ?? "");
                var sample = new Scorpion(selected, draft.Profiles[draft.Players[selected]], draft, default);
                var material = draft.Product("brick", draft.Recipes.Keys.First());
                msg.Text = $"Tier {selected + 1} · {sample.Mass:0.##} kg · {sample.Force:0.#} N · Reichweite {sample.Reach:0.#} m · {sample.Omega:0.#} rad/s\n" +
                    $"Ziegel {material.Recipe} · {material.Mass:0.##} kg · Festigkeit {material.Strength:0.#} · Arbeit {material.Work:0.#} J";
            }
            catch (Exception e) { msg.Text = e.Message; }
        };
        var pathBox = new TextBox { Text = path };
        var load = new Button { Content = "Datei laden" }; var save = new Button { Content = "Speichern und neu starten" };
        var close = new Button { Content = "Schließen" }; var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        row.Children.Add(load); row.Children.Add(save); row.Children.Add(close);
        var panel = new Grid { RowDefinitions = new("Auto,*,Auto,Auto"), Margin = new(12), RowSpacing = 8 };
        panel.Children.Add(pathBox); panel.Children.Add(editor); Grid.SetRow(editor, 1); panel.Children.Add(msg); Grid.SetRow(msg, 2);
        panel.Children.Add(row); Grid.SetRow(row, 3);
        var dialog = new Window { Title = "Konfiguration und Profile", Width = 720, Height = 690, Content = panel };
        load.Click += (_, _) => { try { editor.Text = File.ReadAllText(pathBox.Text!); msg.Text = "Datei geladen"; } catch (Exception e) { msg.Text = e.Message; } };
        save.Click += (_, _) =>
        {
            try
            {
                var config = Definitions.Parse(editor.Text ?? ""); using var checkedWorld = new Simulation(config, World.Seed);
                string dest = Path.GetFullPath(pathBox.Text!); string temp = dest + "." + Guid.NewGuid() + ".tmp";
                File.WriteAllText(temp, editor.Text); File.Move(temp, dest, true); Program.ConfigPath = dest;
                session.Reset(config, checkedWorld.Seed); ReloadSelectors(); target = 0; dialog.Close();
            }
            catch (Exception e) { msg.Text = e.Message; }
        };
        close.Click += (_, _) => dialog.Close(); await dialog.ShowDialog(this); paused = wasPaused; clock.Restart(); Refresh();
    }
}
