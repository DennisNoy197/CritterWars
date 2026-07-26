using System;
using System.Collections.Generic;
using Avalonia.Media;
using CritterWars.Models;

using AColor = Avalonia.Media.Color;
using APoint = Avalonia.Point;
using ARect = Avalonia.Rect;

namespace CritterWars.Rendering;

public sealed class ArenaRenderer
{
    private static readonly IBrush BackgroundBrush = new SolidColorBrush(AColor.FromRgb(18, 20, 24));
    private static readonly IBrush FloorBrush = new SolidColorBrush(AColor.FromRgb(45, 64, 52));
    private static readonly IBrush WallBrush = new SolidColorBrush(AColor.FromRgb(72, 76, 86));
    private static readonly IBrush TeamBlueBrush = new SolidColorBrush(AColor.FromRgb(45, 145, 230));
    private static readonly IBrush TeamRedBrush = new SolidColorBrush(AColor.FromRgb(225, 65, 65));
    private static readonly IBrush TeamGreenBrush = new SolidColorBrush(AColor.FromRgb(70, 190, 105));
    private static readonly IBrush TeamYellowBrush = new SolidColorBrush(AColor.FromRgb(235, 190, 55));
    private static readonly IBrush EnergyBrush = new SolidColorBrush(AColor.FromRgb(255, 215, 55));
    private static readonly Pen GridPen = new(new SolidColorBrush(AColor.FromArgb(65, 255, 255, 255)), 1.0);
    private static readonly Pen ItemOutlinePen = new(new SolidColorBrush(AColor.FromRgb(80, 55, 5)), 2.0);
    private static readonly Pen CreatureOutlinePen = new( new SolidColorBrush(AColor.FromRgb(15, 15, 18)), 2.0);

    public void Render(DrawingContext context, Arena arena, IReadOnlyList<Creature> creatures, IReadOnlyList<Item> items, ARect viewport)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(arena);
        ArgumentNullException.ThrowIfNull(creatures);
        ArgumentNullException.ThrowIfNull(items);

        // Gesamten Zeichenbereich löschen.
        context.DrawRectangle(BackgroundBrush, null, viewport);

        if ( viewport.Width <= 0 || viewport.Height <= 0 || arena.Columns <= 0 || arena.Rows <= 0)return;

        ArenaTransform transform = CalculateTransform( arena, viewport);

        DrawTiles(context, arena, transform);
        DrawItems(context, items, transform);
        DrawCreatures(context, arena, creatures, transform);
    }

    private static ArenaTransform CalculateTransform(Arena arena, ARect viewport)
    {
        double worldWidth = arena.Columns * arena.TileSize;
        double worldHeight = arena.Rows * arena.TileSize;

        double horizontalScale = viewport.Width / worldWidth;
        double verticalScale = viewport.Height / worldHeight;

        // Das Seitenverhältnis der Arena bleibt erhalten.
        double scale = Math.Min(horizontalScale, verticalScale);

        double renderedWidth = worldWidth * scale;
        double renderedHeight = worldHeight * scale;

        // Arena mittig im Control positionieren.
        double offsetX = viewport.X + (viewport.Width - renderedWidth) / 2.0;
        double offsetY = viewport.Y + (viewport.Height - renderedHeight) / 2.0;

        return new ArenaTransform( Scale: scale, OffsetX: offsetX, OffsetY: offsetY);
    }

    private static void DrawTiles( DrawingContext context, Arena arena, ArenaTransform transform)
    {
        double renderedTileSize = arena.TileSize * transform.Scale;

        for (int row = 0; row < arena.Rows; row++)
        {
            for (int column = 0; column < arena.Columns; column++)
            {
                double x = transform.OffsetX + column * renderedTileSize;

                double y = transform.OffsetY + row * renderedTileSize;

                var tileRectangle = new ARect( x, y, renderedTileSize, renderedTileSize);

                IBrush brush = arena.IsWalkable(column, row) ? FloorBrush : WallBrush;

                context.DrawRectangle( brush, GridPen, tileRectangle);
            }
        }
    }


    private static void DrawItems(DrawingContext context, IReadOnlyList<Item> items, ArenaTransform transform)
    {
        foreach (Item item in items)
        {
            APoint center = WorldToScreen(item.Position.X, item.Position.Y, transform);
            double radius = item.Radius * transform.Scale;
            context.DrawEllipse(EnergyBrush, ItemOutlinePen, center, radius, radius);
        }
    }

    private static void DrawCreatures(DrawingContext context, Arena arena, IReadOnlyList<Creature> creatures, ArenaTransform transform)
    {
        foreach (Creature creature in creatures)
        {
            DrawCreature(context, arena, creature, transform);
        }
    }

    private static void DrawCreature(DrawingContext context, Arena arena, Creature creature, ArenaTransform transform)
    {
        APoint center = WorldToScreen(creature.Position.X, creature.Position.Y, transform);

        double angle = creature.Rotation;

        double forwardX = Math.Cos(angle);
        double forwardY = Math.Sin(angle);

        // Senkrechter Vektor zur Bewegungsrichtung.
        double sideX = -forwardY;
        double sideY = forwardX;

        double tileSize = arena.TileSize * transform.Scale;
        double creatureLength = tileSize * 0.80;
        double creatureWidth = tileSize * 0.48;

        // Die Spitze liegt deutlich weiter vor dem Mittelpunkt
        // als die Rückseite dahinter.
        APoint tip = new(center.X + forwardX * creatureLength * 0.65, center.Y + forwardY * creatureLength * 0.65);
        APoint rearCenter = new(center.X - forwardX * creatureLength * 0.35, center.Y - forwardY * creatureLength * 0.35);
        APoint rearLeft = new(rearCenter.X + sideX * creatureWidth * 0.5, rearCenter.Y + sideY * creatureWidth * 0.5);
        APoint rearRight = new(rearCenter.X - sideX * creatureWidth * 0.5, rearCenter.Y - sideY * creatureWidth * 0.5);

        StreamGeometry triangleGeometry = CreateTriangleGeometry( tip, rearLeft, rearRight);

        context.DrawGeometry(GetTeamBrush(creature.TeamId), CreatureOutlinePen, triangleGeometry);
    }

    private static StreamGeometry CreateTriangleGeometry( APoint tip, APoint rearLeft, APoint rearRight)
    {
        var geometry = new StreamGeometry();

        using StreamGeometryContext geometryContext = geometry.Open();

        geometryContext.BeginFigure( tip, isFilled: true);
        geometryContext.LineTo(rearLeft);
        geometryContext.LineTo(rearRight);
        geometryContext.EndFigure(isClosed: true);

        return geometry;
    }

    private static APoint WorldToScreen(double worldX, double worldY, ArenaTransform transform)
    {
        return new APoint(transform.OffsetX + worldX * transform.Scale, transform.OffsetY + worldY * transform.Scale);
    }

    private static IBrush GetTeamBrush(int teamId)
    {
        return teamId switch
        {
            0 => TeamBlueBrush,
            1 => TeamRedBrush,
            2 => TeamGreenBrush,
            3 => TeamYellowBrush,
            _ => TeamBlueBrush
        };
    }

    private readonly record struct ArenaTransform(double Scale, double OffsetX, double OffsetY);
}