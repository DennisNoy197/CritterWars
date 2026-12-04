using System;
using System.Collections.Immutable;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using CritterWars.Rendering3D;
using CritterWars.World;

namespace CritterWars.Checks;

internal static partial class Scenarios
{
    private static void EyeViews()
    {
        using var world=new Simulation(ShippedMap("default")); using var control=new Simulation(world.Config);
        var reader=new SceneReader(); var renderer=new ArenaRenderer(); var options=new EyeSettings();
        var scene=reader.Capture(world,0,null,false);
        var shell=scene.Animals[0].Segments[0].Pose.Center;
        StaticBody Block(int id, Vector3 offset, Vector3 size, string color) =>
            new(new(ObjectKind.Block,id),shell+offset,size,color,"brick");
        var marker=Block(90,new(1.7f,0,.03f),new(.16f,.12f,.18f),"#FF00FF");
        var wall=Block(91,new(1.15f,0,0),new(.08f,1.3f,.9f),"#188120");
        static bool Purple(int p)=>((p>>16)&255)>80 && (p&255)>80 && ((p>>8)&255)<10;
        static double X(FrameBuffer f)=>Enumerable.Range(0,f.Pixels.Length).Where(i=>Purple(f.Pixels[i])).Average(i=>i%f.Width);
        var front=scene with { Blocks=[marker] };
        var pair=renderer.RenderEyes(front,options);
        double left=X(pair.Left),right=X(pair.Right);
        Assert(left-right>5 && left-right<28,"Vorzeichen und Größe der Stereoparallaxe");
        var original=pair.Left.Pixels.ToArray();
        var animal=scene.Animals[0]; var segment=animal.Segments[0];
        var rotated = segment.Pose with { Center=segment.Pose.Center+new Vector3(0,.1f,.12f),
            Rotation=Quaternion.CreateFromAxisAngle(Vector3.UnitZ,.08f)*segment.Pose.Rotation };
        var shifted=animal with {Segments=animal.Segments.SetItem(0,segment with { Pose=rotated })};
        var follow=renderer.RenderEyes(front with {Animals=scene.Animals.SetItem(0,shifted)},options);
        Assert(X(follow.Left)<left-12 && X(follow.Right)<right-12,"Beide Linsen folgen der Rumpfpose");
        renderer.Camera.Resize(100,80); renderer.Overview(front); renderer.Camera.Pan(new(10,10),new(60,12));
        Assert(original.SequenceEqual(renderer.RenderEyes(front,options).Left.Pixels),"Unabhängige Editorkamera");
        pair=renderer.RenderEyes(scene with { Blocks=[marker,wall] },options);
        Assert(!pair.Left.Pixels.Any(Purple) && !pair.Right.Pixels.Any(Purple),"Wand verdeckt Ziel in beiden Augen");
        var held=wall with { Id=new(ObjectKind.Held,92) };
        pair=renderer.RenderEyes(front with { Animals=front.Animals.SetItem(0,front.Animals[0] with {Held=held}) },options);
        Assert(!pair.Left.Pixels.Any(Purple) && !pair.Right.Pixels.Any(Purple),"Getragene Last verdeckt Ziel");
        var backdrop=scene with { Blocks=[Block(95,new(3,0,.4f),new(.1f,8,6),"#FF00FF")] };
        var withJaws=renderer.RenderEyes(backdrop,options).Left.Pixels.ToArray();
        var bare=animal with {Segments=animal.Segments.Where(s=>s.Name!="jaw").ToImmutableArray()};
        var withoutJaws=renderer.RenderEyes(backdrop with {Animals=scene.Animals.SetItem(0,bare)},options).Left.Pixels;
        Assert(Enumerable.Range(0,withJaws.Length).Count(i=>!Purple(withJaws[i]) && Purple(withoutJaws[i]))>30,"Eigene Greifbacken verdecken die Hintergrundfläche");
        var claws=renderer.RenderEyes(scene,options).Left.Pixels;
        Assert(claws.Count(c=>((c>>8)&255)>((c>>16)&255)*1.5 && (c&255)>75)>30,"Eigene Gliedmaßen im Bild");
        for(int i=0;i<24;i++)
        {
            float[] drives=new float[42]; drives[11]=.5f; drives[0]=.6f;
            var cmd=new Command(Muscles:drives);
            Input(world,0,cmd); Input(control,0,cmd);
            var view=reader.Capture(world,i%2,null,i%2==0);
            var eyes=renderer.RenderEyes(view,options);
            Assert(eyes.Episode==world.Episode && eyes.Tick==world.Tick && eyes.Animal==i%2,"Synchrones Augenpaar");
            Assert(JsonSerializer.Serialize(world.Observe(0),Definitions.Json)==JsonSerializer.Serialize(control.Observe(0),Definitions.Json),
                "Identische Körperbeobachtung mit beiden und ohne Kameras");
        }
        var moved=reader.Capture(world,0,null,false) with {Blocks=[marker]};
        Assert(!original.SequenceEqual(renderer.RenderEyes(moved,options).Left.Pixels),"Bewegte Augen");
        Console.WriteLine($"Parallaxe am nahen Prüfstein {left-right:F1} px, beide Verdeckungen und 24 Vergleichsticks bestanden.");
    }

    public static int BenchmarkEyes()
    {
        Console.WriteLine($"{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, {Environment.OSVersion}, {Environment.ProcessorCount} logische CPUs");
        foreach(bool on in new[]{false,true})
        {
            using var world=new Simulation(ShippedMap("default"));
            var reader=new SceneReader(); var eyes=new ArenaRenderer(); var editor=new ArenaRenderer();
            editor.Camera.Resize(800,500); editor.Camera.Center(new(world.Animals[0].Position,0));
            var brick=world.Config.Product("brick","Basalt");
            for(int i=0;i<500;i++) world.Structure.Add(brick,new(new(4+i%25*2,4+i/25*2,0),.6f,1.2f,.6f),0);
            double sim=0,display=0,stereo=0; int pairs=0;
            for(int i=-120;i<180;i++)
            {
                var t=Stopwatch.GetTimestamp(); world.Step();
                if(i>=0) sim+=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                t=Stopwatch.GetTimestamp(); var scene=reader.Capture(world,0,null,false); editor.Render(scene,new(true));
                if(i>=0) display+=Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                if(on && i%6==0)
                {
                    t=Stopwatch.GetTimestamp(); eyes.RenderEyes(scene,new());
                    if(i>=0) { stereo+=Stopwatch.GetElapsedTime(t).TotalMilliseconds; pairs++; }
                }
            }
            Console.WriteLine($"Vorschau {on}, 180 Ticks, Simulation {sim/180:F3}, Editor {display/180:F3}, {pairs} Paare, Auge-Paar {stereo/Math.Max(1,pairs):F3} ms; {world.Structure.Contacts} aktive Kontaktpaare");
        }
        return 0;
    }
}
