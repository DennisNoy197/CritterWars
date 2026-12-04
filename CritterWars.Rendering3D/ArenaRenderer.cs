using System.Collections.Immutable;
using System.Numerics;
using CritterWars.World;

namespace CritterWars.Rendering3D;

public readonly record struct Hit(ObjectId Object, Vector3 Point, Vector3 Normal, float Distance);
public readonly record struct ViewOptions(bool Grid = true, bool HideRoofs = false, ObjectId? Target = null);

public sealed partial class ArenaRenderer
{
    private sealed record Sector(Vector3 Center, Vector3 Half, Model[] Models);
    private sealed class ModelIndex
    {
        private ImmutableArray<StaticBody> previous;
        private Dictionary<StaticBody, Model> cache = [];
        public Sector[] Sectors { get; private set; } = [];
        public void Update(ImmutableArray<StaticBody> bodies)
        {
            if (previous == bodies) return;
            var next = new Dictionary<StaticBody, Model>(bodies.Length);
            foreach (var b in bodies) next[b] = cache.TryGetValue(b, out var model) ? model : ModelBuilder.Static(b);
            Sectors = next.Values.GroupBy(m => ((int)m.Center.X / 8, (int)m.Center.Y / 8)).Select(group =>
            {
                var items = group.ToArray();
                var min = items[0].Min; var max = items[0].Max;
                foreach (var m in items) { min = Vector3.Min(min, m.Min); max = Vector3.Max(max, m.Max); }
                return new Sector((min + max) / 2, (max - min) / 2, items);
            }).ToArray();
            previous = bodies; cache = next;
        }
    }
    private ModelIndex blocks = new(), sites = new();
    private Model[] animals = [];
    private readonly Dictionary<int, (AnimalPose Pose, Model Model)> animalModels = [];
    private static bool SameGeometry(AnimalPose a, AnimalPose b) =>
        a.Optics == b.Optics && a.Segments.AsSpan().SequenceEqual(b.Segments.AsSpan()) && a.Base == b.Base && a.Facing == b.Facing && a.Size == b.Size && a.Radius == b.Radius &&
        a.Grip == b.Grip && a.Held?.Center == b.Held?.Center && a.Held?.Size == b.Held?.Size && a.Stand == b.Stand && a.Swing == b.Swing && a.Feet.AsSpan().SequenceEqual(b.Feet.AsSpan()) &&
        a.Joints.AsSpan().SequenceEqual(b.Joints.AsSpan()) &&
        a.Tips.AsSpan().SequenceEqual(b.Tips.AsSpan());
    private SceneSnapshot? prepared;
    public FrameBuffer Frame { get; } = new();
    public Camera Camera { get; } = new();
    public float UpperBound { get; private set; }

    public void Prepare(SceneSnapshot scene)
    {
        if (ReferenceEquals(prepared, scene)) return;
        if (prepared?.Episode != scene.Episode) { blocks = new(); sites = new(); animalModels.Clear(); }
        blocks.Update(scene.Blocks); sites.Update(scene.Sites);
        List<Model> dynamic = [];
        foreach (var a in scene.Animals)
        {
            if (!animalModels.TryGetValue(a.Id, out var cached) || !SameGeometry(cached.Pose, a))
                animalModels[a.Id] = cached = (a, ModelBuilder.Animal(a));
            dynamic.Add(cached.Model);
            if (a.Held is { } held) dynamic.Add(ModelBuilder.Static(held));
        }
        animals = dynamic.ToArray();
        UpperBound = Math.Max(animals.Max(m => m.Max.Z), blocks.Sectors.Select(s => s.Center.Z + s.Half.Z).DefaultIfEmpty().Max());
        prepared = scene;
    }
    public void Overview(SceneSnapshot scene)
    {
        Prepare(scene);
        Camera.Fit(new(scene.Extent, UpperBound));
    }
    private IEnumerable<Model> Visible(bool hideRoofs, Vector2? pixel = null)
    {
        bool Relevant(Vector3 c, Vector3 half)
        {
            if (!Camera.Visible(c, half)) return false;
            if (pixel is not { } p) return true;
            var q = Camera.Project(c);
            return Math.Abs(q.X - p.X) <= .708f * (half.X + half.Y) * Camera.Scale + .01f &&
                   Math.Abs(q.Y - p.Y) <= (.5f * (half.X + half.Y) + .708f * half.Z) * Camera.Scale + .01f;
        }
        foreach (var index in new[] { sites, blocks })
            foreach (var sector in index.Sectors)
                if (Relevant(sector.Center, sector.Half))
                    foreach (var m in sector.Models)
                        if (!(hideRoofs && m.Roof) && Relevant(m.Center, m.Half)) yield return m;
        foreach (var m in animals) if (Relevant(m.Center, m.Half)) yield return m;
    }
    public IReadOnlyList<Hit> Pick(SceneSnapshot scene, Vector2 pixel, bool hideRoofs)
    {
        if (!Camera.Contains(pixel)) return [];
        Prepare(scene);
        var ray = Camera.ScreenRay(pixel);
        var hits = new List<Hit>();
        foreach (var m in Visible(hideRoofs, pixel))
        {
            Hit? nearest = null;
            foreach (var f in m.Faces)
            {
                if (Vector3.Dot(f.Normal, Camera.Toward) <= .00001f) continue;
                float t = Vector3.Dot(f.A - ray.Origin, f.Normal) / Vector3.Dot(ray.Direction, f.Normal);
                if (t < 0 || t >= nearest?.Distance) continue;
                var p = ray.At(t);
                if (Vector3.Dot(Vector3.Cross(f.B - f.A, p - f.A), f.Normal) < -.0001f ||
                    Vector3.Dot(Vector3.Cross(f.C - f.B, p - f.B), f.Normal) < -.0001f ||
                    Vector3.Dot(Vector3.Cross(f.A - f.C, p - f.C), f.Normal) < -.0001f) continue;
                nearest = new(m.Id, p, f.Normal, t);
            }
            if (nearest is { } hit) hits.Add(hit);
        }
        if (Camera.Ground(pixel, scene.Extent) is { } floor)
            hits.Add(new(new(ObjectKind.Ground, 0), floor, Vector3.UnitZ, Vector3.Distance(ray.Origin, floor)));
        return hits.OrderBy(h => h.Distance).ThenBy(h => h.Object.Kind).ThenBy(h => h.Object.Id).ToArray();
    }
    public FrameBuffer Render(SceneSnapshot scene, ViewOptions options)
    {
        Frame.Begin(Camera.Width, Camera.Height);
        if (!Camera.Ready) return Frame;
        Prepare(scene);
        void Line(Vector3 a, Vector3 b, int color) => Frame.Line(Camera.Project(a), Camera.Project(b), color, 1.35f / Camera.Scale);
        void Plane(Vector3 a, Vector3 b, Vector3 c, int color) =>
            Frame.Triangle(Camera.Project(a), Camera.Project(b), Camera.Project(c), color | unchecked((int)0xff000000));
        float w = scene.Extent.X, h = scene.Extent.Y;
        Vector3 o = default, e = new(w, 0, 0), s = new(0, h, 0), se = new(w, h, 0);
        Plane(o, e, se, 0x354940); Plane(o, se, s, 0x354940);
        var bottom = -Vector3.UnitZ * .32f;
        foreach (var (a, b) in new[] { (e, se), (se, s) })
        { Plane(a, b, b + bottom, 0x526158); Plane(a, b + bottom, a + bottom, 0x526158); }
        if (options.Grid)
        {
            int step = 1;
            while (step * Camera.Scale < 12) step *= 2;
            for (int x = step; x < w; x += step) Line(new(x, 0, 0), new(x, h, 0), 0x44584A);
            for (int y = step; y < h; y += step) Line(new(0, y, 0), new(w, y, 0), 0x44584A);
        }
        Line(o, e, 0x92A18E); Line(e, se, 0x92A18E); Line(se, s, 0x92A18E); Line(s, o, 0x92A18E);
        var aSelected = scene.Animals[scene.Selected];
        void Ring(Vector3 center, float radius, int color)
        {
            var last = center + Vector3.UnitX * radius;
            for (int i = 1; i <= 64; i++)
            {
                var (sin, cos) = MathF.SinCos(i * MathF.Tau / 64);
                var p = center + new Vector3(cos, sin, 0) * radius;
                Line(last, p, color); last = p;
            }
        }
        float reach2 = aSelected.Reach * aSelected.Reach - aSelected.Base.Z * aSelected.Base.Z;
        if (reach2 > 0) Ring(new(aSelected.Base.X, aSelected.Base.Y, .025f), MathF.Sqrt(reach2), 0x8ABDB2);
        Ring(aSelected.Base + Vector3.UnitZ * .025f, aSelected.Radius + .18f, 0xEFE7B6);
        foreach (var m in Visible(options.HideRoofs))
            foreach (var f in m.Faces)
            {
                if (Vector3.Dot(f.Normal, Camera.Toward) <= .00001f) continue;
                int color = options.Target == m.Id ? Mesh.Shade(0xFFF19B, .75f + .25f * f.Normal.Z) : f.Color;
                Frame.Triangle(Camera.Project(f.A), Camera.Project(f.B), Camera.Project(f.C), color);
            }
        void Outline(Box3 box, int color, bool topOnly)
        {
            Vector3 p = new(box.At.X, box.At.Y, box.At.Z + .012f);
            var dx = Vector3.UnitX * box.W; var dy = Vector3.UnitY * box.D; var dz = Vector3.UnitZ * box.H;
            foreach (var (a, b) in new[] { (p, p + dx), (p + dx, p + dx + dy), (p + dx + dy, p + dy), (p + dy, p) })
            {
                if (!topOnly) { Line(a, b, color); Line(a, a + dz, color); }
                Line(a + dz, b + dz, color);
            }
        }
        if (scene.Preview is { } place) Outline(place.Box, place.Valid ? 0x7DF0BB : 0xFB6652, false);
        if (scene.Diagnostics)
            foreach (var foot in aSelected.Feet)
            {
                var joint = new Vector3(foot.X, foot.Y, foot.Z + .012f * aSelected.Size);
                int color = foot.Contact ? 0x85F1A2 : 0xF5AF63;
                Ring(joint, .11f * aSelected.Size, color);
                if (!foot.Contact && joint.Z > aSelected.Base.Z)
                    Line(new(joint.X, joint.Y, aSelected.Base.Z), joint, color);
            }
        foreach (var c in scene.Contacts) Line(c - Vector3.UnitZ * .12f, c + Vector3.UnitZ * .12f, 0x90ECFC);
        if (scene.Diagnostics)
            foreach (var c in aSelected.SkinContacts)
            {
                Ring(c, .043f * aSelected.Size, 0xFFCA61);
                Line(c, c + Vector3.UnitZ * .08f * aSelected.Size, 0xFFCA61);
            }
        return Frame;
    }
}
