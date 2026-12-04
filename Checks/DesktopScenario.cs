using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Interactivity;
using CritterWars.Checks;
using CritterWars.World;

namespace CritterWars.Views;

public partial class MainWindow
{
    // In-process test of the actual desktop controls. Advance only through the single-step button.
    private async void RunDesktopCheck()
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
            CheckParameters(Click);
            CheckCameraControls(Click);
            CheckAdjacentBricks(Click, Step);
            CheckEating(Click, Step);
            Click(RestartButton);
            CheckSourceRows(Click, Step);
            Click(RestartButton);
            Scenarios.DesktopScenario(World, (id, c) =>
            {
                AnimalSelect.SelectedIndex = id; ControlSelect.SelectedIndex = (int)Controller.Human;
                SetKey(Key.W, c.Forward > 0); SetKey(Key.S, c.Forward < 0); SetKey(Key.A, c.Turn < 0); SetKey(Key.D, c.Turn > 0);
                int channel = c.Axes == null ? -1 : Array.FindIndex(c.Axes, v => v != 0);
                if (channel >= 0) AxisSelect.SelectedIndex = channel;
                SetKey(Key.K, channel >= 0 && c.Axes![channel] > 0);
                SetKey(Key.J, channel >= 0 && c.Axes![channel] < 0);
                SetKey(Key.LeftShift, channel >= 0 && Math.Abs(c.Axes![channel]) < 1);
                if (c.Kind != "idle")
                {
                    if (c.Kind != "collect" && c.Resource != "") StockSelect.SelectedItem = c.Resource;
                    TemplateSelect.SelectedItem = c.Template; RecipeSelect.SelectedItem = c.Recipe;
                    Quantity.Value = (decimal)c.Amount;
                    if (c.Target != 0)
                    {
                        Click(CenterButton);
                        var box = World.Structure.Blocks[c.Target].Box;
                        for (int i = 0; i <= World.Structure.Blocks.Count + 4 && target != c.Target; i++)
                            PickTarget(ArenaControl.Screen(box.Center));
                        if (target != c.Target) throw new Exception("Bauziel nicht auswählbar");
                    }
                    else PickTarget(new Point(-1, -1));
                    Refresh();
                    var button = c.Kind == "collect"
                        ? ReachRows.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<Button>())
                            .First(b => b.Tag is Source s && s.Kind == c.Resource && (c.Target == 0 || s.Id == c.Target))
                        : new[] { HarvestButtons, BuildButtons, ToolButtons, TurnButtons }.SelectMany(p => p.Children.OfType<Button>())
                            .Single(b => Equals(b.Tag, c.Kind));
                    Click(button);
                }
                Step();
            }, Step);
            AxisSelect.SelectedIndex = 4; KeyEvent(Key.K, true); Step(); KeyEvent(Key.K, false);
            if (Animal.Joints[0] <= 0) throw new Exception("Manueller Greiferkanal");
            AxisSelect.SelectedIndex = 10; KeyEvent(Key.J, true); Step(); KeyEvent(Key.J, false);
            if (Animal.Joints[6] >= 0) throw new Exception("Manueller Stachelkanal");
            session.Reset(ConfigurationFile.Load(),1); ReloadSelectors(); AnimalSelect.SelectedIndex=0; ControlSelect.SelectedIndex=(int)Controller.Human; Refresh(); Click(CenterButton);
            AxisSelect.SelectedIndex=5;
            if(!BodySelectors.IsVisible || Animal.JointPositions().Length!=21) throw new Exception("Körperbedienung");
            Capture("Koerper-Start");
            var lehm=ReachRows.Children.OfType<Grid>().SelectMany(row=>row.Children.OfType<Button>()).First(b=>b.Tag is Source s && s.Kind=="lehm");
            if(!lehm.IsEnabled) throw new Exception("Lehm am Startgreifer");
            Click(lehm); Step();
            if(Animal.Stores!.Amount(0)<=0) throw new Exception("Kontaktaufnahme im Fenster");
            SetKey(Key.R,true); for(int i=0;i<24;i++) Step(); SetKey(Key.R,false);
            var positions=Animal.JointPositions();
            if(Math.Abs(positions[5])<.02) throw new Exception("Schulterbedienung");
            Capture("Koerper-Schulter");
            var craft=BuildButtons.Children.OfType<Button>().Single(b=>Equals(b.Tag,"craft"));
            Click(craft); Step();
            for(int i=0;i<100 && Animal.Job!=null;i++) Step();
            if(Animal.Held==null) throw new Exception("Fertigung im Körperfenster: "+Animal.Status);
            Capture("Koerper-Ziegel");
            EyeToggle.IsChecked=true; Overlay.IsChecked=true; Refresh();
            TouchSelect.SelectedIndex=5; Refresh();
            if(TouchLabel.Text?.Contains("Berührt")!=true || JointLabel.Text?.Contains("rad/s")!=true)
                throw new Exception("Körperdiagnose der klemmenden linken Backe");
            await eyeUpdate;
            if (eyeTick!=World.Tick || eyeSubject?.Animal!=selected || leftBitmap==null || rightBitmap==null)
                throw new Exception("Augenpaar in Pause");
            if(Program.CheckImages is {} folder)
            {
                leftBitmap.Save(System.IO.Path.Combine(folder,"Linkes-Auge.png"));
                rightBitmap.Save(System.IO.Path.Combine(folder,"Rechtes-Auge.png"));
                Capture("Augendiagnose");
            }
            long shown=eyeTick; Refresh(); await eyeUpdate;
            if(eyeTick!=shown) throw new Exception("Augentick in Pause");
            EyeResolution.SelectedIndex=0; EyeFov.Value=75; Refresh(); await eyeUpdate;
            if(leftBitmap?.PixelSize.Width!=160 || rightBitmap?.PixelSize.Width!=160 || eyeTick!=shown)
                throw new Exception("Auflösung im pausierten Zustand ändern");
            EyeResolution.SelectedIndex=1; EyeFov.Value=90; Refresh(); await eyeUpdate;
            Step(); await eyeUpdate;
            if(eyeTick!=shown+1) throw new Exception("Augenpaar nach Einzelschritt");
            AnimalSelect.SelectedIndex=1; await eyeUpdate;
            if(eyeSubject?.Animal!=1 || eyeTick!=World.Tick) throw new Exception("Augen des zweiten Tiers");
            EyeToggle.IsChecked=false; AnimalSelect.SelectedIndex=0; Refresh();
            if(leftBitmap!=null || rightBitmap!=null) throw new Exception("Vorschau ausblenden");
            Click(ToolButtons.Children.OfType<Button>().Single(b=>Equals(b.Tag,"drop"))); Step();
            if(Animal.Held!=null || World.Structure.Blocks.Count!=1) throw new Exception("Ablegen im Körperfenster");
            Click(FitButton); Capture("Koerper-Uebersicht");
            Click(RestartButton); if(Animal.Stores!.Amount(0)!=0) throw new Exception("Reset mit vier Lagern");
            Console.WriteLine("OK Desktop: neuer Körper, Kontaktaufnahme, Schulter, Übersicht und Reset.");
            Console.WriteLine("OK Desktop: Aktionsschaltflächen, Auswahllisten, Ziele, WASD, Einzelschritt, Tierwechsel, manuelle Gelenke.");
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); result = 1; }
        ((IClassicDesktopStyleApplicationLifetime)Application.Current!.ApplicationLifetime!).Shutdown(result);
    }

    private void CheckParameters(Action<Button> click)
    {
        string path = System.IO.Path.GetTempFileName();
        var originalPath = Program.ConfigPath;
        try
        {
            click(SettingsButton);
            var dialog = OwnedWindows.Single();
            var panel = (Grid)dialog.Content!;
            var fields = panel.Children.OfType<TextBox>().ToArray();
            var buttons = panel.Children.OfType<StackPanel>().Single().Children.OfType<Button>().ToArray();
            var config = Scenarios.DesktopMap();
            var rectangular = config with { Map = config.Map with { Width = 96 } };
            System.IO.File.WriteAllText(path, System.Text.Json.JsonSerializer.Serialize(rectangular, Definitions.Json));
            fields[0].Text = path;
            click(buttons[0]);
            int episode = World.Episode;
            click(buttons[1]);
            if (World.Episode != episode + 1 || World.Arena.Columns != 96 || World.Arena.Rows != 128)
                throw new Exception("Parametereditor und rechteckige Karte");
        }
        finally
        {
            Program.ConfigPath = originalPath;
            System.IO.File.Delete(path);
        }
    }

    private void Capture(string name)
    {
        if (Program.CheckImages == null) return;
        System.IO.Directory.CreateDirectory(Program.CheckImages);
        UpdateLayout();
        using var image = new Avalonia.Media.Imaging.RenderTargetBitmap(new((int)Bounds.Width, (int)Bounds.Height));
        image.Render(this);
        image.Save(System.IO.Path.Combine(Program.CheckImages, name + ".png"));
    }

    private void CheckCameraControls(Action<Button> click)
    {
        session.Reset(Scenarios.DesktopMap(), 1);
        Refresh(); click(CenterButton); Capture("Start");
        if (Program.CheckImages != null)
        {
            for (int tick = 0; tick < 22; tick++)
            {
                World.Submit(new(World.Episode, World.Tick, 0, new(Forward: .65)));
                World.Step();
            }
            Overlay.IsChecked = true;
            Refresh(); click(CenterButton);
            Point center = ArenaControl.Screen(new(Animal.Position, 0));
            var mouse = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
            ArenaControl.RaiseEvent(new PointerWheelEventArgs(ArenaControl, mouse, this,
                ArenaControl.TranslatePoint(center, this)!.Value, 0, new(), KeyModifiers.None, new Vector(0, 5)));
            Capture("Gang");
            Overlay.IsChecked = false;
            session.Reset(Scenarios.DesktopMap(), 1);
            Refresh(); click(CenterButton);
        }
        click(FitButton); Capture("Uebersicht");
        click(CenterButton);
        CheckPointerCamera();
        click(CenterButton);
        var a = Animal;
        var cell = new Cell((int)a.Position.X, (int)a.Position.Y, 0);
        var brick = World.Config.Product("brick", "Lehm");
        var ledge = World.Structure.Add(brick, new(cell, brick.Shape.X, brick.Shape.Y, brick.Shape.Z), 0);
        a.Height = ledge.Box.Top; a.SupportId = ledge.Id;
        var stone = World.Config.Product("brick", "Basalt");
        var doorCell = cell + new Cell(3, -2, 0);
        var door = World.Structure.Add(World.Config.Product("door", "Lehm"), new(doorCell, 1, 1, 2), 0);
        door.Open = true;
        foreach (int side in new[] { -1, 1 })
            for (int level = 0; level < 3; level++)
                World.Structure.Add(stone, new(new(doorCell.X + side, doorCell.Y, level * stone.Shape.Z),
                    stone.Shape.Y, stone.Shape.X, stone.Shape.Z), 0);
        var roof = World.Structure.Add(World.Config.Product("roof", "Basalt"), new(doorCell + new Cell(-1, 0, 2), 3, 1, 1), 0);
        a.Held = new Block(999, brick, new(default, brick.Shape.X, brick.Shape.Y, brick.Shape.Z), 0);
        Refresh();
        var roofPoint = ArenaControl.Screen(roof.Box.Center);
        PickTarget(roofPoint);
        if (target != roof.Id) throw new Exception("Dachauswahl");
        Capture("Aufbau");
        HideRoofs.IsChecked = true; Refresh();
        if (target != 0) throw new Exception("Ausgeblendetes Ziel");
        Capture("Dachschnitt");
        HideRoofs.IsChecked = false;
        session.Reset(Scenarios.DesktopMap(classic: true), 1);
        Refresh();
        if (target != 0 || Animal.Held != null || World.Structure.Blocks.Count != 0) throw new Exception("Reset der Zielauswahl");
    }

    private void CheckPointerCamera()
    {
        var pointer = new Pointer(Pointer.GetNextFreeId(), PointerType.Mouse, true);
        var middle = new PointerPointProperties(RawInputModifiers.MiddleMouseButton, PointerUpdateKind.MiddleButtonPressed);
        var at = new System.Numerics.Vector3(Animal.Position, 0);
        var neighbour = at + System.Numerics.Vector3.UnitX;
        Point anchor = ArenaControl.Screen(at);
        Point Root(Point p) => ArenaControl.TranslatePoint(p, this)!.Value;
        double Distance(Point a, Point b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
        double before = Distance(anchor, ArenaControl.Screen(neighbour));
        ArenaControl.RaiseEvent(new PointerWheelEventArgs(ArenaControl, pointer, this, Root(anchor), 0, new(), KeyModifiers.None, new Vector(0, 1)));
        if (Distance(anchor, ArenaControl.Screen(at)) > 1 || Distance(anchor, ArenaControl.Screen(neighbour)) < before * 1.15)
            throw new Exception($"Mausradzoom: Anker {anchor} -> {ArenaControl.Screen(at)}, 1 m {before} -> {Distance(ArenaControl.Screen(at), ArenaControl.Screen(neighbour))}");
        var to = new Point(anchor.X + 31, anchor.Y - 19);
        ArenaControl.RaiseEvent(new PointerPressedEventArgs(ArenaControl, pointer, this, Root(anchor), 1, middle, KeyModifiers.None, 1));
        ArenaControl.RaiseEvent(new PointerEventArgs(PointerMovedEvent, ArenaControl, pointer, this, Root(to), 2, middle, KeyModifiers.None));
        ArenaControl.RaiseEvent(new PointerReleasedEventArgs(ArenaControl, pointer, this, Root(to), 3, new(), KeyModifiers.None, MouseButton.Middle));
        if (Distance(to, ArenaControl.Screen(at)) > 1 || pointer.Captured != null)
            throw new Exception("Verschieben mit Mitteltaste");
    }

    private void CheckAdjacentBricks(Action<Button> click, Action step)
    {
        void Complete(Button button, string kind)
        {
            click(button);
            step();
            while (Animal.Job != null) step();
            if (Animal.Status.Kind != kind || Animal.Status.State != "succeeded")
                throw new Exception($"{kind}: {StatusLabel.Text}, {PlaceLabel.Text}");
        }
        var craft = BuildButtons.Children.OfType<Button>().Single(b => Equals(b.Tag, "craft"));
        var build = BuildButtons.Children.OfType<Button>().Single(b => Equals(b.Tag, "build"));
        session.Reset(Scenarios.DesktopMap(), 1);
        Refresh();
        Quantity.Value = 4;
        var clay = ReachRows.Children.OfType<Grid>().SelectMany(row => row.Children.OfType<Button>())
            .First(b => b.Tag is Source s && s.Kind == "lehm");
        Complete(clay, "collect");
        click(craft); step();
        if (Animal.Held == null || craft.IsEnabled) throw new Exception("Fertigung belegt sofort die Klaue");
        Capture("Fertigung");
        while (Animal.Job != null) step();
        var rotate = TurnButtons.Children.OfType<Button>().Single(b => Equals(b.Tag, "rotateZ"));
        Complete(rotate, "rotateZ");
        var firstBox = Animal.CarryBox();
        Complete(build, "build");
        if (World.Structure.Blocks.Values.Single().Box != firstBox) throw new Exception("Verbauen an der Klauenposition");
        Complete(craft, "craft");
        Complete(rotate, "rotateZ");
        if (build.IsEnabled || displayed!.Valid) throw new Exception("Belegte Klauenposition wird abgewiesen");
        keys.Add(Key.R);
        for (int i = 0; i < 100 && !build.IsEnabled; i++) step();
        keys.Remove(Key.R);
        if (!build.IsEnabled) throw new Exception("Klaue konnte zweiten Stein nicht positionieren");
        var secondBox = Animal.CarryBox();
        Complete(build, "build");
        var lower = World.Structure.Blocks.Values.Last();
        if (lower.Box != secondBox) throw new Exception("Zweiter Stein versetzt");
        Complete(craft, "craft");
        Complete(rotate, "rotateZ");
        void Hold(Key key, int ticks)
        {
            ArenaControl.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = key });
            for (int i = 0; i < ticks; i++) step();
            ArenaControl.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyUpEvent, Key = key });
            step();
        }
        Hold(Key.T, World.Config.Physics.Hz * 2);
        var stacked = secondBox with { At = secondBox.At with { Z = secondBox.Top } };
        if (displayed is not { Valid: true } || displayed.Box != stacked || !build.IsEnabled)
            throw new Exception($"Stapelhöhe beim Heben: {PlaceLabel.Text}");
        Hold(Key.T, World.Config.Physics.Hz / 3);
        if (Animal.CarryBox().At.Z <= secondBox.Top) throw new Exception("Klaue konnte die Auflage nicht verlassen");
        Hold(Key.G, World.Config.Physics.Hz);
        if (Animal.CarryBox() != stacked) throw new Exception("Stapelhöhe beim Senken");
        Complete(build, "build");
        var upper = World.Structure.Blocks.Values.Last();
        if (upper.Box != stacked || !World.Structure.Bonds.Any(f => f.A == upper.Id && f.B == lower.Id && f.Axis == 2))
            throw new Exception("Obere Steinlage nicht verbunden");
        Capture("Stapel");
        if (Program.CheckImages != null)
        {
            Complete(craft, "craft");
            keys.Add(Key.Q);
            for (int i = 0; i < 50; i++) step();
            keys.Remove(Key.Q);
            var drop = ToolButtons.Children.OfType<Button>().Single(b => Equals(b.Tag, "drop"));
            Complete(drop, "drop");
            Capture("Bauzustand");
        }
        PickTarget(ArenaControl.Screen(upper.Box.Center));
        var remove = BuildButtons.Children.OfType<Button>().Single(b => Equals(b.Tag, "dismantle"));
        Complete(remove, "dismantle");
        bool stoodOnRow = false;
        ArenaControl.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyDownEvent, Key = Key.W });
        for (int tick = 0; tick < 3 * World.Config.Physics.Hz; tick++)
        {
            step();
            stoodOnRow |= Animal.SupportId == lower.Id && Animal.Height == lower.Box.Top;
        }
        ArenaControl.RaiseEvent(new KeyEventArgs { RoutedEvent = KeyUpEvent, Key = Key.W });
        if (!stoodOnRow || Animal.Position.X <= secondBox.At.X + secondBox.W + Animal.Radius || Animal.Height != 0)
            throw new Exception($"Reihe mit W übersteigen: x={Animal.Position.X}, z={Animal.Height}");
        session.Reset(Scenarios.DesktopMap(classic: true), 1);
        Refresh();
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
