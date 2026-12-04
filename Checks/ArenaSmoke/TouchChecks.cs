using System.Diagnostics;
using System.Numerics;
using BodyHandle = BepuPhysics.BodyHandle;
using CritterWars.World;

internal static class TouchChecks
{
    internal static void Run(Definitions cfg)
    {
        const float dt=1f/240;
        static void Check(bool ok,string name) { if (!ok) throw new Exception(name); }
        foreach (var (part,zone) in new[]{("upper",2),("palm",4),("jaw",5),("tail",25),("shaft",14)})
        {
            using var w = new Simulation(cfg);
            var a=w.Animals[0]; var m=w.Mechanics!; var body=a.Body!;
            var p=a.PhysicalSegments().First(s=>s.Name==part).Pose;
            var at = p.Center + Vector3.Transform(new Vector3(part=="upper" ? p.Size.X*.42f : 0,0,p.Size.Z/2+.006f),p.Rotation);
            m.AddStatic(at,new(.028f));
            m.Substep(1f/240); body.Skin.Read();
            var active=string.Join(",",BodyChannels.Zones.Where((_,i)=>a.Skin[i].Contact));
            Check(a.Skin[zone].Contact,$"{part} an Prüfkörper: {active}");
            if (part=="upper") Check(!a.Skin[4].Contact && !a.Skin[5].Contact,"Freie Hand");
            if (part=="palm" || part=="jaw") Check(!a.Skin[2].Contact,"Freier Ellenbogen");
        }
        foreach (int side in new[]{0,1})
        {
            using var w = new Simulation(cfg);
            var a=w.Animals[side]; var body=a.Body!; var m=w.Mechanics!;
            var upper=a.PhysicalSegments().Where(s=>s.Name=="upper").ElementAt(side).Pose;
            var elbow=upper.Center+Vector3.Transform(Vector3.UnitX*upper.Size.X*.42f, upper.Rotation);
            m.AddStatic(elbow + Vector3.UnitZ*(upper.Size.Z*.5f+.09f),new(.09f,.09f,.18f));
            int axis=5+7*side, elbowZone=2+6*side;
            body.Drive(0,1,0,dt);
            m.Engine.Bodies[body.Chest].BecomeKinematic();
            float peak=0,load=0,velocity=0;
            for(int i=0;i<120;i++)
            {
                body.Input[axis*2+1]=.7f; body.Drive(0,1,0,dt); m.Substep(dt); body.Read(dt,.01f); body.Skin.Read();
                if(a.Skin[elbowZone].Normal<=peak || a.Skin[elbowZone+2].Contact) continue;
                peak=a.Skin[elbowZone].Normal; load=a.AxisReading(axis).NegativeLoad; velocity=Math.Abs(a.AxisReading(axis).Velocity);
            }
            Check(peak>.1f && load>.05f && velocity<2,"Kraftübertragung Ellenbogen "+side+$": {peak}/{load}/{velocity}");
        }
        using var rig=new RigidMechanics(cfg);
        BodyHandle Box(Vector3 p,Vector3 size)=>rig.Body(new(p,Quaternion.Identity,size),1,.6f);
        var weight=Box(new(7,7,.25f),new(.5f)); var skin=new BodySkin(rig); skin.Register(weight,0);
        for(int i=0;i<60;i++) rig.Substep(dt);
        skin.Read();
        Check(skin.Values[0].Contact && Math.Abs(skin.Values[0].Normal-cfg.Physics.Gravity)<.5,"Statische Traglast "+skin.Values[0]);
        var sleeper=rig.Engine.Bodies[weight]; sleeper.Awake=false;
        for(int i=0;i<20;i++) rig.Substep(dt/2);
        skin.Read();
        Check(skin.Values[0].Contact && Math.Abs(skin.Values[0].Normal-cfg.Physics.Gravity)<.5,"Schlafende Traglast "+skin.Values[0]);
        var opposing=Box(new(12,12,2),new(.5f)); var pair=new BodySkin(rig); pair.Register(opposing,0);
        rig.AddStatic(new(11.504f,12,2),new(.5f,1,1)); rig.AddStatic(new(12.496f,12,2),new(.5f,1,1));
        for(int i=0;i<8;i++) rig.Substep(dt);
        pair.Read(); var pressure=pair.Values[0];
        Check(pressure.Contact && pressure.Normal>1 && Math.Abs(pressure.Force.X)<pressure.Normal*.1f,"Gegendruck "+pressure);
        var mount=Box(new(18,18,3),new(.12f)); rig.Engine.Bodies[mount].BecomeKinematic();
        var link=Box(new(18.35f,18,3),new(.64f,.12f,.12f));
        var hinge=new MuscleJoint(rig,mount,link,new(18,18,3),Vector3.UnitZ,false,.25f,2,4,.02f);
        var jointSkin=new BodySkin(rig); jointSkin.Register(link,1);
        for(int i=0;i<300;i++) { hinge.Drive(1,0,1); rig.Substep(dt); hinge.Read(dt,.01f); }
        jointSkin.Read();
        Check(Math.Abs(hinge.Position-.25f)<.012f && Math.Abs(hinge.Velocity)<.03f &&
            hinge.Force[0]>.95f && !jointSkin.Values[1].Contact,"Gelenkanschlag ohne Hautkontakt");
        var partA=Box(new(22,22,3),new(.4f)); var partB=Box(new(22.397f,22,3),new(.4f));
        var shared=new BodySkin(rig); shared.Register(partA,1); shared.Register(partB,4);
        rig.Substep(dt); shared.Read();
        Check(shared.Values[1].Contact && shared.Values[4].Contact && shared.Values[1].Normal>.01f &&
            (shared.Values[1].Force+shared.Values[4].Force).Length()<.02f,"Selbstkontakt auf zwei Oberflächen");
        rig.Remove(partB);
        Check(!shared.Values[1].Contact && !shared.Values[4].Contact,"Entfernung ohne weiteren Tick");
        var barely=Box(new(26,26,3),new(.5f)); var noLoad=new BodySkin(rig); noLoad.Register(barely,1);
        rig.AddStatic(new(26.5f,26,3),new(.5f)); rig.Substep(dt); noLoad.Read();
        Check(noLoad.Values[1].Contact && noLoad.Values[1].Normal<.01f,"Lastfreie Berührung innerhalb der Toleranz");
        using var world=new Simulation(cfg);
        var animal=world.Animals[0]; var second=world.Animals[1];
        Check(animal.Skin.ToArray().All(v=>v==default) && BodyChannels.Zones.Distinct().Count()==28,"Reset/Schema");
        var first=animal.Body!.Axes[5].Reading;
        for(int i=0;i<15;i++)
        {
            var input=new float[42]; input[11]=.65f;
            world.Submit(new(world.Episode,world.Tick,0,new(Muscles:input))); world.Step();
        }
        var actual=animal.AxisReading(5);
        Check(actual.Position<first.Position-.015f && actual.PositiveLength!=first.PositiveLength && actual.NegativeLoad>0,"Freie Achse");
        Check(animal.Skin.Length==second.Skin.Length && second.Skin.ToArray().Any(v=>v.Normal>.1),"Profile");
        Console.WriteLine($"Tastsinn: 28 Zonen, Standlast {skin.Values[0].Normal:F2} N, Gegendruck {pressure.Normal:F2} N / Fx {pressure.Force.X:F2} N.");
        if (!Environment.GetCommandLineArgs().Contains("--touch-benchmark")) return;
        var clay=cfg.Product("brick","Basalt");
        for(int i=0;i<500;i++) world.Structure.Add(clay,new(new(4+i%25*2,4+i/25*2,0),.6f,1.2f,.6f),0);
        for(int i=0;i<32;i++) world.Step();
        var watch=Stopwatch.StartNew();
        for(int i=0;i<1000;i++)
        {
            for(int j=0;j<4;j++) world.Mechanics!.RememberSkinStepTimes(world.Mechanics.LastDt);
            foreach(var a in world.Animals) a.Body!.Skin.Read();
        }
        Console.WriteLine($"Haut beider Tiere {watch.Elapsed.TotalMilliseconds/1000:F4} ms pro Durchlauf; {world.Mechanics!.Engine.Bodies.ActiveSet.Count} aktive Starrkörper, {world.Mechanics.Contacts.Count} aktive Kontaktpaare, 500 Steine.");
    }
}
