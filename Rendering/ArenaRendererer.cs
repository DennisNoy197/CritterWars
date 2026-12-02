using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Media;
using CritterWars.Models;

namespace CritterWars.Rendering;

public sealed class ArenaRenderer
{
    private readonly Dictionary<string, IBrush> colors = [];
    private IBrush Brush(string hex)
    {
        if (!colors.TryGetValue(hex, out var brush)) colors.Add(hex, brush = new SolidColorBrush(Color.Parse(hex)));
        return brush;
    }
    private static (double Scale, Point Origin) Transform(Arena a, Rect r)
    {
        double s = Math.Min(r.Width / a.WorldWidth, r.Height / a.WorldHeight);
        return (s, new((r.Width - a.WorldWidth * s) / 2, (r.Height - a.WorldHeight * s) / 2));
    }
    public Point MapPoint(Arena a, Rect r, Point point)
    {
        var (s, o) = Transform(a, r); return new((point.X - o.X) / s, (point.Y - o.Y) / s);
    }
    public void Render(DrawingContext ctx, Simulation world, Rect viewport, int selected, int target, string template, Placement? preview, bool overlay)
    {
        var arena = world.Arena; var (s, o) = Transform(arena, viewport);
        if (s <= 0) return;
        Point P(double x, double y) => new(o.X + x * s, o.Y + y * s);
        Rect Box(Box3 b, double shift = 0) => new(P(b.At.X, b.At.Y - shift), new Size(b.W * s, b.D * s));
        Pen Pen(string color, double width = 1) => new(Brush(color), width);
        void Line(string col, double x, double y, double u, double v, double width = 1) => ctx.DrawLine(Pen(col, width), P(x, y), P(u, v));
        void Text(string value, Point at, string col, double size) => ctx.DrawText(new FormattedText(value, CultureInfo.InvariantCulture,
            FlowDirection.LeftToRight, Typeface.Default, size, Brush(col)), at);
        ctx.DrawRectangle(Brush("#283631"), null, new Rect(o, new Size(arena.WorldWidth * s, arena.WorldHeight * s)));
        for (int x = 0; x <= arena.Columns; x++) Line("#39483E", x, 0, x, arena.Rows);
        for (int y = 0; y <= arena.Rows; y++) Line("#39483E", 0, y, arena.Columns, y);
        foreach (var d in world.Depots)
        {
            ctx.DrawRectangle(Brush("#374842"), Pen("#8CADA3"), Box(d.Area));
            Text("L" + (d.Id + 1), Box(d.Area).TopLeft, "#CCE0D5", Math.Max(9, s * .4));
        }
        var animal = world.Animals[selected];
        double radiusSquared = animal.Reach * animal.Reach - animal.Height * animal.Height;
        if (radiusSquared > 0)
        {
            double radius = Math.Sqrt(radiusSquared) * s;
            ctx.DrawEllipse(Brush("#126ACBD2"), Pen("#829EDDD8"), P(animal.Position.X, animal.Position.Y), radius, radius);
        }
        foreach (var source in world.Sources.Where(v => v.Quantity > 0))
        {
            var p = P(source.Position.X, source.Position.Y);
            if (world.Config.Materials.TryGetValue(source.Kind, out var m))
            {
                ctx.DrawRectangle(Brush(m.Color), Pen("#222C28"), new Rect(p.X - .26 * s, p.Y - .22 * s, .52 * s, .44 * s), 3, 3);
                ctx.DrawLine(Pen("#DFD5BD"), p, new(p.X + .19 * s, p.Y - .14 * s));
            }
            else ctx.DrawEllipse(Brush(world.Config.Foods[source.Kind].Color), Pen("#202B23"), p, s * .21, s * .21);
        }
        foreach (var b in world.Structure.Blocks.Values.OrderBy(b => b.Box.Top).ThenBy(b => b.Id))
        {
            string color = world.Config.Materials[b.Product.Ingredients.Keys.First()].Color;
            double shift = Math.Min(.38, b.Box.Top * .09);
            ctx.DrawRectangle(Brush("#161D1D"), null, Box(b.Box));
            var face = Box(b.Box, shift);
            ctx.DrawRectangle(b.Open ? Brush("#39483E") : Brush(color), Pen(b.Id == target ? "#FFFFFF" : overlay && b.Stress > b.Product.Strength * .6 ? "#FB5E51" : "#192021", b.Id == target ? 3 : 1), face);
            string label = b.Product.Template switch { "door" => b.Open ? "↔" : "T", "roof" => "D", _ => "" };
            Text(label + b.Box.Top, face.TopLeft, "#172220", Math.Max(9, s * .42));
        }
        if (overlay)
            foreach (var f in world.Structure.Bonds) ctx.DrawEllipse(Brush("#76DCEC"), null, P(f.Center.X, f.Center.Y), 3, 3);
        foreach (var a in world.Animals)
        {
            double x = a.Position.X, y = a.Position.Y, angle = a.Heading, size = a.Profile.Size;
            Point Relative(double front, double side) => P(x + size * (Math.Cos(angle) * front - Math.Sin(angle) * side),
                y + size * (Math.Sin(angle) * front + Math.Cos(angle) * side));
            var team = a.Id == 0 ? "#6ACBD2" : "#EB9A75";
            for (int side = -1; side <= 1; side += 2)
                for (int i = -1; i <= 1; i++)
                {
                    bool stance = (side == -1 ? i != 0 : i == 0) == (a.Stand == 0);
                    int group = stance ? a.Stand : 1 - a.Stand;
                    double phase = a.FootReach[group] + (stance ? 0 : .19 * Math.Sin(a.Swing * Math.PI));
                    var knee = Relative(i * .33 + phase, side * .56);
                    var pen = Pen(stance ? team : "#738A82", Math.Max(1, s * .075));
                    ctx.DrawLine(pen, Relative(i * .22, side * .14), knee);
                    ctx.DrawLine(pen, knee, Relative(i * .48 + phase, side * .73));
                }
            ctx.DrawEllipse(Brush(team), Pen("#19342F", 2), P(x, y), s * a.Radius, s * a.Radius);
            for (int tool = 0; tool < 3; tool++)
            {
                var tip = a.ToolPoint(tool); var end = P(tip.X, tip.Y);
                var joint = Relative(tool == 2 ? -.8 : .53, tool == 2 ? -.28 : tool == 0 ? -.64 : .64);
                var pen = Pen(tool == 2 ? "#D6C67E" : team, Math.Max(1, s * .085));
                ctx.DrawLine(pen, Relative(tool == 2 ? -.23 : .14, 0), joint); ctx.DrawLine(pen, joint, end);
                if (tool != 2)
                {
                    double opening = (1 - a.Joints[tool * 3 + 2]) * .11 + .04;
                    ctx.DrawLine(pen, end, new(end.X + s * .19 * Math.Cos(angle + .4), end.Y + s * .19 * Math.Sin(angle + .4) - s * opening));
                    ctx.DrawLine(pen, end, new(end.X + s * .19 * Math.Cos(angle - .4), end.Y + s * .19 * Math.Sin(angle - .4) + s * opening));
                }
                if (a.Held != null && a.Grip == tool) ctx.DrawRectangle(Brush("#CFA87F"), pen, new Rect(end, new Size(.45 * s, .25 * s)));
            }
            if (selected == a.Id) ctx.DrawEllipse(null, Pen("#F0EDC3"), P(x, y), s * (a.Radius + .18), s * (a.Radius + .18));
        }
        var anchor = world.AnchorFor(world.Animals[selected], template);
        ctx.DrawRectangle(null, Pen("#F5D26E", 2), Box(anchor.Box));
        if (preview is { Valid: true }) ctx.DrawRectangle(Brush("#444DDCA6"), Pen("#79F3C3", 2), Box(preview.Box, .13));
        foreach (var (source, _) in world.SourcesInReach(animal))
            Text("#" + source.Id, P(source.Position.X + .3, source.Position.Y - .55), "#F1F6ED", Math.Clamp(s * .42, 11, 16));
        Text("↑ N", P(.3, .2), "#C7DACF", 14);
    }
}
