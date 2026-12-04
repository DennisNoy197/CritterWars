using System.Collections.Immutable;
using System.Numerics;

namespace CritterWars.Rendering3D;

public sealed record EyeSettings(int Width = 320, int Height = 240, float HorizontalFov = 90, int PairsPerSecond = 10,
    float Separation = .122f, float Forward = .397f, float Elevation = .185f, float DownDegrees = 8)
{
    public static readonly EyeSettings Default = new();
    internal Vector3 Lens(int side) => new(Forward, side * Separation / 2, Elevation);
}
public readonly record struct EyePair(int Episode, long Tick, int Animal, FrameBuffer Left, FrameBuffer Right);

internal readonly struct EyeCamera
{
    internal readonly Vector3 Center, Forward, Right, Up;
    private readonly float horizontal, vertical, focal, near, far;
    private readonly int width, height;

    internal EyeCamera(AnimalPose animal, EyeSettings settings, int side, float distance)
    {
        var chest = animal.Segments[0].Pose;
        Center = chest.Center + Vector3.Transform(settings.Lens(side) * animal.Size, chest.Rotation);
        var pitch = Quaternion.CreateFromAxisAngle(Vector3.UnitY, settings.DownDegrees * MathF.PI / 180);
        var rotation = Quaternion.Normalize(chest.Rotation * pitch);
        Forward = Vector3.Transform(Vector3.UnitX, rotation);
        Right = Vector3.Transform(Vector3.UnitY, rotation);
        Up = Vector3.Transform(Vector3.UnitZ, rotation);
        width = settings.Width; height = settings.Height;
        horizontal = MathF.Tan(settings.HorizontalFov * MathF.PI / 360);
        vertical = horizontal * height / width;
        focal = width / (2 * horizontal);
        near = .01f * animal.Size; far = distance;
    }
    private Vector3 Local(Vector3 world)
    {
        var v = world - Center;
        return new(Vector3.Dot(v, Right), Vector3.Dot(v, Up), Vector3.Dot(v, Forward));
    }
    internal bool Visible(Vector3 center, Vector3 half)
    {
        var p = Local(center); float r = half.Length();
        return p.Z + r >= near && p.Z - r <= far &&
            Math.Abs(p.X) <= horizontal * p.Z + r * MathF.Sqrt(1 + horizontal * horizontal) &&
            Math.Abs(p.Y) <= vertical * p.Z + r * MathF.Sqrt(1 + vertical * vertical);
    }
    private Vector3 Project(Vector3 p) => new(width / 2f + focal * p.X / p.Z, height / 2f - focal * p.Y / p.Z, 1 / p.Z);
    private static int Clip(ReadOnlySpan<Vector3> polygon, Span<Vector3> output, float plane, bool minimum)
    {
        int count = 0;
        var last = polygon[^1];
        bool inside = minimum ? last.Z >= plane : last.Z <= plane;
        foreach (var next in polygon)
        {
            bool keep = minimum ? next.Z >= plane : next.Z <= plane;
            if (inside != keep) output[count++] = Vector3.Lerp(last, next, (plane - last.Z) / (next.Z - last.Z));
            if (keep) output[count++] = next;
            last = next; inside = keep;
        }
        return count;
    }
    internal void Triangle(FrameBuffer frame, Vector3 a, Vector3 b, Vector3 c, int color)
    {
        a = Local(a); b = Local(b); c = Local(c);
        if (a.Z >= near && b.Z >= near && c.Z >= near && a.Z <= far && b.Z <= far && c.Z <= far)
        { frame.Triangle(Project(a), Project(b), Project(c), color); return; }
        Span<Vector3> clipped = stackalloc Vector3[5], polygon = stackalloc Vector3[5];
        polygon[0]=a; polygon[1]=b; polygon[2]=c;
        int n = Clip(polygon[..3], clipped, near, true);
        if (n < 3) return;
        n = Clip(clipped[..n], polygon, far, false);
        for (int i = 1; i < n-1; i++) frame.Triangle(Project(polygon[0]), Project(polygon[i]), Project(polygon[i+1]), color);
    }
}

public sealed partial class ArenaRenderer
{
    private readonly FrameBuffer leftEye = new(), rightEye = new();

    // Pair buffers belong to this renderer until the next call. Use a separate renderer on the preview worker.
    public EyePair RenderEyes(SceneSnapshot scene, EyeSettings settings)
    {
        if (settings.Width is < 16 or > 2048 || settings.Height is < 16 or > 2048 || !(settings.HorizontalFov is >= 30 and <= 150))
            throw new ArgumentOutOfRangeException(nameof(settings));
        var animal = scene.Animals[scene.Selected];
        if (animal.Segments.IsDefaultOrEmpty) throw new InvalidOperationException("Augen benötigen einen gegliederten Körper.");
        if (animal.Optics != settings)
            scene = scene with { Animals = scene.Animals.SetItem(scene.Selected, animal with {Optics=settings}) };
        if (scene.Diagnostics && scene.Blocks.Any(b=>b.Stressed))
            scene = scene with { Blocks = scene.Blocks.Select(b=>b with { Stressed=false }).ToImmutableArray() };
        Prepare(scene);
        void Draw(FrameBuffer target, int side)
        {
            var eye = new EyeCamera(animal, settings, side, scene.Extent.Length() + UpperBound + 2);
            target.Begin(settings.Width,settings.Height);
            Vector3 x = new(scene.Extent.X,0,0), y = new(0,scene.Extent.Y,0);
            const int floor = unchecked((int)0xff354940);
            eye.Triangle(target,default,x,x+y,floor); eye.Triangle(target,default,x+y,y,floor);
            void ModelFaces(Model model)
            {
                if (!eye.Visible(model.Center,model.Half)) return;
                foreach (var f in model.Faces)
                    if (Vector3.Dot(f.Normal,eye.Center-f.A)>0) eye.Triangle(target,f.A,f.B,f.C,f.Color);
            }
            foreach (var index in new[]{sites,blocks})
                foreach (var sector in index.Sectors)
                    if (eye.Visible(sector.Center,sector.Half)) foreach (var model in sector.Models) ModelFaces(model);
            foreach (var model in animals) ModelFaces(model);
        }
        Draw(leftEye,-1); Draw(rightEye,1);
        return new(scene.Episode,scene.Tick,animal.Id,leftEye,rightEye);
    }
}
