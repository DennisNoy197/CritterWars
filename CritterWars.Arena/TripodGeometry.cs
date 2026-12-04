using System.Numerics;

namespace CritterWars.World;

// Shoes are children 0..2 so the existing support controller can still address each sole.
internal sealed class TripodGeometry
{
    internal readonly SolidPose[] Parts = new SolidPose[12];
    internal TripodGeometry(Vector3[] feet, float scale)
    {
        for (int j = 0; j < 3; j++)
        {
            var p = feet[j];
            Parts[j] = new(p, Quaternion.Identity, new Vector3(.20f, .14f, .10f) * scale);
            var knee = new Vector3(p.X * .90f, p.Y * .82f, .18f * scale);
            var socket = new Vector3(p.X * .76f - .08f * scale, Math.Sign(p.Y) * .29f * scale, .19f * scale);
            Parts[3 + 2*j] = Rod(socket, knee, .084f * scale);
            Parts[4 + 2*j] = Rod(knee, p + Vector3.UnitZ * .033f * scale, .066f * scale);
            var root = new Vector3(p.X*.32f-.12f*scale, Math.Sign(p.Y)*.12f*scale, .40f*scale);
            Parts[9+j] = Rod(root, socket, .09f * scale);
        }
    }
    private static SolidPose Rod(Vector3 start, Vector3 end, float width)
    {
        var x = Vector3.Normalize(end - start);
        var y = Vector3.Normalize(Vector3.Cross(Vector3.UnitZ, x));
        var rot = Quaternion.CreateFromRotationMatrix(Matrix4x4.CreateWorld(Vector3.Zero, -Vector3.Cross(x,y), y));
        return new((start + end) / 2, rot, new(Vector3.Distance(start,end), width, width));
    }
    internal int PartAt(Vector3 local)
    {
        int best = 0;
        float distance = float.PositiveInfinity;
        for (int i = 0; i < Parts.Length; i++)
        {
            var p = Parts[i];
            var d = Vector3.Abs(Vector3.Transform(local - p.Center, Quaternion.Conjugate(p.Rotation))) - p.Size / 2;
            float v = Vector3.Max(d, Vector3.Zero).Length() + Math.Min(0, Math.Max(d.X, Math.Max(d.Y, d.Z)));
            if (v < distance) { best = i; distance = v; }
        }
        return best;
    }
}
