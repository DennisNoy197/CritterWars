using System;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CritterWars.Rendering3D;
using CritterWars.World;

namespace CritterWars.Views.Controls;

public sealed class ArenaView : Control
{
    private readonly ArenaRenderer renderer = new();
    private readonly SceneReader reader = new();
    private SceneSnapshot? scene;
    internal SceneSnapshot? Snapshot => scene;
    private WriteableBitmap? bitmap;
    private Point? drag, previousClick;
    private ObjectId? picked;
    private bool grid = true, hideRoofs;
    private Camera Camera => renderer.Camera;
    public ArenaView()
    {
        Focusable = true; ClipToBounds = true;
        PointerWheelChanged += (_, e) =>
        {
            Camera.Zoom(Pixel(e.GetPosition(this)), (float)e.Delta.Y);
            previousClick = null;
            InvalidateVisual(); e.Handled = true;
        };
        PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsMiddleButtonPressed) return;
            drag = e.GetPosition(this); e.Pointer.Capture(this); e.Handled = true;
        };
        PointerMoved += (_, e) =>
        {
            if (drag is not { } from) return;
            var to = e.GetPosition(this); Camera.Pan(Pixel(from), Pixel(to));
            drag = to; previousClick = null; InvalidateVisual();
        };
        PointerReleased += (_, e) =>
        {
            if (drag == null || e.GetCurrentPoint(this).Properties.IsMiddleButtonPressed) return;
            drag = null; e.Pointer.Capture(null);
        };
        PointerCaptureLost += (_, _) => drag = null;
        SizeChanged += (_, _) => { ResizeCamera(); previousClick = null; };
    }
    private void ResizeCamera() => Camera.Resize((int)Math.Round(Bounds.Width), (int)Math.Round(Bounds.Height));
    private static Vector2 Pixel(Point p) => new((float)p.X, (float)p.Y);
    public Point Screen(Vector3 p) { var q = Camera.Project(p); return new(q.X, q.Y); }
    // Called while the host owns its simulation gate; drawing and picking use only this copy.
    public void Update(Simulation world, int selected, Placement? preview, bool diagnostics, bool showGrid, bool cut, EyeSettings? optics=null)
    {
        bool recenter = scene == null || scene.Episode != world.Episode || scene.Selected != selected;
        scene = reader.Capture(world, selected, preview, diagnostics,optics);
        grid = showGrid; hideRoofs = cut;
        if (recenter) { picked = null; previousClick = null; Center(); }
        if (picked is { Kind: ObjectKind.Block } block && (!world.Structure.Blocks.TryGetValue(block.Id, out var b) ||
            cut && b.Product.Template == "roof")) picked = null;
        if (picked is { Kind: ObjectKind.Source } source && !scene.Sites.Any(s => s.Id == source)) picked = null;
        if (picked is { Kind: ObjectKind.Held } held && !scene.Animals.Any(a => a.Held?.Id == held)) picked = null;
        InvalidateVisual();
    }
    public int TargetBlock => picked is { Kind: ObjectKind.Block } b ? b.Id : 0;
    public void Pick(Point point)
    {
        if (scene == null) return;
        var hits = renderer.Pick(scene, Pixel(point), hideRoofs).Where(h => h.Object.Kind != ObjectKind.Ground).ToArray();
        int last = previousClick is { } click && Vector2.DistanceSquared(Pixel(click), Pixel(point)) < 9 ? Array.FindIndex(hits, h => h.Object == picked) : -1;
        picked = hits.Length == 0 ? null : hits[(last + 1) % hits.Length].Object;
        previousClick = point; InvalidateVisual();
    }
    public void Center()
    {
        if (scene == null) return;
        Camera.Center(scene.Animals[scene.Selected].Base); previousClick = null; InvalidateVisual();
    }
    public void Overview()
    {
        if (scene == null) return;
        renderer.Overview(scene); previousClick = null; InvalidateVisual();
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        bitmap?.Dispose(); bitmap = null;
        base.OnDetachedFromVisualTree(e);
    }
    public override void Render(DrawingContext context)
    {
        if (scene == null || !Camera.Ready) return;
        var frame = renderer.Render(scene, new(grid, hideRoofs, picked));
        var size = new PixelSize(frame.Width, frame.Height);
        if (bitmap == null || bitmap.PixelSize != size)
        {
            bitmap?.Dispose();
            bitmap = new(size, new(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
        }
        using (var buffer = bitmap.Lock())
        {
            if (buffer.RowBytes == frame.Width * 4) Marshal.Copy(frame.Pixels, 0, buffer.Address, frame.Pixels.Length);
            else for (int y = 0; y < frame.Height; y++) Marshal.Copy(frame.Pixels, y * frame.Width,
                buffer.Address + y * buffer.RowBytes, frame.Width);
        }
        context.DrawImage(bitmap, new Rect(Bounds.Size));
        void Label(string value, Point p, bool backdrop = false)
        {
            var text = new FormattedText(value, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 12, Brushes.Ivory);
            if (backdrop) context.DrawRectangle(Brushes.DarkSlateGray, null, new Rect(p.X - 3, p.Y - 1, text.Width + 6, text.Height + 2));
            context.DrawText(text, p);
        }
        var animal = scene.Animals[scene.Selected];
        foreach (var site in scene.Sites)
        {
            if (site.Id.Kind != ObjectKind.Depot && (Camera.Scale < 10 ||
                Vector3.Distance(new(site.Center.X, site.Center.Y, 0), animal.Base) > animal.Reach)) continue;
            var projected = Camera.Project(site.Center + Vector3.UnitZ * (site.Size.Z * .5f + .02f));
            var at = new Point(projected.X + 3, projected.Y - 13);
            if (frame.VisibleAt(projected, 1.5f / Camera.Scale)) Label(site.Id.Kind == ObjectKind.Depot ? $"L{site.Id.Id + 1}" : $"#{site.Id.Id}", at);
        }
        if (picked is { } id)
        {
            Vector3? center = id.Kind switch
            {
                ObjectKind.Block => scene.Blocks.First(b => b.Id == id).Center,
                ObjectKind.Animal => scene.Animals[id.Id].Base + Vector3.UnitZ * .35f,
                ObjectKind.Held => scene.Animals.First(a => a.Held?.Id == id).Held?.Center,
                _ => scene.Sites.First(s => s.Id == id).Center
            };
            string type = id.Kind switch
            {
                ObjectKind.Block => "Bauteil",
                ObjectKind.Held => "Gehaltenes Teil",
                ObjectKind.Source => "Quelle",
                ObjectKind.Animal => "Skorpion",
                _ => "Lager"
            };
            int number = id.Kind is ObjectKind.Animal or ObjectKind.Depot ? id.Id + 1 : id.Id;
            if (center is { } position && Screen(position) is var mark && new Rect(Bounds.Size).Contains(mark))
            {
                // Screen overlay identifies the selected object even when cycling to a hidden one.
                context.DrawEllipse(null, new Pen(Brushes.Gold, 1.5), mark, 5, 5);
                Label($"{type} #{number}", new(mark.X + 8, mark.Y - 16), true);
            }
        }
        var pen = new Pen(Brushes.Ivory, 1.5);
        // Directions projected onto the ground. The scale bar follows +X.
        Point origin = new(19, 31), north = new(42, 15), east = new(42, 47);
        context.DrawLine(pen, origin, north); context.DrawLine(pen, origin, east);
        Label("N", new(north.X + 3, north.Y - 8)); Label("X", new(east.X + 3, east.Y - 8));
        float meters = Camera.Scale < 5 ? 10 : Camera.Scale < 15 ? 5 : 1;
        Point start = new(18, Bounds.Height - 27);
        Point end = new(start.X + .7071 * meters * Camera.Scale, start.Y + .5 * meters * Camera.Scale);
        // Place the bar above the bottom margin at high zoom.
        start = new(start.X, start.Y - (end.Y - start.Y)); end = new(end.X, Bounds.Height - 27);
        context.DrawLine(pen, start, end); Label($"{meters} m", new(end.X + 5, end.Y - 8));
    }
}
