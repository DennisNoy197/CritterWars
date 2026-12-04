using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Numerics;
using CritterWars.Rendering3D;
using CritterWars.World;

namespace CritterWars.Checks;

internal static partial class Scenarios
{
    public static int Benchmark3D()
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        Console.WriteLine($"{System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}, {Environment.OSVersion}, {Environment.ProcessorCount} CPUs");
        Console.WriteLine("map parts sites phase view simMean simP95 simMax captureMean renderMean renderP95 renderMax heapMiB workingMiB");
        foreach (string config in new[] { "default", "large" })
            foreach (int count in new[] { 500, 2000 })
                foreach (bool overview in new[] { false, true })
                    MeasureScene(ShippedMap(config), count, overview);
        return 0;
    }
    private static void MeasureScene(Definitions config, int count, bool overview)
    {
        using var world = new Simulation(config); var actor = world.Animals[0];
        var brick = config.Product("brick", "Basalt");
        int width = world.Arena.Columns;
        var rng = new Random(31);
        var origin = new Cell((int)actor.Position.X, (int)actor.Position.Y, 0);
        // A small assembly within the close camera remains visible in every phase.
        for (int x = -4; x <= 4; x += 2)
            for (int z = 0; z < 2; z++)
                world.Structure.Add(brick, new(new(origin.X + x, origin.Y - 4, z * brick.Shape.Z), brick.Shape.X, brick.Shape.Y, brick.Shape.Z), 0);
        for (int i = world.Structure.Blocks.Count; i < count; i++)
        {
            Box3 box;
            do box = new(new(rng.Next(width - 1), rng.Next(width), 0), brick.Shape.X, brick.Shape.Y, brick.Shape.Z);
            while (!world.Structure.Fits(box) || world.Animals.Any(a => box.Distance(a.Position.X, a.Position.Y, 0) < 8));
            world.Structure.Add(brick, box, 0);
        }
        actor.Add("basalt", brick.Shape.Volume);
        var hand=new float[42];
        void Work(int i)
        {
            var j=actor.JointPositions(); var speed=actor.JointSpeeds();
            for(int axis=4;axis<10;axis++)
            {
                float v=Math.Clamp(((axis==5?-.42f:0)-j[axis])*5-speed[axis]*.45f,-1,1);
                hand[axis*2]=Math.Max(0,v); hand[axis*2+1]=Math.Max(0,-v);
            }
            if(actor.Status.Reason=="close_jaws" || actor.Held!=null) hand[20]=1;
            if(i>=100) { hand[20]=0; hand[21]=1; }
            if(i==99 && world.Structure.Blocks.Count==count) throw new InvalidOperationException("Fertigung: "+actor.Status+" / "+actor.JointPositions()[5]);
            var cmd=i==28?new Command("craft",Hand:0,Portions:[brick.Shape.Volume,0,0,0],Muscles:hand):
                i==100?new Command("drop",Hand:0,Muscles:hand):new Command(Muscles:hand);
            world.Submit(new(world.Episode,world.Tick,0,cmd));
        }
        var renderer = new ArenaRenderer();
        renderer.Camera.Resize(800, 500);
        var reader = new SceneReader();
        SceneSnapshot Read() => reader.Capture(world, 0, null, false);
        renderer.Camera.Center(new(actor.Position, 0));
        if (overview) renderer.Overview(Read());
        for (int i = 0; i < 32; i++)
        {
            world.Step();
            var view = Read();
            renderer.Render(view, new(true));
        }
        void Measure(string name, Action<int> action)
        {
            const int n = 120;
            var sim = new double[n]; var copy = new double[n]; var times = new double[n];
            for (int i = 0; i < n; i++)
            {
                var t = Stopwatch.GetTimestamp();
                action(i); world.Step();
                sim[i] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                t = Stopwatch.GetTimestamp(); var view = Read(); copy[i] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
                t = Stopwatch.GetTimestamp();
                renderer.Render(view, new(true));
                times[i] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            }
            double heap = GC.GetTotalMemory(true) / 1048576d;
            using var process = Process.GetCurrentProcess();
            double working = process.WorkingSet64 / 1048576d;
            Array.Sort(sim);
            string viewName = overview ? "gesamt" : "nah";
            Array.Sort(times);
            Console.WriteLine($"{width} {count} {world.Sources.Count} {name} {viewName} {sim.Average():F3} {sim[113]:F3} {sim[^1]:F3} {copy.Average():F3} {times.Average():F3} {times[113]:F3} {times[^1]:F3} {heap:F1} {working:F1}");
        }
        Measure("Ruhe", _ => { });
        for(int i=0;i<120;i++) { Work(-1); world.Step(); }
        Measure("Bau+Gang", i =>
        {
            Work(i);
            var legs=new float[42]; int stand=i/30%2;
            for(int g=0;g<2;g++) { legs[g*4+(g==stand?1:0)]=.5f; legs[g*4+2+(g==stand?1:0)]=.45f; }
            world.Submit(new(world.Episode, world.Tick, 1, new(Muscles:legs,Stand:stand)));
        });
        Assert(actor.Held == null && world.Structure.Blocks.Count == count + 1, "Lastszene hat gebaut: "+actor.Status);
        var pier = world.Structure.Add(brick, new(origin + new Cell(-4, 1, 0), brick.Shape.X, brick.Shape.Y, brick.Shape.Z), 0);
        var tower = new List<Block>();
        for (int z = 1; z <= 4; z++) tower.Add(world.Structure.Add(brick, new(new(origin.X - 4, origin.Y + 1, z * brick.Shape.Z), brick.Shape.X, brick.Shape.Y, brick.Shape.Z), 0));
        world.Step();
        Measure("Fall", i => { if (i == 0) world.Structure.Remove(pier); });
        Assert(tower.Any(b => b.Box.At.Z < brick.Shape.Z*.5f || b.Box.At.Z == 0 || !world.Structure.Blocks.ContainsKey(b.Id)), "Einsturz");
    }
}
