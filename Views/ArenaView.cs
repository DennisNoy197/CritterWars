using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using CritterWars.Models;
using CritterWars.Rendering;


namespace CritterWars.Views.Controls;

public sealed class ArenaView : Control
{
    static ArenaView()
    {
        // Ändert sich die Arena oder die Listenreferenz,
        // wird das Control automatisch neu gezeichnet.
        AffectsRender<ArenaView>(ArenaProperty, CreaturesProperty, ItemsProperty);
    }

    public ArenaView()
    {
        ClipToBounds = true;

        // Wird später für Tastatureingaben benötigt.
        Focusable = true;
    }



    public static readonly StyledProperty<Arena?> ArenaProperty = AvaloniaProperty.Register<ArenaView, Arena?>(nameof(Arena));
    public static readonly StyledProperty<IReadOnlyList<Creature>?> CreaturesProperty = AvaloniaProperty.Register<ArenaView, IReadOnlyList<Creature>?>(nameof(Creatures));
    public static readonly StyledProperty<IReadOnlyList<Item>?> ItemsProperty = AvaloniaProperty.Register<ArenaView, IReadOnlyList<Item>?>(nameof(Items));
    private readonly ArenaRenderer _renderer = new();



    public IReadOnlyList<Item>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }
    
    public Arena? Arena
    {
        get => GetValue(ArenaProperty);
        set => SetValue(ArenaProperty, value);
    }

    public IReadOnlyList<Creature>? Creatures
    {
        get => GetValue(CreaturesProperty);
        set => SetValue(CreaturesProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (Arena is null)
        {
            context.DrawRectangle( Brushes.Black, null, new Rect(Bounds.Size));
            return;
        }

        _renderer.Render(context, Arena, Creatures ?? [], Items ?? [], new Rect(Bounds.Size));
    }

    /// <summary>
    /// Fordert eine Neuzeichnung der Arena an.
    /// Wird später nach einem Simulationsschritt aufgerufen.
    /// </summary>
    public void RequestRedraw()
    {
        InvalidateVisual();
    }
}