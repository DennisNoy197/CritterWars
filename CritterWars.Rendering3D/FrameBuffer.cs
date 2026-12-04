using System.Numerics;

namespace CritterWars.Rendering3D;

// BGRA pixels and camera-space z (larger values are closer). Orthographic depth is affine.
public sealed class FrameBuffer
{
    private float[] depth = [];
    public int[] Pixels { get; private set; } = [];
    public int Width { get; private set; }
    public int Height { get; private set; }
    internal void Begin(int width, int height)
    {
        if (Width != width || Height != height)
        {
            Width = width; Height = height;
            Pixels = new int[checked(width * height)];
            depth = new float[Pixels.Length];
        }
        Array.Fill(Pixels, unchecked((int)0xff162124));
        Array.Fill(depth, float.NegativeInfinity);
    }
    internal void Triangle(Vector3 a, Vector3 b, Vector3 c, int color)
    {
        var ab = b - a; var ac = c - a;
        float area = ab.X * ac.Y - ab.Y * ac.X;
        if (Math.Abs(area) < .00001f) return;
        float dzdx = (ab.Z * ac.Y - ab.Y * ac.Z) / area, dzdy = (ab.X * ac.Z - ab.Z * ac.X) / area;
        if (a.Y > b.Y) (a, b) = (b, a);
        if (b.Y > c.Y) (b, c) = (c, b);
        if (a.Y > b.Y) (a, b) = (b, a);
        int y0 = Math.Max(0, (int)MathF.Ceiling(a.Y - .5f));
        int y1 = Math.Min(Height, (int)MathF.Ceiling(c.Y - .5f));
        float longSlope = (c.X - a.X) / (c.Y - a.Y);
        float upperSlope = b.Y > a.Y ? (b.X - a.X) / (b.Y - a.Y) : 0;
        float lowerSlope = c.Y > b.Y ? (c.X - b.X) / (c.Y - b.Y) : 0;
        for (int y = y0; y < y1; y++)
        {
            float py = y + .5f;
            float x0 = a.X + (py - a.Y) * longSlope;
            float x1 = py < b.Y ? a.X + (py - a.Y) * upperSlope : b.X + (py - b.Y) * lowerSlope;
            if (x1 < x0) (x0, x1) = (x1, x0);
            int left = Math.Max(0, (int)MathF.Ceiling(x0 - .5f)), right = Math.Min(Width, (int)MathF.Ceiling(x1 - .5f));
            float z = a.Z + (left + .5f - a.X) * dzdx + (py - a.Y) * dzdy;
            for (int i = y * Width + left, end = y * Width + right; i < end; i++, z += dzdx)
                if (z >= depth[i]) { Pixels[i] = color; depth[i] = z; }
        }
    }
    public bool VisibleAt(Vector3 projected, float tolerance)
    {
        int x = (int)MathF.Floor(projected.X), y = (int)MathF.Floor(projected.Y);
        return (uint)x < Width && (uint)y < Height && projected.Z + tolerance >= depth[y * Width + x];
    }
    internal void Line(Vector3 a, Vector3 b, int rgb, float tolerance)
    {
        var d = b - a; float start = 0, end = 1;
        bool Clip(float p, float q)
        {
            if (p == 0) return q >= 0;
            float k = q / p;
            if (p < 0) start = Math.Max(start, k); else end = Math.Min(end, k);
            return start <= end;
        }
        if (!Clip(-d.X, a.X) || !Clip(d.X, Width - 1 - a.X) || !Clip(-d.Y, a.Y) || !Clip(d.Y, Height - 1 - a.Y)) return;
        int n = Math.Max(1, (int)MathF.Ceiling((end - start) * Math.Max(Math.Abs(d.X), Math.Abs(d.Y))));
        var step = d * ((end - start) / n);
        var p = a + d * start;
        int color = rgb | unchecked((int)0xff000000);
        for (int j = 0; j <= n; j++, p += step)
        {
            int x = (int)p.X, y = (int)p.Y;
            if ((uint)x >= Width || (uint)y >= Height) continue;
            int i = y * Width + x;
            if (p.Z + tolerance >= depth[i]) { Pixels[i] = color; depth[i] = Math.Max(p.Z, depth[i]); }
        }
    }
}
