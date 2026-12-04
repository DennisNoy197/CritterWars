using System.Numerics;
using CritterWars.World;

namespace CritterWars.Rendering3D;

internal readonly record struct Triangle(Vector3 A, Vector3 B, Vector3 C, Vector3 Normal, int Color);
internal sealed record Model(ObjectId Id, Vector3 Min, Vector3 Max, Triangle[] Faces, bool Roof = false)
{
    internal Vector3 Center => (Min + Max) / 2;
    internal Vector3 Half => (Max - Min) / 2;
}

internal sealed class Mesh(Vector3[] vertices, int[] indices)
{
    public static readonly Mesh Cube = new(
        [new(-.5f,-.5f,-.5f),new(.5f,-.5f,-.5f),new(.5f,.5f,-.5f),new(-.5f,.5f,-.5f),
         new(-.5f,-.5f,.5f),new(.5f,-.5f,.5f),new(.5f,.5f,.5f),new(-.5f,.5f,.5f)],
        [0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7]);
    // Four square rings bevel the perimeter, keeping the outer dimensions of the collision box.
    public static readonly Mesh Brick = BeveledBox();
    private static Mesh BeveledBox()
    {
        List<Vector3> corners = [];
        List<int> faces = [];
        foreach (var (z, r) in new[] { (-.5f, .48f), (-.48f, .5f), (.48f, .5f), (.5f, .48f) })
            corners.AddRange([new(-r, -r, z), new(r, -r, z), new(r, r, z), new(-r, r, z)]);
        for (int ring = 0; ring < 3; ring++)
            for (int side = 0; side < 4; side++)
            {
                int a = 4 * ring + side, b = 4 * ring + (side + 1) % 4;
                faces.AddRange([a, b, b + 4, a, b + 4, a + 4]);
            }
        faces.AddRange([0, 2, 1, 0, 3, 2, 12, 13, 14, 12, 14, 15]);
        return new([.. corners], [.. faces]);
    }
    public static readonly Mesh Ore = Rings([(.39f, -.5f), (.52f, -.24f), (.40f, .31f), (.22f, .5f)], 6);
    public static readonly Mesh Shell = Rings([(.02f, -.5f), (.40f, -.30f), (.50f, .04f), (.41f, .31f), (.15f, .5f)], 10);
    public static readonly Mesh Limb = Rings([(.5f, -.5f), (.37f, .5f)], 5);
    public static readonly Mesh TailSegment = Rings([(.30f, -.5f), (.48f, -.30f), (.50f, .08f), (.41f, .36f), (.27f, .5f)], 9);
    public static readonly Mesh Spike = Rings([(.5f, -.5f), (.012f, .5f)], 6);
    private static Mesh Rings((float Radius, float Z)[] rings, int n)
    {
        List<Vector3> v = [];
        List<int> ix = [];
        foreach (var (radius, z) in rings)
            for (int i = 0; i < n; i++)
            {
                float t = MathF.Tau * i / n;
                v.Add(new(radius * MathF.Cos(t), radius * MathF.Sin(t), z));
            }
        for (int k = 0; k < rings.Length - 1; k++)
            for (int i = 0; i < n; i++)
            {
                int a = k * n + i, b = k * n + (i + 1) % n;
                ix.AddRange([a, b, b + n, a, b + n, a + n]);
            }
        int last = (rings.Length - 1) * n;
        for (int i = 1; i < n - 1; i++) ix.AddRange([0, i + 1, i, last, last + i, last + i + 1]);
        return new([.. v], [.. ix]);
    }
    private static readonly Vector3 Light = Vector3.Normalize(new(.18f, -.45f, .87f));
    internal static int Shade(int color, float factor)
    {
        int Channel(int shift) => Math.Clamp((int)(((color >> shift) & 255) * factor), 0, 255) << shift;
        return unchecked((int)0xff000000) | Channel(16) | Channel(8) | Channel(0);
    }
    internal void Append(List<Triangle> result, Vector3 center, Vector3 x, Vector3 y, Vector3 z, int color)
    {
        Span<Vector3> world = stackalloc Vector3[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            var p = vertices[i];
            world[i] = center + x * p.X + y * p.Y + z * p.Z;
        }
        for (int i = 0; i < indices.Length; i += 3)
        {
            var a = world[indices[i]]; var b = world[indices[i + 1]]; var c = world[indices[i + 2]];
            var normal = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            float intensity = .64f + .41f * Vector3.Dot(normal, Light);
            result.Add(new(a, b, c, normal, Shade(color, intensity)));
        }
    }
}

internal sealed class ModelBuilder
{
    private readonly List<Triangle> faces = [];
    public void Shape(Mesh mesh, Vector3 at, Vector3 size, int color, float angle = 0)
    {
        var (s, c) = MathF.SinCos(angle);
        mesh.Append(faces, at, new Vector3(c, s, 0) * size.X, new Vector3(-s, c, 0) * size.Y, Vector3.UnitZ * size.Z, color);
    }
    public void Link(Vector3 a, Vector3 b, float diameter, int color, bool taper = false, Mesh? mesh = null)
    {
        var z = b - a;
        if (z.LengthSquared() < .000001f) return;
        var axis = Vector3.Normalize(z);
        var x = Vector3.Normalize(Vector3.Cross(Math.Abs(axis.Z) > .9f ? Vector3.UnitY : Vector3.UnitZ, axis));
        (mesh ?? (taper ? Mesh.Spike : Mesh.Limb)).Append(faces, (a + b) / 2, x * diameter, Vector3.Cross(axis, x) * diameter, z, color);
    }
    public Model Finish(ObjectId id, bool roof = false)
    {
        Vector3 min = new(float.MaxValue), max = new(float.MinValue);
        foreach (var f in faces)
        {
            min = Vector3.Min(min, Vector3.Min(f.A, Vector3.Min(f.B, f.C)));
            max = Vector3.Max(max, Vector3.Max(f.A, Vector3.Max(f.B, f.C)));
        }
        return new(id, min, max, [.. faces], roof);
    }
    public static Model Static(StaticBody body)
    {
        var builder = new ModelBuilder();
        var c = body.Center; var size = body.Size;
        int color = body.Stressed ? 0xFB6652 : Convert.ToInt32(body.Color[1..], 16);
        if (body.Open && body.Rotation==null)
        {
            float lintel = Math.Min(.15f, size.Z * .1f);
            c.Z += (size.Z - lintel) / 2;
            size.Z = lintel;
        }
        var mesh = body.Form switch { "food" => Mesh.Shell, "ore" => Mesh.Ore, "depot" => Mesh.Cube, _ => Mesh.Brick };
        if(body.Rotation is {} q)
        {
            void Part(Mesh part,Vector3 offset,Vector3 extent,int tint)=>part.Append(builder.faces,c+Vector3.Transform(offset,q),
                Vector3.Transform(Vector3.UnitX,q)*extent.X,Vector3.Transform(Vector3.UnitY,q)*extent.Y,Vector3.Transform(Vector3.UnitZ,q)*extent.Z,tint);
            if(body.Open)
            {
                float rim=Math.Min(.12f,size.Z*.1f),jamb=Math.Min(.10f,size.X*.1f);
                Part(mesh,new(0,0,(size.Z-rim)*.5f),new(size.X,size.Y,rim),color);
                foreach(int side in new[]{-1,1})
                    Part(mesh,new(side*(size.X-jamb)*.5f,0,-rim*.5f),new(jamb,size.Y,size.Z-rim),color);
                return builder.Finish(body.Id);
            }
            Part(mesh,Vector3.Zero,size,color);
            Part(Mesh.Brick,size*.36f,size*.29f,Mesh.Shade(color,1.3f));
            if(body.Id.Kind==ObjectKind.Block)
                Part(Mesh.Cube,new(0,0,size.Z*.495f),new(size.X*.85f,size.Y*.32f,size.Z*.015f),Mesh.Shade(color,body.Loose?.72f:1.14f));
            return builder.Finish(body.Id,body.Form=="roof");
        }
        builder.Shape(mesh, c, size, color);
        if (body.Orientation is { } orientation)
        {
            // The keyed corner follows the part even when a turn swaps equal-length sides.
            var corner = orientation.Transform(new(.36f, .36f, .36f));
            builder.Shape(Mesh.Brick, c + corner * size, size * .29f, Mesh.Shade(color, 1.32f));
            if (body.Id.Kind == ObjectKind.Block && !body.Loose)
                builder.Shape(Mesh.Cube, c - Vector3.UnitZ * size.Z * .39f,
                    new(size.X + .004f, size.Y + .004f, size.Z * .07f), 0xD5C8A8);
        }
        if (body.Form is "roof" or "door" || body.Loose && body.Id.Kind == ObjectKind.Block)
        {
            // An inset band on the top identifies the template even in the roof overview.
            builder.Shape(Mesh.Cube, c + Vector3.UnitZ * (size.Z / 2 + .001f),
                new(size.X * .85f, size.Y * (body.Form == "roof" ? .13f : .45f), .003f),
                Mesh.Shade(color, body.Loose ? .72f : 1.14f));
        }
        return builder.Finish(body.Id, body.Form == "roof");
    }
    public static Model Animal(AnimalPose a)
    {
        var model = new ModelBuilder();
        int shell = a.Id == 0 ? 0x52BABD : 0xDE895D;
        int legs = Mesh.Shade(shell, .83f);
        var chest=a.Segments.IsDefaultOrEmpty?default:a.Segments[0].Pose;
        var front = new Vector3(a.Facing, 0);
        var side = new Vector3(-a.Facing.Y, a.Facing.X, 0);
        Vector3 Local(float x, float y, float z) => !a.Segments.IsDefaultOrEmpty ?
            chest.Center+Vector3.Transform(new Vector3(x+.05f,y,z-.32f)*a.Size,chest.Rotation) : a.Base + (x * front + y * side + z * Vector3.UnitZ) * a.Size;
        float heading = MathF.Atan2(a.Facing.Y, a.Facing.X);
        void Shell(Vector3 center, Vector3 size, int color, float angle)
        {
            if (a.Segments.IsDefaultOrEmpty || angle != heading)
                model.Shape(Mesh.Shell, center, size * a.Size, color, angle);
            else Mesh.Shell.Append(model.faces, center, Vector3.Transform(Vector3.UnitX,chest.Rotation)*size.X*a.Size,
                Vector3.Transform(Vector3.UnitY,chest.Rotation)*size.Y*a.Size, Vector3.Transform(Vector3.UnitZ,chest.Rotation)*size.Z*a.Size,color);
        }
        int jointColor = Mesh.Shade(shell, .65f);
        int horn = a.Id == 0 ? 0xE2CF9A : 0xF5CD94;
        foreach (var foot in a.Feet)
        {
            int leg = foot.Leg, sign = foot.Side;
            Vector3 sole = new(foot.X, foot.Y, foot.Z);
            var hip = Local(leg * .20f + .02f, sign * .19f, .29f);
            var travel = sole - Local(leg * .32f, sign * .48f, 0);
            // Keep the knee outside the shell; the shank folds toward the heel in swing.
            var knee = Local(leg * .36f, sign * .60f, .30f) + travel * .52f;
            var toeDir = Vector3.Normalize(side * sign + front * (leg * .80f + .15f));
            var heel = sole - toeDir * .095f * a.Size + Vector3.UnitZ * .065f * a.Size;
            float footAngle = MathF.Atan2(toeDir.Y, toeDir.X);
            if (a.Segments.IsDefaultOrEmpty)
            {
                model.Link(hip, knee, .115f * a.Size, legs);
                Shell(knee, new(.106f, .105f, .105f), jointColor, heading);
                model.Link(knee, heel, .084f * a.Size, legs);
            }
            Shell(sole + Vector3.UnitZ * .035f * a.Size, new(.23f, .096f, .07f), horn, footAngle);
            var across = new Vector3(-toeDir.Y, toeDir.X, 0);
            foreach (int digit in new[] { -1, 1 })
            {
                var baseToe = sole + (toeDir * .055f + across * (.025f * digit) + Vector3.UnitZ * .036f) * a.Size;
                model.Link(baseToe, sole + (toeDir * .15f + across * (.045f * digit)) * a.Size, .042f * a.Size, horn, true);
            }
        }

        // Overlapping tergites taper toward the narrow attachment of the tail.
        Shell(Local(-.22f, 0, .30f), new(.87f, .50f, .32f), jointColor, heading);
        for (int i = 0; i < 5; i++)
        {
            float fullness = 1 - .075f * i;
            Shell(Local(-.06f - i * .12f, 0, .32f), new(.31f, .60f * fullness, .34f * fullness),
                Mesh.Shade(shell, 1 - .035f * i), heading);
        }
        Shell(Local(.22f, 0, .32f), new(.57f, .62f, .36f), Mesh.Shade(shell, 1.10f), heading);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var socket = a.Optics.Lens(sign) - new Vector3(.037f,0,.026f);
            var center = a.Segments.IsDefaultOrEmpty ? Local(.31f,sign*.061f,.479f) :
                chest.Center + Vector3.Transform(socket * a.Size,chest.Rotation);
            Shell(center, new(.064f,.057f,.046f), 0x283532, heading);
        }

        if(!a.Segments.IsDefaultOrEmpty)
        {
            SolidPose palmPose=default;
            foreach(var segment in a.Segments)
            {
                if(segment.Name=="chest") continue;
                var p=segment.Pose;
                if(segment.Name=="palm") palmPose=p;
                if(segment.Name=="jaw")
                {
                    var railEnd=p.Center-Vector3.Transform(Vector3.UnitX*p.Size.X*.38f,p.Rotation);
                    var lateral=Vector3.Transform(Vector3.UnitY,palmPose.Rotation);
                    float sideSign=Math.Sign(Vector3.Dot(p.Center-palmPose.Center,lateral));
                    var socket=palmPose.Center+lateral*(sideSign*palmPose.Size.Y*.38f);
                    model.Link(socket,railEnd,p.Size.Z*.54f,jointColor);
                }
                int tint=segment.Name switch { "joint"=>jointColor,"jaw" or "tip"=>horn,_=>shell };
                var x=Vector3.Transform(Vector3.UnitX,p.Rotation)*p.Size.X;
                var y=Vector3.Transform(Vector3.UnitY,p.Rotation)*p.Size.Y;
                var z=Vector3.Transform(Vector3.UnitZ,p.Rotation)*p.Size.Z;
                if(segment.Name=="shaft") Mesh.Limb.Append(model.faces,p.Center,y,z,x,legs);
                else if(segment.Name=="tip") Mesh.Spike.Append(model.faces,p.Center,y,z,x,tint);
                else if(segment.Name=="tail") Mesh.TailSegment.Append(model.faces,p.Center,y,z,x,tint);
                else if(segment.Name=="jaw")
                {
                    Mesh.Shell.Append(model.faces,p.Center-x*.08f,x*.84f,y,z,tint);
                    Mesh.Spike.Append(model.faces,p.Center+x*.34f,y*.75f,z*.72f,x*.32f,tint);
                }
                else Mesh.Shell.Append(model.faces,p.Center,x,y,z,tint);
            }
            return model.Finish(new(ObjectKind.Animal,a.Id));
        }
        for (int tool = 0; tool < 2; tool++)
        {
            int sign = tool == 0 ? -1 : 1;
            var carried = tool == a.Grip ? a.Held : null;
            var tip = carried?.Center ?? new Vector3(a.Tips[tool], a.Base.Z + .4f);
            var shoulder = Local(.25f, sign * .21f, .28f);
            var dir = Vector3.Normalize(new Vector3(tip.X - shoulder.X, tip.Y - shoulder.Y, 0));
            float gap = (.025f + .09f * (1 - (float)a.Joints[tool * 3 + 2])) * a.Size;
            if (carried is { } part)
            {
                bool alongX = Math.Abs(dir.X) >= Math.Abs(dir.Y);
                dir = alongX ? Vector3.UnitX * Math.Sign(dir.X) : Vector3.UnitY * Math.Sign(dir.Y);
                tip -= dir * ((alongX ? part.Size.X : part.Size.Y) * .5f - .08f * a.Size);
                gap = (alongX ? part.Size.Y : part.Size.X) * .5f;
            }
            var lateral = new Vector3(-dir.Y, dir.X, 0);
            var elbow = Vector3.Lerp(shoulder, tip, .39f) + lateral * sign * .26f * a.Size;
            var palm = tip - dir * .39f * a.Size + lateral * sign * .05f * a.Size;
            model.Link(shoulder, elbow, .18f * a.Size, legs);
            model.Link(elbow, palm, .21f * a.Size, shell);
            Shell(palm, new(.53f, .32f, .23f), shell, MathF.Atan2(dir.Y, dir.X));
            foreach (int finger in new[] { -1, 1 })
            {
                var knuckle = palm + (dir * .12f + lateral * (.095f * finger)) * a.Size;
                var bend = tip - dir * .12f * a.Size + lateral * finger * (gap + .05f * a.Size);
                model.Link(knuckle, bend, .138f * a.Size, shell);
                model.Link(bend, tip + lateral * finger * gap, .085f * a.Size, horn, true);
            }
        }
        var end = new Vector3(a.Tips[2], a.Base.Z + .7f * a.Size);
        var root = Local(-.54f, 0, .32f);
        var arch = Local(-.76f, 0, 1.00f);
        var crest = Vector3.Lerp(arch, end, .38f) + Vector3.UnitZ * .39f * a.Size;
        var bulb = end + (front * .09f + Vector3.UnitZ * .38f) * a.Size;
        Vector3[] tail = [root, Local(-.78f, 0, .52f), arch, Vector3.Lerp(arch, crest, .49f) +
            Vector3.UnitZ * .08f * a.Size, crest, Vector3.Lerp(crest, bulb, .52f) + Vector3.UnitZ * .10f * a.Size, bulb];
        for (int i = 1; i < tail.Length; i++)
        {
            float width = .34f - i * .022f;
            var overlap = Vector3.Normalize(tail[i] - tail[i - 1]) * (.028f * a.Size);
            model.Link(tail[i - 1] - overlap, tail[i] + overlap, width * a.Size, shell, mesh: Mesh.TailSegment);
        }
        Shell(bulb, new(.30f, .20f, .24f), Mesh.Shade(shell, .88f), heading);
        var barb = end + (Vector3.UnitZ * .17f + front * .19f) * a.Size;
        model.Link(bulb, barb, .145f * a.Size, horn);
        model.Link(barb, end, .103f * a.Size, horn, true);
        return model.Finish(new(ObjectKind.Animal, a.Id));
    }
}
