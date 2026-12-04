using System.Numerics;

namespace CritterWars.Rendering3D;

public readonly record struct Ray(Vector3 Origin, Vector3 Direction)
{
    public Vector3 At(float t) => Origin + Direction * t;
}

public sealed class Camera
{
    private const float Diagonal = .70710678f;
    private static readonly Vector3 Right = new(Diagonal, -Diagonal, 0);
    private static readonly Vector3 Down = new(.5f, .5f, -Diagonal);
    internal static readonly Vector3 Toward = new(.5f, .5f, Diagonal);
    public Vector3 Focus { get; private set; }
    public float Scale { get; private set; } = 64;
    public int Width { get; private set; }
    public int Height { get; private set; }
    public bool Ready => Width > 0 && Height > 0;
    private Vector3? overviewSize;

    public void Resize(int width, int height)
    {
        Width = Math.Max(0, width);
        Height = Math.Max(0, height);
        if (overviewSize is { } size) Fit(size);
    }
    public void Center(Vector3 at)
    {
        overviewSize = null;
        Focus = at;
        Scale = 64;
    }
    public void Fit(Vector3 size)
    {
        overviewSize = size;
        Focus = size / 2;
        if (Ready) Scale = .93f * Math.Min(Width / (Diagonal * (size.X + size.Y)),
            Height / (.5f * (size.X + size.Y) + Diagonal * size.Z));
    }
    public Vector3 Project(Vector3 point)
    {
        Vector3 delta = point - Focus;
        return new(Width * .5f + Scale * Vector3.Dot(delta, Right),
            Height * .5f + Scale * Vector3.Dot(delta, Down), Vector3.Dot(delta, Toward));
    }
    public Ray ScreenRay(Vector2 pixel)
    {
        if (!Ready) throw new InvalidOperationException("Leerer Viewport");
        var origin = Focus + Right * ((pixel.X - Width * .5f) / Scale) + Down * ((pixel.Y - Height * .5f) / Scale);
        return new(origin + 1024 * Toward, -Toward);
    }
    private Vector3 OnPlane(Vector2 pixel, float z)
    {
        var ray = ScreenRay(pixel);
        return ray.At((z - ray.Origin.Z) / ray.Direction.Z);
    }
    public Vector3? Ground(Vector2 pixel, Vector2 extent, float height = 0)
    {
        if (!Contains(pixel)) return null;
        var point = OnPlane(pixel, height);
        return point.X >= -.0001f && point.Y >= -.0001f && point.X <= extent.X + .0001f && point.Y <= extent.Y + .0001f
            ? Vector3.Clamp(point, new(0, 0, height), new(extent, height)) : null;
    }
    public bool Contains(Vector2 p) => Ready && p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height;
    public void Pan(Vector2 from, Vector2 to)
    {
        if (!Ready) return;
        overviewSize = null;
        Focus += OnPlane(from, 0) - OnPlane(to, 0);
    }
    public void Zoom(Vector2 pixel, float steps)
    {
        if (!Contains(pixel)) return;
        overviewSize = null;
        var before = OnPlane(pixel, 0);
        Scale = Math.Clamp(Scale * MathF.Pow(1.2f, steps), .25f, 160);
        Focus += before - OnPlane(pixel, 0);
    }

    internal bool Visible(Vector3 center, Vector3 half)
    {
        var p = Project(center);
        float dx = Diagonal * (half.X + half.Y) * Scale;
        float dy = (.5f * (half.X + half.Y) + Diagonal * half.Z) * Scale;
        return p.X + dx >= 0 && p.X - dx < Width && p.Y + dy >= 0 && p.Y - dy < Height;
    }
}
