using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CritterWars.Models;
using CritterWars.Rendering;

namespace CritterWars.Views.Controls;

public sealed class ArenaView : Control
{
    private readonly ArenaRenderer renderer = new();
    public Simulation? World;
    public object SimulationGate = new();
    public int Selected, Target;
    public string Template = "brick";
    public Placement? Preview;
    public bool Overlay;
    public ArenaView() { Focusable = true; ClipToBounds = true; }
    public Point MapPoint(Point point) => renderer.MapPoint(World!.Arena, new Rect(Bounds.Size), point);
    public override void Render(DrawingContext context)
    {
        lock (SimulationGate)
            if (World != null) renderer.Render(context, World, new Rect(Bounds.Size), Selected, Target, Template, Preview, Overlay);
    }
}
