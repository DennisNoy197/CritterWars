using System.Numerics;
using CritterWars.World;

internal static class ToolChecks
{
    internal static void Run(Definitions cfg)
    {
        using var w=new Simulation(cfg);
        var a=w.Animals[0]; var m=w.Mechanics!; var body=a.Body!;
        var tip=m.Pose(body.Tip);
        float top=Structure.Bounds(tip).Top;
        var end=body.Tool(2);
        // Keep the entire plate above the starting segment, with the distal end below its middle.
        float ceiling=Math.Max(top+.04f,end.Z+.13f);
        m.AddStatic(new(end.X,end.Y,ceiling+.08f),new(.70f,.70f,.16f));
        float peak=0,maxZ=0;
        for(int i=0;i<180;i++)
        {
            float[] muscles=new float[42];
            muscles[38]=.55f; muscles[41]=.85f;
            w.Submit(new(w.Episode,w.Tick,0,new(Muscles:muscles))); w.Step();
            float z=body.Tool(2).Z;
            if(Vector2.Distance(new(end.X,end.Y),new(body.Tool(2).X,body.Tool(2).Y))<.32f)
            {
                maxZ=Math.Max(maxZ,z);
                peak=Math.Max(peak,ContactLoad.Measure(m,[body.Tip],body.Tip,m.LastDt,body.Tool(2)).Force.Length());
            }
        }
        if(peak<=.01f || maxZ>ceiling+.015f || w.Animals[1].Health!=100) throw new Exception($"Stachel und Platte: Kraft {peak:F3}, Höhe {maxZ:F3}/{ceiling:F3}");
        var door=cfg.Product("door","Basalt");
        var gate=w.Structure.Add(door,new(new(9,9,0),1,1,2),0);
        Vector3 outside=new(9.5f,8.5f,.5f),inside=new(9.5f,10.5f,.5f);
        if(m.ClearPath(outside,inside)) throw new Exception("Geschlossene Tür");
        m.DoorShape(gate,true); w.Structure.ToggleDoor(gate);
        if(!m.ClearPath(outside,inside) || m.ClearPath(outside with {Z=1.96f},inside with {Z=1.96f}))
            throw new Exception("Öffnung und tragender Türsturz");
        m.DoorShape(gate,false); w.Structure.ToggleDoor(gate);
        if(m.ClearPath(outside,inside)) throw new Exception("Tür schließen");
        Console.WriteLine($"Stachel meldet Kontaktlast an der Platte, Türöffnung und Sturz kollidieren entsprechend ihrer Form.");
    }
}
