using System.Collections.Immutable;
using System.Numerics;
using CritterWars.World;

namespace CritterWars.Rendering3D;

public enum ObjectKind { Ground, Block, Animal, Source, Depot, Held }
public readonly record struct ObjectId(ObjectKind Kind, int Id);
public readonly record struct StaticBody(ObjectId Id, Vector3 Center, Vector3 Size, string Color,
    string Form, bool Open = false, bool Loose = false, bool Stressed = false, PartOrientation? Orientation = null, Quaternion? Rotation=null);
public sealed record AnimalPose(int Id, Vector3 Base, Vector2 Facing, float Radius, float Size, float Reach,
    int Stand, float Swing, ImmutableArray<FootPose> Feet, ImmutableArray<double> Joints,
    ImmutableArray<Vector2> Tips, int Grip, StaticBody? Held, ImmutableArray<BodySegment> Segments=default)
{
    public ImmutableArray<Vector3> SkinContacts { get; init; } = [];
    public EyeSettings Optics { get; init; } = EyeSettings.Default;
}
public sealed record SceneSnapshot(int Episode, long Tick, Vector2 Extent, ImmutableArray<StaticBody> Blocks,
    ImmutableArray<StaticBody> Sites, ImmutableArray<AnimalPose> Animals, ImmutableArray<Vector3> Contacts,
    Placement? Preview, int Selected, bool Diagnostics = false);

// Capture under the session gate. Everything passed across that boundary is immutable.
public sealed class SceneReader
{
    private Simulation? previous;
    private (int,int) heldIds;
    private long blockRevision = -1, siteRevision = -1, stressRevision = -1;
    private ImmutableArray<StaticBody> blocks, sites;
    private ImmutableArray<Vector3> contacts;
    public SceneSnapshot Capture(Simulation world, int selected, Placement? preview, bool diagnostics, EyeSettings? optics=null)
    {
        if (previous != world)
        {
            previous = world;
            blockRevision = siteRevision = stressRevision = -1;
        }
        StaticBody BlockBody(Block b, ObjectKind kind) => new(new(kind, b.Id), b.PhysicalPose?.Center??b.Box.Center,
            b.PhysicalPose?.Size??new(b.Box.W, b.Box.D, b.Box.H), world.Config.Materials.GetValueOrDefault(b.Product.Ingredients.Keys.First())?.Color??world.Config.Foods[b.Product.Ingredients.Keys.First()].Color,
            b.Product.Template, b.Open, b.Loose, diagnostics && b.Stress > b.Product.Strength * .6, b.Orientation,b.PhysicalPose?.Rotation);
        long stress = diagnostics ? world.Structure.Rebuilds : -1;
        var heldNow=(world.Animals[0].Held?.Id??-1,world.Animals[1].Held?.Id??-1);
        if (blockRevision != world.Structure.Revision || stressRevision != stress || heldIds!=heldNow)
        {
            heldIds=heldNow;
            blocks = world.Structure.Blocks.Values.Where(b=>b.PhysicalPose==null || !world.Animals.Any(a=>a.Held==b)).Select(b => BlockBody(b, ObjectKind.Block)).ToImmutableArray();
            contacts = diagnostics ? world.Structure.Bonds.Select(f => f.Center).ToImmutableArray() : [];
            blockRevision = world.Structure.Revision;
            stressRevision = stress;
        }
        if (siteRevision != world.Sources.Revision)
        {
            var builder = ImmutableArray.CreateBuilder<StaticBody>();
            foreach (var d in world.Depots)
                builder.Add(new(new(ObjectKind.Depot, d.Id), new(d.Area.Center.X, d.Area.Center.Y, .009f),
                    new(d.Area.W, d.Area.D, .018f), "#50766A", "depot"));
            foreach (var s in world.Sources.Where(s => s.Quantity > 0))
            {
                bool stone = world.Config.Materials.TryGetValue(s.Kind, out var m);
                builder.Add(new(new(ObjectKind.Source, s.Id), new(s.Position, stone ? .18f : .22f),
                    stone ? new(.54f, .43f, .36f) : new(.47f, .47f, .44f),
                    stone ? m!.Color : world.Config.Foods[s.Kind].Color, stone ? "ore" : "food"));
            }
            sites = builder.ToImmutable();
            siteRevision = world.Sources.Revision;
        }
        AnimalPose Pose(Scorpion a)
        {
            var tips = ImmutableArray.Create(a.ToolPoint(0), a.ToolPoint(1), a.ToolPoint(2));
            StaticBody? held = a.Held is { } b ? BlockBody(b, ObjectKind.Held) with
            {
                Center = b.PhysicalPose?.Center??a.CarryBox().Center
            } : null;
            return new(a.Id, new(a.Position, (float)a.Height), a.Facing, (float)a.Radius, (float)a.Profile.Size,
                (float)a.Reach, a.Stand, (float)a.Swing, [.. world.Feet(a)], [.. a.Joints], tips, a.Grip, held,[..a.PhysicalSegments()])
                { SkinContacts = diagnostics ? [..a.ContactMarkers()] : [],
                  Optics = a.Id==selected && optics!=null ? optics : EyeSettings.Default };
        }
        return new(world.Episode, world.Tick, new(world.Arena.Columns, world.Arena.Rows), blocks, sites,
            world.Animals.Select(Pose).ToImmutableArray(), contacts, preview, selected, diagnostics);
    }
}
